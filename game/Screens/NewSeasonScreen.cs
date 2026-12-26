using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Barn;
using HorseGame.Core;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Figures;
using HorseGame.Mornings;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// Setting up a season: which barn, how strong the company, your name and your colours. Behind the papers is the yard itself,
/// as it will be on the first morning: painted in the colours, with the horses the season's number brings, and a rider who has
/// the jacket on.
/// </summary>
public partial class NewSeasonScreen : Control
{
	private static readonly string[] Dyes =
		["#F7F4EC", "#1C1C1E", "#C2272D", "#6E1F2B", "#E8772B", "#F6D743", "#B8893B", "#1F3D2B", "#1E7A3C", "#A9CF46", "#3FB6B4", "#1F4E9E", "#24375A", "#5B2F82", "#EE9DB6", "#8E9196"];

	private static readonly string[] Classes =
	[
		"The local circuit as you remember it.",
		"Better horses in the good barns, and stalls are harder to come by.",
		"Every rival has improved, and more of them claim. A plan is needed.",
		"The big outfits send an extra star each.",
		"The best company there is.",
	];

	/// <summary>Widths of the papers at the two sides.</summary>
	private int Left => Lay.Narrow(this) ? 392 : 456;
	private int Right => Lay.Narrow(this) ? 372 : 408;

	private const int Edge = 16;

	private BarnDef _barn = Game.Content.Barns[0];
	private int _class = Math.Clamp(SaveFiles.BestClass() + 1, 1, 5);
	private string _stable = "", _trainer = "", _seed = "";
	private Silks _silks;
	private int _slot = Enumerable.Range(1, SaveFiles.Slots).FirstOrDefault(s => !SaveFiles.Exists(s), 0);

	/// <summary>The number of the season for whoever does not write one down.</summary>
	private readonly ulong _drawn = GD.Randi() % 1_000_000 + 1;

	private Fitting _yard;
	private Control _was, _barns, _form, _hand, _large, _sheets;
	private Label _signed;
	private bool _held;

	/// <summary>Counts what was written as the number of the season. The horses come when nothing more is added to it.</summary>
	private int _wrote;

	public override void _Ready()
	{
		this.Cover();
		Sound.Ambience("barn");
		Sound.Music("title");
		_silks = Copy(_barn.Silks);
		AddChild(_yard = Fitting.Of(Plan, Lodgers, Rider()));
		AddChild(_was = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild(_hand = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild(_barns = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild(_form = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild(_large = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild(_sheets = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		Resized += Arrange;
		Arrange();
	}

	private void Arrange()
	{
		_yard.Frame(new Rect2(Edge + Left, 0, Size.X - Left - Right - 2 * Edge, Size.Y), Size);
		Build();
	}

	public override void _UnhandledKeyInput(InputEvent input)
	{
		if (input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } || _sheets.GetChildCount() > 0)
			return;
		Main.Go(new TitleScreen());
		GetViewport().SetInputAsHandled();
	}

	/// <summary>The rider can be turned round by hand.</summary>
	public override void _GuiInput(InputEvent input)
	{
		if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } press)
			_held = press.Pressed && _yard.Rider.Grow(20).HasPoint(press.Position);
		else if (input is InputEventMouseMotion move)
		{
			MouseDefaultCursorShape = _yard.Rider.Grow(20).HasPoint(move.Position) ? CursorShape.Drag : CursorShape.Arrow;
			if (_held)
				_yard.Turn(move.Relative.X * 0.012f);
		}
	}

	public override string _GetTooltip(Vector2 at) => _yard.Rider.Grow(20).HasPoint(at) ? "Drag to turn the rider round" : "";

	// ---- What it will be ----

	private string Called => _stable.Trim() != "" ? _stable.Trim() : _barn.Name;

	private ulong Seed => _seed.Trim() == "" ? _drawn : ulong.TryParse(_seed.Trim(), out var number) ? number : (ulong)_seed.Trim().Aggregate(7L, (sum, c) => sum * 31 % 1_000_000_007 + c);

	private YardPlan Plan => YardPlan.First(Called, _silks, _barn.Stalls, Seed);

	private List<Lodger> Lodgers => [.. SeasonEngine.HorsesOf(Game.Content, _barn.Id, Seed).Select(h => new Lodger(h.Id, h.Name, h.Look, false))];

	/// <summary>One of the riders of the circuit has a minute.</summary>
	private Outfit Rider()
	{
		var face = Faces.Of(Rng.Stream(_drawn, "who tries the colours on").Pick(Game.Content.Jockeys).Name);
		return face with { Height = 0.92f, Silks = _silks, Hat = Hat.Jockey, Cut = face.Woman ? HairCut.Bun : HairCut.Short, Legs = "#ece6da", Boots = true, Shoes = "#1b1310" };
	}

	private void Build()
	{
		Barns();
		Hand();
		Form();
	}

	// ---- The barns ----

	private void Barns()
	{
		_barns.Clear();
		// In a low window the pictures are smaller, so that everything about the barn can be read below them.
		var wide = (Left - 40 - 14) / 2f;
		var high = Mathf.Round(Mathf.Min(wide * Picture.Shape, (Size.Y - 462) / 3));
		var pictures = Lay.Grid(2, 14, 12);
		foreach (var barn in Game.Content.Barns)
			pictures.AddChild(new Picture { Barn = barn, Chosen = barn == _barn, Pressed = () => Choose(barn), CustomMinimumSize = new Vector2(wide, high + 25) });
		var ages = _barn.Horses.GroupBy(h => h.Age).OrderBy(g => g.Key).Select(g => $"{g.Count()} aged {g.Key}");
		var text = Lay.Column(4, Say.Quote(_barn.About, 16), Leader.Of("To begin with", Words.Money(_barn.Money)), Leader.Of("Stalls", _barn.Stalls.ToString()), Leader.Of("Horses", string.Join(", ", ages)), Say.Para(_barn.Plan, 16), Lay.Row(6, Icons.Icon("star", 16, Skin.Brass).Top(), Say.Para(_barn.PerkText, 16)));
		var page = Lay.Column(8, Lay.Row(8, Say.Title("Choose your barn", 27), Lay.Push(), Buttons.Quiet("Back", () => Main.Go(new TitleScreen()), "left")), Sheet.Rule(), pictures, Lay.Gap(0, 2), Lay.Scroll(text).Tall(), Size.Y > 860 ? Ornament.Of("tail", 40, new Color(Skin.Ink, 0.55f)) : null);
		_barns.AddChild(Sheet.Of(page, 20).Place(0, 0, 0, 1, Edge, Edge, Edge + Left, -Edge));
	}

	/// <summary>Another barn. Its own colours come with it, unless somebody has mixed some.</summary>
	public void Choose(BarnDef barn)
	{
		if (barn == _barn)
			return;
		var plain = Same(_silks, _barn.Silks);
		_barn = barn;
		if (plain)
			_silks = Copy(barn.Silks);
		Move();
		Build();
	}

	/// <summary>Another barn, or other horses in it. The picture as it was fades away over the new one.</summary>
	private async void Move()
	{
		_was.Clear();
		if (!Settings.CalmMotion && GetViewport().GetTexture().GetImage() is { } image)
			_was.AddChild(new TextureRect { Texture = ImageTexture.CreateFromImage(image), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore }.Cover());
		_yard.Become(Plan, Lodgers);
		if (_was.GetChildCount() == 0)
			return;
		var old = _was.GetChild<TextureRect>(0);
		// The first picture of the new one takes longer. The fading begins after it.
		for (var i = 0; i < 2; i++)
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		if (!IsInstanceValid(old) || !old.IsInsideTree())
			return;
		var fade = old.CreateTween();
		fade.TweenProperty(old, "modulate:a", 0f, 0.35).SetTrans(Tween.TransitionType.Sine);
		fade.TweenCallback(Callable.From(old.QueueFree));
	}

	/// <summary>The cards this barn starts with that not every barn has, held like a hand.</summary>
	private void Hand()
	{
		_hand.Clear();
		var common = Game.Content.Barns.Select(b => b.Deck.Distinct()).Aggregate((a, b) => a.Intersect(b)).ToHashSet();
		var own = _barn.Deck.Where(c => !common.Contains(c)).GroupBy(c => c).ToList();
		const float scale = 0.66f;
		var (from, to) = (Edge + Left + 16, Size.X - Edge - Right - Size.Y * 0.27f);
		var face = CardView.Face * scale;
		var step = own.Count < 2 ? 0 : Math.Min(face.X + 6, (to - from - face.X) / (own.Count - 1));
		for (var i = 0; i < own.Count; i++)
		{
			var view = CardView.Of(Game.Content.Card(own[i].Key), null, scale);
			view.TooltipText = "";
			(view.Position, view.Size) = (new Vector2(from + i * step, Size.Y - face.Y - 14), face);
			view.MouseEntered += () => LargeCard.Show(_large, new Card { Def = view.Def.Id }, view.GetGlobalRect());
			view.MouseExited += () => _large.Clear();
			_hand.AddChild(view);
			if (own[i].Count() < 2)
				continue;
			var twice = Lay.Panel(Skin.Box(Skin.Burgundy, 11, Skin.BrassLight, 1, 0, 2), Skin.Text($"× {own[i].Count()}", Skin.DataBold, 16, Skin.Paper, HorizontalAlignment.Center));
			(twice.Position, twice.Size, twice.MouseFilter) = (view.Position + new Vector2(8, face.Y * 0.27f), new Vector2(38, 22), MouseFilterEnum.Ignore);
			_hand.AddChild(twice);
		}
		var line = Say.Bold($"The training deck: {Words.Count(_barn.Deck.Length, "card")}. Not every barn starts with these.", 16, Skin.Paper).OverPicture();
		(line.Position, line.Size) = (new Vector2(from, Size.Y - face.Y - 42), new Vector2(to - from, 24));
		_hand.AddChild(line);
		// Who is standing there.
		var name = Plate.Of(_yard.Names[0], 17);
		(name.Size, name.Position) = (name.CustomMinimumSize, _yard.Before - new Vector2(name.CustomMinimumSize.X / 2, 0));
		_hand.AddChild(name);
	}

	// ---- The form ----

	private void Form()
	{
		_form.Clear();
		_signed = null;
		var stable = Field(_stable, _barn.Name, 26, text =>
		{
			_stable = text;
			_yard.Call(_silks, Called);
		});
		var trainer = Field(_trainer, "Your name", 24, text =>
		{
			_trainer = text;
			Sign();
		});
		var seed = Field(_seed, "Leave empty for a new one", 12, async text =>
		{
			_seed = text;
			var wrote = ++_wrote;
			await ToSignal(GetTree().CreateTimer(0.45), SceneTreeTimer.SignalName.Timeout);
			if (wrote != _wrote || !IsInsideTree())
				return;
			Move();
			Hand();
		});
		var classes = Buttons.Choices([.. Enumerable.Range(1, 5).Select(c => (c.ToString(), Classes[c - 1]))], _class - 1, i =>
		{
			_class = i + 1;
			Form();
		});
		foreach (var button in classes.GetChildren().OfType<Button>())
			button.Wide();
		var meet = Game.Content.Meet(1);
		var form = Lay.Column(8, Printed.Masthead("Application for stalls", $"{Game.Content.Track(meet.Track).Name}, {meet.Name}", true, 34),
			Line("Stable", stable), Line("Trainer", trainer), Line("Class", Lay.Column(2, classes, Say.Para(Classes[_class - 1], 15, Skin.InkSoft)).Wide()), Line("Season number", seed).Hint("The same number brings the same horses, races and weather. Good for comparing notes with a friend."),
			Sheet.Hair(), Say.Head("Your colours"), Colours());
		var slot = Say.Data(_slot > 0 ? $"Saved as season {_slot} of {SaveFiles.Slots}" : "All three places are taken: the oldest season is replaced", 15, _slot > 0 ? Skin.InkSoft : Skin.Burgundy, HorizontalAlignment.Center);
		Say.Fit(slot, Right - 44, 15, 12);
		var start = Buttons.Primary("Open the barn", Start, "stall", sound: "call_to_post");
		start.AddThemeFontSizeOverride("font_size", 26);
		start.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		// In a low window there is no room for the signature.
		var page = Lay.Column(8, Lay.Scroll(form).Tall(), Size.Y > 860 ? Foot() : null, slot, start);
		_form.AddChild(Sheet.Of(page, 22, ruled: true).Place(1, 0, 1, 1, -Right - Edge, Edge, -Edge, -Edge));
	}

	/// <summary>Every form is signed at its foot, with the name that was written above.</summary>
	private Control Foot()
	{
		_signed = Say.Pencil("", 36, null, HorizontalAlignment.Center).Cover();
		(_signed.RotationDegrees, _signed.PivotOffset) = (-2, new Vector2(Right / 2 - 22, 22));
		Sign();
		var line = new Control { CustomMinimumSize = new Vector2(0, 44), MouseFilter = MouseFilterEnum.Ignore };
		line.AddChild(_signed);
		return Lay.Column(1, line, Sheet.Hair(), Say.Data("Signed, the trainer", 14, Skin.InkSoft, HorizontalAlignment.Center));
	}

	private void Sign()
	{
		if (_signed == null)
			return;
		_signed.Text = _trainer.Trim();
		Say.Fit(_signed, Right - 70, 36, 18);
	}

	private static Control Line(string name, Control field) => Lay.Row(10, Say.Bold(name, 17, Skin.InkSoft).Sized(104).Top(), field.Wide());

	/// <summary>A line of the form. What somebody writes on it is in their own hand.</summary>
	private static LineEdit Field(string text, string hint, int most, Action<string> changed)
	{
		var field = new LineEdit { Text = text, PlaceholderText = hint, MaxLength = most, CustomMinimumSize = new Vector2(0, 36) };
		void Pen()
		{
			field.AddThemeFontOverride("font", field.Text == "" ? Skin.BodyItalic : Skin.Hand);
			field.AddThemeFontSizeOverride("font_size", field.Text == "" ? 17 : 26);
		}
		Pen();
		field.AddThemeColorOverride("font_color", Skin.Navy);
		foreach (var state in new[] { "normal", "focus" })
		{
			var box = Skin.Box(new Color(Skin.PaperShade, state == "focus" ? 0.45f : 0), 2, state == "focus" ? Skin.Brass : new Color(Skin.InkSoft, 0.7f));
			(box.BorderWidthLeft, box.BorderWidthTop, box.BorderWidthRight, box.BorderWidthBottom) = (0, 0, 0, state == "focus" ? 2 : 1);
			(box.ContentMarginLeft, box.ContentMarginRight, box.ContentMarginTop, box.ContentMarginBottom) = (6, 6, 0, 0);
			field.AddThemeStyleboxOverride(state, box);
		}
		field.TextChanged += value =>
		{
			Pen();
			changed(value);
		};
		return field;
	}

	// ---- Silks ----

	private Control Colours()
	{
		void Wear() => _yard.Wear(_silks, Called);
		var rows = Lay.Column(5);
		void Pattern<T>(string name, Func<T> get, Action<T> set) where T : struct, Enum
		{
			var values = Enum.GetValues<T>();
			var label = Say.Data(Spaced(get().ToString()), 17, null, HorizontalAlignment.Center).Wide();
			void Step(int by)
			{
				set(values[Mathf.PosMod(Array.IndexOf(values, get()) + by, values.Length)]);
				label.Text = Spaced(get().ToString());
				Wear();
			}
			rows.AddChild(Lay.Row(4, Say.Bold(name, 16, Skin.InkSoft).Sized(78), Buttons.Quiet("", () => Step(-1), "left"), label, Buttons.Quiet("", () => Step(1), "right")));
		}
		void Dye(string name, Func<string> get, Action<string> set)
		{
			var pots = new Pots { Taken = get };
			pots.Picked = color =>
			{
				set(color);
				Wear();
			};
			rows.AddChild(Lay.Row(4, Say.Data(name, 16, Skin.InkSoft).Sized(78).Top(), pots.Wide()));
		}
		Pattern("Jacket", () => _silks.Pattern, p => _silks.Pattern = p);
		Dye("Main", () => _silks.Main, c => (_silks.Main, _silks.SleeveMain) = (c, c));
		Dye("Second", () => _silks.Second, c => (_silks.Second, _silks.SleeveSecond) = (c, c));
		Pattern("Sleeves", () => _silks.Sleeves, p => _silks.Sleeves = p);
		Pattern("Cap", () => _silks.Cap, p => _silks.Cap = p);
		Dye("Cap colour", () => _silks.CapMain, c => _silks.CapMain = c);
		Dye("Trim", () => _silks.CapSecond, c => _silks.CapSecond = c);
		return rows;
	}

	private static string Spaced(string name) => string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? $" {char.ToLowerInvariant(c)}" : c.ToString()));

	private static Silks Copy(Silks s) => new() { Pattern = s.Pattern, Main = s.Main, Second = s.Second, Sleeves = s.Sleeves, SleeveMain = s.SleeveMain, SleeveSecond = s.SleeveSecond, Cap = s.Cap, CapMain = s.CapMain, CapSecond = s.CapSecond };

	private static bool Same(Silks a, Silks b) => a.Pattern == b.Pattern && a.Main == b.Main && a.Second == b.Second && a.Sleeves == b.Sleeves && a.Cap == b.Cap && a.CapMain == b.CapMain && a.CapSecond == b.CapSecond;

	private void Start()
	{
		var seed = Seed;
		var slot = _slot > 0 ? _slot : Enumerable.Range(1, SaveFiles.Slots).MinBy(SaveFiles.Modified);
		void Go()
		{
			var options = new SeasonOptions { Seed = seed, Barn = _barn.Id, Class = _class, StableName = _stable.Trim(), TrainerName = _trainer.Trim(), Silks = _silks };
			SeasonEngine made = null;
			Main.Go(() => made = SeasonEngine.Start(Game.Content, options), () =>
			{
				Game.Begin(made, slot);
				BookPage.Forget();
				return new SeasonFrame();
			}, slow: Stage.Open);
		}
		if (_slot > 0)
			Go();
		else
			_sheets.AddChild(Ask.Open("Replace a season?", $"All three places are taken. {SaveFiles.Read(slot)?.Me.Name ?? "The oldest one"} in place {slot} was played longest ago and would be lost.", "Replace it", Go));
	}

	/// <summary>Sixteen pots of dye in two rows. The one that is taken has a ring round it.</summary>
	private sealed partial class Pots : Control
	{
		private const int Row = 8;
		private const float Round = 11, High = 29;

		public Func<string> Taken;
		public Action<string> Picked;
		private int _over = -1;

		public Pots() => CustomMinimumSize = new Vector2(Row * 30, High * 2);

		private Vector2 Spot(int pot) => new((pot % Row + 0.5f) * Size.X / Row, (pot / Row + 0.5f) * High);

		private int At(Vector2 at) => Enumerable.Range(0, Dyes.Length).FirstOrDefault(i => Spot(i).DistanceTo(at) < Round + 3, -1);

		public override void _Notification(int what)
		{
			if (what == NotificationMouseExit)
				Over(-1);
		}

		private void Over(int pot)
		{
			if (pot == _over)
				return;
			_over = pot;
			MouseDefaultCursorShape = pot < 0 ? CursorShape.Arrow : CursorShape.PointingHand;
			QueueRedraw();
		}

		public override void _GuiInput(InputEvent input)
		{
			if (input is InputEventMouseMotion move)
				Over(At(move.Position));
			else if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } press && At(press.Position) is >= 0 and var pot)
			{
				AcceptEvent();
				Sound.Play("click");
				Picked(Dyes[pot]);
				QueueRedraw();
			}
		}

		public override void _Draw()
		{
			for (var i = 0; i < Dyes.Length; i++)
			{
				var (spot, dye) = (Spot(i), new Color(Dyes[i]));
				if (string.Equals(Dyes[i], Taken(), StringComparison.OrdinalIgnoreCase))
					DrawCircle(spot, Round + 3.5f, Skin.Burgundy, false, 2.2f, true);
				else if (i == _over)
					DrawCircle(spot, Round + 2.5f, Skin.Brass, false, 2, true);
				DrawCircle(spot + new Vector2(0, 1.2f), Round, new Color(Skin.Ink, 0.35f), antialiased: true);
				DrawCircle(spot, Round, dye.Darkened(0.28f), antialiased: true);
				DrawCircle(spot, Round - 1.4f, dye, antialiased: true);
				DrawArc(spot, Round - 4, Mathf.Pi * 1.08f, Mathf.Pi * 1.55f, 10, new Color(1, 1, 1, 0.45f), 1.6f, true);
			}
		}
	}

	/// <summary>The print of a barn with its name under it. A click chooses it.</summary>
	private sealed partial class Picture : Control
	{
		/// <summary>Height of a print for its width.</summary>
		public const float Shape = 138 / 220f;

		public BarnDef Barn;
		public bool Chosen;
		public Action Pressed;
		private bool _over;

		public override void _Ready()
		{
			TextureFilter = TextureFilterEnum.LinearWithMipmaps;
			MouseDefaultCursorShape = CursorShape.PointingHand;
			MouseEntered += () => Over(true);
			MouseExited += () => Over(false);
		}

		private void Over(bool over)
		{
			_over = over;
			QueueRedraw();
		}

		public override void _GuiInput(InputEvent input)
		{
			if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
				return;
			AcceptEvent();
			Sound.Play("page");
			Pressed();
		}

		public override void _Draw()
		{
			var wide = Mathf.Min(Size.X, (Size.Y - 25) / Shape);
			var print = new Rect2((Size.X - wide) / 2, 0, wide, wide * Shape);
			if (Chosen || _over)
				DrawStyleBox(Skin.Box(Chosen ? Skin.BrassLight.Lerp(Skin.Paper, 0.45f) : new Color(Skin.BrassLight, 0.30f), 3, Chosen ? Skin.Brass : null, Chosen ? 1 : 0), new Rect2(Vector2.Zero, Size).Grow(4));
			DrawTextureRect(Prints.Of("barns/" + Barn.Id), print, false);
			DrawString(Skin.Title, new Vector2(0, Size.Y - 6), Barn.Name, HorizontalAlignment.Center, Size.X, 17, Chosen ? Skin.Burgundy : Skin.Ink);
		}
	}
}
