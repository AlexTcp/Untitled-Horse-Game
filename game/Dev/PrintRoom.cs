using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Figures;
using HorseGame.Mornings;
using HorseGame.Nature;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Dev;

/// <summary>
/// Poses the scenes of the training cards and letters for their prints: `demo=Prints to=C:/dir only=swim,farrier,letters/`. Of each it keeps what
/// the press needs: the picture, which way every surface faces, how far away everything is, the same of the figures alone, and
/// what steams. `tools/prints/press.py` makes the prints out of that.
/// </summary>
public sealed partial class PrintRoom : Control
{
	private static readonly Vector2I Plate = new(2304, 1296);

	/// <summary>Horses to choose from. No two neighbours are alike.</summary>
	private static readonly HorseLook[] Coats =
	[
		new() { Coat = Coat.Bay, Shade = 0.35, Face = FaceMark.Star, Socks = [0, 0, 0.35, 0] }, new() { Coat = Coat.Grey, Shade = 0.30, Dapple = 0.8 }, new() { Coat = Coat.Chestnut, Shade = 0.30, Face = FaceMark.Blaze, Socks = [0.5, 0, 0.6, 0.4] },
		new() { Coat = Coat.DarkBay, Shade = 0.55, Face = FaceMark.Strip }, new() { Coat = Coat.Chestnut, Shade = 0.6, Face = FaceMark.Star, Socks = [0, 0.3, 0, 0] }, new() { Coat = Coat.Bay, Shade = 0.6, Socks = [0.4, 0.4, 0.5, 0.5], Face = FaceMark.Blaze },
		new() { Coat = Coat.Grey, Shade = 0.6, Dapple = 0.9 }, new() { Coat = Coat.Bay, Shade = 0.2, Face = FaceMark.Snip }, new() { Coat = Coat.Black, Shade = 0.6, Face = FaceMark.Star }, new() { Coat = Coat.Roan, Shade = 0.4 },
	];

	private static readonly string[] Names = ["Lantern", "Neighbor", "Snowdrop", "Harbour", "Quarter", "Whistle", "Copper", "Road", "Nettle", "Larkspur"];

	/// <summary>One picture to take.</summary>
	/// <param name="Track">Which of the season's three meets it is taken at.</param>
	private sealed record Subject(string Name, Where Where, int Track, Color Ink, int Number);

	private string _to;
	private readonly List<Task> _writing = [];
	private List<Subject> _subjects;

	public static PrintRoom Of(string to, string only)
	{
		var wanted = only.Split(',', StringSplitOptions.RemoveEmptyEntries);
		// Neighbours in a deck are seen side by side: another place, another season and another horse for each.
		var all = Game.Content.Cards.GroupBy(c => c.Family).SelectMany(g => g.Select((card, i) => new Subject(card.Id, Scenes.Of(card.Id), (i + (int)g.Key) % 3, Words.FamilyColor(card.Family), i * 3 + (int)g.Key))).ToList();
		// The letters are nobody's: they have the green of the game.
		all.AddRange(Game.Content.Events.Select(e => e.Id).Append("no_runners").Select((id, i) => new Subject("letters/" + id, Scenes.Of("letters/" + id), i % 3, Skin.GreenMid, i * 3 + 1)));
		return new PrintRoom { Name = "PrintRoom", _to = to, _subjects = [.. all.Where(s => wanted.Length == 0 || wanted.Any(w => s.Name == w || w.EndsWith('/') && s.Name.StartsWith(w))).OrderBy(s => (s.Where, s.Track, s.Ink.ToHtml()))] };
	}

	/// <summary>All pictures have been taken.</summary>
	public bool Done { get; private set; }

	public override async void _Ready()
	{
		Directory.CreateDirectory(_to + "/letters");
		foreach (var group in _subjects.GroupBy(s => (s.Where, s.Track, s.Ink)))
		{
			var place = Build(group.Key.Where, group.Key.Track, Barn(group.Key.Ink));
			AddChild(place);
			foreach (var subject in group)
				await Take(place, subject);
			place.QueueFree();
		}
		await Task.WhenAll(_writing);
		GD.Print($"PRINTS {_subjects.Count} taken");
		Done = true;
	}

	/// <summary>The stable of a family of cards has its colour.</summary>
	private static Silks Barn(Color ink)
	{
		var (main, second) = ("#" + ink.ToHtml(false), "#F3E9D2");
		return new Silks { Pattern = SilksPattern.Quarters, Main = main, Second = second, SleeveMain = second, SleeveSecond = main, Cap = CapPattern.Quarters, CapMain = main, CapSecond = second };
	}

	private static Place Build(Where where, int track, Silks silks)
	{
		var meet = Game.Content.Meets.Where(m => Game.Content.Track(m.Track) != null).ElementAt(track);
		var (at, year) = (Game.Content.Track(meet.Track), Foliage.Of(meet.Id));
		var yard = new YardPlan("", silks, 6, year, Land.Of(at.Name), Cast.Groom(5, silks));
		return Scenes.Build(where, at, year, yard, [.. Enumerable.Range(0, 5).Select(i => Lodger(track * 3 + i + 4))]);
	}

	private static Lodger Lodger(int which) => new(which + 1, Names[which % Names.Length], Coats[which % Coats.Length], false, 0.4f);

	private async Task Take(Place place, Subject subject)
	{
		var horses = Enumerable.Range(0, 6).Select(i => Lodger(subject.Number + i)).ToList();
		place.Play(subject.Name, new Party(horses, [], Barn(subject.Ink), 5));
		place.Appear(Plate, 0);
		var time = place.Scene.Still;
		place.ShowAt(time, still: true);
		await Keep(place, $"{subject.Name}_c");
		// The rest is measured and not seen: no light, no air, and what is written comes out as it is.
		var quad = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, Layers = 3, ExtraCullMargin = 10000 };
		var pass = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Dev/print_pass.gdshader") };
		pass.RenderPriority = 127;
		quad.MaterialOverride = pass;
		var eye = place.Eye;
		eye.AddChild(quad);
		quad.Position = new Vector3(0, 0, -1);
		(eye.Environment, var seen) = (new Godot.Environment { BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.Black, TonemapMode = Godot.Environment.ToneMapper.Linear }, eye.CullMask);
		await Keep(place, $"{subject.Name}_n");
		pass.SetShaderParameter("told", 1);
		await Keep(place, $"{subject.Name}_d");
		eye.CullMask = Race.RaceField.Layer;
		await Keep(place, $"{subject.Name}_m");
		// Steam and breath come after the black, not before it, and hide behind whatever is there. Dust and lettering are no steam.
		eye.CullMask = seen;
		var dust = place.FindChildren("*", "", true, false).OfType<Node3D>().Where(n => n is Race.Kickback or Label3D && n.Visible).ToList();
		dust.ForEach(d => d.Visible = false);
		pass.SetShaderParameter("told", 2);
		pass.RenderPriority = -128;
		await Keep(place, $"{subject.Name}_s");
		dust.ForEach(d => d.Visible = true);
		eye.Environment = null;
		quad.QueueFree();
	}

	private async Task Keep(Place place, string name)
	{
		for (var i = 0; i < 2; i++)
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		var image = place.GetTexture().GetImage();
		_writing.Add(Task.Run(() => image.SavePng($"{_to}/{name}.png")));
		if (_writing.Count >= 12)
		{
			await Task.WhenAll(_writing);
			_writing.Clear();
		}
	}
}
