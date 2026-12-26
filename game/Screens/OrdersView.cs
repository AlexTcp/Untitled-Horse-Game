using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>Who rides one of your entered horses, and what you tell the rider.</summary>
public partial class OrdersView : VBoxContainer
{
	public SeasonFrame Frame;
	public Horse Horse;
	public RaceCard Race;

	private static SeasonEngine E => Game.Engine;

	public override void _Ready()
	{
		AddThemeConstantOverride("separation", 6);
		var entry = Race.Entries.Find(e => e.Horse == Horse.Id);
		var planning = Game.S.Phase == Phase.Planning;
		if (planning)
		{
			var jockey = Game.Content.Jockeys[entry.Jockey];
			var together = Horse.Riders.GetValueOrDefault(entry.Jockey);
			AddChild(Lay.Row(9, Portrait.Cameo(jockey.Name, 46), Lay.Column(-3, Say.Bold(Words.Rider(jockey), 18), Say.Data(together > 0 ? $"Has ridden {Horse.Him} {Times(together)}" : $"First time on {Horse.Him}", 15, Skin.InkSoft)).Wide(),
				Buttons.Make("Change rider", () => Frame.Put(RiderSheet.Open(Frame, Horse, Race)), icon: "cap"),
				Buttons.Quiet("Scratch", Scratch, "cross", "Take the horse out of the race again. Costs nothing.")));
		}
		var orders = entry.Tactics;
		AddChild(Line("Early", Buttons.Choices([.. Words.Positions.Select(p => (p.Text, p.Hint))], Array.FindIndex(Words.Positions, p => p.Call == orders.Position), i => Set(t => t.Position = Words.Positions[i].Call))));
		AddChild(Line("Path", Buttons.Choices([.. Words.Paths.Select(p => (p.Text, p.Hint))], Array.FindIndex(Words.Paths, p => p.Call == orders.Path), i => Set(t => t.Path = Words.Paths[i].Call))));
		AddChild(Line("The run", Buttons.Choices([.. Words.Moves.Select(p => (p.Text, p.Hint))], Array.FindIndex(Words.Moves, p => p.Call == orders.Move), i => Set(t => t.Move = Words.Moves[i].Call))));
		// What the barn has learned about the horse and heard about the rail, two reasons at most.
		var others = Race.Entries.Where(e => e.Horse != Horse.Id).Select(e => Game.S.Horse(e.Horse)).ToList();
		foreach (var advice in Advice.ForTheRider(Horse, Race, E.RailFor(Race), Form.Pace(others).Fronts).Take(2))
			AddChild(Lay.Row(6, Icons.Icon("eye", 16, Skin.Brass), Say.Para(advice, 15, Skin.InkSoft).Wide()));
	}

	private static string Times(int n) => n switch { 1 => "once", 2 => "twice", _ => $"{n} times" };

	private static Control Line(string name, HBoxContainer choices)
	{
		foreach (var button in choices.GetChildren().OfType<Button>())
			button.AddThemeFontSizeOverride("font_size", 15);
		return Lay.Row(6, Say.Bold(name, 16, Skin.InkSoft).Sized(56), choices);
	}

	private void Set(Action<Tactics> change)
	{
		var tactics = Race.Entries.Find(e => e.Horse == Horse.Id).Tactics.Copy();
		change(tactics);
		Frame.Do(E.SetTactics(Horse.Id, tactics));
	}

	private void Scratch()
	{
		E.Scratch(Horse.Id);
		Frame.Do(null, "page");
	}
}

/// <summary>The jocks' room: everyone who might ride, what they are good at, and who will say yes.</summary>
public static class RiderSheet
{
	public static Overlay Open(SeasonFrame frame, Horse horse, RaceCard race)
	{
		Overlay sheet = null;
		sheet = Overlay.Of(() =>
		{
			var engine = Game.Engine;
			var jockeys = Game.Content.Jockeys;
			var now = race.Entries.Find(e => e.Horse == horse.Id)?.Jockey ?? -1;
			var rows = Lay.Column(5);
			foreach (var index in Enumerable.Range(0, jockeys.Count).OrderBy(i => engine.RiderSaysNo(i, horse, race) != null).ThenByDescending(i => SeasonEngine.RiderWorth(jockeys[i], horse)))
			{
				var jockey = jockeys[index];
				var no = engine.RiderSaysNo(index, horse, race);
				var together = horse.Riders.GetValueOrDefault(index);
				var about = Lay.Column(-3, Lay.Row(8, Say.Bold(Words.Rider(jockey), 19), Say.Data(together > 0 ? $"{Words.Count(together, "ride")} on {horse.Name}" : "", 15, Skin.GreenMid)), Say.Para(no == null ? jockey.Allowance > 0 ? $"{jockey.About} {Lighter(jockey.Allowance)}" : jockey.About : no + ".", 15, no == null ? Skin.InkSoft : Skin.Burgundy)).Wide().Level();
				var button = index == now ? (Control)Say.Bold("Riding", 17, Skin.Burgundy, HorizontalAlignment.Center).Sized(96) : Buttons.Make("Ask", () =>
				{
					if (frame.Do(engine.SetRider(horse.Id, index), "stamp"))
						sheet.Close();
				}, Theming.Dark).Unless(no).Sized(96);
				var row = Lay.Row(14, Portrait.Of(jockey.Name, 62), about, Skill("Tactics", jockey.Tactics, "Judges pace, sits still and finds the right path. Counts most, above all over a distance."), Skill("Hands", jockey.Hands, "Settles a horse that pulls or worries, and gets it to take the place you asked for."), Skill("Drive", jockey.Drive, "Finds more on the run for home."), button);
				var panel = Lay.Panel(Skin.Box(new Color(Skin.PaperShade, no == null ? 0.45f : 0.2f), 4, new Color(Skin.PaperEdge, 0.6f), 1, 6), row);
				rows.AddChild(panel);
			}
			return Sheet.Of(Lay.Column(10, Lay.Row(10, Say.Title($"A rider for {horse.Name}", 26), Lay.Push(), Buttons.Quiet("Close", () => sheet.Close(), "cross")),
				Say.Para("Good riders go where the winners are. A name for winning, a live horse and rides together all help them say yes. Dot has them in the order she would ask.", 16, Skin.InkSoft), Sheet.Rule(), Lay.Scroll(Lay.Pad(rows, 0, 0, 10, 0)).Tall()), 24);
		}, new Vector2(960, 720));
		return sheet;
	}

	/// <summary>What an apprentice's allowance is worth: about a tenth of a length a pound over a mile, less in a sprint.</summary>
	private static string Lighter(int pounds) => $"{pounds} pounds less to carry, worth {(pounds >= 7 ? "two thirds of a length" : "half a length")} over a mile.";

	/// <summary>A skill as five pips.</summary>
	private static Control Skill(string name, double value, string hint)
	{
		var pips = Lay.Row(3);
		var filled = Math.Clamp((int)Math.Round((value - 0.3) / 0.65 * 5), 1, 5);
		for (var i = 0; i < 5; i++)
			pips.AddChild(Lay.Panel(Skin.Box(i < filled ? Skin.Green : new Color(Skin.Ink, 0.14f), 2), null).Sized(13, 9));
		pips.Alignment = BoxContainer.AlignmentMode.Center;
		return Lay.Column(2, Say.Data(name, 15, Skin.InkSoft, HorizontalAlignment.Center), pips).Snug().Hint(hint);
	}
}
