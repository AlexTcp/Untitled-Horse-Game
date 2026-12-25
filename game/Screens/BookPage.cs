using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Screens;

using Figures = HorseGame.Core.Season.Figures;

/// <summary>The condition book: every race written so far on the left page, one of them in full on the right.</summary>
public partial class BookPage : Page
{
	// What the book lies open at, kept while other pages are looked at.
	private static int _race, _horse;
	private static int _list;
	private static bool _field;

	private Control _left, _right;
	private float _scrolled;

	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	/// <summary>A new season, a new book.</summary>
	public static void Forget() => (_race, _horse, _list, _field) = (0, 0, 0, false);

	/// <summary>Opens the book at this race the next time it is shown.</summary>
	public static void Remember(int race, int horse)
	{
		(_race, _horse, _field) = (race, horse, false);
		if (S.Race(race) is { } found)
			_list = found.Week - S.Week;
	}

	public override void _Ready()
	{
		AddChild((_left = new Control { MouseFilter = MouseFilterEnum.Ignore }).Place(0, 0, 0.44f, 1, 14, 14, -6, -14));
		AddChild((_right = new Control { MouseFilter = MouseFilterEnum.Ignore }).Place(0.44f, 0, 1, 1, 6, 14, -14, -14));
	}

	public override void Refresh()
	{
		if (S.Race(_race) is null)
		{
			_list = Math.Clamp(_list, 0, 3);
			_race = Suggested()?.Id ?? S.ThisWeek.FirstOrDefault()?.Id ?? 0;
		}
		if (S.Horse(_horse) is not { Stable: SeasonState.Mine })
			_horse = 0;
		List();
		RacePage();
	}

	/// <summary>Where to open the page: a race one of yours is in, or the one that suits one of them best.</summary>
	private RaceCard Suggested()
	{
		var races = Races().ToList();
		var eyes = S.Horse(_horse) is { } one ? [one] : S.MyHorses.ToList();
		return races.Find(r => r.Entries.Exists(e => eyes.Exists(h => h.Id == e.Horse)))
			?? (from r in races from h in eyes where Conditions.Bar(h, r, Conditions.NeedsTag(h, r)) == null orderby Advice.Margin(h, r) descending select r).FirstOrDefault() ?? races.FirstOrDefault();
	}

	private IEnumerable<RaceCard> Races() => S.Book.Where(r => r.Week == S.Week + _list).OrderBy(r => r.Number);

	// ---- Left page ----

	private void List()
	{
		if (_left.FindChild("Rows", true, false) is ScrollContainer before)
			_scrolled = before.ScrollVertical;
		_left.Clear();
		var meet = Game.Content.Meet(S.Week);
		var weeks = new List<(string, string)> { ("This week", "Entries are open") };
		for (var w = 1; w <= BookWriter.Ahead && S.Week + w <= SeasonState.LastWeek; w++)
			weeks.Add(($"Week {S.Week + w}", "Written already. Entries open that week."));
		var stakes = weeks.Count;
		weeks.Add(("Stakes calendar", "Every stakes race still to come this season"));
		if (_list > stakes)
			_list = stakes;

		var chooser = Buttons.Choices([.. weeks], _list, i =>
		{
			(_list, _scrolled) = (i, 0);
			if (i < stakes)
				_race = Suggested()?.Id ?? _race;
			Refresh();
		});

		// Whose eyes it is read with.
		var mine = S.MyHorses.ToList();
		var eyes = Lay.Flow(4);
		eyes.AddChild(Eye("All horses", 0));
		foreach (var horse in mine)
			eyes.AddChild(Eye(horse.Name, horse.Id));

		var rows = Lay.Column(4);
		if (_list == stakes)
			foreach (var def in Game.Content.Stakes.Where(d => d.Week >= S.Week).OrderBy(d => d.Week))
				rows.AddChild(StakesRow(def));
		else
			foreach (var race in Races())
				rows.AddChild(Row(race));
		var scroll = Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall();
		scroll.Name = "Rows";
		var column = Lay.Column(8,
			Lay.Row(10, Say.Title("Condition Book", 28), Lay.Push(), Say.Data($"{Game.Content.Track(meet.Track).Name}, {meet.Name}", 17, Skin.InkSoft)),
			Sheet.Rule(), chooser, eyes, Sheet.Hair(), scroll);
		_left.AddChild(Sheet.Of(column, 20).Cover());
		Callable.From(() => scroll.ScrollVertical = (int)_scrolled).CallDeferred();
	}

	private Control Eye(string name, int id)
	{
		var button = Buttons.Make(name, () =>
		{
			_horse = _horse == id ? 0 : id;
			if (_horse != 0 && _list < 3)
				_race = Suggested()?.Id ?? _race;
			Refresh();
		}, Theming.Choice, hint: id == 0 ? "Show every race" : $"Show how the races suit {name}");
		button.ToggleMode = true;
		button.ButtonPressed = _horse == id;
		button.AddThemeFontSizeOverride("font_size", 15);
		return button;
	}

	private Control Row(RaceCard race)
	{
		var chosen = race.Id == _race;
		var number = Lay.Panel(Skin.Box(race.Type == RaceType.Stakes ? Skin.Burgundy : Skin.Green, 3, null, 0, 0), Say.Bold(race.Number.ToString(), 19, Skin.Paper, HorizontalAlignment.Center)).Sized(30, 30).Snug();
		var title = Say.Bold(Conditions.Title(race), 18, race.Type == RaceType.Stakes ? Skin.Burgundy : Skin.Ink);
		title.ClipText = true;
		var terms = Say.Data($"{Words.Trip(race)}  ·  {Words.Who(race)}  ·  {Words.Money(race.Purse)}", 16, Skin.InkSoft);
		terms.ClipText = true;
		var text = Lay.Column(-3, title, terms).Wide();
		var marks = Lay.Column(0);
		marks.Alignment = BoxContainer.AlignmentMode.Center;
		var entered = race.Entries.Where(e => S.Horse(e.Horse).Stable == SeasonState.Mine).Select(e => S.Horse(e.Horse).Name).ToList();
		if (entered.Count > 0)
			marks.AddChild(Mark($"In: {string.Join(", ", entered)}", Skin.Burgundy));
		if (S.Horse(_horse) is { } horse)
		{
			var bar = Conditions.Bar(horse, race, Conditions.NeedsTag(horse, race));
			var fit = Advice.FitFor(horse, race, race.Week == S.Week ? E.Look(horse) : null);
			marks.AddChild(Mark(bar == null ? Advice.Word(fit) : "Not eligible", bar == null ? Words.FitColor(fit) : new Color(Skin.InkSoft, 0.7f)));
		}
		else if (entered.Count == 0)
		{
			var able = S.MyHorses.Count(h => Conditions.Bar(h, race, Conditions.NeedsTag(h, race)) == null && Advice.FitFor(h, race) >= Fit.HasAChance);
			if (able > 0)
				marks.AddChild(Mark($"{Words.Count(able, "horse")} of yours", Skin.GreenMid));
		}
		return Pick.Row(Lay.Row(10, number, text, marks), chosen, () =>
		{
			_race = race.Id;
			_field = false;
			Refresh();
		});
	}

	private static Label Mark(string text, Color color) => Say.Bold(text, 16, color, HorizontalAlignment.Right);

	private Control StakesRow(StakesDef def)
	{
		var race = S.Book.Find(r => r.Name == def.Name && r.Week == def.Week);
		var grade = Say.Bold(def.Cup ? "CUP" : def.Grade > 0 ? $"G{def.Grade}" : "Stk", 17, def.Cup || def.Grade == 1 ? Skin.Burgundy : def.Grade > 0 ? Skin.Brass.Darkened(0.15f) : Skin.InkSoft, HorizontalAlignment.Center).Sized(36);
		var surface = new RaceCard { Ages = def.Ages, Fillies = def.Fillies, Surface = def.Surface, Furlongs = def.Furlongs };
		var text = Lay.Column(-3, Say.Bold(def.Name, 18), Say.Data($"{Words.Trip(surface)}  ·  {Words.Who(surface)}  ·  {Words.Money(def.Purse)}{(def.Berth != "" ? $"  ·  earns a place in the {def.Berth}" : "")}", 16, Skin.InkSoft)).Wide();
		var week = Lay.Column(-3, Say.Bold(def.Week == S.Week ? "This week" : $"Week {def.Week}", 16, Skin.InkSoft, HorizontalAlignment.Right));
		week.Alignment = BoxContainer.AlignmentMode.Center;
		if (S.Horse(_horse) is { } horse)
		{
			// How it would suit the horse, as far as anyone can say so long before.
			var card = new RaceCard { Week = def.Week, Type = RaceType.Stakes, Grade = def.Grade, Cup = def.Cup, Ages = def.Ages, Fillies = def.Fillies, Surface = def.Surface, Furlongs = def.Furlongs };
			var able = Conditions.AgeFits(horse.Age, def.Ages) && (!def.Fillies || horse.Sex == Sex.Female);
			var fit = Advice.FitFor(horse, card);
			week.AddChild(Mark(able ? Advice.Word(fit) : "Not eligible", able ? Words.FitColor(fit) : new Color(Skin.InkSoft, 0.7f)));
		}
		return Pick.Row(Lay.Row(10, grade, text, week), race != null && race.Id == _race, race == null ? null : () =>
		{
			_race = race.Id;
			Refresh();
		});
	}

	// ---- Right page ----

	private void RacePage()
	{
		_right.Clear();
		if (S.Race(_race) is not { } race)
		{
			_right.AddChild(Sheet.Of(Say.Quote("Nothing is written yet.", 20), 26).Cover());
			return;
		}
		var head = Lay.Column(0, Lay.Row(8, Say.Head(race.Week == S.Week ? $"Race {race.Number}, Saturday" : $"Race {race.Number}, week {race.Week}"), Lay.Push(), Say.Data(race.ByRequest ? "Written at your request" : race.Berth != "" ? $"Winner goes to the {race.Berth}" : "", 16, Skin.Brass.Darkened(0.2f))),
			Say.Title(Conditions.Title(race), 30, race.Type == RaceType.Stakes ? Skin.Burgundy : Skin.Ink));
		var course = Game.Content.Track(race.Track).Courses.First(c => c.Surface == race.Surface).Build();
		var facts = Lay.Grid(2, 14, 1);
		void Fact(string what, string text)
		{
			facts.AddChild(Say.Data(what, 16, Skin.InkSoft));
			facts.AddChild(Say.Bold(text, 17).Wide());
		}
		Fact("Distance", $"{Units.DistanceName(race.Furlongs)}, {Words.Surface(race.Surface)}, {(race.Sprint ? "one turn" : "two turns")}");
		Fact("Purse", $"{Words.Money(race.Purse)}. The winner gets {Words.Money((int)(race.Purse * 0.6))}, second {Words.Money((int)(race.Purse * 0.2))}");
		if (race.Fee > 0)
			Fact("Entry fee", $"{Words.Money(race.Fee)}{(race.Cup ? $", or {Words.Money(SeasonEngine.CupFee(race))} without a place" : "")}");
		if (race.Tag > 0)
			Fact("Claiming price", $"{Words.Money(race.Tag)}{(race.ForSale ? ", every runner" : ", for those entered for it")}");
		Fact("Usually won with", $"a figure of about {Figures.ClassPar(race):0}");
		if (race.Week == S.Week)
			Fact("Field so far", Words.Count(race.Entries.Count, "runner"));

		var field = race.Entries.Select(e => S.Horse(e.Horse)).ToList();
		var top = Lay.Row(18, TrackMap.Of(course, race.Furlongs, 230).Top(), Lay.Column(6, facts, Say.Quote(Conditions.Plain(race), 16)).Wide());

		var open = race.Week == S.Week;
		var body = Lay.Column(8);
		if (_field && open)
			Field(body, race, field);
		else
		{
			var barred = S.MyHorses.Where(h => Conditions.Bar(h, race, Conditions.NeedsTag(h, race)) != null).ToList();
			foreach (var horse in Words.ByFit(S.MyHorses.Except(barred), race))
				body.AddChild(Mine(horse, race));
			if (barred.Count > 0)
				body.AddChild(Lay.Pad(Say.Head(barred.Count == S.MyHorses.Count() ? "None of yours may run here" : "Not for this race", Skin.InkSoft, 14), 0, 4, 0, 0));
			foreach (var reason in barred.GroupBy(h => Conditions.Bar(h, race, Conditions.NeedsTag(h, race))))
				body.AddChild(Lay.Row(8, Icons.Icon("lock", 16, Skin.InkSoft).Top(), Say.Para($"{string.Join(", ", reason.Select(h => h.Name))}: {char.ToLowerInvariant(reason.Key[0])}{reason.Key[1..]}.", 16, Skin.InkSoft)));
		}
		var tabs = open ? Buttons.Choices([("Your horses", ""), ($"The field ({race.Entries.Count})", "Who else is in, and what they have done")], _field ? 1 : 0, i =>
		{
			_field = i == 1;
			RacePage();
		}) : Lay.Row(0, Say.Head("Your horses"));
		_right.AddChild(Sheet.Of(Lay.Column(8, head, Sheet.Rule(), top, tabs, Sheet.Hair(), Lay.Scroll(Lay.Pad(body, 0, 0, 8, 0)).Tall()), 22).Cover());
	}

	/// <summary>One of your horses and this race: does it fit, and what the crew would say about it.</summary>
	private Control Mine(Horse horse, RaceCard race)
	{
		Outlook? day = race.Week == S.Week ? E.Look(horse) : null;
		var fit = Advice.FitFor(horse, race, day);
		var entry = race.Entries.Find(e => e.Horse == horse.Id);
		var name = Lay.Row(10, Say.Bold(horse.Name, 20), Say.Data(Words.Kind(horse), 16, Skin.InkSoft), Lay.Push(), Say.Bold(Advice.Word(fit), 18, Words.FitColor(fit)));
		var (low, high) = Advice.Likely(horse, race.Furlongs, race.Surface, day);
		var text = Lay.Column(1, name, Say.Para($"Most likely runs a figure of {low:0} to {high:0}. {string.Join(" ", Advice.Remarks(horse, race, day, Game.Content))}", 16)).Wide();
		if (Conditions.NeedsTag(horse, race) || race.ForSale)
			text.AddChild(Say.Para($"For sale here at {Words.Money(race.Tag)}. The market would pay about {Words.Money(Figures.Value(horse))} for {horse.Him}.", 16, Cheap(horse, race) ? Skin.Burgundy : Skin.InkSoft));
		var action = Lay.Column(4);
		action.Alignment = BoxContainer.AlignmentMode.Center;
		if (race.Week == S.Week && entry == null)
		{
			var other = S.EnteredIn(horse.Id);
			var no = E.WhyNotEnter(horse, race);
			var tag = Conditions.NeedsTag(horse, race) || race.ForSale;
			action.AddChild(Buttons.Primary(other != null ? "Switch here" : tag ? "Enter for the tag" : "Enter", () => Enter(horse, race), hint: tag ? $"Any stable may claim {horse.Him} for {Words.Money(race.Tag)}." : "").Unless(no));
			if (no != null)
				text.AddChild(Say.Data(no + ".", 16, Skin.Burgundy));
		}
		var row = Lay.Row(12, HorsePicture.Of(horse, 84, 62).Top(), text, action);
		var column = Lay.Column(8, row);
		if (entry != null)
		{
			column.AddChild(Sheet.Hair());
			column.AddChild(new OrdersView { Frame = Frame, Horse = horse, Race = race });
		}
		return Lay.Panel(Skin.Box(entry != null ? Skin.BrassLight.Lerp(Skin.Paper, 0.72f) : new Color(Skin.PaperShade, 0.45f), 5, entry != null ? Skin.Brass : new Color(Skin.PaperEdge, 0.6f), 1, 10), column);
	}

	/// <summary>Whether the tag of a race is well below what the horse is worth.</summary>
	private static bool Cheap(Horse horse, RaceCard race) => Figures.Value(horse) > race.Tag * 1.25;

	private void Enter(Horse horse, RaceCard race)
	{
		if ((Conditions.NeedsTag(horse, race) || race.ForSale) && Cheap(horse, race))
			Frame.Put(Ask.Open($"Run {horse.Name} for {Words.Money(race.Tag)}?", $"The market would pay about {Words.Money(Figures.Value(horse))} for {horse.Him}. In this race any stable may take {horse.Him} for {Words.Money(race.Tag)}, and that is all you would get.", "Enter anyway", () => Send(horse, race)));
		else
			Send(horse, race);
	}

	private void Send(Horse horse, RaceCard race)
	{
		if (Frame.Do(E.Enter(horse.Id, race.Id), "stamp"))
			Frame.Tell($"{horse.Name} is in race {race.Number}. {Game.Content.Jockeys[race.Entries.Find(e => e.Horse == horse.Id).Jockey].Name} will ride.");
	}

	/// <summary>Everyone entered so far, as past performances show them.</summary>
	private void Field(VBoxContainer body, RaceCard race, List<Horse> field)
	{
		var pace = Form.Pace(field);
		body.AddChild(Lay.Row(8, Icons.Icon("bolt", 18, Skin.Burgundy), Say.Bold($"Early pace: {pace.Word}.", 17, Skin.Burgundy), Say.Para(pace.Text, 16)));
		foreach (var entry in race.Entries.OrderByDescending(e => Form.Public(S.Horse(e.Horse), race.Furlongs, race.Surface) ?? 0))
			body.AddChild(Rival(race, entry));
	}

	private Control Rival(RaceCard race, Entry entry)
	{
		var horse = S.Horse(entry.Horse);
		var stable = S.Stables[horse.Stable];
		var text = Lay.Column(-2, Say.Bold(horse.Name, 18, horse.Stable == SeasonState.Mine ? Skin.Burgundy : Skin.Ink), Say.Data($"{Words.Kind(horse)}, {stable.Trainer}", 15, Skin.InkSoft)).Wide();
		var form = Lay.Column(-2, Say.Data(Words.Style(horse), 16), Say.Data($"Figures {Words.LastFigures(horse)}", 16, Skin.InkSoft)).Sized(150);
		var record = Lay.Column(-2, Say.Data(horse.Career().Starts == 0 ? "First start" : horse.Career().ToString(), 16), Say.Data($"Last {Words.Finishes(horse, 4)}", 16, Skin.InkSoft)).Sized(104);
		var row = Lay.Row(10, Badge.Of(stable.Silks, 36), text, form, record);
		var buttons = Lay.Column(2);
		buttons.Alignment = BoxContainer.AlignmentMode.Center;
		if (S.Scouted.ContainsKey(horse.Id))
			text.AddChild(Say.Data($"Marked up: training {Condition.Word(horse).ToLowerInvariant()}, {Words.Likely(horse, race)}", 15, Skin.GreenMid));
		if (race.Claims.Exists(c => c.Horse == horse.Id && c.Stable == SeasonState.Mine))
			buttons.AddChild(Buttons.Make("Take the claim back", () =>
			{
				E.WithdrawClaim(race.Id);
				Frame.Do(null, "page");
			}, icon: "cross"));
		else if (horse.Stable != SeasonState.Mine && (race.ForSale || entry.ForTag))
			buttons.AddChild(Buttons.Make($"Claim, {Words.Money(E.ClaimPrice(race))}", () => Claim(race, horse), icon: "coin", hint: "The horse is yours after the race, whatever it does. Its old stable keeps the purse.").Unless(E.WhyNotClaim(horse, race)));
		if (E.Perk("claimLook") > 0 && !S.ClaimLookUsed && horse.Stable != SeasonState.Mine && (race.ForSale || entry.ForTag))
			buttons.AddChild(Buttons.Make("Look it over", () => Frame.Do(E.LookOver(horse.Id), "page"), icon: "eye", hint: "Once a week, for nothing."));
		var page = Buttons.Quiet("Form", () => Frame.OpenHorse(horse.Id), "ledger", "Its past performances");
		row.AddChild(buttons);
		row.AddChild(page);
		return Lay.Panel(Skin.Box(new Color(Skin.PaperShade, 0.35f), 4, new Color(Skin.PaperEdge, 0.5f), 1, 7), row);
	}

	private void Claim(RaceCard race, Horse horse) =>
		Frame.Put(Ask.Open($"Claim {horse.Name}?", $"{Words.Money(E.ClaimPrice(race))} goes in the box now. If more than one stable wants the horse, a shake of the dice decides. You get it after the race.", "Drop the claim", () => Frame.Do(E.PlaceClaim(race.Id, horse.Id), "spend")));
}
