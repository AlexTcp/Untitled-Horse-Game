using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// Saturday: the day's program on the left, one race on the right. Before it is run that is the program page with last
/// words to the rider; afterwards it is the chart, and why your horse finished where it did.
/// </summary>
public partial class RaceDayPage : Page
{
	private static int _race;

	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	private static bool Mine(RaceCard race) => race.Entries.Any(e => S.Horse(e.Horse).Stable == SeasonState.Mine || WasMine(race, e.Horse));

	/// <summary>A horse of yours that was claimed out of the race ran in your colours all the same.</summary>
	private static bool WasMine(RaceCard race, int horse) => E.Outcomes.TryGetValue(race.Id, out var outcome) && outcome.Reviews.Exists(r => r.Horse == horse);

	private static List<RaceCard> Today => [.. S.ThisWeek];

	public override void Refresh()
	{
		this.Clear();
		if (S.Race(_race) is not { } race || race.Week != S.Week)
			race = Today.FirstOrDefault(r => Mine(r) && !E.Outcomes.ContainsKey(r.Id)) ?? Today.FirstOrDefault();
		_race = race?.Id ?? 0;
		AddChild(Sheet.Of(Program(), 20).Place(0, 0, 0, 1, 14, 14, 424, -14));
		var page = race == null ? Say.Quote("No racing today.", 20) : E.Outcomes.TryGetValue(race.Id, out var outcome) ? Chart(outcome) : Runners(race);
		AddChild(Sheet.Of(page, 22).Place(0, 0, 1, 1, 438, 14, -14, -14));
	}

	// ---- The day ----

	private Control Program()
	{
		var track = Game.Content.Track(Game.Content.Meet(S.Week).Track);
		var rows = Lay.Column(4);
		foreach (var race in Today)
			rows.AddChild(Row(race));
		var wet = S.Wet switch { 0 => "A dry day.", 1 => "Rain overnight, drying out.", 2 => "Rain all morning.", _ => "It is pouring." };
		var waiting = Today.Count(r => Mine(r) && !E.Outcomes.ContainsKey(r.Id));
		var home = Buttons.Primary(waiting > 0 ? "Skip the rest and go home" : "Home to the barn", () => End(waiting), "stall");
		home.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		if (waiting > 0)
			home.ThemeTypeVariation = "";
		return Lay.Column(8, Say.Title(track.Name, 28), Say.Data($"Saturday of week {S.Week}. {wet} {Words.Rail(S.Rail)}.", 16, Skin.InkSoft), Sheet.Rule(), Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall(), home);
	}

	private void End(int waiting)
	{
		void Go() => Frame.Do(E.EndRaceDay(), "page");
		if (waiting == 0)
			Go();
		else
			Frame.Put(Ask.Open("Not staying for it?", $"{Words.Count(waiting, "race")} with a runner of yours {(waiting == 1 ? "has" : "have")} not been run. The horses run all the same, and you read about it in the evening.", "Go home", Go, "Stay"));
	}

	private Control Row(RaceCard race)
	{
		var run = E.Outcomes.TryGetValue(race.Id, out var outcome);
		var names = Lay.Column(-3, Say.Bold(Conditions.Title(race), 17, race.Type == RaceType.Stakes ? Skin.Burgundy : Skin.Ink), Say.Data($"{Words.Trip(race)}, {race.Entries.Count} runners, {Words.Money(race.Purse)}", 15, Skin.InkSoft)).Wide();
		names.GetChild<Label>(0).ClipText = true;
		foreach (var entry in race.Entries.Where(e => S.Horse(e.Horse).Stable == SeasonState.Mine || WasMine(race, e.Horse)))
		{
			var horse = S.Horse(entry.Horse);
			var text = run ? $"{horse.Name}: {SeasonEngine.Ordinal(outcome.Lines[outcome.Result.Runners.FindIndex(r => r.Entrant.HorseId == horse.Id)].Finish)}" : horse.Name;
			names.AddChild(Lay.Row(6, Cloth.Of(entry.Post, 18), Say.Bold(text, 16, Skin.Burgundy)));
		}
		var number = Lay.Panel(Skin.Box(run ? Skin.InkSoft : Mine(race) ? Skin.Burgundy : Skin.Green, 3), Say.Bold(race.Number.ToString(), 18, Skin.Paper, HorizontalAlignment.Center)).Sized(28, 28).Top();
		return Pick.Row(Lay.Row(10, number, names, run ? Icons.Icon("check", 16, Skin.GreenMid) : Lay.Gap(1)), race.Id == _race, () =>
		{
			_race = race.Id;
			Refresh();
		});
	}

	// ---- Before the race ----

	private Control Runners(RaceCard race)
	{
		var field = race.Entries.OrderBy(e => e.Post).ToList();
		var horses = field.Select(e => S.Horse(e.Horse)).ToList();
		var going = E.GoingFor(race);
		var pace = Form.Pace(horses);
		var picks = field.OrderByDescending(e => Form.Public(S.Horse(e.Horse), race.Furlongs, race.Surface) ?? 40).Take(3).ToList();
		var course = Game.Content.Track(race.Track).Courses.First(c => c.Surface == race.Surface).Build();

		var picked = Lay.Row(6, Say.Bold("Clocker's selections", 16, Skin.InkSoft));
		foreach (var entry in picks)
			picked.AddChild(Cloth.Of(entry.Post, 22));
		var head = Lay.Row(18, Lay.Column(2, Say.Head($"Race {race.Number}"), Say.Title(Conditions.Title(race), 28, race.Type == RaceType.Stakes ? Skin.Burgundy : Skin.Ink),
			Say.Data($"{Units.DistanceName(race.Furlongs)}, {Words.Surface(race.Surface)} ({going.ToString().ToLowerInvariant()}). {Words.Money(race.Purse)}. {Words.Who(race)}.", 17, Skin.InkSoft), picked).Wide(), TrackMap.Of(course, race.Furlongs, 200));

		var rows = Lay.Column(0);
		foreach (var entry in field)
			rows.AddChild(Runner(race, entry));

		var column = Lay.Column(8, head, Sheet.Rule(), Lay.Row(16, PaceMap(field, horses).Wide(), Lay.Column(0, Say.Bold($"Early pace: {pace.Word}", 17, Skin.Burgundy), Say.Para(pace.Text, 16)).Sized(330)),
			Lay.Column(2, Lay.Pad(Line(Lay.Gap(54, 1), "HORSE", "", "TRAINER", "RIDER", "LBS", "STYLE", "RECORD", "LAST", "FIGURES", Lay.Gap(48, 1), 13, Skin.InkSoft), 6, 0, 14, 0), Sheet.Hair(Skin.Green), Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall()).Tall());
		foreach (var entry in field.Where(e => S.Horse(e.Horse).Stable == SeasonState.Mine))
			column.AddChild(Paddock(race, entry));
		var watch = Buttons.Primary(Mine(race) ? "To the gate" : "Watch it", () => Run(race, watch: true), "flag", sound: "bell_small");
		watch.AddThemeFontSizeOverride("font_size", 24);
		column.AddChild(Lay.Row(10, Lay.Push(), Buttons.Make("Only the result", () => Run(race, watch: false), icon: "ledger"), watch));
		return column;
	}

	private Control Runner(RaceCard race, Entry entry)
	{
		var horse = S.Horse(entry.Horse);
		var stable = S.Stables[horse.Stable];
		var mine = horse.Stable == SeasonState.Mine;
		var jockey = Game.Content.Jockeys[entry.Jockey];
		var row = Line(Lay.Row(4, Cloth.Of(entry.Post, 24), Badge.Of(stable.Silks, 26)).Sized(54), horse.Name, Words.Kind(horse), stable.Trainer, Words.Rider(jockey), $"{entry.Weight - jockey.Allowance}", Words.Style(horse),
			horse.Career().Starts == 0 ? "First start" : horse.Career().ToString(), Words.Finishes(horse, 4), Words.LastFigures(horse), Slim(Buttons.Quiet("Form", () => Frame.OpenHorse(horse.Id))).Sized(48), 16, mine ? Skin.Burgundy : Skin.Ink);
		Control lines = row;
		var remark = race.Claims.Exists(c => c.Horse == horse.Id && c.Stable == SeasonState.Mine) ? "Your claim is in for this one." : S.Scouted.ContainsKey(horse.Id) ? $"Marked up: {Words.Likely(horse, race)}." : "";
		if (remark != "" && !mine)
			lines = Lay.Column(-4, row, Lay.Pad(Say.Data(remark, 15, Skin.GreenMid), 64, 0, 0, 0));
		return Lay.Panel(Skin.Box(mine ? Skin.BrassLight.Lerp(Skin.Paper, 0.6f) : new Color(Skin.PaperShade, entry.Post % 2 == 0 ? 0.40f : 0.05f), 3), Lay.Pad(lines, 6, 2, 6, 2));
	}

	/// <summary>One line of the program. The heading has the same columns.</summary>
	private HBoxContainer Line(Control badge, string horse, string kind, string trainer, string rider, string weight, string style, string record, string last, string figures, Control form, int size, Color color)
	{
		var heading = size < 15;
		Color? ink = heading ? color : null;
		var (sort, starts) = (Say.Cell(kind, 122, size - (heading ? 0 : 1), Skin.InkSoft), Say.Cell(record, 68, size, ink));
		sort.Visible = starts.Visible = !Lay.Narrow(this);
		return Lay.Row(9, badge, Say.Cell(horse, 60, size + (heading ? 0 : 2), color, bold: true).Wide(1.2f), sort, Say.Cell(trainer, 60, size, ink).Wide(1.2f), Say.Cell(rider, 60, size, ink).Wide(1.1f), Say.Cell(weight, 28, size, ink),
			Say.Cell(style, 88, size, ink), starts, Say.Cell(last, 58, size, ink), Say.Cell(figures, 66, size, ink, bold: !heading), form);
	}

	/// <summary>A button no higher than its row of the table.</summary>
	private static Button Slim(Button button)
	{
		foreach (var state in new[] { "normal", "hover", "pressed", "focus" })
		{
			var box = Skin.Box(state == "hover" ? new Color(Skin.PaperEdge, 0.5f) : new Color(0, 0, 0, 0), 4);
			(box.ContentMarginLeft, box.ContentMarginRight, box.ContentMarginTop, box.ContentMarginBottom) = (8, 8, 2, 2);
			button.AddThemeStyleboxOverride(state, box);
		}
		button.CustomMinimumSize = Vector2.Zero;
		button.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		return button;
	}

	/// <summary>Who should be where early on, from front to back.</summary>
	private static Control PaceMap(List<Entry> field, List<Horse> horses)
	{
		var map = Lay.Row(6);
		foreach (var style in new[] { RunStyle.FrontRunner, RunStyle.Stalker, RunStyle.MidPack, RunStyle.Closer })
		{
			var chips = Lay.Flow(3);
			for (var i = 0; i < field.Count; i++)
				if ((Form.Style(horses[i]) ?? RunStyle.MidPack) == style)
					chips.AddChild(Cloth.Of(field[i].Post, 22).Hint(horses[i].Name + (Form.Style(horses[i]) == null ? ", who has never run" : "")));
			if (chips.GetChildCount() == 0)
				chips.AddChild(Say.Data("Nobody", 16, new Color(Skin.InkSoft, 0.6f)));
			map.AddChild(Lay.Panel(Skin.Box(new Color(Skin.PaperShade, 0.4f), 4, null, 0, 6), Lay.Column(3, Say.Data(style switch { RunStyle.FrontRunner => "On the lead", RunStyle.Stalker => "Just behind", RunStyle.MidPack => "In the middle", _ => "Coming late" }, 14, Skin.InkSoft), chips)).Wide());
		}
		return map;
	}

	/// <summary>Last words before the riders go up.</summary>
	private Control Paddock(RaceCard race, Entry entry)
	{
		var horse = S.Horse(entry.Horse);
		var word = Condition.Word(horse);
		var feel = word switch
		{
			"Spot on" => "walks round the paddock like the race is already won",
			"Sharp" => "is on the toes and bright in the eye",
			"Fresh" => "is full of beans, perhaps a little too fresh",
			"Tired" or "Dull" => "looks a little flat today",
			"Short of work" => "is carrying a bit of condition still",
			_ => "looks well",
		};
		return Lay.Panel(Skin.Box(Skin.BrassLight.Lerp(Skin.Paper, 0.72f), 5, Skin.Brass, 1, 10), Lay.Row(16, HorsePicture.Of(horse, 110, 84),
			Lay.Column(4, Lay.Row(8, Cloth.Of(entry.Post, 22), Say.Bold($"{horse.Name} {feel}.", 18)), new OrdersView { Frame = Frame, Horse = horse, Race = race }).Wide()));
	}

	private void Run(RaceCard race, bool watch)
	{
		var outcome = E.Run(race.Id);
		Game.Save();
		if (watch)
		{
			Frame.Watch(outcome);
			return;
		}
		Sound.Play("page");
		Refresh();
	}

	// ---- After the race ----

	private Control Chart(RaceOutcome outcome)
	{
		var race = outcome.Race;
		var head = Lay.Row(12, Lay.Column(0, Say.Head($"Race {race.Number}, official"), Say.Title(Conditions.Title(race), 26, race.Type == RaceType.Stakes ? Skin.Burgundy : Skin.Ink),
			Say.Data($"{Units.DistanceName(race.Furlongs)}, {Words.Surface(race.Surface)} ({outcome.Going.ToString().ToLowerInvariant()}) in {Units.Time(outcome.Result.FinalTime)}. Purse {Words.Money(race.Purse)}.", 17, Skin.InkSoft)).Wide());
		if (outcome.Recording != null)
			head.AddChild(Buttons.Make("Watch it again", () => Frame.Watch(outcome), icon: "play").Top());

		var column = Lay.Column(8, head, Sheet.Rule());
		foreach (var review in outcome.Reviews)
			column.AddChild(Review(outcome, review));

		var table = Lay.Column(2, Lay.Row(8, Say.Cell("", 26), Say.Cell("", 26), Say.Cell("HORSE", 60, 13, Skin.InkSoft, bold: true).Wide(1.2f), Say.Cell("RIDER", 60, 13, Skin.InkSoft, bold: true).Wide(), Say.Cell("CALLS", 88, 13, Skin.InkSoft, bold: true), Say.Cell("BEHIND", 56, 13, Skin.InkSoft, HorizontalAlignment.Right, true),
			Say.Cell("FIG", 34, 13, Skin.InkSoft, HorizontalAlignment.Right, true), Say.Cell("COMMENT", 60, 13, Skin.InkSoft, bold: true).Wide(1.7f)), Sheet.Hair(Skin.Green));
		var rows = Lay.Column(1);
		foreach (var (line, runner) in outcome.Lines.Zip(outcome.Result.Runners))
		{
			var mine = outcome.Reviews.Exists(r => r.Horse == runner.Entrant.HorseId);
			var color = mine ? Skin.Burgundy : Skin.Ink;
			var claimed = line.ClaimedBy != "" ? $". Claimed by {line.ClaimedBy}" : "";
			rows.AddChild(Lay.Panel(Skin.Box(mine ? Skin.BrassLight.Lerp(Skin.Paper, 0.6f) : new Color(0, 0, 0, 0), 3, null, 0, 2), Lay.Row(8, Say.Cell(line.Finish.ToString(), 26, 19, Skin.Burgundy, HorizontalAlignment.Right, true), Cloth.Of(line.Post, 23),
				Say.Cell(runner.Entrant.Name, 60, 18, color, bold: true).Wide(1.2f), Say.Cell(line.Jockey, 60, 16).Wide(), Say.Cell(string.Join(" ", line.Places.Take(line.Places.Count - 1)), 88, 16, Skin.InkSoft), Say.Cell(line.Finish == 1 ? "–" : Units.ShortMargin(line.Behind), 56, 17, null, HorizontalAlignment.Right),
				Say.Cell(line.Figure.ToString(), 34, 17, null, HorizontalAlignment.Right, true), Say.Cell(line.Note + claimed, 60, 15, Skin.InkSoft).Wide(1.7f).Hint(line.Note + claimed))));
		}
		table.AddChild(Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall());
		column.AddChild(table.Tall());

		var next = Today.FirstOrDefault(r => Mine(r) && !E.Outcomes.ContainsKey(r.Id));
		column.AddChild(Lay.Row(10, Lay.Push(), next != null ? Buttons.Primary($"On to race {next.Number}", () =>
		{
			_race = next.Id;
			Refresh();
		}, "right") : Buttons.Primary("Home to the barn", () => End(0), "stall")));
		return column;
	}

	/// <summary>What the race was made of for one of your horses, in lengths won and lost.</summary>
	private static Control Review(RaceOutcome outcome, RaceReview review)
	{
		var horse = S.Horse(review.Horse);
		var line = outcome.Lines[outcome.Result.Runners.FindIndex(r => r.Entrant.HorseId == horse.Id)];
		var text = Lay.Column(3, Lay.Row(10, Say.Title($"{horse.Name}, {SeasonEngine.Ordinal(line.Finish)}", 22, Skin.Burgundy), Lay.Push(), Say.Bold(line.Earned > 0 ? Words.Money(line.Earned) : "", 20, Skin.Green)), Say.Para(review.Headline, 18));
		if (review.Reasons.Count > 0)
			text.AddChild(Lay.Row(8, Say.Data("Lengths", 14, Skin.InkSoft).Sized(82), Lay.Row(0, Say.Data("lost", 14, Skin.BurgundyLight, HorizontalAlignment.Center).Wide(), Say.Data("won", 14, Skin.GreenMid, HorizontalAlignment.Center).Wide()).Sized(150))
				.Hint($"What each of these cost {horse.Him} or gave {horse.Him}, taken by itself. The others had troubles of their own, so it does not add up to the margin."));
		foreach (var reason in review.Reasons.Take(4))
			text.AddChild(Lay.Row(8, Say.Bold(reason.What, 16, Skin.InkSoft).Sized(82).Top(), new Balance { Lengths = reason.Lengths }.Sized(150, 18).Top(), Say.Para(reason.Text, 16)));
		text.AddChild(Lay.Row(8, Icons.Icon("eye", 17, Skin.Brass).Top(), Say.Para(review.Lesson, 16, Skin.InkSoft)));
		return Lay.Panel(Skin.Box(new Color(Skin.PaperShade, 0.45f), 5, Skin.PaperEdge, 1, 12), Lay.Row(16, HorsePicture.Of(horse, 130, 104).Top(), text.Wide()));
	}

	/// <summary>Lengths gained to the right in green, lost to the left in burgundy.</summary>
	private partial class Balance : Control
	{
		public double Lengths;

		public override void _Draw()
		{
			var middle = Size.X / 2;
			var wide = (float)Math.Min(1, Math.Abs(Lengths) / 6) * (middle - 26);
			DrawLine(new Vector2(middle, 1), new Vector2(middle, Size.Y - 1), Skin.InkSoft, 1);
			var good = Lengths > 0;
			DrawRect(new Rect2(good ? middle : middle - wide, 4, wide, Size.Y - 8), good ? Skin.GreenMid : Skin.BurgundyLight);
			DrawString(Skin.DataBold, good ? new Vector2(middle + wide + 4, Size.Y - 4) : new Vector2(middle - wide - 34, Size.Y - 4), $"{(good ? "+" : "−")}{Math.Abs(Lengths):0.#}", good ? HorizontalAlignment.Left : HorizontalAlignment.Right, 30, 15, Skin.Ink);
		}
	}
}
