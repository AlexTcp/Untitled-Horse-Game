using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;
using HorseGame.Ui;

namespace HorseGame.Screens;

using Figures = HorseGame.Core.Season.Figures;

/// <summary>
/// Everything known about one horse. Your own show what the barn believes; for a rival's horse there is only what anyone can
/// read in the past performances. <see cref="HorseAlbum"/> puts it on its pages.
/// </summary>
public static class HorsePage
{
	internal static readonly (Attr Attr, string Name, string Hint)[] Abilities =
	[
		(Attr.Speed, "Speed", "How fast it can go, and how long above its cruising speed. Rules sprints."),
		(Attr.Foot, "Turn of Foot", "How quickly it changes gear. Too little costs lengths. From about 60 on it mostly decides when to ask: plenty means a short, sharp run made late, less means a longer one that must start sooner."),
		(Attr.Stamina, "Stamina", "How well it holds its speed as the race goes on. Rules routes."),
		(Attr.Gate, "Gate", "How fast and how reliably it leaves the gate. A green one gives away a length, and more in a sprint. A few mornings of schooling teach it."),
		(Attr.Sense, "Racing Sense", "Settles, saves energy, takes openings and does what the rider asks."),
	];

	/// <summary>Opens its album over the page.</summary>
	public static Overlay Open(SeasonFrame frame, int id)
	{
		Overlay sheet = null;
		var reading = new HorseAlbum.Reading { Horse = id };
		sheet = Overlay.Of(() => HorseAlbum.Of(frame, reading, () => sheet), HorseAlbum.Whole);
		return sheet;
	}

	/// <summary>What buyers see in the horse against what the barn sees: the moment to sell is when they see more.</summary>
	internal static string Market(Horse horse)
	{
		var (theirs, ours) = (Figures.InTheMarket(horse), Figures.Trips.Max(f => Figures.Rating(Advice.Now(horse), f)));
		return Math.Abs(theirs - ours) < 1.5 ? $"Buyers take {horse.Him} for a {theirs:0}, and so do we."
			: $"Buyers {(horse.Lines.Count > 0 ? $"go by {horse.His} last races and see" : $"have never seen {horse.Him} run and hope for")} a {theirs:0}. We make {horse.Him} a {ours:0}.";
	}

	internal static Control Note(string icon, string text) => Lay.Row(8, Icons.Icon(icon, 18, Skin.Green).Top(), Say.Para(text, 16).Top());

	internal static Control Ability(Horse horse, bool mine)
	{
		var grid = Lay.Grid(3, 10, 5);
		foreach (var (attr, name, hint) in Abilities)
		{
			var i = (int)attr;
			var now = horse.Known.Now[i];
			var gained = mine && horse.GainedLately[i] >= 0.25;
			grid.AddChild(Say.Bold(name, 17).Hint(hint));
			grid.AddChild(Band.Of(now, horse.Known.Ceiling[i]).Wide().Hint($"{hint}\nThe crew puts it between {now.Band.Low:0} and {now.Band.High:0} today, and says it could reach {horse.Known.Ceiling[i].Band.Low:0} to {horse.Known.Ceiling[i].Band.High:0}."));
			grid.AddChild(gained ? Icons.Icon("up", 15, Skin.GreenMid).Hint("Has come on this week") : Lay.Gap(15));
		}
		var sure = Advice.Sureness(horse);
		return Lay.Column(5, Lay.Row(8, Say.Head("Ability"), Lay.Push(), Say.Data(sure < 0.3 ? "Mostly guesswork so far" : sure < 0.6 ? "A fair idea" : "Well known", 16, Skin.InkSoft)), grid,
			Say.Para("Green: today, as near as the barn can tell. Brass: what it may grow into. 60 is a useful racehorse.", 14, Skin.InkSoft, Skin.Data));
	}

	internal static Control Suits(Horse horse)
	{
		var known = horse.Known;
		var grid = Lay.Grid(2, 12, 0);
		void Liking(string name, Estimate estimate)
		{
			grid.AddChild(Say.Data(name, 16, Skin.InkSoft));
			grid.AddChild(Say.Bold(Effects.Speak(horse, Advice.SurfaceWord(estimate, horse.Lines.Exists(l => l.Surface.ToString() == name) || horse.Seen.Contains(name))), 16));
		}
		Liking("Dirt", known.Dirt);
		Liking("Turf", known.Turf);
		Liking("Synthetic", known.Synthetic);
		Liking("Wet ground", known.Wet);
		return Lay.Column(4, Say.Head("Distance"), TripCurve.Of(horse).Hint("How well each trip should suit, best at the top."), grid);
	}

	/// <summary>Past performances, newest first, the way they are printed: every race on one line and its note under it.</summary>
	/// <param name="open">Shows the race of a line, by its number among all of the horse.</param>
	/// <param name="slim">The rider goes to the note, where a line is too short for both.</param>
	internal static Control Past(Horse horse, Action<int> open, bool slim)
	{
		(string Name, float Width, HorizontalAlignment Align)[] columns =
		[
			("WEEK", 44, HorizontalAlignment.Left), ("TRACK", 40, HorizontalAlignment.Left), ("TRIP", 54, HorizontalAlignment.Left), ("GOING", 58, HorizontalAlignment.Left), ("CLASS", 74, HorizontalAlignment.Left),
			("CALLS", 60, HorizontalAlignment.Left), ("FINISH", 58, HorizontalAlignment.Left), ("BEHIND", 44, HorizontalAlignment.Right), ("FIG", 28, HorizontalAlignment.Right), ("RIDER", 80, HorizontalAlignment.Left),
		];
		if (slim)
			columns = columns[..^1];
		Label Wide(Label cell, int column) => column == 9 ? cell.Wide() : cell;
		var head = Lay.Row(slim ? 6 : 8);
		for (var i = 0; i < columns.Length; i++)
			head.AddChild(Wide(Say.Cell(columns[i].Name, columns[i].Width, 13, Skin.InkSoft, columns[i].Align, bold: true), i));
		var rows = Lay.Column(1);
		for (var number = horse.Lines.Count - 1; number >= 0; number--)
		{
			var (line, chosen) = (horse.Lines[number], number);
			var won = line.Finish == 1;
			string[] cells =
			[
				line.Week < 1 ? "Winter" : line.Week.ToString(), line.Track, Units.ShortDistance(line.Furlongs), $"{line.Going}{(line.Surface == Surface.Turf ? " T" : line.Surface == Surface.Synthetic ? " S" : "")}", line.Class,
				string.Join(" ", line.Places.Take(Math.Max(0, line.Places.Count - 1))), $"{SeasonEngine.Ordinal(line.Finish)} of {line.Field}", won ? "–" : Units.ShortMargin(line.Behind), line.Figure.ToString(), Words.Charted(line.Jockey),
			];
			var row = Lay.Row(slim ? 6 : 8);
			for (var i = 0; i < columns.Length; i++)
				row.AddChild(Wide(Say.Cell(cells[i], columns[i].Width, 17, won && i is 6 or 8 ? Skin.Burgundy : Skin.Ink, columns[i].Align, bold: i is 6 or 8), i));
			var note = Say.Note((slim ? $"{cells[9]}: " : "") + line.Note + (line.ClaimedBy != "" ? $". Claimed by {line.ClaimedBy}" : line.Tag > 0 && line.Class.StartsWith("OC") ? ". In for the tag" : ""));
			rows.AddChild(Pick.Row(Lay.Column(-3, row, Lay.Pad(note.Wide(), (int)columns[0].Width + (slim ? 6 : 8), 0, 0, 0)), false, () => open(chosen), slim: true, printed: true).Hint($"Won by {line.Winner}{(line.Second != "" ? $" from {line.Second}" : "")} in {Units.Time(line.WinningTime)}{(line.Earned > 0 ? $". Earned {Words.Money(line.Earned)}" : "")}"));
			rows.AddChild(Sheet.Hair(new Color(Skin.PaperEdge, 0.4f)));
		}
		if (horse.Lines.Count == 0)
			rows.AddChild(Say.Quote(horse.Career().Starts == 0 ? "Has never run." : "Ran far from here, and nobody has the charts.", 17));
		return Lay.Column(2, Lay.Pad(head, 7, 0, 0, 0), Sheet.Hair(Skin.Green), Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall());
	}

	internal static Overlay Rename(SeasonFrame frame, Horse horse)
	{
		Overlay sheet = null;
		sheet = Overlay.Of(() =>
		{
			var field = new LineEdit { Text = horse.BarnName, MaxLength = 14, PlaceholderText = "What the grooms call it" };
			void Done()
			{
				Game.Engine.Rename(horse.Id, field.Text);
				sheet.Close();
				frame.Do(null, "page");
			}
			field.TextSubmitted += _ => Done();
			field.Ready += field.GrabFocus;
			return Sheet.Of(Lay.Column(14, Say.Title($"{horse.Name}'s barn name", 24), field, Lay.Row(10, Lay.Push(), Buttons.Make("Never mind", () => sheet.Close()), Buttons.Primary("Write it on the door", Done))), 26);
		}, new Vector2(460, 200));
		return sheet;
	}

	internal static void Sell(SeasonFrame frame, Horse horse, Func<Overlay> page) =>
		frame.Put(Ask.Open($"Sell {horse.Name}?", horse.Off
			? $"Somebody with time and a paddock pays {Words.Money(Game.Engine.SalePrice(horse))} for {horse.Name} as things are. Sound, it would be a good deal more."
			: $"A buyer pays {Words.Money(Game.Engine.SalePrice(horse))} today and the van comes this afternoon. {horse.Name} will be racing for someone else."
				+ (Game.Engine.JustBought(horse) ? $" Everybody knows what you paid for {horse.Him}: until week {Game.Engine.FreeToSell(horse)} nobody offers more than that." : ""), "Shake hands on it", () =>
		{
			page().Close();
			frame.Do(Game.Engine.Sell(horse.Id), "coins");
		}));
}
