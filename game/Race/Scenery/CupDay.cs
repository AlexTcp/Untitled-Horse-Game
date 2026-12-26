using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Figures;
using HorseGame.Ui;

namespace HorseGame.Race.Scenery;

/// <summary>
/// What a stakes race and the Cup have over an ordinary day. For every stakes race the cup waits on a dais by the wire.
/// For the Cup itself the infield is packed too: people on grass banks with tents above them, the name of the race in tall
/// letters, banners in the colours of every runner's stable, and paper in the winner's colours when it is won.
/// </summary>
public sealed partial class CupDay : Node3D
{
	/// <summary>Where the cup waits: metres from the wire along the track, and out from the inside rail.</summary>
	public const float CupAt = 2.1f, CupOff = -4.4f;

	/// <summary>The banks, by their two ends in metres from the wire, and how softly they end. The tote board and the winner's circle lie between them.</summary>
	private static readonly (float From, float To, float Soft)[] Banks = [(-154, -50, 12), (-29, 17.5f, 5), (33.5f, 96, 8)];

	/// <summary>How high they are.</summary>
	private const float Crest = 4.2f;

	private ShaderMaterial _paper;

	/// <summary>The cannons that shoot it and what they shoot: those before the stand, and those inside the track.</summary>
	private readonly Node3D[] _cannons = new Node3D[2];
	private Node3D _cup;
	private double _wire;

	public static CupDay Create(Racetrack track, RaceShow show, Crowd crowd)
	{
		var day = new CupDay { Name = "CupDay" };
		var race = NameOf(show);
		day.Dais(track, race, show.Occasion >= 3);
		if (show.Occasion < 3)
			return day;
		day.Hills(track);
		People(track, show, crowd);
		day.Letters(track, race);
		day.Tents(track);
		day.Banners(track, show);
		if (show.Recording == null)
			return day;
		day._wire = show.Result.FinalTime + show.Recording.ClockStart;
		day.Confetti(track, show);
		return day;
	}

	/// <summary>"Meridian Cup" of "Race 8, Meridian Cup (G1)".</summary>
	public static string NameOf(RaceShow show)
	{
		var title = show.Title[(show.Title.IndexOf(", ", StringComparison.Ordinal) + 2)..];
		var grade = title.IndexOf(" (", StringComparison.Ordinal);
		return grade < 0 ? title : title[..grade];
	}

	/// <summary>Somebody takes the cup away.</summary>
	public void Give() => _cup.Visible = false;

	/// <summary>For somebody who stands with a camera on one side of the track: no paper flies there.</summary>
	public void Spare(bool inside)
	{
		if (_cannons[inside ? 1 : 0] is { } near)
			near.Visible = false;
	}

	public void ShowAt(double time) => _paper?.SetShaderParameter("after", (float)(time - _wire));

	// ---- The cup ----

	private void Dais(Racetrack track, string race, bool great)
	{
		var (cloth, dark, gold) = (Skin.Burgundy, Skin.Burgundy.Darkened(0.35f), new Color("c99a45"));
		var dais = new Shapes()
			.Box(new Vector3(0, 0.14f, 0), new Vector3(3.2f, 0.28f, 2.4f), new Color("dcd6c8")).Box(new Vector3(0, 0.40f, 0), new Vector3(2.3f, 0.26f, 1.7f), new Color("e6e0d2"))
			.Loft(cloth, 20, new Vector3(0, 0.53f, 0), (0, 0.56f, 0.56f), (0.5f, 0.47f, 0.47f), (0.93f, 0.43f, 0.43f), (0.95f, 0, 0))
			.Loft(gold, 20, new Vector3(0, 0.53f, 0), (0.03f, 0.572f, 0.572f), (0.10f, 0.560f, 0.560f)).Loft(gold, 20, new Vector3(0, 0.53f, 0), (0.86f, 0.446f, 0.446f), (0.90f, 0.443f, 0.443f));
		// Folds of the cloth.
		for (var i = 0; i < 14; i++)
		{
			var turn = i * Mathf.Tau / 14;
			var out_ = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn));
			dais.Drum(new Vector3(0, 0.64f, 0) + out_ * 0.535f, new Vector3(0, 1.38f, 0) + out_ * 0.425f, 0.035f, 0.008f, i % 2 == 0 ? cloth : dark, 5);
		}
		var stand = dais.Stand(track.WireAt(CupOff) + new Vector3(CupAt, 0, 0));
		_cup = Trophy.Create(race, great ? 1.05f : 0.72f, great);
		_cup.Position = new Vector3(0, 1.48f, 0);
		stand.AddChild(_cup);
		AddChild(stand);
	}

	// ---- Inside the track ----

	/// <summary>How high the ground is there: metres from the wire along the straight, and in from the rail.</summary>
	private static float Rise(float along, float off)
	{
		var up = Mathf.Clamp((off - 7.5f) / 13.5f, 0, 1);
		var slope = Crest * Mathf.Lerp(up, Mathf.SmoothStep(0, 1, up), 0.55f) * (1 - Mathf.SmoothStep(33, 44, off));
		var most = 0f;
		foreach (var (from, to, soft) in Banks)
			most = Math.Max(most, Mathf.SmoothStep(from, from + soft, along) * (1 - Mathf.SmoothStep(to - soft, to, along)));
		return slope * most;
	}

	/// <summary>The banks themselves, in the grass of the infield.</summary>
	private void Hills(Racetrack track)
	{
		const float wide = 2, deep = 1.5f;
		var rail = track.Oval.Radius + track.Oval.InnerEdge;
		var grass = track.GetNode<MeshInstance3D>("Ground").MaterialOverride;
		foreach (var (from, to, _) in Banks)
		{
			var tool = new SurfaceTool();
			tool.Begin(Mesh.PrimitiveType.Triangles);
			var (columns, rows) = ((int)((to - from) / wide) + 1, (int)(38 / deep));
			for (var row = 0; row <= rows; row++)
				for (var column = 0; column <= columns; column++)
				{
					var (along, off) = (Math.Min(to, from + column * wide), 7 + row * deep);
					tool.SetNormal(new Vector3(Rise(along - 0.5f, off) - Rise(along + 0.5f, off), 1, Rise(along, off + 0.5f) - Rise(along, off - 0.5f)).Normalized());
					// The foot goes a little into the ground.
					tool.AddVertex(new Vector3(track.Wire + along, Rise(along, off) - 0.03f, rail - off));
				}
			for (var row = 0; row < rows; row++)
				for (var column = 0; column < columns; column++)
				{
					var i = row * (columns + 1) + column;
					foreach (var corner in new[] { i, i + columns + 1, i + 1, i + 1, i + columns + 1, i + columns + 2 })
						tool.AddIndex(corner);
				}
			AddChild(new MeshInstance3D { Mesh = tool.Commit(), MaterialOverride = grass });
		}
	}

	private static void People(Racetrack track, RaceShow show, Crowd crowd)
	{
		const int rows = 16;
		var rng = Rng.Stream(0, "infield:" + show.Track);
		var rail = track.Oval.Radius + track.Oval.InnerEdge;
		for (var row = 0; row < rows; row++)
		{
			var full = Mathf.Lerp(0.98f, 0.66f, (float)row / rows);
			var clump = rng.Next();
			for (var along = -152f; along < 94; along += 0.68f)
			{
				if (rng.Chance(0.20))
					clump = rng.Next();
				var off = 6.0f + row * 0.95f + (float)rng.Range(-0.25, 0.25);
				var high = Rise(along, off);
				// On the flat nobody sees anything from farther back. The winner's circle stays free.
				if (clump > full || row > 6 && high < 1 || Mathf.Abs(along - 25) < 7.5f)
					continue;
				var at = new Vector3(track.Wire + along + (float)rng.Range(-0.16, 0.16), high, rail - off);
				if (rng.Chance(0.10))
					crowd.AddChild(at + new Vector3(0, rng.Chance(0.5) ? 1.32f : 0, 0), 0);
				crowd.Add(at, 0, true, far: true);
			}
		}
	}

	/// <summary>The name of the race, on a green wall along the top of the bank behind the wire.</summary>
	private void Letters(Racetrack track, string race)
	{
		// From the camera at the wire, the post comes to stand between the last two words.
		const float size = 4.0f, wall = 1.7f, gap = -3.3f, thick = 0.5f;
		var (font, layers) = (Skin.TitleHeavy, 12);
		var words = race.ToUpperInvariant();
		var cut = words.LastIndexOf(' ');
		var middle = new Vector3(track.Wire + gap, Crest, track.Oval.Radius + track.Oval.InnerEdge - 23);
		// How far the letters stand below the middle of their line.
		var low = (font.GetAscent(96) - font.GetDescent(96)) / 2 / 96 * size;
		void Write(string text, int side)
		{
			if (text == "")
				return;
			var wide = font.GetStringSize(text, fontSize: 96).X / 96 * size;
			var at = middle + new Vector3(side * (0.75f + wide / 2), 0, 0);
			// Many thin ones, one behind the other, make thick letters.
			for (var i = 0; i < layers; i++)
			{
				var letters = Kit.Sign(text, font, size, i == layers - 1 ? Skin.Burgundy : new Color("8a6a38"), at + new Vector3(0, wall + low + 0.02f, (i + 1) * thick / layers));
				letters.AlphaCut = Label3D.AlphaCutMode.OpaquePrepass;
				// A cream edge, so that they can be read before trees and before the sky.
				if (i == layers - 1)
					(letters.OutlineSize, letters.OutlineModulate) = (9, new Color("f6edd8"));
				AddChild(letters);
			}
			AddChild(new Shapes().Box(at + new Vector3(0, wall / 2 - 1.5f, 0), new Vector3(wide + 1.1f, wall + 3, 0.8f), Skin.Green).Box(at + new Vector3(0, wall, 0), new Vector3(wide + 1.3f, 0.10f, 1.0f), Skin.Brass)
				.Box(at + new Vector3(0, wall - 0.24f, 0.40f), new Vector3(wide + 0.7f, 0.04f, 0.04f), Skin.Brass).Stand(Vector3.Zero));
		}
		Write(cut < 0 ? words : words[..cut], -1);
		Write(cut < 0 ? "" : words[(cut + 1)..], 1);
	}

	/// <summary>Round tents with striped roofs, above the crowd.</summary>
	private void Tents(Racetrack track)
	{
		var rng = Rng.Stream(0, "tents:" + track.Wire);
		var rail = track.Oval.Radius + track.Oval.InnerEdge;
		var stripes = new[] { Skin.Burgundy, Skin.Green, Skin.Navy, new Color("b8862f") };
		var i = 0;
		for (var along = -140f; along < 90; along += (float)rng.Range(12, 19), i++)
		{
			var (size, off) = ((float)rng.Range(0.85, 1.25), 27.5f + (float)rng.Range(0, 3));
			var high = Rise(along, off);
			// They stand on the banks, but not behind the letters.
			if (high < Crest * 0.9f || along > -30 && along < 12)
				continue;
			var tent = Tent(stripes[i % stripes.Length]).Stand(new Vector3(track.Wire + along, high, rail - off));
			tent.Scale = Vector3.One * size;
			tent.Rotation = new Vector3(0, (float)rng.Range(0, 3), 0);
			AddChild(tent);
			var cloth = Flags.Cloth(stripes[(i + 1) % stripes.Length], Skin.Paper, 1, 1.5f);
			Flags.Raise(this, tent.Position + new Vector3(0, 5.5f * size, 0), 1.7f, 1.5f, cloth);
		}
	}

	private static Shapes Tent(Color stripe)
	{
		var (cream, white) = (new Color("e9dfc8"), new Color("dedacd"));
		var tent = new Shapes();
		(float Up, float Out)[] roof = [(2.35f, 3.95f), (2.75f, 3.80f), (3.30f, 2.45f), (4.10f, 1.15f), (5.55f, 0.05f)];
		const int sides = 20;
		Vector3 At(int side, int ring) => new(Mathf.Cos(side * Mathf.Tau / sides) * roof[ring].Out, roof[ring].Up - (ring == 0 && side % 2 == 1 ? 0.16f : 0), Mathf.Sin(side * Mathf.Tau / sides) * roof[ring].Out);
		for (var side = 0; side < sides; side++)
			for (var ring = 0; ring + 1 < roof.Length; ring++)
				tent.Face(side / 2 % 2 == 0 ? cream : stripe, At(side, ring), At(side, ring + 1), At(side + 1, ring + 1), At(side + 1, ring));
		for (var post = 0; post < 10; post++)
		{
			var foot = new Vector3(Mathf.Cos(post * Mathf.Tau / 10) * 3.75f, 0, Mathf.Sin(post * Mathf.Tau / 10) * 3.75f);
			tent.Beam(foot, foot + Vector3.Up * 2.75f, 0.09f, white);
		}
		return tent;
	}

	// ---- Colours ----

	/// <summary>A banner for every runner, twice: along the infield rail, and before the stand.</summary>
	private void Banners(Racetrack track, RaceShow show)
	{
		var (count, rail) = (show.Runners.Count, track.Oval.Radius + track.Oval.InnerEdge);
		for (var i = 0; i < 2 * count; i++)
		{
			// None before the letters.
			var along = -116 + i * (146f / (2 * count - 1));
			Banner(this, show.Runners[i % count].Silks, new Vector3(track.Wire + along + (along > -25 ? 34 : 0), 0, rail - 2.2f), 1.75f, 5.2f);
		}
		var (half, middle) = Stand.Extent(track);
		for (var i = 0; i < count; i++)
			Banner(this, show.Runners[i].Silks, new Vector3(middle - half + (i + 0.5f) * 2 * half / count, 0, track.Oval.Radius + track.Oval.Edge + 1.5f), 1.15f, 3.3f);
	}

	/// <summary>One banner on its pole, seen from +Z unless it is turned.</summary>
	internal static void Banner(Node3D parent, Silks silks, Vector3 foot, float wide, float tall, Basis? turned = null)
	{
		var high = tall + 2.9f;
		var pole = new Shapes().Drum(Vector3.Zero, new Vector3(0, high, 0), 0.075f, 0.05f, new Color("e9e4d6"), 8).Ball(new Vector3(0, high + 0.10f, 0), Vector3.One * 0.15f, new Color("c99a45"), 10, 6)
			.Drum(new Vector3(-0.1f, high - 0.18f, 0.02f), new Vector3(wide + 0.22f, high - 0.18f, 0.02f), 0.03f, 0.03f, new Color("c99a45"), 6).Ball(new Vector3(wide + 0.24f, high - 0.18f, 0.02f), Vector3.One * 0.06f, new Color("c99a45"), 6, 4).Stand(foot);
		var cloth = new ShaderMaterial { Shader = Hangs };
		cloth.SetShaderParameter("size", new Vector2(wide, tall));
		cloth.SetShaderParameter("body_pattern", (int)silks.Pattern);
		cloth.SetShaderParameter("sleeve_pattern", (int)silks.Sleeves);
		cloth.SetShaderParameter("body_main", new Color(silks.Main));
		cloth.SetShaderParameter("body_second", new Color(silks.Second));
		cloth.SetShaderParameter("sleeve_main", new Color(silks.SleeveMain));
		cloth.SetShaderParameter("sleeve_second", new Color(silks.SleeveSecond));
		pole.AddChild(new MeshInstance3D
		{
			Mesh = new PlaneMesh { Orientation = PlaneMesh.OrientationEnum.Z, Size = new Vector2(wide, tall), SubdivideWidth = 4, SubdivideDepth = 14, CenterOffset = new Vector3(wide / 2 + 0.08f, -tall / 2, 0) },
			Position = new Vector3(0, high - 0.20f, 0.02f), MaterialOverride = cloth, Layers = 1 | RaceField.Layer,
		});
		pole.Basis = turned ?? Basis.Identity;
		parent.AddChild(pole);
	}

	private static readonly Shader Hangs = GD.Load<Shader>("res://game/Race/Scenery/banner.gdshader");

	// ---- When it is won ----

	private void Confetti(Racetrack track, RaceShow show)
	{
		const int cannons = 16, each = 250;
		var rng = Rng.Stream(0, "confetti");
		var (path, winner) = (show.Recording.Path, show.Result.Runners[0].Index);
		var silks = show.Runners[winner].Silks;

		// One pair of cannons after the other, just before the winner comes to them.
		double When(double s)
		{
			var frames = show.Recording.Frames;
			var last = frames[^1][winner];
			if (last.S < s)
				return (frames.Count - 1) * RaceRecording.FrameTime + (s - last.S) / Math.Max(8, last.V) - _wire;
			var i = frames.Count - 1;
			while (i > 0 && frames[i - 1][winner].S >= s)
				i--;
			return i * RaceRecording.FrameTime - _wire;
		}
		_paper = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/confetti.gdshader") };
		_paper.SetShaderParameter("colours", new[] { new Color(silks.Main), new Color(silks.Second), new Color("e8b64a"), new Color("f1e8d4"), new Color("8f2636") });
		_paper.SetShaderParameter("after", -1f);
		foreach (var inside in new[] { true, false })
		{
			var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new PlaneMesh { Size = new Vector2(0.075f, 0.11f) }, InstanceCount = cannons * each };
			var foot = new Shapes();
			for (var i = 0; i < cannons; i++)
			{
				var ahead = -5 + i * 5.4;
				var (x, z, _) = path.Place(path.Distance + ahead, inside ? -2.6 : track.Oval.Edge + 1.6);
				var at = new Vector3((float)x, 0, (float)z);
				var shot = (float)Math.Max(0.03, When(path.Distance + ahead - 14));
				foot.Drum(at, at + new Vector3(0, 0.95f, inside ? 0.12f : -0.12f), 0.13f, 0.11f, Skin.Green, 10).Drum(at + new Vector3(0, 0.80f, inside ? 0.10f : -0.10f), at + new Vector3(0, 0.88f, inside ? 0.11f : -0.11f), 0.125f, 0.125f, Skin.Brass, 10);
				for (var k = 0; k < each; k++)
				{
					many.SetInstanceTransform(i * each + k, new Transform3D(Basis.Identity, at));
					many.SetInstanceCustomData(i * each + k, new Color((float)rng.Next(), inside ? 1 : -1, shot, 0));
				}
			}
			var side = _cannons[inside ? 1 : 0] = new Node3D();
			side.AddChild(foot.Stand(Vector3.Zero));
			side.AddChild(new MultiMeshInstance3D { Multimesh = many, MaterialOverride = _paper, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(track.WireAt(0) + new Vector3(-40, -1, -40), new Vector3(170, 40, 110)) });
			AddChild(side);
		}
	}
}
