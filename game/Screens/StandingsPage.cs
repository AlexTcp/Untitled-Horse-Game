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

/// <summary>The race for leading trainer, what the season is about, the horses to beat, and results so far.</summary>
public partial class StandingsPage : Page
{
	private static int _view;

	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	public override void Refresh()
	{
		this.Clear();
		AddChild(Sheet.Of(Title(), 22).Place(0, 0, 0.5f, 1, 14, 14, -7, -14));
		var tabs = Buttons.Choices([("The season", "What you are playing for"), ("Horses to beat", "The best on the grounds"), ("Results", "Every race this season with a runner of yours, and the stakes")], _view, i =>
		{
			_view = i;
			Refresh();
		});
		var page = _view switch { 1 => Horses(), 2 => Results(), _ => Season() };
		AddChild(Sheet.Of(Lay.Column(10, tabs, Sheet.Rule(), page.Tall()), 22).Place(0.5f, 0, 1, 1, 7, 14, -14, -14));
	}

	private Control Title()
	{
		var meet = Game.Content.Meet(S.Week);
		var rows = Lay.Column(3);
		var rank = 1;
		var face = Lay.Narrow(this) ? 36 : 48;
		foreach (var stable in S.Standings())
		{
			var mine = stable.Id == SeasonState.Mine;
			var row = Lay.Row(10, Say.Cell(rank.ToString(), 26, 20, Skin.Burgundy, HorizontalAlignment.Right, true), Portrait.Of(mine ? Portrait.You : stable.Trainer, face), Badge.Of(stable.Silks, 32), Lay.Column(-3, Say.Bold(stable.Trainer, 19, mine ? Skin.Burgundy : Skin.Ink), Say.Data(stable.Name, 15, Skin.InkSoft)).Wide().Level(),
				Say.Cell(stable.MeetWins.ToString(), 44, 21, null, HorizontalAlignment.Right, true), Say.Cell(stable.MeetSeconds.ToString(), 40, 18, Skin.InkSoft, HorizontalAlignment.Right), Say.Cell(stable.MeetThirds.ToString(), 40, 18, Skin.InkSoft, HorizontalAlignment.Right),
				Say.Cell(stable.Points.ToString(), 62, 18, null, HorizontalAlignment.Right), Say.Cell(Words.Money(stable.Earnings), 92, 17, Skin.InkSoft, HorizontalAlignment.Right));
			rows.AddChild(Lay.Panel(Skin.Box(mine ? Skin.BrassLight.Lerp(Skin.Paper, 0.6f) : new Color(Skin.PaperShade, rank % 2 == 0 ? 0.35f : 0.12f), 3, null, 0, 3), row).Hint(mine ? "You" : Game.Content.Trainers.Find(t => t.Id == stable.Def)?.About ?? ""));
			rank++;
		}
		var head = Lay.Row(10, Say.Cell("", 26), Lay.Gap(39 + face), Say.Cell("TRAINER", 60, 14, Skin.InkSoft, bold: true).Wide(), Say.Cell("WINS", 44, 14, Skin.InkSoft, HorizontalAlignment.Right, true), Say.Cell("2ND", 40, 14, Skin.InkSoft, HorizontalAlignment.Right, true),
			Say.Cell("3RD", 40, 14, Skin.InkSoft, HorizontalAlignment.Right, true), Say.Cell("STANDING", 62, 14, Skin.InkSoft, HorizontalAlignment.Right, true).Hint("Standing with the racing office: points for wins and places, more in better races. It decides your stalls at the next track."), Say.Cell("SEASON", 92, 14, Skin.InkSoft, HorizontalAlignment.Right, true));
		var left = meet.LastWeek - S.Week;
		return Lay.Column(8, Lay.Row(10, Say.Title("Leading Trainer", 28), Lay.Push(), Say.Data($"{meet.Name}, {(left == 0 ? "last week" : $"{Words.Weeks(left)} to go")}", 17, Skin.InkSoft)), Sheet.Rule(),
			Say.Para("Most wins at the meet takes the title. Seconds and thirds only break ties.", 16, Skin.InkSoft), Lay.Pad(head, 5, 0, 13, 0), Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall());
	}

	private Control Season()
	{
		var column = Lay.Column(10);
		column.AddChild(Say.Head("What you are playing for"));
		column.AddChild(Goal("Leading trainer of the Fall Meet", S.Week >= 17 ? $"You are {SeasonEngine.Ordinal(E.Rank)} with {Words.Count(S.Me.MeetWins, "win")}." : "Weeks 17 to 24 at Old Meridian. Everyone starts from nothing again.", S.Meets.Count > 2 && S.Meets[^1].Mine));
		var cups = Game.Content.Stakes.Where(d => d.Cup).ToList();
		var berths = S.Berths.Select(b => b.Split(':')).Where(b => S.Horse(int.Parse(b[0])) is { Stable: SeasonState.Mine }).Select(b => $"{S.Horse(int.Parse(b[0])).Name} has a place in the {b[1]}.").ToList();
		column.AddChild(Goal($"A Cup race in week {cups.Select(c => c.Week).DefaultIfEmpty(24).Max()}", berths.Count > 0 ? string.Join(" ", berths) : "Win a graded race this season, or one of the preps, and the horse is in. Buying in costs five times the fee.", S.Results.Any(r => r.Cup && r.Stables[0] == SeasonState.Mine)));
		column.AddChild(Say.Quote("Either makes it a season to remember. Both make it a grand one.", 16));
		column.AddChild(Sheet.Hair());

		if (S.Week <= SeasonEngine.Breaks[^1])
		{
			var next = SeasonEngine.Breaks.First(b => b >= S.Week);
			column.AddChild(Say.Head($"Stalls at the next track, after week {next}"));
			column.AddChild(Say.Para($"The next racing secretary looks at your standing with the racing office at this meet. You have {Words.Count(S.Me.Points, "point")}.", 16, Skin.InkSoft));
			var ladder = Lay.Row(6);
			foreach (var (points, stalls) in E.StallSteps(next))
			{
				var reached = S.Me.Points >= points;
				var box = Lay.Column(-3, Say.Bold(Words.Count(stalls, "stall"), 18, reached ? Skin.Paper : Skin.Ink, HorizontalAlignment.Center), Say.Data($"from {points}", 15, reached ? Skin.PaperShade : Skin.InkSoft, HorizontalAlignment.Center));
				ladder.AddChild(Lay.Panel(Skin.Box(reached ? Skin.GreenMid : new Color(Skin.PaperShade, 0.6f), 4, reached ? Skin.Green : Skin.PaperEdge, 1, 8), box).Wide());
			}
			column.AddChild(ladder);
			column.AddChild(Say.Data("Below the first step there is no room for you, and the season ends there.", 15, Skin.InkSoft));
			column.AddChild(Sheet.Hair());
		}

		column.AddChild(Say.Head("Titles so far"));
		foreach (var meet in S.Meets)
			column.AddChild(Lay.Row(10, Portrait.Cameo(meet.Mine ? Portrait.You : meet.Trainer, 42, meet.Mine ? Skin.Brass : Skin.InkSoft), Say.Para(meet.Mine ? $"{meet.Meet}: yours, with {Words.Count(meet.Wins, "win")}." : $"{meet.Meet}: {meet.Trainer}, {Words.Count(meet.Wins, "win")}. You were {SeasonEngine.Ordinal(meet.MyRank)} with {meet.MyWins}.", 16)));
		if (S.Meets.Count == 0)
			column.AddChild(Say.Quote("None yet.", 16));
		column.AddChild(Sheet.Hair());
		column.AddChild(Say.Head("Your season"));
		column.AddChild(Say.Data($"{Words.Count(S.Me.Starts, "start")}: {Words.Count(S.Me.Wins, "win")}, {Words.Count(S.Me.Seconds, "second")}, {Words.Count(S.Me.Thirds, "third")}. {Words.Count(S.Me.StakesWins, "stakes win")}. {Words.Money(S.Me.Earnings)} in purses.", 18));
		return Lay.Scroll(Lay.Pad(column, 0, 0, 10, 0));
	}

	private static Control Goal(string title, string text, bool done) =>
		Lay.Row(10, Icons.Icon(done ? "star" : "target", 26, done ? Skin.Brass : Skin.Green).Top(), Lay.Column(0, Say.Bold(title, 19), Say.Para(text, 16, Skin.InkSoft)).Wide());

	/// <summary>The best horses by their published figures: learn their names, and how they run.</summary>
	private Control Horses()
	{
		var best = S.Horses.Where(h => h.Lines.Count > 0).Select(h => (Horse: h, Best: h.Lines.TakeLast(5).OrderByDescending(l => l.Figure).Take(2).Average(l => l.Figure))).OrderByDescending(x => x.Best).Take(24);
		var rows = Lay.Column(3);
		foreach (var (horse, figure) in best)
		{
			var stable = S.Stables[horse.Stable];
			var mine = horse.Stable == SeasonState.Mine;
			var last = horse.LastRace;
			var (low, high) = Trips(horse);
			var text = Lay.Column(-4, Say.Bold(horse.Name, 18, mine ? Skin.Burgundy : Skin.Ink), Say.Data($"{Words.Kind(horse)}, {stable.Trainer}", 15, Skin.InkSoft)).Wide();
			var how = Lay.Column(-4, Say.Data($"{Words.Style(horse)}, {low}{(low == high ? "" : $" to {high}")}", 15), Say.Data($"{horse.Career()}  last {SeasonEngine.Ordinal(last.Finish)} {last.Class}", 15, Skin.InkSoft)).Sized(190);
			rows.AddChild(Lay.Panel(Skin.Box(new Color(Skin.PaperShade, mine ? 0.7f : 0.25f), 3, null, 0, 5), Lay.Row(10, Badge.Of(stable.Silks, 30), text, how, Say.Cell($"{figure:0}", 36, 21, Skin.Green, HorizontalAlignment.Right, true), Buttons.Quiet("Form", () => Frame.OpenHorse(horse.Id)))));
		}
		return Lay.Column(6, Say.Para("By their two best figures lately. 78 usually wins a stakes race, 84 a great one.", 16, Skin.InkSoft), Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall());
	}

	/// <summary>Shortest and longest trip it has run well at lately, as published.</summary>
	private static (string Low, string High) Trips(Horse horse)
	{
		var best = horse.Lines.TakeLast(8).Max(l => l.Figure);
		var good = horse.Lines.TakeLast(8).Where(l => l.Figure > best - 6).Select(l => l.Furlongs).ToList();
		return (Units.ShortDistance(good.Min()), Units.ShortDistance(good.Max()));
	}

	private Control Results()
	{
		var rows = Lay.Column(6);
		foreach (var race in S.Results.AsEnumerable().Reverse().Where(r => r.Mine || r.Grade > 0 || r.Cup).Take(60))
		{
			var first = Lay.Row(8, Say.Bold($"Week {race.Week}, race {race.Number}", 15, Skin.InkSoft).Sized(120), Say.Bold(race.Title, 17, race.Grade > 0 || race.Cup ? Skin.Burgundy : Skin.Ink).Wide(), Say.Data(Units.Time(race.Time), 16, Skin.InkSoft));
			var order = Lay.Column(-2);
			for (var i = 0; i < race.Names.Count; i++)
			{
				var mine = race.Stables[i] == SeasonState.Mine;
				if (i < 3 || mine)
					order.AddChild(Say.Data($"{SeasonEngine.Ordinal(i + 1)}  {race.Names[i]}{(i > 0 ? $", beaten {Units.Margin(race.Behind[i])}" : "")}", 16, mine ? Skin.Burgundy : Skin.Ink));
			}
			rows.AddChild(Lay.Column(0, first, Lay.Pad(order, 128, 0, 0, 0), Sheet.Hair()));
		}
		if (S.Results.Count == 0)
			rows.AddChild(Say.Quote("Nothing has been run yet.", 17));
		return Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0));
	}
}
