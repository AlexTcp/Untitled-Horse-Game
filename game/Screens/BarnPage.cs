using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// The morning: your horses along the shedrow, this week's hand of cards, and everything known about the horse you are
/// standing with. A card is played by clicking it and then a horse, or by dragging it onto one.
/// </summary>
public partial class BarnPage : Page
{
	/// <summary>The horse looked at, kept while other pages are open.</summary>
	private static int _looking;

	private Control _week, _stall, _tiles, _hand, _prompt;
	private readonly List<HorseTile> _row = [];

	/// <summary>The card in hand, and the horses chosen for it so far.</summary>
	private Card _card;
	private readonly List<int> _chosen = [];

	/// <summary>Horse the pointer is on: the stall card previews the card on it.</summary>
	private int _over;

	public override bool ShowsBarn => true;

	/// <summary>The share of the height above the row of horses.</summary>
	public static float Free(float high) => (high - 400) / high;

	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	public override void _Ready()
	{
		// The lid of the tack trunk, where the cards lie.
		var shelf = Sheet.Desk();
		AddChild(shelf.Place(0, 1, 1, 1, 0, -240, 0, 0));
		AddChild(new ColorRect { Color = Skin.Walnut.Lightened(0.14f), MouseFilter = MouseFilterEnum.Ignore }.Place(0, 1, 1, 1, 0, -243, 0, -240));
		AddChild(new TextureRect { Texture = Shade, MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize }.Place(0, 1, 1, 1, 0, -240, 0, -222));
		_week = new Control { MouseFilter = MouseFilterEnum.Ignore };
		_stall = new Control { MouseFilter = MouseFilterEnum.Ignore };
		AddChild(_week.Place(0, 0, 0, 1, 14, 14, 304, -412));
		AddChild(_stall.Place(1, 0, 1, 1, -446, 14, -14, -14));
		AddChild((_tiles = Lay.Row(8)).Place(0, 1, 1, 1, 14, -400, -460, -258));
		AddChild((_prompt = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }).Place(0, 1, 1, 1, 14, -444, -460, -406));
		AddChild((_hand = new Control { MouseFilter = MouseFilterEnum.Pass }).Place(0, 1, 1, 1, 14, -252, -460, 0));
	}

	public override void Refresh()
	{
		if (S.Horse(_looking) is not { Stable: SeasonState.Mine })
			_looking = S.MyHorses.FirstOrDefault()?.Id ?? 0;
		if (_card != null && !S.Hand.Contains(_card))
			Drop();
		Week();
		Tiles();
		Stall();
		Hand();
	}

	private Horse Looking => S.Horse(_looking);

	/// <summary>The soft shadow under the edge of the shelf.</summary>
	private static readonly GradientTexture2D Shade = new() { Gradient = new Gradient { Offsets = [0, 1], Colors = [new Color(0, 0, 0, 0.5f), new Color(0, 0, 0, 0)] }, FillFrom = Vector2.Zero, FillTo = new Vector2(0, 1), Width = 8, Height = 32 };

	// ---- Left: the week ----

	private void Week()
	{
		_week.Clear();
		var facts = Lay.Column(4,
			Fact(Words.WeatherIcon(S.RainChance), Words.Weather(S.RainChance) + "."),
			Fact("flag", Words.Rail(S.Rail) + "."));
		var runners = S.ThisWeek.Count(r => r.Entries.Any(e => S.Horse(e.Horse).Stable == SeasonState.Mine));
		facts.AddChild(Fact("horse", runners == 0 ? "Nobody is entered yet." : $"{Words.Count(runners, "race")} with a runner of yours."));

		var log = Lay.Column(8);
		foreach (var played in S.Log.AsEnumerable().Reverse())
			log.AddChild(LogEntry(played));
		foreach (var news in S.News.AsEnumerable().Reverse().Where(n => n.Week >= S.Week - 1).Take(12))
			log.AddChild(NewsLine(news));
		var column = Lay.Column(8, Say.Head($"Week {S.Week}, the morning line"), Sheet.Rule(), facts, Sheet.Hair(), Lay.Scroll(log).Tall());
		_week.AddChild(Sheet.Of(column, 16).Cover());
	}

	private static Control Fact(string icon, string text) => Lay.Row(8, Icons.Icon(icon, 18, Skin.Green).Top(), Say.Para(text, 16));

	private static Control LogEntry(Played played)
	{
		var def = Effects.Resolve(Game.Content.Card(played.Card), played.Refined);
		var column = Lay.Column(1, Lay.Row(6, Icons.Icon(Words.FamilyIcon(def.Family), 16, Words.FamilyColor(def.Family)), Say.Bold(def.Name, 16, Words.FamilyColor(def.Family))));
		foreach (var note in played.Notes)
			column.AddChild(Say.Para(note, 15));
		if (played.Notes.Count == 0 && played.Horses.Count > 0)
			column.AddChild(Say.Para(string.Join(", ", played.Horses.Select(id => S.Horse(id)?.Name)), 15));
		return column;
	}

	public static Control NewsLine(News news)
	{
		var icon = news.Kind switch { "win" => "cup", "claim" => "coin", "vet" => "vet", "money" => "coin", "rival" => "flag", _ => "letter" };
		var color = news.Kind switch { "win" => Skin.Brass.Darkened(0.1f), "vet" => Skin.BurgundyLight, "money" => Skin.Burgundy, _ => Skin.InkSoft };
		return Lay.Row(8, Icons.Icon(icon, 16, color).Top(), Say.Para(news.Text, 15));
	}

	// ---- The row of horses ----

	private void Tiles()
	{
		_tiles.Clear();
		_row.Clear();
		var horses = S.MyHorses.ToList();
		var empty = horses.Count < S.Stalls && horses.Count < 9;
		var count = Math.Max(1, horses.Count + (empty ? 1 : 0));
		var gap = horses.Count > 8 ? 5 : 8;
		_tiles.AddThemeConstantOverride("separation", gap);
		// The row ends where the stall card begins, however many horses there are.
		var tight = (Math.Max(400, Size.X - 474) + gap) / count - gap < HorseTile.Full;
		foreach (var horse in horses)
		{
			var tile = new HorseTile { Horse = horse, Page = this, Tight = tight };
			_row.Add(tile);
			_tiles.AddChild(tile);
		}
		if (empty)
			_tiles.AddChild(EmptyStall());
		Mark();
	}

	private Control EmptyStall()
	{
		var button = Buttons.Dark("Empty stall", () => Frame.Open("Sales"), "stall", "Buy a horse, or claim one out of a race");
		button.IconAlignment = HorizontalAlignment.Center;
		button.VerticalIconAlignment = VerticalAlignment.Top;
		button.CustomMinimumSize = new Vector2(104, 0);
		button.SizeFlagsVertical = SizeFlags.ExpandFill;
		return button;
	}

	/// <summary>Shows on every tile whether it is looked at, chosen, or cannot take the card in hand.</summary>
	private void Mark()
	{
		foreach (var tile in _row)
			tile.Mark(tile.Horse.Id == _looking, _card, _chosen.Contains(tile.Horse.Id));
		Frame.Visit(_looking);
	}

	/// <summary>The pointer came to a horse, or left it (0).</summary>
	public void Over(int horse)
	{
		if (_over == horse)
			return;
		_over = horse;
		if (_card != null)
			Stall();
	}

	public void Click(Horse horse)
	{
		_looking = horse.Id;
		if (_card == null)
		{
			Sound.Play("hoof_step");
			Mark();
			Stall();
			return;
		}
		if (E.WhyNot(_card, horse) is { } no)
		{
			Frame.Do($"{horse.Name}: {no}");
			return;
		}
		var def = E.Def(_card);
		if (def.Target == CardTarget.Several && def.Count > 1)
		{
			if (!_chosen.Remove(horse.Id))
				_chosen.Add(horse.Id);
			if (_chosen.Count < def.Count)
			{
				Sound.Play("click");
				Mark();
				Stall();
				Prompt();
				return;
			}
		}
		else
			_chosen.Add(horse.Id);
		PlayCard();
	}

	/// <summary>A card was dropped on a horse.</summary>
	public void DropOn(int cardId, Horse horse)
	{
		Take(S.Hand.Find(c => c.Id == cardId));
		Click(horse);
	}

	// ---- The hand ----

	private void Hand()
	{
		_hand.Clear();
		// Side by side while there is room, then one over the other.
		var wide = Math.Max(400, Size.X - 474 - 180);
		var gap = S.Hand.Count < 2 ? 0 : (int)Math.Clamp((wide - S.Hand.Count * CardView.Face.X) / (S.Hand.Count - 1), -110, 8);
		var cards = Lay.Row(gap);
		cards.Alignment = BoxContainer.AlignmentMode.Center;
		cards.MouseFilter = MouseFilterEnum.Ignore;
		foreach (var card in S.Hand)
		{
			var view = CardView.Of(card);
			view.Barred = E.WhyNot(card);
			view.Draggable = E.Def(card).Target is CardTarget.Horse or CardTarget.Several;
			view.Picked = card == _card;
			view.Pressed = () => Take(card);
			view.TooltipText = view.Barred ?? E.Def(card).About;
			view.Showing = CardView.Face.X + (card == S.Hand[^1] ? 0 : Math.Min(0, gap));
			cards.AddChild(new HandSlot { View = view, Up = card == _card });
		}
		if (S.Hand.Count == 0)
			cards.AddChild(Say.Quote("Nothing left in your hand this week. The routines go on without it.", 18, new Color(Skin.PaperShade, 0.8f)).Sized(640).Snug());

		var sets = Lay.Row(3);
		for (var i = 0; i < Math.Max(S.Sets, SeasonEngine.SetsAWeek); i++)
			sets.AddChild(Icons.Icon("gallop", 22, i < S.Sets ? Skin.BrassLight : new Color(Skin.PaperShade, 0.22f)));
		var hire = Buttons.Dark($"+1 set  {Words.Money(E.SetCost)}", () => Frame.Do(E.HireRider(), "spend"), "group", "Hire a freelance rider for one more set this week.")
			.Unless(S.Freelance >= 3 ? "Nobody else is free this week" : E.SetCost > S.Money ? "Not enough money" : null);
		var left = Lay.Column(6, Say.Head("Sets left", Skin.BrassLight, 15), sets.Hint("Your crew takes four sets of horses to the track in a week. Most cards need one."), hire, Lay.Push(),
			Say.Data($"Draw pile {S.Draw.Count}   Discard {S.Discard.Count + S.Spent.Count}", 15, new Color(Skin.PaperShade, 0.8f)).Hint("Five cards come from the draw pile every Monday. When it is empty the discard pile is shuffled into it. A card you have played is out until next week."));
		_hand.AddChild(left.Place(0, 0, 0, 1, 2, 14, 170, -14));
		_hand.AddChild(cards.Place(0, 0, 1, 1, 170, 0, 0, 0));
		Prompt();
	}

	/// <summary>Picks up a card, or puts it down again. One for the whole barn asks to be played.</summary>
	private void Take(Card card)
	{
		if (card == null)
			return;
		if (card == _card)
			Drop();
		else if (E.WhyNot(card) is { } no)
		{
			Frame.Do(no);
			return;
		}
		else
		{
			_card = card;
			_chosen.Clear();
			Sound.Play("draw");
		}
		Mark();
		Stall();
		Hand();
	}

	private void Drop()
	{
		_card = null;
		_chosen.Clear();
		_over = 0;
	}

	private void Prompt()
	{
		_prompt.Clear();
		if (_card == null)
			return;
		var def = E.Def(_card);
		var (text, ready) = def.Target switch
		{
			CardTarget.All or CardTarget.Barn => ($"{def.Name}", true),
			CardTarget.Several => (_chosen.Count == 0 ? $"{def.Name}: choose up to {def.Count} horses" : $"{def.Name}: {_chosen.Count} of {def.Count} chosen", _chosen.Count > 0),
			_ => ($"{def.Name}: choose a horse", false),
		};
		var row = Lay.Row(10, Say.Bold(text, 19, Skin.Paper));
		if (ready)
			row.AddChild(Buttons.Primary(def.Target is CardTarget.Several ? "Send them out" : "Play it", PlayCard, "check"));
		row.AddChild(Buttons.Dark("Put it back", () => Take(_card), "cross"));
		_prompt.AddChild(Lay.Panel(Skin.Box(new Color(Skin.GreenDeep, 0.92f), 8, Skin.Brass, 1, 6), Lay.Pad(row, 10, 0, 4, 0)));
	}

	private void PlayCard()
	{
		var (card, horses) = (_card, _chosen.ToArray());
		var family = E.Def(card).Family;
		if (Frame.Do(E.Play(card.Id, horses), "stamp"))
		{
			// Notes of what came of it are on top of the list at the left.
			Sound.Play(family switch { CardFamily.Care => "munch", CardFamily.Office => "page", _ => "canter" }, 0.7f);
		}
		else
			Drop();
	}

	// ---- Right: the horse you are standing with ----

	private void Stall()
	{
		_stall.Clear();
		var go = GoButton();
		var horse = _card != null && S.Horse(_over) is { } over ? over : Looking;
		if (horse == null)
		{
			_stall.AddChild(Sheet.Of(Lay.Column(10, Say.Title("An empty barn", 24), Say.Para("There is not a horse in the place. Buy one at the sales, or claim one out of a race.")), 20).Place(0, 0, 1, 1, 0, 0, 0, -76));
			_stall.AddChild(go);
			return;
		}
		var card = _card != null && E.WhyNot(_card, horse) == null ? _card : null;
		var look = E.Look(horse, null, card);

		var header = Lay.Column(2, Plate.Of(horse.Name, 21, 330), Say.Data($"{Words.Kind(horse)}  ·  \"{horse.BarnName}\"  ·  {Words.Record(horse)}", 17, Skin.InkSoft, HorizontalAlignment.Center));
		header.GetChild<Control>(1).SizeFlagsHorizontal = SizeFlags.ExpandFill;

		var word = Condition.Word(horse);
		var state = horse.Off ? $"{horse.Setback.Name}, {Words.Weeks(horse.Setback.Weeks)} off" : horse.Watch ? "Vet's list: easy days only" : word;
		var condition = Lay.Column(3,
			Lay.Row(8, Say.Head("Condition"), Lay.Push(), Say.Bold(state, 17, horse.Off || horse.Watch ? Skin.Burgundy : Words.ConditionColor(word))),
			Meter.Full("Fitness", Skin.Fitness, horse.Fitness, look.Fitness, Condition.Ready.Fitness).Hint(Term("Fitness")),
			Meter.Full("Freshness", Skin.Freshness, horse.Freshness, look.Freshness, Condition.Ready.Freshness).Hint($"{Term("Freshness")} {Words.Raced(horse, S.Week)}".Trim()),
			Meter.Full("Edge", Skin.Edge, horse.Edge, look.Edge, Condition.Ready.Edge).Hint(Term("Edge")));
		if (card != null)
			condition.AddChild(Risk(look.Risk));
		else if (Condition.Comeback(horse) < 0.72)
			condition.AddChild(Say.Para($"{Words.Raced(horse, S.Week)} Weeks without a race put that right.", 14, Skin.Burgundy, Skin.Data));
		else
			condition.AddChild(Say.Para("The number is where Saturday finds it. The mark is what a horse needs to race its best.", 14, Skin.InkSoft, Skin.Data));

		Routine[] routines = [Routine.Gallops, Routine.Easy, Routine.Rest];
		var routine = Buttons.Choices([.. routines.Select(r => (Words.RoutineName(r), Words.RoutineHint(r)))], Array.IndexOf(routines, horse.Off || horse.Watch ? Routine.Rest : horse.Routine), i => Frame.Do(E.SetRoutine(horse.Id, routines[i])));
		foreach (var button in routine.GetChildren().OfType<Button>())
		{
			button.Wide();
			if (horse.Off || horse.Watch)
				button.Unless(horse.Off ? "Resting until it is sound" : "The vet wants an easy week");
		}

		var body = Lay.Column(9, header, condition, routine.Wide(), Sheet.Hair(), Races(horse), Sheet.Hair(), About(horse));
		var foot = Buttons.Make("Open the horse's page", () => Frame.OpenHorse(horse.Id), "", "horse");
		foot.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		_stall.AddChild(Sheet.Of(Lay.Column(8, Lay.Scroll(body).Tall(), foot), 18).Place(0, 0, 1, 1, 0, 0, 0, -76));
		_stall.AddChild(go);
	}

	private static string Term(string name) => Game.Content.Terms.Find(t => t.Term == name)?.Text ?? "";

	private static Control Risk(double risk)
	{
		if (risk < 0.001)
			return Say.Data("No strain on the legs.", 16, Skin.GreenMid);
		var word = risk < 0.012 ? "Hardly any risk of a setback" : risk < 0.03 ? "A small risk of a setback" : risk < 0.07 ? "A real risk of a setback" : "Asking for trouble";
		return Say.Bold($"{word}: {risk * 100:0.#}%", 16, risk < 0.012 ? Skin.GreenMid : risk < 0.03 ? Skin.Brass.Darkened(0.2f) : Skin.Burgundy);
	}

	/// <summary>Where it runs this week, or where it could.</summary>
	private Control Races(Horse horse)
	{
		var column = Lay.Column(4);
		if (S.EnteredIn(horse.Id) is { } race)
		{
			var entry = race.Entries.Find(e => e.Horse == horse.Id);
			column.AddChild(Lay.Row(8, Say.Head("Entered"), Lay.Push(), Say.Bold(Advice.Word(Advice.FitFor(horse, race, E.Look(horse))), 16, Words.FitColor(Advice.FitFor(horse, race, E.Look(horse))))));
			column.AddChild(Say.Bold($"Race {race.Number}: {Conditions.Title(race)}", 18));
			column.AddChild(Say.Data($"{Words.Trip(race)}, {Words.Money(race.Purse)}. {Game.Content.Jockeys[entry.Jockey].Name} rides.", 16, Skin.InkSoft));
			if (E.Look(horse).Freshness < Condition.FitToRun)
				column.AddChild(Say.Para($"Too tired: on Saturday the vet will scratch any horse below freshness {Condition.FitToRun:0}. Easier days would help.", 16, Skin.Burgundy));
			column.AddChild(Lay.Row(6, Buttons.Dark("Race page", () => Frame.OpenRace(race.Id, horse.Id), "ledger"), Buttons.Quiet("Scratch", () => Scratch(horse), "cross")));
			return column;
		}
		column.AddChild(Say.Head("Races this week"));
		if (horse.Off)
		{
			column.AddChild(Say.Para($"None until {horse.He} is sound again.", 16, Skin.InkSoft));
			return column;
		}
		var fits = S.ThisWeek.Where(r => E.WhyNotEnter(horse, r) == null).OrderByDescending(r => Advice.Margin(horse, r) - Unsuited(horse, r)).Take(3).ToList();
		foreach (var spot in fits)
		{
			var fit = Advice.FitFor(horse, spot, E.Look(horse, racing: true));
			var button = Buttons.Quiet("", () => Frame.OpenRace(spot.Id, horse.Id), hint: "See it in the condition book");
			var line = Lay.Row(6, Say.Bold($"R{spot.Number}", 16, Skin.Burgundy).Sized(26), Say.Data($"{Conditions.Short(spot)}, {Words.Trip(spot)}, {Words.Money(spot.Purse)}", 16).Wide(), Say.Bold(Advice.Word(fit), 16, Words.FitColor(fit)));
			line.MouseFilter = MouseFilterEnum.Ignore;
			foreach (var part in line.GetChildren().OfType<Control>())
				part.MouseFilter = MouseFilterEnum.Ignore;
			button.CustomMinimumSize = new Vector2(0, 27);
			button.AddChild(line.Cover());
			button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			column.AddChild(button);
		}
		if (fits.Count == 0)
			column.AddChild(Say.Para(horse.Age <= 2 && S.Week < BookWriter.BabyRaces ? $"Two-year-olds start racing in week {BookWriter.BabyRaces}. Until then {horse.He} can learn the trade in the mornings."
				: S.ThisWeek.Any() ? $"Nothing in this week's book for {horse.Him}." : "No racing this week.", 16, Skin.InkSoft));
		return column;
	}

	/// <summary>Points to take off a race for a trip the horse does not want, when suggesting it.</summary>
	private static double Unsuited(Horse horse, RaceCard race)
	{
		var (low, high) = Advice.Trips(horse);
		return Math.Max(0, Math.Max(low - race.Furlongs, race.Furlongs - high)) * 1.5;
	}

	private void Scratch(Horse horse)
	{
		E.Scratch(horse.Id);
		Frame.Do(null, "page");
	}

	/// <summary>What sort of horse it is, as far as anyone can say.</summary>
	private static Control About(Horse horse)
	{
		var known = horse.Known;
		var column = Lay.Column(4, Say.Head("What the barn thinks"),
			Fact("target", $"Best at {Advice.TripWords(horse)}. {(Form.Style(horse) is { } style ? StyleWords(style) : "Has not shown a style yet.")}"),
			Fact("heart", known.KnowsTemper ? Effects.Speak(horse, Advice.TemperText(horse.Temperament)) : "Too early to say what sort of character this is."));
		foreach (var id in horse.Quirks.Where(known.KnowsQuirk))
			column.AddChild(Fact(Game.Content.Quirk(id).Good switch { > 0 => "star", < 0 => "eye", _ => "leaf" }, Words.Habit(horse, Game.Content.Quirk(id))));
		if (known.Remarks.Count > 0)
			column.AddChild(Say.Quote($"\"{known.Remarks[^1].Text}\"  {known.Remarks[^1].Who}, week {known.Remarks[^1].Week}", 16));
		return column;
	}

	private static string StyleWords(RunStyle style) => style switch
	{
		RunStyle.FrontRunner => "Likes to be in front.", RunStyle.Stalker => "Sits just behind the leaders.", RunStyle.MidPack => "Runs in the middle of the field.", _ => "Comes from behind.",
	};

	private Control GoButton()
	{
		if (S.Event is { Choice: < 0 })
		{
			var letter = Buttons.Primary($"Answer: {E.EventNow.Title}", () => Frame.Put(EventLetter.Open(Frame)), "letter", "Something needs your attention first.");
			letter.AddThemeFontSizeOverride("font_size", 22);
			return letter.Place(0, 1, 1, 1, 0, -64, 0, 0);
		}
		var mine = S.MyHorses.Count(h => S.EnteredIn(h.Id) != null);
		var text = mine == 0 ? "End the week" : $"Go racing with {Words.Count(mine, "runner")}";
		var button = Buttons.Primary(text, GoRacing, "flag", "Entries close, the week's routines are done, and Saturday comes.", "call_to_post");
		button.AddThemeFontSizeOverride("font_size", 26);
		return button.Place(0, 1, 1, 1, 0, -64, 0, 0);
	}

	private void GoRacing()
	{
		var left = S.Hand.Count(c => E.WhyNot(c) == null);
		var idle = S.MyHorses.Count(h => S.EnteredIn(h.Id) == null && !h.Off && S.ThisWeek.Any(r => E.WhyNotEnter(h, r) == null && Advice.FitFor(h, r, E.Look(h, racing: true)) >= Fit.FitsWell));
		var mine = S.MyHorses.Any(h => S.EnteredIn(h.Id) != null);
		if (left == 0 && (mine || idle == 0))
		{
			Leave();
			return;
		}
		var text = left > 0 ? $"You can still play {Words.Count(left, "card")} this week." : "";
		if (!mine && idle > 0)
			text += $"{(text == "" ? "" : " ")}Nobody is entered, and {Words.Count(idle, "horse fits", "horses fit")} a race in the book.";
		Frame.Put(Ask.Open("Close the entries?", text, "Go on to Saturday", Leave, "Not yet"));
	}

	/// <summary>To the track. Whoever the vet keeps at home on Saturday morning is named, or it would just be missing from the card.</summary>
	private void Leave()
	{
		var known = S.News.ToHashSet();
		var frame = Frame;
		if (!frame.Do(E.GoRacing()))
			return;
		foreach (var news in S.News.Where(n => n.Kind == "vet" && !known.Contains(n)))
			frame.Tell(news.Text);
	}

	public override void _UnhandledKeyInput(InputEvent input)
	{
		if (input is not InputEventKey { Pressed: true, Echo: false } key)
			return;
		var number = (int)(key.Keycode - Key.Key1);
		if (number >= 0 && number < S.Hand.Count)
			Take(S.Hand[number]);
		else if (_card != null && key.Keycode == Key.Escape)
			Take(_card);
		else if (key.Keycode is Key.Left or Key.Right && _row.Count > 0)
		{
			var at = _row.FindIndex(t => t.Horse.Id == _looking);
			_looking = _row[Mathf.PosMod(at + (key.Keycode == Key.Right ? 1 : -1), _row.Count)].Horse.Id;
			Mark();
			Stall();
		}
		else if (key.Keycode is Key.Enter or Key.KpEnter && _card != null)
		{
			if (E.Def(_card).Target is CardTarget.Horse)
				Click(Looking);
			else
				PlayCard();
		}
		else
			return;
		GetViewport().SetInputAsHandled();
	}
}

/// <summary>Room for one card of the hand: the card rises out of it when the pointer comes.</summary>
public partial class HandSlot : Control
{
	public CardView View;
	public bool Up;
	private float _showing;

	public override void _Ready()
	{
		CustomMinimumSize = new Vector2(CardView.Face.X, 246);
		MouseFilter = MouseFilterEnum.Ignore;
		_showing = View.Showing;
		View.Position = Rest;
		View.PivotOffset = new Vector2(CardView.Face.X / 2, CardView.Face.Y);
		AddChild(View);
		View.MouseEntered += () => Rise(true);
		View.MouseExited += () => Rise(false);
	}

	private Vector2 Rest => new(0, Up ? -22 : 3);

	private void Rise(bool up)
	{
		ZIndex = up ? 5 : 0;
		View.Showing = up ? CardView.Face.X : _showing;
		var tween = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
		tween.TweenProperty(View, "position", up ? new Vector2(0, -34) : Rest, 0.12f);
		tween.TweenProperty(View, "scale", up ? new Vector2(1.13f, 1.13f) : Vector2.One, 0.12f);
	}
}

/// <summary>One horse in the row: picture, name, condition, and where it runs. Cards are dropped here.</summary>
public partial class HorseTile : Control
{
	/// <summary>The least room for a tile with everything on it.</summary>
	public const int Full = 126;

	public Horse Horse;
	public BarnPage Page;

	/// <summary>In a full barn: a smaller picture, with the word for its condition under it.</summary>
	public bool Tight;
	private PanelContainer _panel;
	private Meter[] _meters;
	private Card _card;
	private bool _looked, _chosen, _inside;

	private static SeasonEngine E => Game.Engine;

	public override void _Ready()
	{
		this.Wide();
		CustomMinimumSize = new Vector2(Tight ? 52 : 104, 0);
		Resized += () => _panel.Size = Size;
		MouseDefaultCursorShape = CursorShape.PointingHand;
		var look = E.Look(Horse);
		var marks = Condition.Ready;
		_meters = [Meter.Slim(Skin.Fitness, Horse.Fitness, look.Fitness, marks.Fitness), Meter.Slim(Skin.Freshness, Horse.Freshness, look.Freshness, marks.Freshness), Meter.Slim(Skin.Edge, Horse.Edge, look.Edge, marks.Edge)];
		var entry = Game.S.EnteredIn(Horse.Id);
		var (word, ink) = Words.State(Horse);
		var routine = Icons.Icon(Words.RoutineIcon(Horse.Off || Horse.Watch ? Routine.Rest : Horse.Routine), 15, Skin.InkSoft);
		var feel = Say.Bold(word, Tight ? 15 : 16, ink);
		BoxContainer signs = Tight ? Lay.Column(1) : Lay.Row(4);
		if (entry != null)
			signs.AddChild(Lay.Panel(Skin.Box(Skin.Burgundy, 3, null, 0, 0), Lay.Pad(Say.Bold(Tight ? $"R{entry.Number}" : $"Race {entry.Number}", 14, Skin.Paper), Tight ? 3 : 5, -2, Tight ? 3 : 5, -1)));
		foreach (var _ in E.CardsOn(Horse.Id))
			signs.AddChild(Icons.Icon("cards", 14, Skin.Brass.Darkened(0.15f)));
		var name = Say.Bold(Horse.Name, Tight ? 15 : 17);
		(name.ClipText, name.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
		(feel.AutowrapMode, feel.CustomMinimumSize) = (TextServer.AutowrapMode.WordSmart, new Vector2(40, 0));
		feel.AddThemeConstantOverride("line_spacing", -5);
		var high = Tight ? 44 : 62;
		var picture = HorsePicture.Of(Horse, Tight ? 44 : 74, high);
		var side = (Tight ? Lay.Column(2, routine, signs) : Lay.Column(1, Lay.Row(5, routine, signs), feel)).Wide();
		side.Alignment = BoxContainer.AlignmentMode.Center;
		var column = Lay.Column(Tight ? 2 : 3, name, Lay.Row(Tight ? 5 : 8, picture, side));
		if (Tight)
			column.AddChild(feel);
		foreach (var meter in _meters)
			column.AddChild(meter);
		Resized += () => Say.Fit(name, Size.X - 14, Tight ? 15 : 17, 12);
		Resized += () => picture.CustomMinimumSize = new Vector2(Mathf.Clamp(Size.X * (Tight ? 0.5f : 0.42f), 34, 88), high);
		_panel = Lay.Panel(Skin.Box(Skin.Paper, 6, Skin.PaperEdge, 1, 7, 6), column);
		Ignore(_panel);
		AddChild(_panel);
		MouseEntered += () => Hover(true);
		MouseExited += () => Hover(false);
	}

	/// <summary>The tile itself takes the mouse, not its parts.</summary>
	private static void Ignore(Control control)
	{
		control.MouseFilter = MouseFilterEnum.Ignore;
		foreach (var child in control.GetChildren().OfType<Control>())
			Ignore(child);
	}

	public void Mark(bool looked, Card card, bool chosen)
	{
		(_looked, _card, _chosen) = (looked, card, chosen);
		var barred = card != null && E.Def(card).Target is not CardTarget.Barn && E.WhyNot(card, Horse) != null;
		var edge = chosen ? Skin.Burgundy : card != null && !barred ? Skin.Brass : looked ? Skin.Brass : Skin.PaperEdge;
		_panel.AddThemeStyleboxOverride("panel", Skin.Box(looked ? Skin.Paper.Lightened(0.25f) : Skin.Paper, 6, edge, chosen || looked || card != null && !barred ? 3 : 1, 7, 6));
		Modulate = barred ? new Color(0.62f, 0.60f, 0.58f) : Colors.White;
		TooltipText = barred ? E.WhyNot(card, Horse) : "";
		Preview();
	}

	private void Hover(bool inside)
	{
		_inside = inside;
		Preview();
		Page.Over(inside ? Horse.Id : 0);
	}

	/// <summary>With a card in hand, the bars show what it would do here.</summary>
	private void Preview()
	{
		var all = _card != null && E.Def(_card).Target == CardTarget.All;
		var card = _card != null && (_inside || _chosen || all) && E.WhyNot(_card, Horse) == null ? _card : null;
		var look = E.Look(Horse, null, card);
		_meters[0].Set(Horse.Fitness, look.Fitness);
		_meters[1].Set(Horse.Freshness, look.Freshness);
		_meters[2].Set(Horse.Edge, look.Edge);
	}

	public override void _GuiInput(InputEvent input)
	{
		if (input is not InputEventMouseButton { Pressed: true } click)
			return;
		AcceptEvent();
		if (click.ButtonIndex == MouseButton.Left && click.DoubleClick && _card == null)
			Page.Frame.OpenHorse(Horse.Id);
		else if (click.ButtonIndex == MouseButton.Left)
			Page.Click(Horse);
		else if (click.ButtonIndex == MouseButton.Right)
			Page.Frame.OpenHorse(Horse.Id);
	}

	public override bool _CanDropData(Vector2 at, Variant data) => data.VariantType == Variant.Type.Int && Game.S.Hand.Find(c => c.Id == data.AsInt32()) is { } card && E.WhyNot(card, Horse) == null;

	public override void _DropData(Vector2 at, Variant data) => Page.DropOn(data.AsInt32(), Horse);
}
