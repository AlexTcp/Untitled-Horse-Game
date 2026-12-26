using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Race;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// Before a race: the paddock, and the program in your hand. The runners are led round, your rider wants to hear how you
/// want it done, and from here you go and see the race, or only read the result.
/// </summary>
public sealed partial class PaddockView : Control
{
	/// <summary>Width of the program with the desk's edge beside it, and of the corner the rider stands in.</summary>
	private const float Paper = 614, Corner = 296;

	private RaceDayPage _page;
	private RaceCard _race;
	private Paddock _paddock;
	private Control _orders, _corner;
	private Tags _tags;
	private Speech _speech;

	/// <summary>Your horse in the race whose rider stands here, and what the rider has been told.</summary>
	private Horse _mine;
	private Tactics _told;

	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	public static PaddockView Of(RaceDayPage page, RaceCard race) => new() { _page = page, _race = race };

	public RaceCard Race => _race;

	private List<Horse> Mine => [.. _race.Entries.OrderBy(e => e.Post).Select(e => S.Horse(e.Horse)).Where(h => h.Stable == SeasonState.Mine)];

	public override void _Ready()
	{
		this.Cover();
		AddChild(_paddock = Paddock.Create(RaceShow.Before(E, _race), Rng.Derive(S.Seed, "people"), id => Words.Spirits(S.Horse(id))));
		AddChild(_tags = new Tags { Paddock = _paddock }.Cover());
		foreach (var horse in Mine)
			_tags.Own[horse.Id] = horse.Name;
		AddChild(_orders = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild(_corner = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild(Sheet.Of(Program(), 20).Place(0, 0, 0, 1, 14, 14, Paper, -14));
		AddChild(_speech = new Speech { Paddock = _paddock });
		Resized += Room;
		Room();
		Meet(Mine.FirstOrDefault());
	}

	/// <summary>The picture is composed for what the paper leaves free.</summary>
	private void Room()
	{
		var size = GetViewportRect().Size;
		_paddock.Room((Paper - 14) / size.Y, (size.X - 2 * 186) / size.Y);
	}

	/// <summary>Turns to the rider of one of your horses.</summary>
	private void Meet(Horse horse)
	{
		_mine = horse;
		_paddock.Meet(horse?.Id ?? -1);
		_told = Entry?.Tactics.Copy();
		Refresh();
		if (horse == null)
			return;
		var together = horse.Riders.GetValueOrDefault(Entry.Jockey);
		_speech.Tell(together == 0 ? $"First time on {horse.Him} for me. How do you want it done?" : together < 3 ? $"We know each other a little by now, {horse.He} and I. What is the plan?" : $"I know {horse.Him} inside out. Anything special today?", 7);
	}

	private Entry Entry => _mine == null ? null : _race.Entries.Find(e => e.Horse == _mine.Id);

	/// <summary>The orders have changed: the card shows them, and the rider says what they are going to do.</summary>
	public void Refresh()
	{
		_orders.Clear();
		_corner.Clear();
		// Where everything is shown larger the orders do not fit beside the buttons: they lie above them.
		var narrow = Lay.Narrow(this);
		var corner = Buttonry(narrow);
		corner.GrowVertical = GrowDirection.Begin;
		_corner.AddChild(corner.Place(narrow ? 0 : 1, 1, 1, 1, narrow ? Paper + 14 : -Corner, -14, -14, -14));
		if (_mine != null)
		{
			var card = Sheet.Of(Orders(), 14, radius: 5);
			card.GrowVertical = GrowDirection.Begin;
			var over = narrow ? -22 - corner.GetCombinedMinimumSize().Y : -14;
			_orders.AddChild(card.Place(0, 1, 1, 1, Paper + 14, over, narrow ? -14 : -Corner - 12, over));
			if (Words.Answer(_told, Entry.Tactics, Entry.Jockey) is { } answer)
			{
				_speech.Tell(answer, 4.5);
				_paddock.Nod();
			}
			_told = Entry.Tactics.Copy();
		}
	}

	// ---- The rider ----

	private Control Orders()
	{
		var feel = Condition.Word(_mine) switch
		{
			"Spot on" => "walks round the paddock like the race is already won",
			"Sharp" => "is on the toes and bright in the eye",
			"Fresh" => "is full of beans, perhaps a little too fresh",
			"Tired" or "Dull" => "looks a little flat today",
			"Short of work" => "is carrying a bit of condition still",
			_ => "looks well",
		};
		var head = Lay.Row(9, Cloth.Of(Entry.Post, 24), Say.Bold($"{_mine.Name} {feel}.", 19));
		// Two of yours in one race: each rider is told something else.
		var others = Mine.Where(h => h != _mine).ToList();
		if (others.Count > 0)
			head.AddChild(Lay.Push());
		foreach (var other in others)
			head.AddChild(Buttons.Make($"Talk to {Game.Content.Jockeys[_race.Entries.Find(e => e.Horse == other.Id).Jockey].Name}", () => Meet(other), icon: "cap", hint: $"Rides {other.Name} for you."));
		return Lay.Column(8, head, Sheet.Hair(), new OrdersView { Frame = _page.Frame, Horse = _mine, Race = _race });
	}

	/// <summary>Your rider, and what to do next: one above the other in the corner, or side by side.</summary>
	private Control Buttonry(bool flat)
	{
		BoxContainer column = flat ? Lay.Row(8) : Lay.Column(8);
		if (_mine != null)
		{
			var jockey = Game.Content.Jockeys[Entry.Jockey];
			var about = jockey.Allowance > 0 ? $"Apprentice, claims {jockey.Allowance} pounds" : $"Carries {Entry.Weight} pounds";
			var words = Lay.Column(-1, Say.Bold(jockey.Name, 21, Skin.Paper), Say.Data(about, 15, Skin.BrassLight)).Wide();
			if (flat)
				words.Level();
			else
				words.AddChild(Say.Para(jockey.About, 14, Skin.PaperShade));
			column.AddChild(Lay.Panel(Skin.Box(new Color(Skin.GreenDeep, 0.92f), 4, Skin.Brass, 1, 8, 8), Lay.Row(11, Portrait.Card(jockey.Name, flat ? 40 : 66), words)).Wide(1.3f));
		}
		var watch = Buttons.Primary(_mine != null ? "Riders up" : "Watch the race", () => _page.Run(_race, watch: true), "flag", _mine != null ? "They mount, and you go and find a good place to see it from." : "", "bell_small");
		watch.AddThemeFontSizeOverride("font_size", 25);
		watch.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		var read = Buttons.Make("Only the result", () => _page.Run(_race, watch: false), icon: "ledger");
		read.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		column.AddChild(watch);
		column.AddChild(read);
		return column;
	}

	// ---- The program ----

	private Control Program()
	{
		var track = Game.Content.Track(_race.Track);
		var field = _race.Entries.OrderBy(e => e.Post).ToList();
		var horses = field.Select(e => S.Horse(e.Horse)).ToList();
		var pace = Form.Pace(horses);
		var course = track.Courses.First(c => c.Surface == _race.Surface).Build();
		var top = Lay.Row(10, Lay.Column(-2, Say.Title(track.Name, 24), Say.Data($"Saturday of week {S.Week}. {RaceDayPage.Sky} {Words.Rail(S.Rail)}.", 15, Skin.InkSoft)).Wide());

		var races = Lay.Row(5);
		foreach (var race in RaceDayPage.Today)
			races.AddChild(Number(race));
		var yours = RaceDayPage.Today.SelectMany(r => r.Entries.Where(e => S.Horse(e.Horse).Stable == SeasonState.Mine).Select(e => $"{S.Horse(e.Horse).Name} in the {SeasonEngine.Ordinal(r.Number)}")).ToList();
		races.AddChild(Say.Para(yours.Count == 0 ? "Nothing of yours runs today." : $"Yours: {Words.List(yours)}.", 15, Skin.Burgundy, Skin.Data));

		var picked = Lay.Row(6, Say.Bold("Clocker's selections", 15, Skin.InkSoft));
		foreach (var entry in field.OrderByDescending(e => Form.Public(S.Horse(e.Horse), _race.Furlongs, _race.Surface) ?? 40).Take(3))
			picked.AddChild(Cloth.Of(entry.Post, 21));
		var name = Say.Title(Conditions.Title(_race), 27, _race.Type == RaceType.Stakes ? Skin.Burgundy : Skin.Ink);
		Say.Fit(name, 380, 27, 19);
		var head = Lay.Row(14, Lay.Column(1, Say.Head($"Race {_race.Number}"), name,
			Say.Para($"{Units.DistanceName(_race.Furlongs)}, {Words.Surface(_race.Surface)} ({E.GoingFor(_race).ToString().ToLowerInvariant()}). {Words.Money(_race.Purse)}. {Words.Who(_race)}.", 16, Skin.InkSoft, Skin.Data), picked).Wide(), TrackMap.Of(course, _race.Furlongs, 164));

		var rows = Lay.Column(0);
		foreach (var entry in field)
			rows.AddChild(Runner(entry));
		var heading = Lay.Row(8, Lay.Gap(64), Cell("HORSE", "trainer, rider, pounds", 60).Wide(), Cell("STYLE", "record", 92), Cell("LAST", "figures", 62), Lay.Gap(54));

		var waiting = RaceDayPage.Today.Count(r => RaceDayPage.Mine(r) && !E.Outcomes.ContainsKey(r.Id));
		var home = Buttons.Quiet(waiting > 0 ? "Skip the rest and go home" : "Home to the barn", () => _page.End(waiting), "stall");
		home.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
		return Lay.Column(7, top, races, Sheet.Rule(), head, Sheet.Hair(),
			Lay.Row(8, Say.Bold($"Early pace: {pace.Word}.", 16, Skin.Burgundy).Top(), Say.Para(pace.Text, 15, Skin.InkSoft)), RaceDayPage.PaceMap(field, horses),
			Lay.Column(1, Lay.Pad(heading, 6, 2, 14, 0), Sheet.Hair(Skin.Green), Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall()).Tall(), home);
	}

	private static Control Cell(string over, string under, float width) => Lay.Column(-5, Say.Cell(over, width, 13, Skin.InkSoft, bold: true), Say.Cell(under, width, 13, Skin.InkSoft));

	/// <summary>One race of the day, to turn to its page.</summary>
	private Control Number(RaceCard race)
	{
		var (run, open, mine) = (E.Outcomes.ContainsKey(race.Id), race == _race, RaceDayPage.Mine(race));
		var fill = run ? Skin.PaperShade : mine ? Skin.Burgundy : Skin.Green;
		var size = open ? 42 : 34;
		var panel = Lay.Panel(Skin.Box(fill, 4, open ? Skin.Brass : fill.Darkened(0.25f), open ? 3 : 1), Say.Bold(race.Number.ToString(), open ? 25 : 19, run ? Skin.InkSoft : Skin.Paper, HorizontalAlignment.Center)).Sized(size, size);
		panel.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		panel.Hint($"{Conditions.Title(race)}\n{Words.Trip(race)}, {race.Entries.Count} runners, {Words.Money(race.Purse)}{(run ? "\nHas been run" : "")}");
		if (open)
			return panel;
		panel.MouseDefaultCursorShape = CursorShape.PointingHand;
		panel.GuiInput += input =>
		{
			if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
				return;
			Audio.Sound.Play("page");
			_page.Turn(race);
		};
		return panel;
	}

	private Control Runner(Entry entry)
	{
		var horse = S.Horse(entry.Horse);
		var stable = S.Stables[horse.Stable];
		var mine = horse.Stable == SeasonState.Mine;
		var jockey = Game.Content.Jockeys[entry.Jockey];
		var starts = horse.Career().Starts;
		var name = Say.Cell(horse.Name, 60, 19, mine ? Skin.Burgundy : Skin.Ink, bold: true).Wide();
		var who = Say.Cell($"{stable.Trainer}  ·  {Words.Rider(jockey)}  ·  {entry.Weight - jockey.Allowance}", 60, 15, Skin.InkSoft).Wide();
		var about = Lay.Column(-4, name, who).Wide();
		var remark = mine ? "" : _race.Claims.Exists(c => c.Horse == horse.Id && c.Stable == SeasonState.Mine) ? "Your claim is in for this one." : S.Scouted.ContainsKey(horse.Id) ? $"Marked up: {Words.Likely(horse, _race)}." : "";
		if (remark != "")
			about.AddChild(Say.Data(remark, 15, Skin.GreenMid));
		var row = Lay.Row(8, Cloth.Of(entry.Post, 25), Badge.Of(stable.Silks, 28), about,
			Lay.Column(-4, Say.Cell(Words.Style(horse), 92, 16), Say.Cell(starts == 0 ? "First start" : horse.Career().ToString(), 92, 15, Skin.InkSoft)),
			Lay.Column(-4, Say.Cell(Words.Finishes(horse, 4), 62, 16), Say.Cell(Words.LastFigures(horse), 62, 16, bold: true)), RaceDayPage.Slim(Buttons.Quiet("Form", () => _page.Frame.OpenHorse(horse.Id), hint: Words.Kind(horse))).Sized(54));
		var panel = Lay.Panel(Skin.Box(mine ? Skin.BrassLight.Lerp(Skin.Paper, 0.6f) : new Color(Skin.PaperShade, entry.Post % 2 == 0 ? 0.40f : 0.05f), 3), Lay.Pad(row, 6, 1, 6, 2));
		// Whoever the finger is on is the one over there.
		panel.MouseEntered += () => _tags.Point(horse.Id, horse.Name);
		panel.MouseExited += () => _tags.Point(-1);
		foreach (var part in panel.FindChildren("*", "Control", true, false).OfType<Control>().Where(p => p is not Button))
			part.MouseFilter = MouseFilterEnum.Ignore;
		return panel;
	}

	// ---- The horses in the ring ----

	public override void _GuiInput(InputEvent input)
	{
		if (input is InputEventMouseMotion)
		{
			var id = _paddock.At(GetGlobalMousePosition());
			_tags.Point(id, id < 0 ? "" : S.Horse(id).Name);
			MouseDefaultCursorShape = id < 0 ? CursorShape.Arrow : CursorShape.PointingHand;
		}
		else if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && _paddock.At(GetGlobalMousePosition()) is >= 0 and var clicked)
			_page.Frame.OpenHorse(clicked);
	}

	/// <summary>Names over the horses: yours always, any other while it is pointed at.</summary>
	private sealed partial class Tags : Control
	{
		public Paddock Paddock;
		public readonly Dictionary<int, string> Own = [];
		private int _pointed = -1;
		private string _name = "";

		public Tags() => MouseFilter = MouseFilterEnum.Ignore;

		public void Point(int horse, string name = "") => (_pointed, _name) = (horse, name);

		public override void _Process(double delta) => QueueRedraw();

		public override void _Draw()
		{
			foreach (var (id, name) in Own)
				Tag(id, name, Skin.Burgundy, id == _pointed);
			if (_pointed >= 0 && !Own.ContainsKey(_pointed))
				Tag(_pointed, _name, Skin.Green, true);
		}

		private void Tag(int horse, string name, Color color, bool large)
		{
			if (Paddock.Tag(horse) is not { } over)
				return;
			var at = over - GlobalPosition;
			var size = large ? 19 : 16;
			var wide = Skin.DataBold.GetStringSize(name, fontSize: size).X + 16;
			if (at.X < Paper - 30 || at.X > Size.X + 30)
				return;
			var box = new Rect2(Mathf.Clamp(at.X - wide / 2, Paper + 4, Size.X - wide - 4), at.Y - size - 16, wide, size + 6);
			DrawColoredPolygon([new Vector2(at.X - 5, box.End.Y - 1), new Vector2(at.X + 5, box.End.Y - 1), new Vector2(at.X, box.End.Y + 7)], color);
			DrawStyleBox(Skin.Box(color, 3, large ? Skin.BrassLight : null, 1), box);
			DrawString(Skin.DataBold, box.Position + new Vector2(8, size), name, HorizontalAlignment.Left, -1, size, Skin.Paper);
		}
	}

	/// <summary>What the rider says, beside their head.</summary>
	private sealed partial class Speech : Control
	{
		private const float Widest = 268;
		public Paddock Paddock;
		private Label _text;
		private double _left;

		public Speech()
		{
			MouseFilter = MouseFilterEnum.Ignore;
			AddChild(_text = Say.Quote("", 19, Skin.Ink));
			_text.MouseFilter = MouseFilterEnum.Ignore;
		}

		public void Tell(string text, double seconds)
		{
			var wide = Math.Min(Widest, Skin.BodyItalic.GetStringSize(text, fontSize: 19).X + 4);
			(_text.Text, _text.CustomMinimumSize) = (text, new Vector2(wide, 0));
			(_text.Position, _text.Size) = (new Vector2(16, 10), new Vector2(wide, 0));
			_left = seconds;
			_Process(0);
		}

		public override void _Process(double delta)
		{
			_left -= delta;
			if (_left <= 0 || Paddock.Rider() is not { } head)
			{
				Visible = false;
				return;
			}
			Visible = true;
			Modulate = new Color(1, 1, 1, Settings.CalmMotion ? 1 : (float)Math.Min(1, _left / 0.4));
			_text.Size = _text.GetCombinedMinimumSize();
			Size = _text.Size + new Vector2(32, 20);
			var parent = GetParent<Control>().GlobalPosition;
			// Up beside the cap, so that the horses can be seen under it.
			Position = new Vector2(head.X - parent.X - 74 - Size.X, head.Y - parent.Y - 104 - Size.Y);
			QueueRedraw();
		}

		public override void _Draw()
		{
			var paper = Skin.Paper.Lightened(0.45f);
			DrawStyleBox(Skin.Box(paper, 9, Skin.Brass, 1, 0, 8), new Rect2(Vector2.Zero, Size));
			var foot = Size - new Vector2(34, 1.5f);
			Vector2[] tail = [foot, foot + new Vector2(45, 27), foot + new Vector2(20, 0)];
			DrawColoredPolygon(tail, paper);
			DrawPolyline(tail, Skin.Brass, 1, true);
		}
	}
}
