using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Mornings;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>Setting up a season: which barn, how strong the company, your name and your colours.</summary>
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

	private BarnDef _barn = Game.Content.Barns[0];
	private int _class = Math.Clamp(SaveFiles.BestClass() + 1, 1, 5);
	private string _stable = "", _trainer = "", _seed = "";
	private Silks _silks;
	private int _slot = Enumerable.Range(1, SaveFiles.Slots).FirstOrDefault(s => !SaveFiles.Exists(s), 0);
	private Control _page, _sheets;

	public override void _Ready()
	{
		this.Cover();
		AddChild(Sheet.Desk());
		AddChild(_page = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild(_sheets = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		_silks = Copy(_barn.Silks);
		Build();
	}

	public override void _UnhandledKeyInput(InputEvent input)
	{
		if (input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape } || _sheets.GetChildCount() > 0)
			return;
		Main.Go(new TitleScreen());
		GetViewport().SetInputAsHandled();
	}

	private void Build()
	{
		_page.Clear();
		// At the largest text size three barns side by side need everything a little tighter.
		var narrow = Lay.Narrow(this);
		var share = narrow ? 0.67f : 0.64f;
		var barns = Lay.Grid(3, narrow ? 8 : 12, narrow ? 8 : 12);
		foreach (var barn in Game.Content.Barns)
			barns.AddChild(Barn(barn));
		var left = Lay.Column(12, Lay.Row(8, Say.Title("Choose a barn", 30), Lay.Push(), Buttons.Quiet("Back", () => Main.Go(new TitleScreen()), "left")), Sheet.Rule(), Lay.Scroll(Lay.Pad(Lay.Column(12, barns, Sheet.Hair(), Own(_barn)), 0, 0, 8, 0)).Tall());
		_page.AddChild(Sheet.Of(left, narrow ? 16 : 24).Place(0, 0, share, 1, 18, 18, -8, -18));
		_page.AddChild(Sheet.Of(Entry(), narrow ? 16 : 24, ruled: true).Place(share, 0, 1, 1, 8, 18, -18, -18));
	}

	private Control Barn(BarnDef barn)
	{
		var horses = barn.Horses.GroupBy(h => h.Age).OrderBy(g => g.Key).Select(g => $"{g.Count()} aged {g.Key}");
		var text = Lay.Column(5,
			Lay.Row(10, Badge.Of(barn.Silks, 46), Lay.Column(-2, Say.Title(barn.Name, Lay.Narrow(this) ? 18 : 21), Say.Data($"{Words.Money(barn.Money)}, {Words.Count(barn.Stalls, "stall")}", 16, Skin.InkSoft)).Wide()),
			Say.Quote(barn.About, 16), Say.Para($"{Words.Count(barn.Horses.Count, "horse")}: {string.Join(", ", horses)}", 16, Skin.InkSoft, Skin.Data), Say.Para(barn.Plan, 16).Tall(), Lay.Row(6, Icons.Icon("star", 16, Skin.Brass).Top(), Say.Para(barn.PerkText, 16)));
		return Pick.Row(Lay.Pad(text, 4), barn == _barn, () =>
		{
			var plain = Same(_silks, _barn.Silks);
			_barn = barn;
			if (plain)
				_silks = Copy(barn.Silks);
			Build();
		}).Sized(236, 236).Wide();
	}

	/// <summary>The cards this barn starts with that not every barn has.</summary>
	private Control Own(BarnDef barn)
	{
		var common = Game.Content.Barns.Select(b => b.Deck.Distinct()).Aggregate((a, b) => a.Intersect(b)).ToHashSet();
		var cards = Lay.Flow(14);
		foreach (var pile in barn.Deck.Where(c => !common.Contains(c)).GroupBy(c => c))
			cards.AddChild(Lay.Row(2, CardView.Of(Game.Content.Card(pile.Key), null, Lay.Narrow(this) ? 0.72f : 0.88f), Say.Bold(pile.Count() > 1 ? $"× {pile.Count()}" : "", 17, Skin.InkSoft)));
		var text = Lay.Column(4, Say.Head("The training deck"), Say.Para($"{Words.Count(barn.Deck.Length, "card")}. Beside the gallops, breezes and care that every barn starts with, {barn.Name} brings these.", 16)).Sized(210);
		return Lay.Row(18, text, cards.Wide());
	}

	private Control Entry()
	{
		var stable = Field(_stable, _barn.Name, 26, text => _stable = text);
		var trainer = Field(_trainer, "Your name", 24, text => _trainer = text);
		var seed = Field(_seed, "Leave empty for a new one", 12, text => _seed = text);
		var classes = Buttons.Choices([.. Enumerable.Range(1, 5).Select(c => (c.ToString(), Classes[c - 1]))], _class - 1, i =>
		{
			_class = i + 1;
			Build();
		});
		foreach (var button in classes.GetChildren().OfType<Button>())
			button.Wide();
		var form = Lay.Column(8, Say.Title("Your entry", 28), Sheet.Rule(),
			Line("Stable", stable), Line("Trainer", trainer), Line("Class", Lay.Column(2, classes, Say.Para(Classes[_class - 1], 15, Skin.InkSoft)).Wide()), Line("Season number", seed).Hint("The same number brings the same horses, races and weather. Good for comparing notes with a friend."),
			Sheet.Hair(), Say.Head("Your colours"), Colours());
		var slot = _slot > 0 ? $"Saved as season {_slot} of {SaveFiles.Slots}" : "All three places are taken: the oldest season will be replaced";
		var start = Buttons.Primary("Open the barn", Start, "stall", sound: "call_to_post");
		start.AddThemeFontSizeOverride("font_size", 26);
		start.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		return Lay.Pad(Lay.Column(8, Lay.Scroll(Lay.Pad(form, 0, 0, 8, 0)).Tall(), Say.Data(slot, 15, _slot > 0 ? Skin.InkSoft : Skin.Burgundy, HorizontalAlignment.Center), start), 6);
	}

	private static Control Line(string name, Control field) => Lay.Row(10, Say.Bold(name, 17, Skin.InkSoft).Sized(104).Top(), field.Wide());

	private static LineEdit Field(string text, string hint, int most, Action<string> changed)
	{
		var field = new LineEdit { Text = text, PlaceholderText = hint, MaxLength = most };
		field.TextChanged += value => changed(value);
		return field;
	}

	// ---- Silks ----

	private Control Colours()
	{
		var badge = Badge.Of(_silks, 150);
		void Wear() => badge.Wear(_silks);
		var rows = Lay.Column(5);
		void Pattern<T>(string name, Func<T> get, Action<T> set) where T : struct, Enum
		{
			var values = Enum.GetValues<T>();
			var label = Say.Data("", 16, null, HorizontalAlignment.Center).Wide();
			void Step(int by)
			{
				set(values[Mathf.PosMod(Array.IndexOf(values, get()) + by, values.Length)]);
				Show();
			}
			void Show()
			{
				label.Text = Spaced(get().ToString());
				Wear();
			}
			Show();
			rows.AddChild(Lay.Row(4, Say.Data(name, 16, Skin.InkSoft).Sized(52), Buttons.Quiet("", () => Step(-1), "left"), label, Buttons.Quiet("", () => Step(1), "right")));
		}
		void Dye(string name, Func<string> get, Action<string> set)
		{
			var row = Lay.Flow(3);
			foreach (var color in Dyes)
			{
				var pot = new Button { CustomMinimumSize = new Vector2(21, 21), TooltipText = name, MouseDefaultCursorShape = CursorShape.PointingHand };
				foreach (var state in new[] { "normal", "hover", "pressed", "focus" })
					pot.AddThemeStyleboxOverride(state, Skin.Box(Color.FromHtml(color), 10, state == "hover" ? Skin.Brass : Skin.InkSoft, state == "hover" ? 2 : 1));
				pot.Pressed += () =>
				{
					Sound.Play("click");
					set(color);
					Wear();
				};
				row.AddChild(pot);
			}
			rows.AddChild(Lay.Row(4, Say.Data(name, 16, Skin.InkSoft).Sized(52).Top(), row.Wide()));
		}
		Pattern("Jacket", () => _silks.Pattern, p => _silks.Pattern = p);
		Dye("Main", () => _silks.Main, c => (_silks.Main, _silks.SleeveMain) = (c, c));
		Dye("Second", () => _silks.Second, c => (_silks.Second, _silks.SleeveSecond) = (c, c));
		Pattern("Sleeves", () => _silks.Sleeves, p => _silks.Sleeves = p);
		Pattern("Cap", () => _silks.Cap, p => _silks.Cap = p);
		Dye("Cap colour", () => _silks.CapMain, c => _silks.CapMain = c);
		Dye("Trim", () => _silks.CapSecond, c => _silks.CapSecond = c);
		return Lay.Row(12, badge.Top(), rows.Wide());
	}

	private static string Spaced(string name) => string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? $" {char.ToLowerInvariant(c)}" : c.ToString()));

	private static Silks Copy(Silks s) => new() { Pattern = s.Pattern, Main = s.Main, Second = s.Second, Sleeves = s.Sleeves, SleeveMain = s.SleeveMain, SleeveSecond = s.SleeveSecond, Cap = s.Cap, CapMain = s.CapMain, CapSecond = s.CapSecond };

	private static bool Same(Silks a, Silks b) => a.Pattern == b.Pattern && a.Main == b.Main && a.Second == b.Second && a.Sleeves == b.Sleeves && a.Cap == b.Cap && a.CapMain == b.CapMain;

	private void Start()
	{
		var seed = _seed.Trim() == "" ? GD.Randi() % 1_000_000 + 1 : ulong.TryParse(_seed.Trim(), out var number) ? number : (ulong)_seed.Trim().Aggregate(7L, (sum, c) => sum * 31 % 1_000_000_007 + c);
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
}
