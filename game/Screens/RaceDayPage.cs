using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Race;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// Saturday, one race at a time. Before it is run you stand in the paddock with the program in your hand; afterwards the
/// program lies open at the race: on the left page why your horse finished where it did, on the right one the chart.
/// </summary>
public partial class RaceDayPage : Page
{
	private static int _race;

	/// <summary>What is seen before the race.</summary>
	private PaddockView _paddock;

	public override bool ShowsPlace => _paddock != null;

	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	internal static bool Mine(RaceCard race) => race.Entries.Any(e => S.Horse(e.Horse).Stable == SeasonState.Mine || WasMine(race, e.Horse));

	/// <summary>A horse of yours that was claimed out of the race ran in your colours all the same.</summary>
	private static bool WasMine(RaceCard race, int horse) => E.Outcomes.TryGetValue(race.Id, out var outcome) && outcome.Reviews.Exists(r => r.Horse == horse);

	internal static List<RaceCard> Today => [.. S.ThisWeek];

	public override void Refresh()
	{
		if (S.Race(_race) is not { } race || race.Week != S.Week)
			race = Today.FirstOrDefault(r => Mine(r) && !E.Outcomes.ContainsKey(r.Id)) ?? Today.FirstOrDefault();
		_race = race?.Id ?? 0;
		var waits = race != null && !E.Outcomes.ContainsKey(race.Id);
		if (waits && _paddock?.Race == race)
		{
			_paddock.Refresh();
			return;
		}
		this.Clear();
		_paddock = null;
		if (waits)
			AddChild(_paddock = PaddockView.Of(this, race));
		else
		{
			var program = Tabs(Booklet.Open(Skin.Green, race == null ? 0 : 2 * race.Number), race, this).OnTheDesk(ThumbIndex.Wide);
			AddChild(program);
			program.Left.AddChild((race == null ? Lay.Middle(Say.Quote("No racing today.", 20).Sized(300)) : Told(E.Outcomes[race.Id], program)).Cover());
			program.Right.AddChild(Chart(race == null ? null : E.Outcomes[race.Id]).Cover());
			// While you read, somebody develops tonight's front page.
			if (E.Outcomes.Count > 0)
				EveningPage.FromTheRail(Paper.Of(S, Game.Content.Track(Game.Content.Meet(S.Week).Track).Name));
		}
		Frame.Behind();
	}

	/// <summary>Turns to another race of the day.</summary>
	internal void Turn(RaceCard race)
	{
		_race = race.Id;
		Refresh();
	}

	/// <summary>What it is like outside.</summary>
	internal static string Sky => S.Wet switch { 0 => "A dry day.", 1 => "Rain overnight, drying out.", 2 => "Rain all morning.", _ => "It is pouring." };

	// ---- The day ----

	/// <summary>The races of the day as the thumb index of the program.</summary>
	internal static Booklet Tabs(Booklet program, RaceCard open, RaceDayPage page)
	{
		foreach (var race in Today)
		{
			var (run, mine) = (E.Outcomes.TryGetValue(race.Id, out var outcome), Mine(race));
			var yours = mine ? $"\nYours: {Words.List([.. Yours(race, outcome)])}" : "";
			program.Tab(race.Number.ToString(), run ? Skin.PaperShade : mine ? Skin.Burgundy : Skin.Green, race == open,
				$"{Conditions.Title(race)}\n{Words.Trip(race)}, {race.Entries.Count} runners, {Words.Money(race.Purse)}{yours}{(run ? "\nHas been run" : "")}", () => page.Turn(race));
		}
		return program;
	}

	/// <summary>Your horses in a race, and once it has been run where they finished.</summary>
	private static IEnumerable<string> Yours(RaceCard race, RaceOutcome outcome) => race.Entries.Where(e => S.Horse(e.Horse).Stable == SeasonState.Mine || WasMine(race, e.Horse)).Select(e => S.Horse(e.Horse).Name
		+ (outcome == null ? "" : $" {SeasonEngine.Ordinal(outcome.Lines[outcome.Result.Runners.FindIndex(r => r.Entrant.HorseId == e.Horse)].Finish)}"));

	/// <summary>The head of the program: the track, the day, and in pencil what is yours today.</summary>
	/// <param name="picture">Stands in the place of the track's name.</param>
	/// <param name="brief">Of yours only the races are named when they are many.</param>
	internal static Control Head(double rail, Control picture = null, bool brief = false)
	{
		var track = Game.Content.Track(Game.Content.Meet(S.Week).Track);
		var yours = Today.Where(Mine).Select(r => $"{Words.List([.. Yours(r, E.Outcomes.GetValueOrDefault(r.Id))])} in the {SeasonEngine.Ordinal(r.Number)}").ToList();
		var note = Say.Pencil(yours.Count == 0 ? "Nothing of ours runs today." : brief && yours.Count > 2 ? $"Ours are in the {Words.List([.. Today.Where(Mine).Select(r => SeasonEngine.Ordinal(r.Number))])}" : $"Ours: {string.Join(", ", yours)}", 21, yours.Count == 0 ? Skin.InkSoft : Skin.Burgundy, HorizontalAlignment.Center);
		note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		note.AddThemeConstantOverride("line_spacing", -6);
		var day = $"Saturday of week {S.Week}. {Sky} {Words.Rail(rail)}.";
		return Lay.Column(0, picture == null ? Printed.Masthead(track.Name, day, low: true, size: 46) : Lay.Column(4, picture, Between.Of(day)), note);
	}

	internal void End(int waiting)
	{
		void Go() => Frame.Do(E.EndRaceDay(), "page");
		if (waiting == 0)
			Go();
		else
			Frame.Put(Ask.Open("Not staying for it?", $"{Words.Count(waiting, "race")} with a runner of yours {(waiting == 1 ? "has" : "have")} not been run. The horses run all the same, and you read about it in the evening.", "Go home", Go, "Stay"));
	}

	// ---- Before the race ----

	/// <summary>A button no higher than its row of the table.</summary>
	internal static Button Slim(Button button)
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
	internal static Control PaceMap(List<Entry> field, List<Horse> horses)
	{
		var map = Lay.Row(6);
		RunStyle?[] places = [RunStyle.FrontRunner, RunStyle.Stalker, RunStyle.MidPack, RunStyle.Closer];
		foreach (var style in horses.Exists(h => Form.Style(h) == null) ? [.. places, null] : places)
		{
			var chips = Lay.Flow(3);
			for (var i = 0; i < field.Count; i++)
				if (Form.Style(horses[i]) == style)
					chips.AddChild(Cloth.Of(field[i].Post, 22).Hint(horses[i].Name));
			if (chips.GetChildCount() == 0)
				chips.AddChild(Say.Data("Nobody", 16, new Color(Skin.InkSoft, 0.6f)));
			map.AddChild(Lay.Panel(Skin.Box(new Color(Skin.PaperShade, 0.4f), 4, null, 0, 6), Lay.Column(3, Say.Data(style switch { RunStyle.FrontRunner => "On the lead", RunStyle.Stalker => "Just behind", RunStyle.MidPack => "In the middle", null => "Never run", _ => "Coming late" }, 14, Skin.InkSoft), chips)).Wide());
		}
		return map;
	}

	internal void Run(RaceCard race, bool watch)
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

	/// <summary>The left page: the race, and what it was made of for yours. Without one of yours in it, who won.</summary>
	private Control Told(RaceOutcome outcome, Booklet program)
	{
		var race = outcome.Race;
		var ink = race.Type == RaceType.Stakes ? Skin.Burgundy : Skin.Green;
		var head = Lay.Row(13, Initial.Of(race.Number.ToString(), 60, ink), Lay.Column(-3, Say.Head($"{Printed.Place(race.Number)} race, official"), Engraved.Of(Conditions.Title(race), 32, ink, least: 20)).Wide().Level());
		if (outcome.Recording != null)
			head.AddChild(Buttons.Make("Watch it again", () => Frame.Watch(outcome), icon: "play").Level());
		var body = Lay.Column(9);
		if (race.Type == RaceType.Stakes)
			body.AddChild(RacePrint.Wide(race.Name, program.Left.Size.X - 8));
		foreach (var review in outcome.Reviews)
			body.AddChild(Review(outcome, review, program.Left.Size.X < 640));
		if (outcome.Reviews.Count == 0)
			body.AddChild(Winner(outcome));
		body.AddChild(Lay.Pad(CourseMap.Of(Game.Content.Track(race.Track), race.Surface, race.Furlongs, Mathf.Min(program.Left.Size.X - 40, 460)), 0, 8, 0, 0));
		body.AddChild(Printed.End());
		return Lay.Column(8, head, Between.Of($"{Units.DistanceName(race.Furlongs)}, {Words.Surface(race.Surface)} ({outcome.Going.ToString().ToLowerInvariant()}) in {Units.Time(outcome.Result.FinalTime)}. Purse {Words.Money(race.Purse)}."), Lay.Scroll(Lay.Pad(body, 0, 0, 8, 0)).Tall());
	}

	private static Control Winner(RaceOutcome outcome)
	{
		var (line, runner) = (outcome.Lines[0], outcome.Result.Runners[0]);
		var horse = S.Horse(runner.Entrant.HorseId);
		var stable = S.Stables[horse.Stable];
		var second = outcome.Lines.Count > 1 ? $" {Words.By(outcome.Lines[1].Behind)}" : "";
		return Lay.Column(12, Lay.Row(18, Badge.Of(stable.Silks, 128), Lay.Column(3, Say.Title($"{horse.Name} wins{second}", 25), Say.Data($"{Words.Kind(horse)}, trained by {stable.Trainer}, {line.Jockey} up", 17, Skin.InkSoft), Say.Para($"{line.Note[..1].ToUpperInvariant()}{line.Note[1..]}.", 17)).Wide().Level()));
	}

	/// <summary>The right page: everybody who ran, in the order in which they finished.</summary>
	private Control Chart(RaceOutcome outcome)
	{
		var rows = Lay.Column(1);
		foreach (var (line, runner) in outcome == null ? [] : outcome.Lines.Zip(outcome.Result.Runners))
		{
			var mine = outcome.Reviews.Exists(r => r.Horse == runner.Entrant.HorseId);
			var claimed = line.ClaimedBy != "" ? $". Claimed by {line.ClaimedBy}" : "";
			var name = Lay.Row(8, Say.Bold(runner.Entrant.Name, 19, mine ? Skin.Burgundy : Skin.Ink), Say.Cell(line.Jockey, 40, 16, Skin.InkSoft).Wide());
			rows.AddChild(Lay.Panel(Skin.Box(mine ? Skin.BrassLight.Lerp(Skin.Paper, 0.6f) : new Color(Skin.PaperShade, line.Finish % 2 == 0 ? 0 : 0.32f), 3, null, 0, 4), Lay.Row(9, Skin.Text(line.Finish.ToString(), Skin.TitleHeavy, 22, Skin.Burgundy, HorizontalAlignment.Right).Sized(26), Cloth.Of(line.Post, 25), Badge.Of(S.Stables[S.Horse(runner.Entrant.HorseId).Stable].Silks, 34),
				Lay.Column(-3, name, Say.Note(line.Note + claimed)).Wide(), Say.Cell(string.Join(" ", line.Places.Take(line.Places.Count - 1)), 74, 17, Skin.InkSoft), Say.Cell(line.Finish == 1 ? "–" : Units.ShortMargin(line.Behind), 50, 18, null, HorizontalAlignment.Right), Say.Cell(line.Figure.ToString(), 32, 19, null, HorizontalAlignment.Right, true))));
		}
		if (outcome?.Lines.Count < 11)
			rows.AddChild(Printed.End());
		var heading = Lay.Row(9, Lay.Gap(26 + 9 + 28 + 9 + 31), Say.Cell("HORSE, RIDER", 60, 13, Skin.InkSoft, bold: true).Wide(), Say.Cell("CALLS", 74, 13, Skin.InkSoft, bold: true), Say.Cell("BEHIND", 50, 13, Skin.InkSoft, HorizontalAlignment.Right, true), Say.Cell("FIG", 32, 13, Skin.InkSoft, HorizontalAlignment.Right, true));

		var waiting = Today.Count(r => Mine(r) && !E.Outcomes.ContainsKey(r.Id));
		var next = Today.FirstOrDefault(r => Mine(r) && !E.Outcomes.ContainsKey(r.Id));
		var buttons = Lay.Row(10, next == null ? null : Buttons.Quiet("Skip the rest and go home", () => End(waiting), "stall"), Lay.Push(),
			next != null ? Buttons.Primary($"On to race {next.Number}", () => Turn(next), "right") : Buttons.Primary("Home to the barn", () => End(0), "stall"));
		return Lay.Column(6, Head(S.Rail), Lay.Column(2, Lay.Pad(heading, 4, 4, 12, 0), Sheet.Hair(Skin.Green), Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall()).Tall(), buttons);
	}

	/// <summary>What the race was made of for one of your horses, in lengths won and lost.</summary>
	/// <param name="narrow">The page has less room than usual.</param>
	private static Control Review(RaceOutcome outcome, RaceReview review, bool narrow)
	{
		var (label, bar) = narrow ? (70, 116) : (82, 150);
		var horse = S.Horse(review.Horse);
		var line = outcome.Lines[outcome.Result.Runners.FindIndex(r => r.Entrant.HorseId == horse.Id)];
		var text = Lay.Column(3, Lay.Row(10, Say.Title($"{horse.Name}, {SeasonEngine.Ordinal(line.Finish)}", 22, Skin.Burgundy), Lay.Push(), Say.Bold(line.Earned > 0 ? Words.Money(line.Earned) : "", 20, Skin.Green)), Say.Para(review.Headline, 18));
		if (review.Reasons.Count > 0)
			text.AddChild(Lay.Row(8, Say.Data("Lengths", 14, Skin.InkSoft).Sized(label), Lay.Row(0, Say.Data("lost", 14, Skin.BurgundyLight, HorizontalAlignment.Center).Wide(), Say.Data("won", 14, Skin.GreenMid, HorizontalAlignment.Center).Wide()).Sized(bar))
				.Hint($"What each of these cost {horse.Him} or gave {horse.Him}, taken by itself. The others had troubles of their own, so it does not add up to the margin."));
		foreach (var reason in review.Reasons.Take(4))
			text.AddChild(Lay.Row(8, Say.Bold(reason.What, 16, Skin.InkSoft).Sized(label).Top(), new Balance { Lengths = reason.Lengths }.Sized(bar, 18).Top(), Say.Para(reason.Text, 16)));
		text.AddChild(Lay.Row(8, Icons.Icon("eye", 17, Skin.Brass).Top(), Say.Para(review.Lesson, 16, Skin.InkSoft)));
		return Lay.Panel(Skin.Box(new Color(Skin.PaperShade, 0.45f), 5, Skin.PaperEdge, 1, 12), Lay.Row(narrow ? 12 : 16, (narrow ? HorsePicture.Of(horse, 98, 120) : HorsePicture.Of(horse, 146, 178)).Top(), text.Wide()));
	}

	/// <summary>Lengths gained to the right in green, lost to the left in burgundy.</summary>
	private partial class Balance : Control
	{
		public double Lengths;

		public override void _Draw()
		{
			var middle = Size.X / 2;
			var wide = (float)Math.Min(1, Math.Abs(Lengths) / 6) * (middle - 26);
			DrawLine(new Vector2(middle, 1), new Vector2(middle, Size.Y - 1), Skin.InkSoft, this.Thin());
			var good = Lengths > 0;
			DrawRect(new Rect2(good ? middle : middle - wide, 4, wide, Size.Y - 8), good ? Skin.GreenMid : Skin.BurgundyLight);
			DrawString(Skin.DataBold, good ? new Vector2(middle + wide + 4, Size.Y - 4) : new Vector2(middle - wide - 34, Size.Y - 4), $"{(good ? "+" : "−")}{Math.Abs(Lengths):0.#}", good ? HorizontalAlignment.Left : HorizontalAlignment.Right, 30, 15, Skin.Ink);
		}
	}
}
