using System;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Race;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// Saturday night at the desk: the racing paper with your day on its front page and the week's bills in a small box, a
/// folder with one new card for the deck, and what the foreman has noted on the last look round.
/// </summary>
public partial class EveningPage : Page
{
	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;
	private static bool Last => S.Week >= SeasonState.LastWeek;
	private static bool Away => SeasonEngine.Breaks.Contains(S.Week);
	private static string Track => Game.Content.Track(Game.Content.Meet(S.Week).Track).Name;

	/// <summary>Paper left free round the type, room between two columns, and what lies between two parts of a column.</summary>
	private const int Edge = 30, Gutter = 24, Part = 14;

	/// <summary>What the three cards in their folder take on the desk.</summary>
	private const float Cards = 594;

	/// <summary>In how many columns the paper is set, and how wide one is.</summary>
	private int _columns;
	private float _column;
	private Vector2 _room;
	private ScrollContainer _read;

	/// <summary>How wide some of the columns are with what lies between them.</summary>
	private float Across(int columns) => columns * _column + (columns - 1) * Gutter;

	/// <summary>One of yours has won on Cup Day: they print that in colour.</summary>
	private static bool Souvenir(FrontPage page) => Last && page.Line?.Finish == 1;

	public EveningPage() => Resized += () =>
	{
		// The columns are set for the page as it is.
		if (_room != default && _room != GetViewportRect().Size)
			Callable.From(Refresh).CallDeferred();
	};

	public override void Refresh()
	{
		// After a card has been taken one goes on reading where one was.
		var at = _read?.ScrollVertical ?? 0;
		this.Clear();
		_room = GetViewportRect().Size;
		var wide = Mathf.Round(Mathf.Min(Mathf.Min(_room.X * 0.62f, 1080), _room.X - Cards - 68));
		_columns = wide < 820 ? 2 : 3;
		_column = Mathf.Floor((wide - 2 * Edge - (_columns - 1) * Gutter) / _columns);
		AddChild(Lamplight(0.62f));
		// The paper is longer than the desk is deep. It does not get any narrower for the bar beside it.
		var paper = Newspaper.Of(Front(), wide, Edge, _room.Y - 90, 436);
		_read = InTheShade(Lay.Scroll(Lay.Pad(paper, 16, 12, 18, 20)));
		AddChild(_read.Place(0, 0, 0, 1, 0, 0, wide + 46, 0));
		_read.SetDeferred(ScrollContainer.PropertyName.ScrollVertical, at);
		var (left, free) = (wide + 50, _room.X - wide - 68);
		var desk = Mathf.Min(free, 660);
		left += (free - desk) / 2;
		AddChild(Things().Place(0, 0, 0, 1, left, 0, left + desk, 0));
		AddChild(Desk().Place(0, 0, 0, 1, left, 14, left + desk, -14));
		AddChild(Lamplight(0.20f));
	}

	/// <summary>What goes on beyond the edge of the desk lies in the shade there.</summary>
	private static ScrollContainer InTheShade(ScrollContainer scroll)
	{
		scroll.AddThemeColorOverride("scroll_hint_vertical_color", new Color("1d120c"));
		return scroll;
	}

	private static ColorRect Lamplight(float strength)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Ui/lamplight.gdshader") };
		material.SetShaderParameter("night", Colors.White.Lerp(new Color("52454d"), strength));
		material.SetShaderParameter("warm", Colors.White.Lerp(new Color("ffedcf"), strength));
		var light = new ColorRect { Material = material, MouseFilter = MouseFilterEnum.Ignore }.Cover();
		light.Resized += () => material.SetShaderParameter("size", light.Size);
		return light;
	}

	// ---- The paper ----

	private Control Front()
	{
		var page = Paper.Of(S, Track);
		var full = Across(_columns);
		var souvenir = Souvenir(page);
		var headline = Newspaper.Balanced(page.Headline, Skin.TitleHeavy, full, souvenir ? 78 : 62, souvenir ? 99 : _columns == 2 ? 42 : 30);
		var deck = Newspaper.Balanced(page.Deck, Skin.TitleItalic, full, 21, 19);
		var others = page.Others.Count == 0 ? null : Lay.Column(10, Newspaper.Head(page.Others.Count == 1 ? "Also from the barn" : "The others from the barn"), Grid([.. page.Others.Select(Ran)]));
		var results = Lay.Column(10, Newspaper.Head($"Results at {Track}"), Grid([.. Paper.Results(S).Select(r => Result(r, (Across(2) - Gutter) / 2))]));
		var ahead = Last || Away ? Table() : Ahead();
		var news = S.News.Where(n => n.Week == S.Week && n.Kind is not "win").Reverse().ToList();
		var told = news.Count == 0 ? null : Lay.Column(8, [Newspaper.Head("Around the backstretch"), .. news.Select(n => Newspaper.Text(n.Text, 14))]);

		// As many small notices as there is room for beside the other columns, going by the lines everything takes.
		float Lines(string text) => Mathf.Ceil(text.Length * 7.4f / _column);
		var room = (souvenir || _columns == 2 ? 0 : 27) + 5 * ((page.Others.Count + 1) / 2) + 3.4f * ((S.Results.Count(r => r.Week == S.Week) + 1) / 2) + 13
			- page.Story.Sum(p => Lines(p) + 0.4f) - (S.Books.Find(b => b.Week == S.Week)?.Items.Count ?? 0) * 1.2f - 6 - news.Sum(n => Lines(n.Text) + 0.5f) - 5;
		var notices = Paper.Notices(Game.Content, S, _columns == 2 ? 2 : Mathf.Clamp((int)(room / 4.4f), 1, 5));
		var small = Lay.Column(10, [Newspaper.Head("Small notices"), .. notices.Select(n => Lay.Column(0, Small(n.Head), Newspaper.Text(n.Text, 13, align: HorizontalAlignment.Center)))]);

		var sheet = Lay.Column(7, Masthead(full, souvenir), Lay.Pad(headline, 0, -2, 0, souvenir ? 4 : -4), deck, Newspaper.Rule(1), Lay.Gap(0, 1));
		// Where there are only two columns, and on a great day, the picture goes right across the page.
		if (souvenir || _columns == 2)
		{
			sheet.AddChild(Photo(page, full, souvenir ? 0.50f : 1 / PressPhoto.Shape, souvenir));
			sheet.AddChild(Lay.Gap(0, 2));
		}
		var between = Lay.Pad(Newspaper.Column(), Gutter / 2, 0, Gutter / 2 - 1, 0);
		if (_columns == 2)
		{
			sheet.AddChild(Lay.Row(0, Story(page).Sized(_column), between, Lay.Column(Part, Books(), told, small).Sized(_column)));
			sheet.AddChild(Lay.Gap(0, 2));
			sheet.AddChild(Lay.Column(Part, others, results, ahead));
		}
		else
			sheet.AddChild(Lay.Row(0, Lay.Column(Part, souvenir ? null : Photo(page, Across(2), 1 / PressPhoto.Shape, false), others, results, ahead).Sized(Across(2)), between, Lay.Column(Part, Story(page), Books(), told, small).Sized(_column)));
		return sheet;
	}

	/// <summary>The name of the paper between its two ears, and the day under it.</summary>
	private Control Masthead(float full, bool souvenir)
	{
		var ear = _columns == 2 ? 148 : 176;
		var name = Skin.Text(Newspaper.Title, Skin.Nameplate, 70, souvenir ? Skin.Burgundy : Newspaper.Ink, HorizontalAlignment.Center);
		Say.Fit(name, full - 2 * ear - 30, 70, 30);
		var table = S.Standings();
		var shown = table.Take(3).Contains(S.Me) ? table.Take(3) : table.Take(2).Append(S.Me);
		BoxContainer trainers = Lay.Column(0, [Small("Leading trainers"), .. shown.Select(t => Lay.Row(4, Newspaper.Line(t == S.Me ? "You" : Printed.Short(t.Trainer), 13, bold: t == S.Me), Skin.Text($"{t.MeetWins}", Skin.NewsBold, 13, Newspaper.Ink)))]);
		var feature = S.Book.Where(r => r.Week == S.Week + 1).MaxBy(r => r.Purse);
		var next = Last ? ("The season", "is over. The vans leave on Monday.") : Away ? ("On Monday", $"the vans leave for {Game.Content.Track(Game.Content.Meet(S.Week + 1).Track).Name}.")
			: feature == null ? ("Next Saturday", "Six races.") : ("Next Saturday", $"{Conditions.Title(feature)}, {Words.Money(feature.Purse)}");
		BoxContainer ahead = Lay.Column(2, Small(next.Item1), Newspaper.Text(next.Item2, 13, align: HorizontalAlignment.Center));
		trainers.Alignment = ahead.Alignment = BoxContainer.AlignmentMode.Center;
		return Lay.Column(4,
			Lay.Row(12, Newspaper.Boxed(trainers, 7).Sized(ear, 74), name.Wide(), Newspaper.Boxed(ahead, 7).Sized(ear, 74)),
			Newspaper.Rule(3), Lay.Row(8, Day($"Week {S.Week} of {SeasonState.LastWeek}", HorizontalAlignment.Left), Day($"{Track}, Saturday night", HorizontalAlignment.Center), Day(souvenir ? "Souvenir edition" : "Late edition", HorizontalAlignment.Right)), Newspaper.Rule(1));
	}

	private static Label Small(string text) => Skin.Text(text.ToUpperInvariant(), Skin.Heading, 13, Newspaper.Ink, HorizontalAlignment.Center);

	private static Label Day(string text, HorizontalAlignment align) => Newspaper.Line(text, 14, align: align);

	/// <summary>
	/// The photo of the race the story is about, or null while it is not made. Asked for as soon as one of yours has run,
	/// it is ready when the paper comes out.
	/// </summary>
	public static Texture2D FromTheRail(FrontPage page) => page.Horse is { } horse && RunOf(page) is { } run
		? Studio.Press($"press:{S.Seed}:{run.Race.Id}:{horse.Id}:{Figures.Coats.Own(horse.Look)}", () => RaceShow.From(E, run), horse.Id) : null;

	/// <summary>The race of the story with every step of it. After a pause in the game that is forgotten.</summary>
	private static RaceOutcome RunOf(FrontPage page) => E.Outcomes.Values.FirstOrDefault(o => o.Race.Week == S.Week && o.Race.Number == page.Line?.Race && o.Recording != null);

	/// <summary>The race the story is about, as a photographer at the rail has it. After a pause there is only what hangs in the studio, and of a race without a horse of yours, a print.</summary>
	/// <param name="share">How high it is for its width.</param>
	private static Control Photo(FrontPage page, float wide, float share, bool coloured)
	{
		var (from, caption, credit, above) = page.Horse is { } horse ? RunOf(page) != null
				? (() => FromTheRail(page), page.AtTheWire, "Furlong photo", coloured ? 0.62f : 0.5f)
				: (() => Studio.Of(horse, page.Line.Finish == 1 ? Shot.Win : Shot.Head, S.Week), page.Caption, "Furlong photo", page.Line.Finish == 1 ? 0.12f : 0.22f)
			: ((Func<Texture2D>)(() => Prints.Of(page.Race != null ? Prints.Race(page.Race.Title.Split(" (G")[0]) : "letters/no_runners")), page.Caption, "Furlong print", 0.5f);
		return Lay.Column(4, NewsPhoto.Of(from, wide, Mathf.Round(wide * share), above, coloured: coloured), Lay.Row(12, Newspaper.Text(caption, 14, bold: true).Wide(), Skin.Text(credit, Skin.News, 12, Newspaper.Grey).Top()));
	}

	private Control Story(FrontPage page)
	{
		var story = Lay.Column(7);
		for (var i = 0; i < page.Story.Count; i++)
			story.AddChild(Newspaper.Text(i == 0 ? $"{Track.ToUpperInvariant()}, Saturday. {page.Story[i]}" : page.Story[i]));
		return story;
	}

	/// <summary>Two columns side by side.</summary>
	private Control Grid(Control[] items)
	{
		var wide = Mathf.Floor((Across(2) - Gutter) / 2);
		foreach (var item in items)
			item.CustomMinimumSize = new Vector2(wide, item.CustomMinimumSize.Y);
		return Lay.Grid(2, Gutter, 11, items);
	}

	/// <summary>Another one of yours that has run today.</summary>
	private static Control Ran(FrontPage.Runner runner)
	{
		var (horse, line) = (runner.Horse, runner.Line);
		var won = line.Finish == 1;
		var picture = NewsPhoto.Of(() => Studio.Of(horse, won ? Shot.Win : Shot.Head, S.Week), won ? 104 : 66, 70, won ? 0.12f : 0.22f, 2.2f);
		var text = Lay.Column(0, Newspaper.Line(horse.Name, 16, bold: true), Newspaper.Text($"{Sentence(runner.Text)} Figure {line.Figure}{(line.Earned > 0 ? $", {Words.Money(line.Earned)}" : "")}.", 13), Newspaper.Text(Sentence(line.Note), 13, Newspaper.Grey));
		return Lay.Row(10, picture, text.Wide());
	}

	/// <summary>A few words as a sentence.</summary>
	private static string Sentence(string text) => text.Length == 0 ? "" : char.ToUpperInvariant(text[0]) + text[1..] + ".";

	/// <summary>One race of the day. Those with a horse of yours in it have a pencil ring round their number.</summary>
	private static Control Result(Paper.Result result, float room)
	{
		var number = Numeral(result.Race.Number);
		if (result.Race.Mine)
			number = PencilRing.Round(number, result.Race.Number * 0.37f % 1);
		var head = Newspaper.Line(result.Head, 14, bold: true);
		Say.Fit(head, room - 34, 14, 11);
		return Lay.Row(10, number.Top(), Lay.Column(0, head, Newspaper.Text(result.Text, 13)).Wide());
	}

	private static Control Numeral(int number) => Skin.Text($"{number}", Skin.NewsBold, 18, Newspaper.Ink, HorizontalAlignment.Center).Sized(22, 24);

	/// <summary>What next Saturday's book holds. You have pencilled in who is ready for what.</summary>
	private Control Ahead()
	{
		var races = S.Book.Where(r => r.Week == S.Week + 1).OrderBy(r => r.Number).ToList();
		var rows = races.Select(race =>
		{
			var fit = Words.ByFit(S.MyHorses.Where(h => h.Setback is not { Weeks: > 1 } && Conditions.Bar(h, race, Conditions.NeedsTag(h, race)) == null && Advice.FitFor(h, race) >= Fit.FitsWell), race);
			var text = Lay.Column(-1, Newspaper.Line(Conditions.Title(race), 14, bold: true), Newspaper.Line($"{Words.Trip(race)}, {Words.Money(race.Purse)}", 13));
			if (fit.Count > 0)
			{
				var names = Say.Pencil(string.Join(", ", fit.Take(2).Select(h => h.Name)) + (fit.Count > 2 ? $" +{fit.Count - 2}" : ""), 19, align: HorizontalAlignment.Left);
				(names.ClipText, names.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
				text.AddChild(names);
			}
			return (Control)Lay.Row(10, Numeral(race.Number).Top(), text.Wide());
		}).ToArray();
		return Lay.Column(10, Newspaper.Head("Next Saturday"), Grid(rows));
	}

	/// <summary>On the last Saturday of a meet: how all of them have done.</summary>
	private Control Table() => Lay.Column(10, Newspaper.Head($"The {Game.Content.Meet(S.Week).Name}: wins of every barn"), Grid([.. S.Standings().Where(t => t.MeetWins > 0 || t == S.Me).Select((t, i) => Leader.Line($"{i + 1}  {(t == S.Me ? "You" : t.Trainer)}", $"{t.MeetWins}", t == S.Me ? Skin.NewsBold : Skin.News, 14, Newspaper.Ink, Newspaper.Ink, 17))]));

	/// <summary>The week in dollars, in a small box.</summary>
	private static Control Books()
	{
		var books = S.Books.Find(b => b.Week == S.Week)?.Items.OrderByDescending(i => i.Amount).ToList() ?? [];
		var sum = books.Sum(i => i.Amount);
		var column = Lay.Column(1, Skin.Text("The Week's Books", Skin.Title, 18, Newspaper.Ink, HorizontalAlignment.Center));
		foreach (var item in books)
			column.AddChild(Leader.Line(item.What, Words.Money(item.Amount), Skin.News, 13, Newspaper.Ink, item.Amount < 0 ? Skin.Burgundy : Skin.Green, 16));
		column.AddChild(Newspaper.Rule(1));
		column.AddChild(Leader.Line("The week", Words.Money(sum), Skin.NewsBold, 14, Newspaper.Ink, sum < 0 ? Skin.Burgundy : Skin.Green, 18));
		column.AddChild(Leader.Line("In the account", Words.Money(S.Money), Skin.NewsBold, 14, Newspaper.Ink, S.Money < 0 ? Skin.Burgundy : Newspaper.Ink, 18));
		if (!Last)
			column.AddChild(Newspaper.Text($"Monday brings feed bills of {Words.Money(SeasonEngine.Upkeep * S.MyHorses.Count())}{(S.Staff.Count > 0 ? $" and wages of {Words.Money(S.Staff.Sum(m => Game.Content.StaffMember(m.Def).Wage))}" : "")}.", 13, Newspaper.Grey));
		return Newspaper.Boxed(column, 11, 2);
	}

	// ---- The rest of the desk ----

	private Control Desk()
	{
		var column = Lay.Column(16);
		if (S.Offer.Count > 0)
		{
			var none = Buttons.Quiet("None of these", () =>
			{
				E.SkipCard();
				Frame.Do(null, "page");
			}, "cross", "A smaller deck comes round faster.");
			column.AddChild(Folder.Of("Something to take home", Lay.Column(6, Lay.Row(8, Say.Line("One of these can join your training deck.", 16).Wide(), none), Offer.Row(Frame, null, Skin.Ink, 10))));
		}
		column.AddChild(PadLeaf.Of(Last ? Tonight() : Stalls()));
		var next = Buttons.Primary(Last ? "The end of the season" : Away ? "Pack up the barn" : $"On to week {S.Week + 1}", Next, Away ? "van" : "right");
		next.AddThemeFontSizeOverride("font_size", 24);
		return Lay.Column(12, InTheShade(Lay.Scroll(Lay.Pad(column, 6, 2, 10, 16))).Tall(), Lay.Row(0, Lay.Push(), next));
	}

	/// <summary>What lies about on the desk under everything else: next Saturday's program, and the picture of a win.</summary>
	private static Control Things()
	{
		var things = new Control { MouseFilter = MouseFilterEnum.Ignore };
		if (!Last)
		{
			var program = Program(Game.Content.Meet(S.Week + 1));
			program.RotationDegrees = -5;
			things.AddChild(program.Place(0, 1, 0, 1, 26, -330, 26 + 290, 60));
		}
		var win = S.Pictures.Where(p => p.Week == S.Week).OrderByDescending(p => p.Cup).ThenByDescending(p => p.Earned).ToList();
		for (var i = Math.Min(2, win.Count) - 1; i >= 0; i--)
			if (S.Horses.Find(h => h.Id == win[i].Horse) is { } horse)
			{
				var print = Lay.Panel(Skin.Box(new Color("f6f1e6"), 2, null, 0, 0, 14), Lay.Pad(HorsePicture.Of(horse, 330, 232, Shot.Win, S.Week), 9));
				print.RotationDegrees = i == 0 ? 4 : -6;
				things.AddChild(print.Place(0, 1, 0, 1, i == 0 ? 210 : 0, i == 0 ? -372 : -452, i == 0 ? 558 : 348, i == 0 ? -122 : -202));
			}
		return things;
	}

	/// <summary>The cover of a program.</summary>
	private static Control Program(MeetDef meet)
	{
		var (paper, race) = (new Color("f0e2bf"), S.Book.Where(r => r.Week == S.Week + 1 && r.Type == RaceType.Stakes).MaxBy(r => r.Purse));
		var words = Lay.Column(4, Ornament.Of("head", 34, paper), Skin.Text(Game.Content.Track(meet.Track).Name, Skin.TitleHeavy, 34, paper, HorizontalAlignment.Center), Skin.Text("OFFICIAL PROGRAM", Skin.Heading, 17, paper, HorizontalAlignment.Center), Lay.Gap(0, 4));
		if (race != null)
			words.AddChild(Lay.Panel(Skin.Box(paper, 1, null, 0, 4), RacePrint.Wide(race.Name, 240)));
		words.AddChild(Lay.Gap(0, 2));
		words.AddChild(Skin.Text($"{meet.Name}, Week {S.Week + 1}", Skin.TitleItalic, 21, paper, HorizontalAlignment.Center));
		return Lay.Panel(Skin.Box(Skin.Green, 5, null, 0, 9, 16), Lay.Panel(Skin.Box(Colors.Transparent, 3, new Color(paper, 0.7f), 1, 14), words));
	}

	/// <summary>How the week has left every horse, as the round with the lamp finds them.</summary>
	private static Control Stalls()
	{
		var stalls = Lay.Grid(2, 24, 0);
		foreach (var horse in S.MyHorses)
		{
			var (word, ink) = Words.State(horse);
			var ready = Condition.Ready;
			var bars = Lay.Column(3, Meter.Slim(Skin.Fitness, horse.Fitness, horse.Fitness, ready.Fitness), Meter.Slim(Skin.Freshness, horse.Freshness, horse.Freshness, ready.Freshness), Meter.Slim(Skin.Edge, horse.Edge, horse.Edge, ready.Edge));
			stalls.AddChild(Entry(horse, horse.Name, word, ink, bars).Hint("Fitness, freshness and edge tonight. The marks are what a horse needs to race its best."));
		}
		return Lay.Column(0, Written("The last look round"), stalls);
	}

	/// <summary>Who stands in the barn on the last night, and what each has done for it.</summary>
	private static Control Tonight()
	{
		var stalls = Lay.Grid(2, 24, 0);
		foreach (var (horse, runs) in S.MyHorses.Select(h => (h, Runs: h.Lines.Where(l => l.Week >= 1 && l.StableWas == SeasonState.Mine).ToList())).OrderByDescending(x => x.Runs.Sum(l => l.Earned)))
		{
			var best = S.Pictures.Where(p => p.Horse == horse.Id).OrderByDescending(p => p.Cup).ThenByDescending(p => p.Big).ThenByDescending(p => p.Earned).FirstOrDefault();
			var record = runs.Count == 0 ? "Did not start this season" : $"{runs.Count}: {string.Join("-", Enumerable.Range(1, 3).Select(place => runs.Count(l => l.Finish == place)))}, {Words.Money(runs.Sum(l => l.Earned))}";
			var did = best != null ? $"{(best.Big ? "Won the" : "Best day:")} {best.Race}" : runs.Count > 0 ? "Always tried" : "There is next year";
			var line = Say.Pencil(did, 19, best is { Big: true } ? Skin.Burgundy : Skin.InkSoft, HorizontalAlignment.Left);
			Say.Fit(line, HalfLeaf, 19, 14);
			(line.ClipText, line.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
			stalls.AddChild(Entry(horse, horse.Name, "", Skin.Ink, Lay.Column(-4, Say.Data(record, 16), line)));
		}
		var end = Say.Para("That was the last race of the season. The vans come on Monday, and tonight nobody has anywhere to be.", 21, Skin.Navy, Skin.Hand);
		return Lay.Column(0, Written("In the barn tonight"), stalls, Lay.Gap(0, 8), end);
	}

	private static Label Written(string text) => Say.Pencil(text, 27, Skin.Burgundy, HorizontalAlignment.Left).Sized(0, PadLeaf.Pitch);

	/// <summary>Room beside the picture of a horse in one of the two columns of the leaf.</summary>
	private const float HalfLeaf = 184;

	/// <summary>A horse on the foreman's leaf: two lines high, with its picture beside it.</summary>
	private static Control Entry(Horse horse, string name, string word, Color ink, Control under)
	{
		var first = Say.Pencil(name, 23, Skin.Ink, HorizontalAlignment.Left).Wide();
		Say.Fit(first, HalfLeaf - (word == "" ? 0 : Skin.Hand.GetStringSize(word, fontSize: 20).X + 6), 23, 17);
		(first.ClipText, first.TextOverrunBehavior, first.CustomMinimumSize) = (true, TextServer.OverrunBehavior.TrimEllipsis, new Vector2(40, 0));
		var text = Lay.Column(0, Lay.Row(6, first, word == "" ? null : Say.Pencil(word, 20, ink)).Sized(0, PadLeaf.Pitch - 2), under);
		return Lay.Row(10, Lay.Middle(HorsePicture.Of(horse, 54, 56)), text.Wide()).Wide().Sized(0, 2 * PadLeaf.Pitch);
	}

	private void Next()
	{
		if (S.Offer.Count > 0)
			Frame.Put(Ask.Open("Leave the cards?", "None of the three will be there next week.", "Leave them", () => Frame.Do(E.NextWeek(), "page"), "Let me choose"));
		else
			Frame.Do(E.NextWeek(), "page");
	}
}
