using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;
using HorseGame.Mornings;
using HorseGame.Nature;
using HorseGame.Road;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// Between two meets: the country lies before us as a painted map, with the vans ready to leave. On it lie the letter about
/// stalls, what is marked in the diary, the people looking for a job, and the deck, for which there is time now. When the vans
/// are loaded the papers go away, and we drive along to the next track.
/// </summary>
public partial class BreakPage : Page
{
	private const float Edge = 16, Bar = 58;

	private RoadMap _map;
	private Control _papers, _large;
	private bool _leaving;

	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	public override bool ShowsPlace => true;

	public override void Refresh()
	{
		if (_map == null)
		{
			var leg = S.Week < SeasonEngine.Breaks[^1] ? 1 : 2;
			var coats = S.MyHorses.OrderBy(h => h.Id).Select(h => HorsePicture.CoatColor(h.Look)).ToList();
			AddChild(_map = RoadMap.Create(new RoadPlan(leg, Foliage.Of(Game.Content.Meet(S.Week).Id), Foliage.Of(Game.Content.Meet(S.Week + 1).Id), S.Me.Silks, coats)));
			AddChild(_papers = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
			AddChild(_large = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
			_map.Arrived += Arrive;
			Resized += Lie;
		}
		Lie();
	}

	/// <summary>Lays the papers round the part of the map that matters.</summary>
	private void Lie()
	{
		if (_leaving)
			return;
		_papers.Clear();
		_large.Clear();
		// Where everything is shown larger, the deck goes below the diary, so that the people keep their room.
		var narrow = Lay.Narrow(this);
		var (left, low, deck) = (narrow ? 360f : 420f, 226f, narrow ? 0 : 226f + 14);
		var column = Lay.Column(10, Letter(), Diary(left - 236));
		if (narrow)
			column.AddChild(Deck(0));
		else
			_papers.AddChild(Deck(deck - 14).Place(1, 1, 1, 1, -Edge - deck + 14, -Edge - low, -Edge, -Edge));
		_papers.AddChild(column.Place(0, 0, 0, 1, Edge, Edge, Edge + left, -Edge));
		var from = Edge + left + 18;
		var people = Lay.Row(12);
		foreach (var person in S.Applicants)
			people.AddChild(Applicant(person));
		_papers.AddChild(people.Place(0, 1, 1, 1, from, -Edge - low, -Edge - deck, -Edge));
		var tag = Lay.Panel(Skin.Box(Skin.Paper, 2, null, 0, 7, 8), Lay.Row(12, Say.Head("Looking for work"), Say.Data(S.Applicants.Count == 0 ? "Nobody else is asking." : $"{S.Staff.Count} of {SeasonEngine.MostStaff} on the payroll. The first week is paid in advance.", 15, Skin.InkSoft)));
		tag.GrowVertical = GrowDirection.Begin;
		var foot = S.Applicants.Count == 0 ? -Edge : -Edge - low - 8;
		_papers.AddChild(tag.Place(0, 1, 0, 1, from, foot, from, foot));
		var screen = GetViewportRect().Size;
		_map.Frame(new Rect2(from + 40, Bar + 44, screen.X - from - 100, screen.Y - Bar - 44 - low - Edge - 70), screen);
	}

	// ---- The letter and the diary ----

	private Control Letter()
	{
		var next = Game.Content.Meet(S.Week + 1);
		var track = Game.Content.Track(next.Track);
		var horses = S.MyHorses.Count();
		var column = Lay.Column(7, Lay.Column(-3, Say.Head("The Racing Office", Skin.InkSoft, 14), Say.Title(track.Name, 32), Say.Data($"{next.Name}, weeks {next.FirstWeek} to {next.LastWeek}", 17, Skin.InkSoft)), Sheet.Rule(), Say.Para(track.About, 16), Say.Quote(E.Application(S.Week, S.Me.Points).Text, 17, Skin.Burgundy),
			Say.Para($"You have {Words.Count(horses, "horse")} and {Words.Count(S.Stalls, "stall")}.{(horses > S.Stalls ? " Something has to go before the vans do: look under Sales." : horses < S.Stalls ? " There is room for more." : "")}", 16, horses > S.Stalls ? Skin.Burgundy : Skin.Ink));
		var courses = Lay.Column(2);
		foreach (var course in track.Courses)
			courses.AddChild(Lay.Row(8, Lay.Panel(Skin.Box(CourseMap.Ground(course.Surface), 3), null).Sized(14, 14).Snug(), Say.Para($"{char.ToUpperInvariant(Words.Surface(course.Surface)[0])}{Words.Surface(course.Surface)[1..]}: {Units.ShortDistance(course.Furlongs)} around, races from {Units.ShortDistance(course.Distances.Min())} to {Units.ShortDistance(course.Distances.Max())}", 15)));
		column.AddChild(courses);
		var leave = Buttons.Primary($"Load the vans for {track.Name}", Leave, "van").Unless(horses > S.Stalls ? $"Sell {horses - S.Stalls} first: there are only {S.Stalls} stalls" : null);
		leave.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		column.AddChild(Lay.Gap(0, 1));
		column.AddChild(leave);
		return Sheet.Of(column, 18);
	}

	/// <summary>The stakes of the next meet, as somebody has written them down: the great days in red.</summary>
	private Control Diary(float room)
	{
		var next = Game.Content.Meet(S.Week + 1);
		var lines = Lay.Column(0);
		var stakes = Game.Content.Stakes.Where(d => d.Week >= next.FirstWeek && d.Week <= next.LastWeek).OrderBy(d => d.Week).ThenByDescending(d => d.Purse).ToList();
		foreach (var race in stakes)
		{
			var great = race.Cup || race.Grade is 1 or 2;
			var ink = great ? Skin.Burgundy : Skin.Navy;
			var name = Say.Pencil(race.Name, 21, ink, HorizontalAlignment.Left);
			Say.Fit(name, room, 21, 16);
			(name.ClipText, name.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
			var grade = race.Cup ? "Cup" : race.Grade > 0 ? $"G{race.Grade}" : "";
			lines.AddChild(Lay.Row(6, Say.Pencil(race.Week.ToString(), 21, ink).Sized(20), name.Wide(), Say.Pencil(grade, 21, ink).Sized(28), Say.Pencil($"{Units.ShortDistance(race.Furlongs)} {(race.Surface == Surface.Synthetic ? "synth." : Words.Surface(race.Surface))}", 19, ink).Sized(78), Say.Pencil(Short(race.Purse), 21, ink).Sized(46)).Sized(0, PadLeaf.Pitch)
				.Hint($"Week {race.Week}: {race.Name}{(grade == "" ? "" : ", " + grade)}, {Units.ShortDistance(race.Furlongs)} {Words.Surface(race.Surface)}, {Words.Money(race.Purse)}"));
		}
		// The leaf is as long as the list, or as the room there is.
		var scroll = Lay.Scroll(lines).Tall();
		var pad = PadLeaf.Of(Lay.Column(0, Say.Pencil("Marked in the diary", 25, Skin.Burgundy, HorizontalAlignment.Left).Sized(0, PadLeaf.Pitch), scroll));
		pad.SizeFlagsVertical = SizeFlags.ExpandFill;
		pad.CustomMaximumSize = new Vector2(-1, 47 + PadLeaf.Pitch * (stakes.Count + 1.2f));
		return pad;
	}

	private static string Short(int purse) => purse >= 1_000_000 ? $"${purse / 1_000_000.0:0.##}m" : $"${purse / 1000}k";

	// ---- Work ----

	private Control Applicant(StaffMember person)
	{
		var def = Game.Content.StaffMember(person.Def);
		var hire = Buttons.Primary("Hire", () => Frame.Do(E.Hire(person.Def), "stamp")).Unless(S.Staff.Count >= SeasonEngine.MostStaff ? $"There is room for {SeasonEngine.MostStaff}. Let somebody go first" : E.CannotPay(def.Wage) ? "The first week is paid in advance, and there is not enough money" : null);
		hire.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		// The card they bring along, large under the mouse.
		var card = new Card { Def = def.Card };
		var small = CardView.Of(card, 0.46f);
		var over = new Control { MouseFilter = MouseFilterEnum.Pass }.Cover();
		over.MouseEntered += () => LargeCard.Show(_large, card, over.GetGlobalRect());
		over.MouseExited += () => _large.Clear();
		small.AddChild(over);
		var name = Say.Cell(person.Name, 60, 16, Skin.InkSoft, HorizontalAlignment.Right).Wide();
		var wage = Lay.Column(-4, Say.Bold(Words.Money(def.Wage), 21, align: HorizontalAlignment.Center), Say.Data("a week", 15, Skin.InkSoft, HorizontalAlignment.Center));
		var paper = Sheet.Of(Lay.Column(5, Lay.Row(8, Say.Bold(def.Role, 18, Skin.Burgundy), name), Lay.Row(8, Portrait.Of(person.Name, 94).Top(), Lay.Column(0, Lay.Push(), wage, Lay.Push(), hire).Wide(), small.Top()), Say.Para(def.Text, 15)), 11, shadow: 10);
		paper.TooltipText = def.About;
		return paper.Wide();
	}

	/// <summary>The deck as a small pile, and what can be done with it.</summary>
	/// <param name="wide">0 for no picture of it.</param>
	private Control Deck(float wide)
	{
		var cost = E.RefineCost;
		var cards = E.Deck.OrderBy(c => Game.Content.Card(c.Def).Family).ThenBy(c => c.Id).ToList();
		var refine = Buttons.Dark(cost == 0 ? $"Refine a card ({S.Refinements} left)" : $"Refine another ({Words.Money(cost)})", Refine, "up").Unless(E.CannotPay(cost) ? "Not enough money" : null);
		var remove = Buttons.Dark($"Take a card out ({S.Removals} left)", Remove, "trash").Unless(S.Removals <= 0 ? "Enough for one break" : cards.Count <= 6 ? "A deck needs at least six cards" : null);
		var column = Lay.Column(6, Lay.Row(6, Say.Head("Working on the deck").Wide(), Say.Data(cards.Count.ToString(), 16, Skin.InkSoft)).Hint("With no racing this week there is time to think. A refined card does its job better; a card taken out leaves the others coming round more often."));
		if (wide > 0)
			column.AddChild(Pile(cards, wide).Tall());
		column.AddChild(refine);
		column.AddChild(remove);
		return Sheet.Of(column, 11, shadow: 10);
	}

	private static Control Pile(List<Card> cards, float wide)
	{
		var pile = new Control { ClipContents = true, CustomMinimumSize = new Vector2(0, 92), MouseFilter = MouseFilterEnum.Ignore };
		const float scale = 0.42f;
		for (var i = 0; i < Math.Min(4, cards.Count); i++)
		{
			var card = CardView.Of(cards[i * (cards.Count - 1) / 3 % cards.Count], scale);
			card.MouseFilter = MouseFilterEnum.Ignore;
			(card.Position, card.RotationDegrees) = (new Vector2((wide - 24) / 2 - CardView.Face.X * scale / 2 + (i - 1.5f) * 34, 6 + Math.Abs(i - 1.5f) * 5), (i - 1.5f) * 6);
			pile.AddChild(card);
		}
		return pile;
	}

	// ---- The way there ----

	private void Leave()
	{
		if (_leaving)
			return;
		_leaving = true;
		if (!Stage.Open)
		{
			Arrive();
			return;
		}
		Frame.Alone(true);
		_large.Clear();
		foreach (var paper in _papers.GetChildren().OfType<Control>())
		{
			var off = paper.Position + (paper.AnchorRight <= 0.01f && paper.AnchorTop <= 0.01f ? new Vector2(-paper.Size.X - 60, 0) : new Vector2(0, 360));
			paper.CreateTween().TweenProperty(paper, "position", off, 0.65f).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
		}
		var on = Buttons.Dark("Go on", Arrive, "right");
		(on.GrowHorizontal, on.GrowVertical, on.Modulate) = (GrowDirection.Begin, GrowDirection.Begin, new Color(1, 1, 1, 0));
		AddChild(on.Place(1, 1, 1, 1, -24, -20, -24, -20));
		on.CreateTween().TweenProperty(on, "modulate:a", 1.0f, 0.4f).SetDelay(0.7f);
		_map.Leave();
	}

	/// <summary>The vans are there, or nobody wants to see them drive.</summary>
	private void Arrive() => Main.Cut(() =>
	{
		Frame.Alone(false);
		Frame.Do(E.LeaveBreak(), "page");
	}, slow: Stage.Open);

	public override void _Input(InputEvent input)
	{
		if (!_leaving || input is not (InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape or Key.Space or Key.Enter } or InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }))
			return;
		GetViewport().SetInputAsHandled();
		Arrive();
	}

	private void Refine() => Choose("Refine which card?", "The card on the right is what it becomes.", card => card.Refined ? "Refined already" : Game.Content.Card(card.Def).Refined == null ? "Cannot be refined" : null, card => E.Refine(card.Id), true);

	private void Remove() => Choose("Take which card out?", "It leaves the deck for good.", _ => null, card => E.Remove(card.Id), false);

	private void Choose(string title, string text, Func<Card, string> barred, Func<Card, string> act, bool compare)
	{
		Overlay sheet = null;
		Card chosen = null;
		sheet = Overlay.Of(() =>
		{
			var side = Lay.Column(10);
			if (chosen != null)
			{
				side.AddChild(CardView.Of(chosen));
				if (compare)
				{
					side.AddChild(Icons.Icon("down", 24, Skin.Brass).Snug());
					side.AddChild(CardView.Of(new Card { Def = chosen.Def, Refined = true }));
				}
				side.AddChild(Buttons.Primary(compare ? "Refine it" : "Take it out", () =>
				{
					var card = chosen;
					sheet.Close();
					Frame.Do(act(card), "stamp");
				}).Snug());
			}
			var cards = Lay.Scroll(Lay.Pad(DeckPage.Grid(E.Deck, card =>
			{
				chosen = card;
				sheet.Rebuild();
			}, barred), 0, 4, 8, 4));
			return Sheet.Of(Lay.Column(10, Lay.Row(8, Say.Title(title, 26), Lay.Push(), Buttons.Quiet("Close", () => sheet.Close(), "cross")), Say.Para(text, 16, Skin.InkSoft), Sheet.Rule(), Lay.Row(20, cards.Wide(), side.Sized(190)).Tall()), 24);
		}, new Vector2(1200, 780));
		Frame.Put(sheet);
	}
}
