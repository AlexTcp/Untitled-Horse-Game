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

/// <summary>The condition book, a printed booklet: every race written so far on the left page, one of them in full on the right. What is written in pencil is yours.</summary>
public partial class BookPage : Page
{
	// What the book lies open at, kept while other pages are looked at.
	private static int _race, _horse;
	private static int _list;
	private static bool _field;

	private Booklet _book;

	/// <summary>How far down the two pages have been moved, and the race the right one is about.</summary>
	private float _scrolled, _read;
	private int _reading;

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
		AddChild(_book = Booklet.Open(Skin.Burgundy, 2 * S.Week).OnTheDesk());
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
		if (_book.Left.FindChild("Rows", true, false) is ScrollContainer before)
			_scrolled = before.ScrollVertical;
		_book.Left.Clear();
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
		}, 6, Theming.Section);
		chooser.Alignment = BoxContainer.AlignmentMode.Center;

		// Whose eyes it is read with.
		var eyes = Lay.Flow(4, Eye("All horses", null));
		eyes.Alignment = FlowContainer.AlignmentMode.Center;
		foreach (var horse in S.MyHorses)
			eyes.AddChild(Eye(horse.Name, horse));

		var rows = Lay.Column(2);
		if (_list == stakes)
			foreach (var held in Game.Content.Stakes.Where(d => d.Week >= S.Week).OrderBy(d => d.Week).GroupBy(d => Game.Content.Meet(d.Week)))
			{
				rows.AddChild(Lay.Pad(Between.Of($"{Game.Content.Track(held.Key.Track).Name}, {held.Key.Name}", Skin.TitleItalic, 18, Skin.Green), 0, rows.GetChildCount() > 0 ? 10 : 2, 0, 2));
				foreach (var def in held)
					rows.AddChild(StakesRow(def));
			}
		else
			foreach (var race in Races())
				rows.AddChild(Row(race));
		// The printer closes a page that is not full with an ornament.
		if (rows.GetChildCount() is < 8 or > 12)
			rows.AddChild(Printed.End());
		var scroll = Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall();
		scroll.Name = "Rows";
		_book.Left.AddChild(Lay.Column(6, Printed.Masthead("Condition Book", $"{Game.Content.Track(meet.Track).Name}, {meet.Name}, week {S.Week} of {SeasonState.LastWeek}", _book.Low),
			Lay.Column(0, chooser, Sheet.Hair(new Color(Skin.InkSoft, 0.55f))), eyes, scroll).Cover());
		Back(scroll, _scrolled);
	}

	/// <summary>Moves a page to where it was before it was printed again.</summary>
	private async void Back(ScrollContainer scroll, float to)
	{
		Callable.From(() => scroll.ScrollVertical = (int)to).CallDeferred();
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		if (IsInstanceValid(scroll))
			scroll.ScrollVertical = (int)to;
	}

	private Control Eye(string name, Horse horse)
	{
		var id = horse?.Id ?? 0;
		return Pick.Row(horse == null ? Say.Data(name, 16).Level() : Lay.Row(6, HorsePicture.Of(horse, 30, 27).Level(), Say.Data(name, 16)), _horse == id, () =>
		{
			_horse = _horse == id ? 0 : id;
			if (_horse != 0 && _list < 3)
				_race = Suggested()?.Id ?? _race;
			Refresh();
		}, slim: true).Hint(id == 0 ? "Show every race" : $"Show how the races suit {name}");
	}

	private Control Row(RaceCard race)
	{
		var stakes = race.Type == RaceType.Stakes;
		var marks = Lay.Row(12);
		var entered = race.Entries.Where(e => S.Horse(e.Horse).Stable == SeasonState.Mine).Select(e => S.Horse(e.Horse).Name).ToList();
		if (entered.Count > 0)
			marks.AddChild(Mark($"In: {string.Join(", ", entered)}", Skin.Burgundy));
		if (S.Horse(_horse) is { } horse)
		{
			var bar = Conditions.Bar(horse, race, Conditions.NeedsTag(horse, race));
			var fit = Advice.FitFor(horse, race, race.Week == S.Week ? E.Look(horse, racing: true) : null);
			marks.AddChild(Mark(bar == null ? Advice.Word(fit) : "Not eligible", bar == null ? Words.FitColor(fit) : new Color(Skin.InkSoft, 0.7f)));
		}
		else if (entered.Count == 0)
		{
			var able = S.MyHorses.Count(h => Conditions.Bar(h, race, Conditions.NeedsTag(h, race)) == null && Advice.FitFor(h, race) >= Fit.HasAChance);
			if (able > 0)
				marks.AddChild(Mark($"{able} with a chance", Skin.GreenMid));
		}
		var text = Lay.Column(-4, Leader.Line(Conditions.Title(race), Words.Money(race.Purse), Skin.Title, 19, stakes ? Skin.Burgundy : Skin.Ink, stakes ? Skin.Burgundy : Skin.Ink, 19), Terms($"{Words.Trip(race)}, {Words.Who(race)}", marks)).Wide();
		return Pick.Row(Lay.Row(11, Initial.Of(race.Number.ToString(), 40, stakes ? Skin.Burgundy : Skin.Green), text), race.Id == _race, () =>
		{
			_race = race.Id;
			_field = false;
			Refresh();
		}, printed: true);
	}

	/// <summary>The second line of an entry, with what is written beside it.</summary>
	private static Control Terms(string text, Control marks)
	{
		// As high with something in pencil as without.
		return Lay.Row(8, Say.Cell(text, 60, 16, Skin.InkSoft).Wide(), marks).Sized(0, 26);
	}

	private static Label Mark(string text, Color color)
	{
		var mark = Say.Pencil(text, 21, color);
		mark.ClipText = false;
		return mark;
	}

	private Control StakesRow(StakesDef def)
	{
		var race = S.Book.Find(r => r.Name == def.Name && r.Week == def.Week);
		var surface = new RaceCard { Ages = def.Ages, Fillies = def.Fillies, Surface = def.Surface, Furlongs = def.Furlongs };
		var marks = Lay.Row(8);
		if (S.Horse(_horse) is { } horse)
		{
			// How it would suit the horse, as far as anyone can say so long before.
			var card = new RaceCard { Week = def.Week, Type = RaceType.Stakes, Grade = def.Grade, Cup = def.Cup, Ages = def.Ages, Fillies = def.Fillies, Surface = def.Surface, Furlongs = def.Furlongs };
			var able = Conditions.AgeFits(horse.Age, def.Ages) && (!def.Fillies || horse.Sex == Sex.Female);
			var fit = Advice.FitFor(horse, card);
			marks.AddChild(Mark(able ? Advice.Word(fit) : "Not eligible", able ? Words.FitColor(fit) : new Color(Skin.InkSoft, 0.7f)));
		}
		else if (def.Week == S.Week)
			marks.AddChild(Mark("This week", Skin.Burgundy));
		var ink = def.Cup || def.Grade == 1 ? Skin.Burgundy : Skin.Ink;
		var text = Lay.Column(-4, Leader.Line(def.Name + (def.Grade > 0 ? $" (G{def.Grade})" : ""), Words.Money(def.Purse), Skin.Title, 18, ink, ink, 18),
			Terms($"Week {def.Week}, {Words.Trip(surface)}, {Words.Who(surface)}{(def.Berth != "" ? $". Earns a place in the {def.Berth}" : "")}", marks)).Wide();
		return Pick.Row(Lay.Row(11, RacePrint.Small(def.Name, 136), text), race != null && race.Id == _race, race == null ? null : () =>
		{
			_race = race.Id;
			Refresh();
		}, printed: true);
	}

	// ---- Right page ----

	private void RacePage()
	{
		if (_book.Right.FindChild("Race", true, false) is ScrollContainer before)
			_read = before.ScrollVertical;
		_book.Right.Clear();
		if (S.Race(_race) is not { } race)
		{
			_book.Right.AddChild(Lay.Middle(Say.Quote("Nothing is written yet.", 20).Sized(300)).Cover());
			return;
		}
		if (_reading != race.Id)
			(_reading, _read) = (race.Id, 0);
		var (stakes, open) = (race.Type == RaceType.Stakes, race.Week == S.Week);
		var note = race.ByRequest ? "Written at your request" : race.Berth != "" ? $"The winner goes to the {race.Berth}" : "";
		var ink = stakes ? Skin.Burgundy : Skin.Green;
		var head = Lay.Row(13, Initial.Of(race.Number.ToString(), _book.Low ? 50 : 60, ink), Lay.Column(-3,
			Lay.Row(8, Say.Head($"{Printed.Place(race.Number)} race, {(open ? "Saturday" : $"week {race.Week}")}"), Lay.Push(), Skin.Text(note, Skin.TitleItalic, 16, Skin.InkSoft)), Engraved.Of(Conditions.Title(race), 34, ink, least: 21)).Wide().Level());

		var facts = Lay.Column(0, Leader.Of("Distance", $"{Units.DistanceName(race.Furlongs)}, {Words.Surface(race.Surface)}, {(race.Sprint ? "one turn" : "two turns")}"), Leader.Of("Purse", Words.Money(race.Purse)),
			Leader.Of("To the winner, to the second", $"{Words.Money((int)(race.Purse * 0.6))}, {Words.Money((int)(race.Purse * 0.2))}"));
		if (race.Fee > 0)
			facts.AddChild(Leader.Of("Entry fee", $"{Words.Money(race.Fee)}{(race.Cup ? $", or {Words.Money(SeasonEngine.CupFee(race))} without a place" : "")}"));
		if (race.Tag > 0)
			facts.AddChild(Leader.Of("Claiming price", $"{Words.Money(race.Tag)}{(race.ForSale ? ", every runner" : ", for those entered for it")}"));
		facts.AddChild(Leader.Of("Usually won with", $"a figure of about {Figures.ClassPar(race):0}"));
		if (open)
			facts.AddChild(Leader.Of("Field so far", Words.Count(race.Entries.Count, "runner")));
		var wide = _book.Right.Size.X;
		var terms = Lay.Row(18, Lay.Column(5, Say.Para(Conditions.Plain(race), 17, Skin.Ink, Skin.TitleItalic), facts).Wide().Level(), CourseMap.Of(Game.Content.Track(race.Track), race.Surface, race.Furlongs, Mathf.Clamp(wide * 0.44f, 220, 330)).Level());

		var field = race.Entries.Select(e => S.Horse(e.Horse)).ToList();
		var body = Lay.Column(7);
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
				body.AddChild(Lay.Row(8, Icons.Icon("lock", 16, Skin.InkSoft).Top(), Lay.Column(-2, Say.Data(string.Join(", ", reason.Select(h => h.Name)), 17), Say.Para($"{reason.Key}.", 16, Skin.InkSoft)).Wide()));
		}
		var tabs = Buttons.Choices(open ? [("Your horses", ""), ($"The field ({race.Entries.Count})", "Who else is in, and what they have done")] : [("Your horses", "")], _field && open ? 1 : 0, i =>
		{
			_field = i == 1;
			RacePage();
		}, 6, Theming.Section);
		// The page is longer than the paper: the name of the race stays, the rest moves.
		var scroll = Lay.Scroll(Lay.Pad(Lay.Column(8, stakes ? RacePrint.Wide(race.Name, wide - 8) : null, terms, Lay.Column(0, tabs, Sheet.Hair(new Color(Skin.InkSoft, 0.55f))), body), 0, 0, 8, 0)).Tall();
		scroll.Name = "Race";
		_book.Right.AddChild(Lay.Column(8, head, Sheet.Rule(ink), scroll).Cover());
		Back(scroll, _read);
	}

	/// <summary>One of your horses and this race: does it fit, and what the crew would say about it.</summary>
	private Control Mine(Horse horse, RaceCard race)
	{
		Outlook? day = race.Week == S.Week ? E.Look(horse, racing: true) : null;
		var fit = Advice.FitFor(horse, race, day);
		var entry = race.Entries.Find(e => e.Horse == horse.Id);
		var name = Lay.Row(10, Say.Bold(horse.Name, 20), Say.Cell(Words.Kind(horse), 40, 16, Skin.InkSoft).Wide());
		var (low, high) = Advice.Likely(horse, race.Furlongs, race.Surface, day);
		var text = Lay.Column(1, name, Say.Para($"Most likely runs a figure of {low:0} to {high:0}. {string.Join(" ", Advice.Remarks(horse, race, day, Game.Content))}", 16)).Wide();
		if (Conditions.NeedsTag(horse, race) || race.ForSale)
			text.AddChild(Say.Para($"For sale here at {Words.Money(race.Tag)}. A buyer would pay {Words.Money(E.SalePrice(horse))}.", 16, Cheap(horse, race) ? Skin.Burgundy : Skin.InkSoft));
		var word = Say.Pencil(Advice.Word(fit), 23, Words.FitColor(fit), HorizontalAlignment.Center);
		word.ClipText = false;
		var action = Lay.Column(2, word);
		if (race.Week == S.Week && entry == null)
		{
			var other = S.EnteredIn(horse.Id);
			var no = E.WhyNotEnter(horse, race);
			var tag = Conditions.NeedsTag(horse, race) || race.ForSale;
			action.AddChild(Buttons.Primary(other != null ? "Switch here" : tag ? "Enter for the tag" : "Enter", () => Enter(horse, race), hint: tag ? $"Any stable may claim {horse.Him} for {Words.Money(race.Tag)}." : "").Unless(no));
			if (no != null)
				text.AddChild(Say.Data(no + ".", 16, Skin.Burgundy));
		}
		var row = Lay.Row(12, HorsePicture.Of(horse, 84, 76).Top(), text, action);
		var column = Lay.Column(8, row);
		if (entry != null)
		{
			column.AddChild(Sheet.Hair());
			column.AddChild(new OrdersView { Frame = Frame, Horse = horse, Race = race });
		}
		return Lay.Panel(Skin.Box(entry != null ? Skin.BrassLight.Lerp(Skin.Paper, 0.72f) : new Color(Skin.PaperShade, 0.28f), 4, entry != null ? Skin.Brass : new Color(Skin.PaperEdge, 0.5f), 1, 9), column);
	}

	/// <summary>Whether the tag of a race is well below what the horse could be sold for.</summary>
	public static bool Cheap(Horse horse, RaceCard race) => E.SalePrice(horse) > race.Tag * 1.15;

	private void Enter(Horse horse, RaceCard race)
	{
		if ((Conditions.NeedsTag(horse, race) || race.ForSale) && Cheap(horse, race))
			Frame.Put(Ask.Open($"Run {horse.Name} for {Words.Money(race.Tag)}?", $"A buyer would pay {Words.Money(E.SalePrice(horse))} for {horse.Him}. In this race any stable may take {horse.Him} for {Words.Money(race.Tag)}, and that is all you would get.", "Enter anyway", () => Send(horse, race)));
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
		var mine = horse.Stable == SeasonState.Mine;
		var career = horse.Career().Starts == 0 ? "First start" : $"{horse.Career()}, last {Words.Finishes(horse, 4)}";
		var text = Lay.Column(-3, Lay.Row(9, Say.Bold(horse.Name, 19, mine ? Skin.Burgundy : Skin.Ink), Say.Cell(Words.Kind(horse), 40, 16, Skin.InkSoft).Wide(), Say.Data(Words.Style(horse), 16)),
			Lay.Row(9, Say.Cell(stable.Trainer, 40, 16, Skin.InkSoft).Wide(), Say.Data(career, 16, Skin.InkSoft), Say.Bold(Words.LastFigures(horse), 16))).Wide();
		if (S.Scouted.ContainsKey(horse.Id))
			text.AddChild(Say.Pencil($"Training {Condition.Word(horse).ToLowerInvariant()}, {Words.Likely(horse, race)}", 20, Skin.GreenMid, HorizontalAlignment.Left));
		var buttons = Lay.Flow(4);
		if (race.Claims.Exists(c => c.Horse == horse.Id && c.Stable == SeasonState.Mine))
			buttons.AddChild(Buttons.Make("Take the claim back", () =>
			{
				E.WithdrawClaim(race.Id);
				Frame.Do(null, "page");
			}, icon: "cross"));
		else if (!mine && (race.ForSale || entry.ForTag))
			buttons.AddChild(Buttons.Make($"Claim, {Words.Money(E.ClaimPrice(race))}", () => Claim(race, horse), icon: "coin", hint: "The horse is yours after the race, whatever it does. Its old stable keeps the purse.").Unless(E.WhyNotClaim(horse, race)));
		if (E.Perk("claimLook") > 0 && !S.ClaimLookUsed && !mine && (race.ForSale || entry.ForTag))
			buttons.AddChild(Buttons.Make("Look it over", () => Frame.Do(E.LookOver(horse.Id), "page"), icon: "eye", hint: "Once a week, for nothing."));
		if (buttons.GetChildCount() > 0)
			text.AddChild(Lay.Pad(buttons, 0, 6, 0, 2));
		return Lay.Panel(Skin.Box(mine ? Skin.BrassLight.Lerp(Skin.Paper, 0.62f) : new Color(Skin.PaperShade, 0.28f), 4, new Color(mine ? Skin.Brass : Skin.PaperEdge, 0.5f), 1, 7), Lay.Row(11, Badge.Of(stable.Silks, 44), text, Buttons.Quiet("Form", () => Frame.OpenHorse(horse.Id), "ledger", "Its past performances")));
	}

	private void Claim(RaceCard race, Horse horse) =>
		Frame.Put(Ask.Open($"Claim {horse.Name}?", $"{Words.Money(E.ClaimPrice(race))} goes in the box now. If more than one stable wants the horse, a shake of the dice decides. You get it after the race.", "Drop the claim", () => Frame.Do(E.PlaceClaim(race.Id, horse.Id), "spend")));
}
