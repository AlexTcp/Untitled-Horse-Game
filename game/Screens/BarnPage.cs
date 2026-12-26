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
using HorseGame.Mornings;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// The morning: the stable yard with your horses in their doors, this week's hand of cards, and everything known about the
/// horse that has been led out. A card is played by clicking it and then a horse, or by dragging it onto one.
/// </summary>
public partial class BarnPage : Page
{
	/// <summary>The horse looked at, kept while other pages are open.</summary>
	private static int _looking;

	/// <summary>Width of the paper on the right, and how much of the hand shows over the lower edge.</summary>
	private const int Paper = 386, HandHigh = 216;

	/// <summary>How many lines the notebook had when it was last looked at, and in which week.</summary>
	private static (int Week, int Lines) _read;

	private Control _week, _stall, _doors, _hand, _prompt, _book;
	private NoteSlip _slip;
	private MorningView _morning;
	private readonly List<StallBoard> _row = [];
	private Control _empty;

	/// <summary>The card in hand, and the horses chosen for it so far.</summary>
	private Card _card;
	private readonly List<int> _chosen = [];

	/// <summary>Horse the pointer is on: the stall card previews the card on it.</summary>
	private int _over;

	public override bool ShowsBarn => true;

	/// <summary>The part of a screen of this size in which the yard is seen: under the board along the top, left of the paper, above the hand.</summary>
	public static Rect2 Free(Vector2 size) => new(0, 58, size.X - Paper - 12, size.Y - 58 - HandHigh - 2);

	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	public override void _Ready()
	{
		// Words and cards lie on the picture itself. It is a little darker under them.
		AddChild(Shade(true).Place(0, 0, 1, 0, 0, 0, 0, 74));
		AddChild(Shade(false).Place(0, 1, 1, 1, 0, -230, 0, 0));
		_week = new Control { MouseFilter = MouseFilterEnum.Ignore };
		_stall = new Control { MouseFilter = MouseFilterEnum.Ignore };
		AddChild(_week.Place(0, 0, 1, 0, 16, 6, -Paper - 26, 38));
		AddChild(_doors = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild((_morning = new MorningView { Page = this }).Cover());
		AddChild(_slip = new NoteSlip { Visible = false });
		AddChild((_book = new Control { MouseFilter = MouseFilterEnum.Ignore, Visible = false }).Place(0, 0, 0, 1, 14, 44, 344, -HandHigh - 12));
		AddChild(_stall.Place(1, 0, 1, 1, -Paper - 12, 12, -12, -12));
		AddChild((_prompt = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }).Place(0, 1, 1, 1, 186, -HandHigh - 76, -Paper - 24, -HandHigh - 38));
		AddChild((_hand = new Control { MouseFilter = MouseFilterEnum.Pass }).Place(0, 1, 1, 1, 0, -HandHigh, -Paper - 24, 0));
		// In a narrower window the cards lie closer together. Once in a frame is enough.
		Resized += () =>
		{
			if (_laid)
				(_laid, _) = (false, CallDeferred(MethodName.Again));
		};
	}

	/// <summary>The page has been laid out for the size it has.</summary>
	private bool _laid;

	private void Again()
	{
		_laid = true;
		Week();
		Stall();
		Hand();
	}

	/// <summary>From dark at the edge of the page to nothing.</summary>
	public static TextureRect Shade(bool top)
	{
		var (dark, clear) = (new Color(0.04f, 0.08f, 0.05f, top ? 0.62f : 0.70f), new Color(0.04f, 0.08f, 0.05f, 0));
		var gradient = new GradientTexture2D { Gradient = new Gradient { Offsets = [0, 0.45f, 1], Colors = [dark, new Color(dark, dark.A * 0.55f), clear] }, FillFrom = new Vector2(0, top ? 0 : 1), FillTo = new Vector2(0, top ? 1 : 0), Width = 8, Height = 64 };
		return new TextureRect { Texture = gradient, MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
	}

	public override void Refresh()
	{
		if (S.Horse(_looking) is not { Stable: SeasonState.Mine })
			_looking = S.MyHorses.FirstOrDefault()?.Id ?? 0;
		if (_card != null && !S.Hand.Contains(_card))
			Drop();
		Week();
		Doors();
		Stall();
		Hand();
		_laid = true;
	}

	private Horse Looking => S.Horse(_looking);

	// ---- The week ----

	/// <summary>What everybody in the yard knows this morning, in one line along the top.</summary>
	private void Week()
	{
		_week.Clear();
		var runners = S.ThisWeek.Count(r => r.Entries.Any(e => S.Horse(e.Horse).Stable == SeasonState.Mine));
		var line = Lay.Row(18, Sign(Words.WeatherIcon(S.RainChance), Words.Weather(S.RainChance)), Sign("flag", Words.Rail(S.Rail)),
			Sign("horse", runners == 0 ? "Nobody is entered yet" : $"{Words.Count(runners, "race")} with a runner of yours"));
		var lines = Lines;
		var fresh = _read.Week == S.Week ? Math.Max(0, lines - _read.Lines) : lines;
		var latest = S.News.LastOrDefault(n => n.Week >= S.Week - 1);
		if (latest != null && !Lay.Narrow(this))
		{
			var news = Sign("letter", latest.Text).Wide();
			var text = (Label)news.GetChild(1);
			(text.TextOverrunBehavior, text.ClipText) = (TextServer.OverrunBehavior.TrimEllipsis, true);
			text.Wide();
			line.AddChild(news.Hint(latest.Text));
		}
		else
			line.AddChild(Lay.Push());
		line.AddChild(Buttons.Dark(fresh > 0 && !_book.Visible ? $"Notebook ({fresh})" : "Notebook", Leaf, "ledger", "What the clocker, the riders and the paper have to say"));
		_week.AddChild(line.Cover());
		Book();
	}

	/// <summary>A sign and a few words that can be read over a picture.</summary>
	private static HBoxContainer Sign(string icon, string text)
	{
		var sign = Icons.Icon(icon, 20, Skin.BrassLight.Lightened(0.25f));
		var under = Icons.Icon(icon, 20, new Color(Skin.GreenDeep, 0.9f));
		under.ShowBehindParent = true;
		sign.AddChild(under.Place(0, 0, 1, 1, 1, 1.5f, 1, 1.5f));
		return Lay.Row(7, sign, Say.Bold(text, 17, Skin.Paper).OverPicture());
	}

	private static int Lines => S.Log.Count + S.News.Count(n => n.Week >= S.Week - 1);

	/// <summary>Opens the notebook, or shuts it.</summary>
	private void Leaf()
	{
		_book.Visible = !_book.Visible;
		Sound.Play("page", 0.8f);
		Week();
	}

	private void Book()
	{
		_book.Clear();
		if (!_book.Visible)
			return;
		_read = (S.Week, Lines);
		var log = Lay.Column(8);
		foreach (var played in S.Log.AsEnumerable().Reverse())
			log.AddChild(LogEntry(played));
		foreach (var news in S.News.AsEnumerable().Reverse().Where(n => n.Week >= S.Week - 1).Take(12))
			log.AddChild(NewsLine(news));
		if (log.GetChildCount() == 0)
			log.AddChild(Say.Quote("Nothing in it yet this week.", 16));
		var head = Lay.Row(8, Say.Head($"Notebook, week {S.Week}"), Lay.Push(), Buttons.Quiet("", Leaf, "cross", "Shut the notebook"));
		_book.AddChild(Sheet.Of(Lay.Column(8, head, Sheet.Rule(), Lay.Scroll(log).Tall()), 16).Cover());
	}

	private static Control Fact(string icon, string text) => Lay.Row(8, Icons.Icon(icon, 18, Skin.Green).Top(), Say.Para(text, 16));

	public static Control LogEntry(Played played)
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

	/// <summary>A board over every door. The horse in front has the same feeling for the mouse as its own door.</summary>
	private void Doors()
	{
		_doors.Clear();
		_row.Clear();
		_empty = null;
		foreach (var horse in S.MyHorses)
		{
			var board = new StallBoard { Horse = horse, Page = this };
			_row.Add(board);
			_doors.AddChild(board);
		}
		if (_row.Count < S.Stalls)
		{
			_empty = Buttons.Dark("Empty stall", () => Frame.Open("Sales"), "stall", "Buy a horse, or claim one out of a race");
			_empty.AddThemeFontSizeOverride("font_size", 15);
			_doors.AddChild(_empty);
		}
		_doors.AddChild(new InFront { Page = this }.Cover());
		Mark();
		Arrange();
	}

	/// <summary>Hangs the boards where the doors are in the picture.</summary>
	public void Arrange()
	{
		if (Frame.Yard is not { } yard || !yard.IsInsideTree())
			return;
		var origin = _doors.GlobalPosition;
		for (var i = 0; i < _row.Count; i++)
		{
			var door = yard.Door(i);
			_row[i].Hang(new Rect2(door.Position - origin, door.Size), yard.Plate(i) - origin);
		}
		if (_empty == null)
			return;
		var spot = yard.Door(_row.Count);
		_empty.Size = new Vector2(Math.Min(spot.Size.X - 8, 132), 34);
		_empty.Position = yard.Plate(_row.Count) - origin - _empty.Size / 2;
	}

	/// <summary>Shows on every board whether its horse is looked at, chosen, or cannot take the card in hand.</summary>
	private void Mark()
	{
		foreach (var board in _row)
			board.Mark(board.Horse.Id == _looking, _card, _chosen.Contains(board.Horse.Id));
		Frame.Visit(_looking);
	}

	/// <summary>The board of the horse in front.</summary>
	public StallBoard Out => _row.Find(b => b.Horse.Id == _looking);

	/// <summary>The pointer came to a horse, or left it (0).</summary>
	public void Over(int horse)
	{
		if (_over == horse)
			return;
		_over = horse;
		Frame.Yard?.Point(horse);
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
		_dropped = true;
		Click(horse);
	}

	// ---- The hand ----

	private void Hand()
	{
		_hand.Clear();
		// Side by side while there is room, then one over the other.
		var wide = Math.Max(400, Size.X - Paper - 24 - 196);
		var gap = S.Hand.Count < 2 ? 0 : (int)Math.Clamp((wide - S.Hand.Count * CardView.Face.X) / (S.Hand.Count - 1), -130, 8);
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
		_sets = Lay.Column(6, Say.Head("Sets left", Skin.BrassLight, 15), sets.Hint("Your crew takes four sets of horses to the track in a week. Most cards need one."), hire, Lay.Push(),
			Say.Data($"Draw pile {S.Draw.Count}   Discard {S.Discard.Count + S.Spent.Count}", 15, new Color(Skin.PaperShade, 0.8f)).Hint("Five cards come from the draw pile every Monday. When it is empty the discard pile is shuffled into it. A card you have played is out until next week."));
		_hand.AddChild(_sets.Place(0, 0, 0, 1, 16, 40, 184, -12));
		_hand.AddChild(cards.Place(0, 0, 1, 1, 192, 0, 0, 0));
		Prompt();
	}

	/// <summary>How far the hand has sunk out of the way, 0 to 1, and what goes with it.</summary>
	private float _sunk;
	private Control _sets;

	/// <summary>What still shows of the cards then: the upper half of their prints.</summary>
	private const int Peek = 70;

	/// <summary>Where the cards begin at the moment, from the top of the page.</summary>
	public float HandTop => _hand.Position.Y;

	/// <summary>A scene is on.</summary>
	public bool Showing => _morning.On;

	/// <summary>While there is something to see the cards make room. They come back to whoever reaches for them.</summary>
	public override void _Process(double delta)
	{
		var mouse = GetLocalMousePosition();
		var reaching = mouse.X < Size.X - Paper - 12 && mouse.Y > Size.Y - (_sunk > 0.5f ? Peek + 14 : HandHigh + 8);
		var goal = _morning.On && !reaching ? 1 : 0;
		_sunk = Settings.CalmMotion ? goal : Mathf.MoveToward(_sunk, goal, (float)delta / 0.24f);
		var down = Mathf.SmoothStep(0, 1, _sunk);
		_hand.Position = new Vector2(0, Size.Y - HandHigh + down * (HandHigh - Peek));
		_sets.Modulate = new Color(1, 1, 1, 1 - down);
		_morning.Hand = 1 - down;
	}

	/// <summary>Picks up a card, or puts it down again. One for the whole barn asks to be played.</summary>
	private void Take(Card card)
	{
		if (card == null)
			return;
		_morning.Close();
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

	/// <summary>The card was let go over a horse, and not played from the hand.</summary>
	private bool _dropped;

	private void PlayCard()
	{
		var (card, horses) = (_card, _chosen.ToArray());
		var family = E.Def(card).Family;
		var lies = _dropped ? null : _hand.FindChildren("*", nameof(Control), true, false).OfType<CardView>().FirstOrDefault(v => v.Card == card);
		var from = lies == null ? new Rect2((_dropped ? GetGlobalMousePosition() : Size / 2) - CardView.Plate.Size / 2, CardView.Plate.Size) : lies.GetGlobalTransform() * CardView.Plate;
		_dropped = false;
		_before = Looking == null ? null : (_looking, E.Look(Looking));
		if (Frame.Do(E.Play(card.Id, horses), "stamp"))
		{
			// What came of it is on a slip, and in the notebook afterwards. The horse is seen doing it.
			if (Stage.Open)
				_morning.Open(Frame.Stage, card.Def, horses.Length > 0 ? [.. horses] : S.Log[^1].Horses.Count > 0 ? S.Log[^1].Horses : [_looking], from);
			else
				Sound.Play(family switch { CardFamily.Care => "munch", CardFamily.Office => "page", _ => "canter" }, 0.7f);
			_slip.Tell(this, S.Log[^1]);
		}
		else
			Drop();
		_before = null;
	}

	/// <summary>Where the horse in front would have stood on Saturday before the card that is being played: its bars move on from there.</summary>
	private (int Horse, Outlook Then)? _before;

	// ---- Right: the horse you are standing with ----

	private void Stall()
	{
		_stall.Clear();
		var go = GoButton();
		var horse = _card != null && S.Horse(_over) is { } over ? over : Looking;
		if (horse == null)
		{
			_stall.AddChild(Sheet.Of(Lay.Column(10, Say.Title("An empty barn", 24), Say.Para("There is not a horse in the place. Buy one at the sales, or claim one out of a race.")), 20).Place(0, 0, 1, 0));
			_stall.AddChild(go);
			return;
		}
		var card = _card != null && E.WhyNot(_card, horse) == null ? _card : null;
		var look = E.Look(horse, null, card);

		var header = Lay.Column(2, Plate.Of(horse.Name, 21, 300), Say.Data($"{Words.Kind(horse)}  ·  \"{horse.BarnName}\"  ·  {Words.Record(horse)}", 17, Skin.InkSoft, HorizontalAlignment.Center));
		header.GetChild<Control>(1).SizeFlagsHorizontal = SizeFlags.ExpandFill;

		var then = _before?.Horse == horse.Id ? _before?.Then : null;
		var word = Condition.Word(horse);
		var state = horse.Off ? $"{horse.Setback.Name}, {Words.Weeks(horse.Setback.Weeks)} off" : horse.Watch ? "Vet's list: easy days only" : word;
		var condition = Lay.Column(3,
			Lay.Row(8, Say.Head("Condition"), Lay.Push(), Say.Bold(state, 17, horse.Off || horse.Watch ? Skin.Burgundy : Words.ConditionColor(word))).Hint("The number is where Saturday finds it. The mark is what a horse needs to race its best."),
			Meter.Full("Fitness", Skin.Fitness, horse.Fitness, look.Fitness, Condition.Ready.Fitness).From(then?.Fitness).Hint(Term("Fitness")),
			Meter.Full("Freshness", Skin.Freshness, horse.Freshness, look.Freshness, Condition.Ready.Freshness).From(then?.Freshness).Hint($"{Term("Freshness")} {Words.Raced(horse, S.Week)}".Trim()),
			Meter.Full("Edge", Skin.Edge, horse.Edge, look.Edge, Condition.Ready.Edge).From(then?.Edge).Hint(Term("Edge")));
		if (card != null)
			condition.AddChild(Risk(look.Risk));
		else if (Condition.Comeback(horse) < 0.72)
			condition.AddChild(Say.Para($"{Words.Raced(horse, S.Week)} Weeks without a race put that right.", 14, Skin.Burgundy, Skin.Data));

		Routine[] routines = [Routine.Gallops, Routine.Easy, Routine.Rest];
		var routine = Buttons.Choices([.. routines.Select(r => (Words.RoutineName(r), Words.RoutineHint(r)))], Array.IndexOf(routines, horse.Off || horse.Watch ? Routine.Rest : horse.Routine), i => Frame.Do(E.SetRoutine(horse.Id, routines[i])));
		foreach (var button in routine.GetChildren().OfType<Button>())
		{
			button.Wide();
			if (horse.Off || horse.Watch)
				button.Unless(horse.Off ? "Resting until it is sound" : "The vet wants an easy week");
		}

		var body = Lay.Column(8, header, condition, routine.Wide(), Sheet.Hair(), Races(horse), Sheet.Hair(), About(horse));
		var foot = Buttons.Make("Open the horse's page", () => Frame.OpenHorse(horse.Id), "", "horse");
		foot.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		var scroll = Lay.Scroll(body);
		var paper = Sheet.Of(Lay.Column(8, scroll, foot), 16);
		// Only as tall as what is on it: the yard shows under it.
		void Fit() => scroll.CustomMinimumSize = new Vector2(0, Mathf.Min(body.GetCombinedMinimumSize().Y, _stall.Size.Y - 76 - 32 - 8 - foot.GetCombinedMinimumSize().Y));
		body.MinimumSizeChanged += Fit;
		_stall.AddChild(paper.Place(0, 0, 1, 0));
		_stall.AddChild(go);
		Fit();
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
			var rider = Game.Content.Jockeys[entry.Jockey].Name;
			column.AddChild(Lay.Row(9, Portrait.Cameo(rider, 46), Lay.Column(-3, Say.Bold($"Race {race.Number}: {Conditions.Title(race)}", 18), Say.Data($"{Words.Trip(race)}, {Words.Money(race.Purse)}. {rider} rides.", 16, Skin.InkSoft)).Wide()));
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
		if (_morning.On && key.Keycode is Key.Escape or Key.Space or Key.Enter or Key.KpEnter)
		{
			_morning.Close();
			GetViewport().SetInputAsHandled();
			return;
		}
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

/// <summary>Room for one card of the hand. Its foot is below the edge of the screen until the pointer comes: then it rises.</summary>
public partial class HandSlot : Control
{
	public CardView View;
	public bool Up;
	private float _showing;

	public override void _Ready()
	{
		CustomMinimumSize = new Vector2(CardView.Face.X, CardView.Face.Y);
		MouseFilter = MouseFilterEnum.Ignore;
		_showing = View.Showing;
		View.Position = Rest;
		View.PivotOffset = new Vector2(CardView.Face.X / 2, CardView.Face.Y);
		AddChild(View);
		// The one in your hand stays where it is, below the line that says what to do with it.
		if (Up)
			return;
		View.MouseEntered += () => Rise(true);
		View.MouseExited += () => Rise(false);
	}

	private Vector2 Rest => new(0, Up ? -26 : 4);

	private void Rise(bool up)
	{
		ZIndex = up ? 5 : 0;
		View.Showing = up ? CardView.Face.X : _showing;
		var tween = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
		tween.TweenProperty(View, "position", up ? new Vector2(0, -66) : Rest, 0.12f);
		tween.TweenProperty(View, "scale", up ? new Vector2(1.13f, 1.13f) : Vector2.One, 0.12f);
	}
}

/// <summary>
/// One horse's place in the yard: the board over its door with name, condition and where it runs, and the door itself with
/// the horse in it. Cards are dropped here.
/// </summary>
public partial class StallBoard : Control
{
	private const float High = 79;

	public Horse Horse;
	public BarnPage Page;
	private PanelContainer _panel;
	private Control _pinned;
	private Label _name, _word;
	private Control _sign;
	private Meter[] _meters;
	private Card _card;
	private bool _chosen, _inside;

	private static SeasonEngine E => Game.Engine;

	public override void _Ready()
	{
		MouseDefaultCursorShape = CursorShape.PointingHand;
		var look = E.Look(Horse);
		var marks = Condition.Ready;
		_meters = [Meter.Slim(Skin.Fitness, Horse.Fitness, look.Fitness, marks.Fitness), Meter.Slim(Skin.Freshness, Horse.Freshness, look.Freshness, marks.Freshness), Meter.Slim(Skin.Edge, Horse.Edge, look.Edge, marks.Edge)];
		foreach (var meter in _meters)
			meter.CustomMinimumSize = new Vector2(40, 7);
		var (word, ink) = Words.State(Horse);
		_name = Say.Bold(Horse.Name, 17, align: HorizontalAlignment.Center);
		(_name.ClipText, _name.TextOverrunBehavior) = (true, TextServer.OverrunBehavior.TrimEllipsis);
		_sign = Icons.Icon(Words.RoutineIcon(Horse.Off || Horse.Watch ? Routine.Rest : Horse.Routine), 15, Skin.InkSoft);
		var state = Lay.Row(5, _sign, _word = Say.Bold(word, 16, ink));
		state.Alignment = BoxContainer.AlignmentMode.Center;
		var column = Lay.Column(2, _name, state, _meters[0], _meters[1], _meters[2]);
		_panel = Lay.Panel(Skin.Box(Skin.Paper), Lay.Pad(column, 0, -4, 0, 1));
		AddChild(_panel);

		// Where it runs and what has been done with it this week are pinned to the board.
		var pinned = Lay.Row(3);
		foreach (var _ in E.CardsOn(Horse.Id))
			pinned.AddChild(Lay.Panel(Skin.Box(Skin.Paper, 9, Skin.Brass, 1, 0), Lay.Pad(Icons.Icon("cards", 13, Skin.Brass.Darkened(0.2f)), 3)));
		if (Game.S.EnteredIn(Horse.Id) is { } entry)
			pinned.AddChild(Lay.Panel(Skin.Box(Skin.Burgundy, 3, Skin.BrassLight, 1, 0), Lay.Pad(Say.Bold($"Race {entry.Number}", 14, Skin.Paper), 5, -2, 5, -1)));
		AddChild(_pinned = pinned);
		Ignore(_panel);
		Ignore(_pinned);
		MouseEntered += () => Hover(true);
		MouseExited += () => Hover(false);
	}

	/// <summary>The board itself takes the mouse, not its parts.</summary>
	private static void Ignore(Control control)
	{
		control.MouseFilter = MouseFilterEnum.Ignore;
		foreach (var child in control.GetChildren().OfType<Control>())
			Ignore(child);
	}

	/// <summary>Finds its place over a door.</summary>
	/// <param name="door">From the board to the ground.</param>
	/// <param name="plate">The middle of the board.</param>
	public void Hang(Rect2 door, Vector2 plate)
	{
		var wide = Mathf.Min(door.Size.X - 6, 150);
		var top = plate.Y - High / 2 - 6;
		Position = new Vector2(door.Position.X, top);
		Size = new Vector2(door.Size.X, door.End.Y - top);
		_panel.Position = new Vector2((door.Size.X - wide) / 2, 0);
		_panel.Size = new Vector2(wide, High);
		Say.Fit(_name, wide - 12, 17, 12);
		_sign.Visible = wide > 108;
		Say.Fit(_word, wide - (_sign.Visible ? 34 : 12), 16, 12);
		_pinned.ResetSize();
		_pinned.Position = new Vector2(_panel.Position.X + wide - _pinned.GetCombinedMinimumSize().X + 4, -12);
		QueueRedraw();
	}

	public override void _Draw()
	{
		// Two chains from the eave.
		foreach (var x in new[] { _panel.Position.X + 12, _panel.Position.X + _panel.Size.X - 12 })
			DrawLine(new Vector2(x, -9), new Vector2(x, 2), Skin.Brass.Darkened(0.25f), 2, true);
	}

	public void Mark(bool looked, Card card, bool chosen)
	{
		(_card, _chosen) = (card, chosen);
		var barred = card != null && E.Def(card).Target is not CardTarget.Barn && E.WhyNot(card, Horse) != null;
		var lit = chosen || looked || card != null && !barred;
		var box = Skin.Box(looked ? Skin.Paper.Lightened(0.35f) : Skin.Paper, 4, chosen ? Skin.Burgundy : lit ? Skin.Brass : Skin.PaperEdge.Darkened(0.15f), lit ? 3 : 1, 6, 5);
		_panel.AddThemeStyleboxOverride("panel", box);
		Modulate = barred ? new Color(0.62f, 0.60f, 0.58f) : Colors.White;
		TooltipText = barred ? E.WhyNot(card, Horse) : "";
		Preview();
	}

	public void Hover(bool inside)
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

	public override void _GuiInput(InputEvent input) => Take(this, input);

	/// <summary>A click on this horse, wherever it is: on its board, on its door, or on the horse itself.</summary>
	public void Take(Control on, InputEvent input)
	{
		if (input is not InputEventMouseButton { Pressed: true } click)
			return;
		on.AcceptEvent();
		if (click.ButtonIndex == MouseButton.Left && click.DoubleClick && _card == null)
			Page.Frame.OpenHorse(Horse.Id);
		else if (click.ButtonIndex == MouseButton.Left)
			Page.Click(Horse);
		else if (click.ButtonIndex == MouseButton.Right)
			Page.Frame.OpenHorse(Horse.Id);
	}

	public override bool _CanDropData(Vector2 at, Variant data) => Takes(data);

	public bool Takes(Variant data) => data.VariantType == Variant.Type.Int && Game.S.Hand.Find(c => c.Id == data.AsInt32()) is { } card && E.WhyNot(card, Horse) == null;

	public override void _DropData(Vector2 at, Variant data) => Page.DropOn(data.AsInt32(), Horse);
}

/// <summary>The horse that has been led out, for the mouse: its outline in the picture does what its board does.</summary>
public partial class InFront : Control
{
	public BarnPage Page;

	public override void _Ready()
	{
		MouseDefaultCursorShape = CursorShape.PointingHand;
		MouseEntered += () => Page.Out?.Hover(true);
		MouseExited += () => Page.Out?.Hover(false);
	}

	public override bool _HasPoint(Vector2 at) => Page.Out != null && Page.Frame.Yard?.Touches(GlobalPosition + at) == true;

	public override void _GuiInput(InputEvent input) => Page.Out?.Take(this, input);

	public override string _GetTooltip(Vector2 at) => Page.Out?.TooltipText ?? "";

	public override bool _CanDropData(Vector2 at, Variant data) => Page.Out?.Takes(data) == true;

	public override void _DropData(Vector2 at, Variant data) => Page.DropOn(data.AsInt32(), Page.Out.Horse);
}

/// <summary>What came of a card, on a slip of paper that lies on the lawn for a while. A click puts it away.</summary>
public sealed partial class NoteSlip : Control
{
	private const float Wide = 318;
	private BarnPage _page;
	private double _left;
	private bool _seen;

	public void Tell(BarnPage page, Played played)
	{
		_page = page;
		this.Clear();
		var entry = BarnPage.LogEntry(played);
		if (played.Notes.Count == 0 && played.Horses.Count == 1 && Game.S.Horse(played.Horses[0]) is { } horse)
		{
			var look = Game.Engine.Look(horse);
			entry.AddChild(Lay.Row(14, Say.Bold($"Fitness {look.Fitness:0}", 16, Skin.Fitness), Say.Bold($"Freshness {look.Freshness:0}", 16, Skin.Freshness.Darkened(0.15f)), Say.Bold($"Edge {look.Edge:0}", 16, Skin.Edge))
				.Hint("Where this leaves the horse by Saturday, with the routine it has."));
		}
		var sheet = Sheet.Of(entry, 14, fill: Skin.Paper.Lightened(0.25f), shadow: 10);
		sheet.CustomMinimumSize = new Vector2(Wide, 0);
		sheet.MouseFilter = MouseFilterEnum.Ignore;
		AddChild(sheet);
		(MouseFilter, Visible, Modulate, _left) = (MouseFilterEnum.Stop, true, Colors.White, 5 + played.Notes.Sum(n => n.Length) / 16.0);
		sheet.Resized += Settle;
		Settle();
	}

	private void Settle()
	{
		if (GetChildCount() == 0)
			return;
		Size = GetChild<Control>(0).Size;
		Position = Place;
	}

	/// <summary>In the middle of what the horse in front leaves free of the lawn. While a scene is on, in its lower corner.</summary>
	private Vector2 Place
	{
		get
		{
			if (_page.Showing || _page.Frame.Yard is not { } yard)
				return new Vector2(16, _page.HandTop - Size.Y - 16);
			var middle = yard.Lawn.GetCenter() - GetParent<Control>().GlobalPosition;
			return (middle - Size / 2).Clamp(new Vector2(12, 40), new Vector2(Mathf.Max(12, BarnPage.Free(_page.Size).End.X - Size.X - 10), _page.Size.Y - Size.Y - 200));
		}
	}

	public override void _Process(double delta)
	{
		if (!Visible)
			return;
		_left -= delta;
		// It has been read while the scene was on. It stays a little longer, for whoever cut that short.
		if (_seen && !_page.Showing)
			_left = Math.Min(_left, 3);
		_seen = _page.Showing;
		Position = Settings.CalmMotion ? Place : Position.Lerp(Place, 1 - Mathf.Exp(-(float)delta * 13));
		Modulate = new Color(1, 1, 1, Settings.CalmMotion ? 1 : (float)Math.Clamp(_left / 0.5, 0, 1));
		if (_left <= 0)
			Visible = false;
	}

	public override void _GuiInput(InputEvent input)
	{
		if (input is not InputEventMouseButton { Pressed: true })
			return;
		AcceptEvent();
		Visible = false;
	}
}
