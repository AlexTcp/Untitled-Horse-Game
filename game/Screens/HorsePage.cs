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
/// Everything known about one horse, on one sheet. Your own show what the barn believes; for a rival's horse there is
/// only what anyone can read in the past performances.
/// </summary>
public static class HorsePage
{
	private static readonly (Attr Attr, string Name, string Hint)[] Abilities =
	[
		(Attr.Speed, "Speed", "How fast it can go, and how long above its cruising speed. Rules sprints."),
		(Attr.Foot, "Turn of Foot", "How quickly it changes gear. Too little costs lengths. From about 60 on it mostly decides when to ask: plenty means a short, sharp run made late, less means a longer one that must start sooner."),
		(Attr.Stamina, "Stamina", "How well it holds its speed as the race goes on. Rules routes."),
		(Attr.Gate, "Gate", "How fast and how reliably it leaves the gate. A green one gives away a length, and more in a sprint. A few mornings of schooling teach it."),
		(Attr.Sense, "Racing Sense", "Settles, saves energy, takes openings and does what the rider asks."),
	];

	public static Overlay Open(SeasonFrame frame, int id)
	{
		Overlay sheet = null;
		sheet = Overlay.Of(() => Build(frame, Game.S.Horse(id), () => sheet), new Vector2(1240, 810));
		return sheet;
	}

	private static Control Build(SeasonFrame frame, Horse horse, Func<Overlay> sheet)
	{
		var s = Game.S;
		var mine = horse.Stable == SeasonState.Mine;
		var stable = s.Stables[horse.Stable];
		var sale = s.Market.Find(m => m.Horse == horse.Id);
		var insight = mine || sale != null || s.Scouted.ContainsKey(horse.Id);

		// Left: the picture and who it is.
		// From its first win on, the picture is the one that was taken that day.
		var wins = s.Pictures.Where(p => p.Horse == horse.Id).Reverse().ToList();
		var left = Lay.Column(8, HorsePicture.Of(horse, 400, 250, wins.Count > 0 ? Barn.Shot.Win : Barn.Shot.Side), Plate.Of(horse.Name, 24, 400));
		left.AddChild(Say.Data($"{Words.Kind(horse)}{(horse.BarnName != "" && mine ? $"  ·  \"{horse.BarnName}\" in the barn" : "")}", 18, Skin.Ink, HorizontalAlignment.Center));
		left.AddChild(Say.Data($"By {horse.Sire} out of {horse.Dam}, by {horse.DamSire}", 17, Skin.InkSoft, HorizontalAlignment.Center));
		left.AddChild(Lay.Row(8, Lay.Push(), Badge.Of(stable.Silks, 30), Say.Data(mine ? stable.Name : $"{stable.Trainer}, {stable.Name}", 17), Lay.Push()));
		left.AddChild(Sheet.Hair());
		if (Game.Content.Sire(horse.Sire) is { Text: not "" } sire)
			left.AddChild(Note("quill", $"{horse.Sire}: {sire.Text}"));
		if (horse.Origin != "" && mine)
			left.AddChild(Note("letter", horse.Origin));
		if (insight)
		{
			left.AddChild(Note("heart", horse.Known.KnowsTemper ? Effects.Speak(horse, Advice.TemperText(horse.Temperament)) : "Nobody can say yet what sort of character this is."));
			foreach (var quirk in horse.Quirks.Where(horse.Known.KnowsQuirk).Select(Game.Content.Quirk))
				left.AddChild(Note(quirk.Good > 0 ? "star" : quirk.Good < 0 ? "eye" : "leaf", Words.Habit(horse, quirk)));
			if (Advice.RunText(horse) is { } run)
				left.AddChild(Note("bolt", Effects.Speak(horse, run)));
			if (horse.Known.Growth >= 1)
				left.AddChild(Note("easy", horse.Growth switch { Growth.Early => "An early sort: what you see now is most of it.", Growth.Late => "A late sort: give it time, and it will repay you.", _ => "Comes on at an ordinary pace." }));
			if (horse.Known.Response >= 1)
				left.AddChild(Note("work", horse.Response > 1.15 ? "Learns fast: every lesson counts double with this one." : horse.Response < 0.85 ? "Learns slowly. Be patient." : "Takes to work like most horses."));
		}

		if (wins.Count > 0)
		{
			left.AddChild(Sheet.Hair());
			left.AddChild(Say.Head(wins.Count == 1 ? "A win this season, in your silks" : $"{wins.Count} wins this season, in your silks"));
			foreach (var win in wins)
				left.AddChild(Say.Para($"Week {win.Week}: {win.Race}, by {Units.Margin(win.Margin)}. {win.Jockey} up.", 16, win.Big ? Skin.Burgundy : Skin.InkSoft));
		}

		// Right: ability, trips, surfaces, remarks.
		var right = Lay.Column(8);
		if (insight)
			right.AddChild(Lay.Row(24, Ability(horse, mine).Wide(1.25f), Suits(horse).Wide()));
		else
			right.AddChild(Lay.Row(20, Lay.Column(4, Say.Head("From the past performances"), Say.Data($"Usually runs as: {Words.Style(horse)}", 18), Say.Data($"Best recent figure: {(horse.Lines.Count == 0 ? "none" : horse.Lines.TakeLast(6).Max(l => l.Figure))}", 18), Say.Data($"Worth about {Words.Money(Figures.Value(horse))}", 18)).Wide(), Say.Quote("Not your horse: this is what the public knows. A clocker's notebook tells you more.", 16).Wide()));
		right.AddChild(Lay.Row(8, Say.Head("Past performances"), Lay.Push(), Say.Data($"Career {Words.Record(horse)}", 17, Skin.InkSoft)));
		right.AddChild(Past(horse).Tall(1.6f));
		if (insight && horse.Known.Remarks.Count > 0)
		{
			var remarks = Lay.Column(3);
			foreach (var remark in horse.Known.Remarks.AsEnumerable().Reverse().Take(16))
				remarks.AddChild(Lay.Row(8, Say.Data(remark.Week < 1 ? "Winter" : $"Week {remark.Week}", 15, Skin.InkSoft).Sized(54).Top(), Say.Para(remark.Text, 16), Say.Data(remark.Who, 15, Skin.InkSoft).Top()));
			right.AddChild(Say.Head("What has been said"));
			right.AddChild(Lay.Scroll(Lay.Pad(remarks, 0, 0, 8, 0)).Tall());
		}

		var foot = Lay.Row(8);
		if (mine)
		{
			foot.AddChild(Buttons.Make("Barn name", () => frame.Put(Rename(frame, horse)), icon: "pen"));
			foot.AddChild(Buttons.Make($"Sell for {Words.Money(Game.Engine.SalePrice(horse))}", () => Sell(frame, horse, sheet), icon: "coin")
				.Unless(s.Phase is not (Phase.Planning or Phase.Break) ? "Not while racing is on" : s.MyHorses.Count() <= 1 ? "A barn needs at least one horse" : null));
			foot.AddChild(Say.Data(Market(horse), 16, Skin.InkSoft));
			if (horse.PointedAt > 0)
				foot.AddChild(Say.Data($"Pointed at week {horse.PointedAt}", 17, Skin.Plum));
			if (s.Week < horse.JailUntil)
				foot.AddChild(Say.Data($"Must run for {Words.Money(horse.JailTag)} or more until week {horse.JailUntil}", 17, Skin.InkSoft));
		}
		foot.AddChild(Lay.Push());
		foot.AddChild(Buttons.Primary("Close", () => sheet().Close()));

		var columns = Lay.Row(26, Lay.Scroll(left).Sized(410), right.Wide());
		return Sheet.Of(Lay.Column(12, columns.Tall(), foot), 26);
	}

	/// <summary>What buyers see in the horse against what the barn sees: the moment to sell is when they see more.</summary>
	private static string Market(Horse horse)
	{
		var (theirs, ours) = (Figures.InTheMarket(horse), Figures.Trips.Max(f => Figures.Rating(Advice.Now(horse), f)));
		return Math.Abs(theirs - ours) < 1.5 ? $"Buyers take {horse.Him} for a {theirs:0}, and so do we."
			: $"Buyers {(horse.Lines.Count > 0 ? $"go by {horse.His} last races and see" : $"have never seen {horse.Him} run and hope for")} a {theirs:0}. We make {horse.Him} a {ours:0}.";
	}

	private static Control Note(string icon, string text) => Lay.Row(8, Icons.Icon(icon, 18, Skin.Green).Top(), Say.Para(text, 16));

	private static Control Ability(Horse horse, bool mine)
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

	private static Control Suits(Horse horse)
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
	public static Control Past(Horse horse, int most = 30)
	{
		(string Name, float Width, HorizontalAlignment Align)[] columns =
		[
			("WEEK", 42, HorizontalAlignment.Left), ("TRACK", 38, HorizontalAlignment.Left), ("TRIP", 48, HorizontalAlignment.Left), ("GOING", 56, HorizontalAlignment.Left), ("CLASS", 58, HorizontalAlignment.Left),
			("CALLS", 56, HorizontalAlignment.Left), ("FINISH", 56, HorizontalAlignment.Left), ("BEHIND", 42, HorizontalAlignment.Right), ("FIG", 26, HorizontalAlignment.Right), ("RIDER", 90, HorizontalAlignment.Left),
		];
		var head = Lay.Row(8);
		foreach (var (name, width, align) in columns)
			head.AddChild(Say.Cell(name, width, 13, Skin.InkSoft, align, bold: true));
		head.AddChild(Say.Cell("COMMENT", 60, 13, Skin.InkSoft, bold: true).Wide());
		var rows = Lay.Column(1);
		foreach (var line in horse.Lines.AsEnumerable().Reverse().Take(most))
		{
			var won = line.Finish == 1;
			string[] cells =
			[
				line.Week < 1 ? "Winter" : line.Week.ToString(), line.Track, Units.ShortDistance(line.Furlongs), $"{line.Going}{(line.Surface == Surface.Turf ? " T" : line.Surface == Surface.Synthetic ? " S" : "")}", line.Class,
				string.Join(" ", line.Places.Take(Math.Max(0, line.Places.Count - 1))), $"{SeasonEngine.Ordinal(line.Finish)} of {line.Field}", won ? "–" : Units.ShortMargin(line.Behind), line.Figure.ToString(), Words.Charted(line.Jockey),
			];
			var row = Lay.Row(8);
			for (var i = 0; i < columns.Length; i++)
				row.AddChild(Say.Cell(cells[i], columns[i].Width, 16, won && i is 6 or 8 ? Skin.Burgundy : Skin.Ink, columns[i].Align, bold: i is 6 or 8));
			row.AddChild(Comment(line.Note + (line.ClaimedBy != "" ? $". Claimed by {line.ClaimedBy}" : line.Tag > 0 && line.Class.StartsWith("OC") ? ". In for the tag" : "")).Wide().Hint($"{line.Note}\nWon by {line.Winner}{(line.Second != "" ? $" from {line.Second}" : "")} in {Units.Time(line.WinningTime)}{(line.Earned > 0 ? $". Earned {Words.Money(line.Earned)}" : "")}"));
			rows.AddChild(row);
			rows.AddChild(Sheet.Hair(new Color(Skin.PaperEdge, 0.4f)));
		}
		if (horse.Lines.Count == 0)
			rows.AddChild(Say.Quote(horse.Career().Starts == 0 ? "Has never run." : "Ran far from here, and nobody has the charts.", 17));
		return Lay.Column(2, head, Sheet.Hair(Skin.Green), Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall());
	}

	/// <summary>The chart caller's note, on a second line when it needs one.</summary>
	private static Label Comment(string text)
	{
		var label = Say.Data(text, 15, Skin.InkSoft);
		label.CustomMinimumSize = new Vector2(60, 0);
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		label.AddThemeConstantOverride("line_spacing", -4);
		return label;
	}

	private static Overlay Rename(SeasonFrame frame, Horse horse)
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

	private static void Sell(SeasonFrame frame, Horse horse, Func<Overlay> page) =>
		frame.Put(Ask.Open($"Sell {horse.Name}?", horse.Off
			? $"Somebody with time and a paddock pays {Words.Money(Game.Engine.SalePrice(horse))} for {horse.Name} as things are. Sound, it would be a good deal more."
			: $"A buyer pays {Words.Money(Game.Engine.SalePrice(horse))} today and the van comes this afternoon. {horse.Name} will be racing for someone else."
				+ (Game.Engine.JustBought(horse) ? $" Everybody knows what you paid for {horse.Him}: until week {Game.Engine.FreeToSell(horse)} nobody offers more than that." : ""), "Shake hands on it", () =>
		{
			page().Close();
			frame.Do(Game.Engine.Sell(horse.Id), "coins");
		}));
}
