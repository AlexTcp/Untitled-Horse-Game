using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Ui;

namespace HorseGame.Screens;

using Sky = HorseGame.Race.Sky;

/// <summary>
/// The race for leading trainer on the painted board beside the paddock, and next to it a leaflet of the racing office: what
/// the season is about, the horses to beat, and the results so far.
/// </summary>
public partial class StandingsPage : Page
{
	/// <summary>How wide the leaflet is, with the tabs of its index.</summary>
	private const float Paper = 614;

	private static int _view;

	/// <summary>The season and the day of racing after which the names were last seen. After another one they are rehung.</summary>
	private static (ulong Seed, int Week) _seen;

	private NamesBoard _board;
	private Control _papers, _hints;

	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	public override bool ShowsPlace => true;

	public override void Refresh()
	{
		if (_board == null)
		{
			AddChild(_board = Board());
			AddChild(_hints = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
			AddChild(_papers = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
			Resized += Lie;
		}
		Lie();
	}

	private NamesBoard Board()
	{
		var meet = Game.Content.Meet(S.Week);
		var track = Game.Content.Track(meet.Track);
		var names = NameBoard.Of(S, meet.FirstWeek);
		var ran = (S.Seed, S.Results.Count > 0 ? S.Results[^1].Week : 0);
		var rehang = _seen != ran;
		_seen = ran;
		var left = meet.LastWeek - S.Week;
		// Letters are drawn at twice the size they are seen at.
		var screen = GetTree().Root.Size.Y / GetViewportRect().Size.Y;
		return NamesBoard.Create(track, Foliage.Of(meet.Id), S.Phase switch { Phase.RaceDay => Sky.Afternoon, Phase.Evening => Sky.Evening, _ => Sky.Morning }, $"{meet.Name}, {track.Name}", $"Week {S.Week}", S.Phase == Phase.Break ? "final standings" : left switch { 0 => "last week", 1 => "1 week to go", _ => $"{left} weeks to go" },
			names, rehang, [.. S.MyHorses.OrderBy(h => h.Id).Take(3).Select(h => h.Look)], Rng.Derive(S.Seed, "people"), S.Me.Silks, Mathf.Clamp(560 * screen, 480, 1150));
	}

	private void Lie()
	{
		var size = GetViewportRect().Size;
		_papers.Clear();
		var book = Booklet.Page(Skin.Green);
		foreach (var (i, (icon, hint)) in new[] { ("cup", "What you are playing for"), ("horse", "Horses to beat: the best on the grounds"), ("ledger", "Results: every race this season with a runner of yours, and the stakes") }.Index())
			book.Tab("", new[] { Skin.Burgundy, Skin.Green, Skin.Navy }[i], _view == i, hint, () => Turn(i), icon);
		_papers.AddChild(book.Place(0, 0, 0, 1, 0, 12, Paper - ThumbIndex.Wide, -12));
		book.Right.AddChild((_view switch { 1 => Horses(), 2 => Results(), _ => Season() }).Cover());
		_board.Room(new Rect2(Paper, 58, size.X - Paper, size.Y - 58), size);
		Explain();
	}

	private void Turn(int view)
	{
		_view = view;
		Lie();
	}

	/// <summary>Lays what there is to know about each name over the board.</summary>
	private void Explain()
	{
		_hints.Clear();
		void Over(Rect2 part, string text)
		{
			var spot = _board.On(part);
			_hints.AddChild(new Control { Position = spot.Position - GlobalPosition, Size = spot.Size }.Hint(text));
		}
		var names = NameBoard.Of(S, Game.Content.Meet(S.Week).FirstWeek);
		string Told(BoardName n) => $"{Told2(n.Now)}, {Words.Count(n.Stable.Points, "point")} at this meet\n{Words.Money(n.Stable.Earnings)} in purses this season";
		var regulars = names.Where(n => !n.Stable.Small).ToList();
		foreach (var (i, name) in regulars.Index())
			Over(_board.Row(i), $"{SeasonEngine.Ordinal(name.Place)}: {name.Stable.Trainer}, {name.Stable.Name}\n{Told(name)}{(name.Moved == 0 ? "" : $"\n{Words.Count(Math.Abs(name.Moved), "place")} {(name.Moved > 0 ? "up" : "down")} since the last day of racing")}{(name.Stable.Id == SeasonState.Mine || Game.Content.Trainers.Find(t => t.Id == name.Stable.Def)?.About is not { Length: > 0 } about ? "" : "\n" + about)}");
		var visitors = names.Where(n => n.Stable.Small).ToList();
		foreach (var (i, name) in visitors.Index())
			Over(NamesBoard.Visitor(i, visitors.Count), $"{SeasonEngine.Ordinal(name.Place)}: {name.Stable.Trainer}, {name.Stable.Name}\n{Told(name)}");
		Over(NamesBoard.Heads, "Most wins at the meet takes the title. Seconds and thirds only break ties.\nPoints are your standing with the racing office: for wins and places, more in better races. They decide your stalls at the next track.");
	}

	private static string Told2(Tally t) => $"{Words.Count(t.Wins, "win")}, {Words.Count(t.Seconds, "second")}, {Words.Count(t.Thirds, "third")}";

	// ---- The leaflet: what the season is about ----

	private Control Season()
	{
		var column = Lay.Column(8);
		var last = Game.Content.Meets[^1];
		column.AddChild(Goal(CoursePrint(last.Track), $"Leading trainer of the {last.Name}", S.Week >= last.FirstWeek ? S.Me.MeetWins == 0 ? "The first win is what counts now." : $"You are {SeasonEngine.Ordinal(E.Rank)} with {Words.Count(S.Me.MeetWins, "win")}." : $"Weeks {last.FirstWeek} to {last.LastWeek} at {Game.Content.Track(last.Track).Name}. Everyone starts from nothing again.", S.Meets.Count > 2 && S.Meets[^1].Mine));
		var cups = Game.Content.Stakes.Where(d => d.Cup).ToList();
		var berths = S.Berths.Select(b => b.Split(':')).Where(b => S.Horse(int.Parse(b[0])) is { Stable: SeasonState.Mine }).Select(b => (Horse: S.Horse(int.Parse(b[0])).Name, Race: b[1])).ToList();
		var cup = berths.Count > 0 && cups.Exists(c => c.Name == berths[0].Race) ? berths[0].Race : cups.OrderByDescending(c => c.Purse).First().Name;
		column.AddChild(Goal(RacePrint.Small(cup, 168), $"A Cup race in week {cups.Max(c => c.Week)}", berths.Count > 0 ? string.Join(" ", berths.Select(b => $"{b.Horse} has a place in the {b.Race}.")) : "Win a graded race this season, or one of the preps, and the horse is in. Buying in costs five times the fee.", S.Results.Any(r => r.Cup && r.Stables[0] == SeasonState.Mine)));
		column.AddChild(Between.Of("Either makes it a season to remember, both a grand one", Skin.TitleItalic, 17, Skin.InkSoft));

		if (S.Week <= SeasonEngine.Breaks[^1])
		{
			var next = SeasonEngine.Breaks.First(b => b >= S.Week);
			column.AddChild(Lay.Row(8, Say.Head("Stalls at the next track"), Lay.Push(), Say.Data($"allotted after week {next}", 16, Skin.InkSoft)));
			column.AddChild(StallLadder.Of(E.StallSteps(next), S.Me.Points));
			column.AddChild(Say.Quote("The next racing secretary looks at your points at this meet. Below the first step there is no room for you, and the season ends there.", 16));
			column.AddChild(Sheet.Hair());
		}

		column.AddChild(Say.Head("Titles so far"));
		foreach (var meet in S.Meets)
			column.AddChild(Lay.Row(11, Portrait.Cameo(meet.Mine ? Portrait.You : meet.Trainer, 46, meet.Mine ? Skin.Brass : Skin.InkSoft), Lay.Column(-3, Say.Title(meet.Mine ? $"{meet.Meet}: yours" : $"{meet.Meet}: {meet.Trainer}", 18, meet.Mine ? Skin.Burgundy : Skin.Ink),
				Say.Data(meet.Mine ? $"With {Words.Count(meet.Wins, "win")}." : $"{Words.Count(meet.Wins, "win")}. You were {SeasonEngine.Ordinal(meet.MyRank)} with {meet.MyWins}.", 16, Skin.InkSoft)).Wide().Level()));
		if (S.Meets.Count == 0)
			column.AddChild(Say.Quote("None yet. The first is given at the end of the meet.", 16));
		column.AddChild(Sheet.Hair());
		column.AddChild(Lay.Row(8, Say.Head("Your season"), Lay.Push(), Say.Bold($"{Words.Money(S.Me.Earnings)} in purses", 17, Skin.Green)));
		var row = Lay.Row(0);
		foreach (var (what, count) in new[] { ("starts", S.Me.Starts), ("wins", S.Me.Wins), ("seconds", S.Me.Seconds), ("thirds", S.Me.Thirds), ("stakes", S.Me.StakesWins) })
			row.AddChild(Lay.Column(-7, Skin.Text(count.ToString(), Skin.Title, 27, what == "wins" && count > 0 ? Skin.Burgundy : Skin.Ink, HorizontalAlignment.Center), Say.Data(what, 15, Skin.InkSoft, HorizontalAlignment.Center)).Wide());
		column.AddChild(row);
		if (S.Meets.Count == 0 || S.Week > SeasonEngine.Breaks[^1])
			column.AddChild(Printed.End());
		return Lay.Column(7, Printed.Masthead("The Season", "What you are playing for", low: true, size: 40), Lay.Scroll(Lay.Pad(column, 0, 0, 8, 4)).Tall());
	}

	private static Control CoursePrint(string track) => new TextureRect
	{
		Texture = Prints.Of("courses/" + track), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(168, 86), MouseFilter = MouseFilterEnum.Ignore,
		TextureFilter = TextureFilterEnum.LinearWithMipmaps, SizeFlagsVertical = SizeFlags.ShrinkCenter,
	};

	/// <summary>One of the two things that count, with its picture. When it is done, it is stamped.</summary>
	private static Control Goal(Control picture, string title, string text, bool done)
	{
		var words = Lay.Column(1, Say.Title(title, 20, done ? Skin.Burgundy : Skin.Green), Say.Para(text, 16, Skin.InkSoft)).Wide().Level();
		var goal = Lay.Row(13, picture.Level(), words);
		if (!done)
			return goal;
		var stamp = Stamp.Of("DONE", Skin.Burgundy, 25);
		stamp.RotationDegrees = -8;
		picture.AddChild(stamp.Place(0.5f, 0.5f, 0.5f, 0.5f, -stamp.CustomMinimumSize.X / 2, -stamp.CustomMinimumSize.Y / 2, stamp.CustomMinimumSize.X / 2, stamp.CustomMinimumSize.Y / 2));
		return goal;
	}

	// ---- The leaflet: horses to beat ----

	/// <summary>The best horses by their published figures: learn their names, and how they run.</summary>
	private Control Horses()
	{
		var best = S.Horses.Where(h => h.Lines.Count > 0).Select(h => (Horse: h, Best: h.Lines.TakeLast(5).OrderByDescending(l => l.Figure).Take(2).Average(l => l.Figure))).OrderByDescending(x => x.Best).Take(24);
		var rows = Lay.Column(4);
		foreach (var (horse, figure) in best)
		{
			var stable = S.Stables[horse.Stable];
			var mine = horse.Stable == SeasonState.Mine;
			var last = horse.LastRace;
			var (low, high) = Trips(horse);
			var text = Lay.Column(-3, Say.Cell(horse.Name, 60, 19, mine ? Skin.Burgundy : Skin.Ink, bold: true).Wide(), Say.Cell($"{Words.Kind(horse)}, {stable.Trainer}", 60, 15, Skin.InkSoft).Wide(), Say.Cell($"{Words.Style(horse)}, {low}{(low == high ? "" : $" to {high}")}  ·  {horse.Career()}, last {SeasonEngine.Ordinal(last.Finish)}", 60, 15, Skin.InkSoft).Wide()).Wide().Level();
			rows.AddChild(Pick.Row(Lay.Row(11, HorsePicture.Of(horse, 52, 62), Badge.Of(stable.Silks, 30).Level(), text, Say.Title($"{figure:0}", 29, Skin.Green).Level()), mine, () => Frame.OpenHorse(horse.Id), slim: true, printed: true).Hint("Open its past performances"));
		}
		return Lay.Column(7, Printed.Masthead("Horses to Beat", "The best on the grounds, by their two best figures lately", low: true, size: 40), Lay.Scroll(Lay.Pad(rows, 0, 2, 8, 4)).Tall(), Sheet.Hair(),
			Say.Quote("78 usually wins a stakes race, 84 a great one.", 16));
	}

	/// <summary>Shortest and longest trip it has run well at lately, as published.</summary>
	private static (string Low, string High) Trips(Horse horse)
	{
		var best = horse.Lines.TakeLast(8).Max(l => l.Figure);
		var good = horse.Lines.TakeLast(8).Where(l => l.Figure > best - 6).Select(l => l.Furlongs).ToList();
		return (Units.ShortDistance(good.Min()), Units.ShortDistance(good.Max()));
	}

	// ---- The leaflet: results ----

	private Control Results()
	{
		var rows = Lay.Column(7);
		var races = S.Results.AsEnumerable().Reverse().Where(r => r.Mine || r.Grade > 0 || r.Cup).Take(60).ToList();
		var week = 0;
		foreach (var race in races)
		{
			if (race.Week != week)
				rows.AddChild(Lay.Pad(Between.Of($"Week {week = race.Week}, {Game.Content.Track(race.Track).Name}"), 0, 4, 0, 0));
			var great = race.Grade > 0 || race.Cup;
			var order = Lay.Column(-3, Lay.Row(8, Say.Cell(race.Title, 60, 18, great ? Skin.Burgundy : Skin.Ink, bold: true).Wide(), Say.Data(Units.Time(race.Time), 16, Skin.InkSoft)));
			for (var i = 0; i < race.Names.Count; i++)
			{
				var mine = race.Stables[i] == SeasonState.Mine;
				if (i < 3 || mine)
					order.AddChild(Lay.Row(8, Say.Cell(SeasonEngine.Ordinal(i + 1), 34, 16, mine ? Skin.Burgundy : Skin.InkSoft, bold: mine), Badge.Of(S.Stables[race.Stables[i]].Silks, 17).Level(), Say.Cell(race.Names[i], 60, 16, mine ? Skin.Burgundy : Skin.Ink, bold: mine).Wide(), Say.Data(i > 0 ? Units.Margin(race.Behind[i]) : "", 15, Skin.InkSoft)));
			}
			var name = race.Title.Split(" (G")[0];
			Control side = Game.Content.Stakes.Exists(d => d.Name == name) ? RacePrint.Small(name, 128).Top() : Lay.Pad(Initial.Of(race.Number.ToString(), 38, great ? Skin.Burgundy : Skin.Green), 45, 2, 45, 0).Top();
			rows.AddChild(Lay.Row(12, side, order.Wide()));
			rows.AddChild(Sheet.Hair());
		}
		if (races.Count == 0)
			rows.AddChild(Lay.Pad(Say.Pencil("Nothing has been run yet.", 25, Skin.InkSoft, HorizontalAlignment.Center), 0, 80, 0, 0));
		return Lay.Column(7, Printed.Masthead("Results", "Every race with a runner of yours, and the graded stakes", low: true, size: 40), Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 4)).Tall());
	}
}

/// <summary>What the points of a meet are good for: a row of stable doors, open as far as yours reach, and a pencil mark where you stand.</summary>
public partial class StallLadder : Control
{
	private (int Points, int Stalls)[] _steps;
	private int _points;

	public static StallLadder Of((int Points, int Stalls)[] steps, int points) => new() { _steps = steps, _points = points, CustomMinimumSize = new Vector2(240, 152), SizeFlagsHorizontal = SizeFlags.ExpandFill };

	public override void _Notification(int what)
	{
		if (what == NotificationResized)
			QueueRedraw();
	}

	public override void _Draw()
	{
		var step = Size.X / _steps.Length;
		var (floor, wide, high) = (82f, Math.Min(58, step * 0.62f), 70f);
		float Middle(int i) => (i + 0.5f) * step;
		// The way from one to the next, walked as far as the points go.
		var line = floor + 7;
		var far = 0f;
		for (var i = 0; i < _steps.Length; i++)
		{
			var (from, at) = i == 0 ? (0f, 0f) : (_steps[i - 1].Points, Middle(i - 1));
			var share = Mathf.Clamp((_points - from) / (_steps[i].Points - from), 0, 1);
			if (_points >= from)
				far = Mathf.Lerp(at, Middle(i), share);
		}
		if (_points > _steps[^1].Points)
			far = Size.X - 8;
		DrawLine(new Vector2(0, line), new Vector2(Size.X, line), Skin.PaperEdge, 3);
		DrawLine(new Vector2(0, line), new Vector2(far, line), Skin.GreenMid, 3);
		var horse = Icons.Get("horse");
		for (var i = 0; i < _steps.Length; i++)
		{
			var (points, stalls) = _steps[i];
			var open = _points >= points;
			var x = Middle(i);
			// The doorway with an arch, a leaf below and one above it.
			var door = new Rect2(x - wide / 2, floor - high, wide, high);
			var arch = new List<Vector2> { new(door.Position.X, floor) };
			for (var k = 0; k <= 12; k++)
				arch.Add(new Vector2(x - Mathf.Cos(k * Mathf.Pi / 12) * wide / 2, door.Position.Y + 14 - Mathf.Sin(k * Mathf.Pi / 12) * 14));
			arch.Add(new Vector2(door.End.X, floor));
			DrawColoredPolygon([.. arch], open ? Skin.GreenDeep : Skin.PaperShade);
			if (open)
				DrawTextureRect(horse, new Rect2(x - 17, door.Position.Y + 5, 34, 34), false, Skin.PaperShade);
			var leaf = new Rect2(door.Position.X, floor - 29, wide, 29);
			DrawRect(leaf, open ? Skin.GreenMid : Skin.Paper.Lerp(Skin.PaperShade, 0.5f));
			var ink = open ? Skin.Green : Skin.InkSoft;
			DrawPolyline([.. arch], ink, 1.8f, true);
			DrawRect(leaf, ink, false, 1.6f);
			DrawLine(leaf.Position + new Vector2(4, 25), leaf.End - new Vector2(4, 25), open ? Skin.PaperShade : ink, 1.4f, true);
			if (!open)
				DrawLine(new Vector2(x, door.Position.Y + 2), new Vector2(x, leaf.Position.Y), ink, 1.2f);
			// How many stalls, and from how many points.
			DrawCircle(new Vector2(x, line), 4.5f, open ? Skin.GreenMid : Skin.PaperEdge, true, -1, true);
			Centred(Words.Count(stalls, "stall"), Skin.DataBold, 18, new Vector2(x, line + 20), open ? Skin.Green : Skin.Ink);
			Centred($"from {points}", Skin.Data, 15, new Vector2(x, line + 35), Skin.InkSoft);
		}
		// You are here: pencilled under it all, with an arrow to the place on the line, or under a door to what is printed there.
		var (blue, mark) = (Skin.Navy, Mathf.Clamp(far, 6, Size.X - 6));
		var said = $"you: {_points}";
		var room = Skin.Hand.GetStringSize(said, HorizontalAlignment.Left, -1, 23).X;
		var up = line + (Enumerable.Range(0, _steps.Length).Any(i => Math.Abs(Middle(i) - mark) < 34) ? 39 : 7);
		DrawPolyline([new(mark + 1, line + 49), new(mark, up + 1)], blue, 2, true);
		DrawPolyline([new(mark - 5, up + 7), new(mark, up), new(mark + 6, up + 6)], blue, 2, true);
		DrawString(Skin.Hand, new Vector2(Mathf.Clamp(mark - room / 2, 0, Size.X - room), line + 66), said, HorizontalAlignment.Left, -1, 23, blue);
	}

	private void Centred(string text, Font font, int size, Vector2 at, Color ink) => DrawString(font, at + new Vector2(-font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X / 2, 0), text, HorizontalAlignment.Left, -1, size, ink);
}
