using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Mornings;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// The title: daybreak at the track with a horse in your colours, and what can be done from here, listed like the runners of
/// a race. Once there is a season to go on with, the horse is the one that has done most for you in it.
/// </summary>
public partial class TitleScreen : Control
{
	/// <summary>Where the words begin.</summary>
	private const int Edge = 72;

	private Daybreak _dawn;
	private Label _name, _about;
	private VBoxContainer _cover, _card;
	private ColorRect _dark;
	private ShaderMaterial _light, _night;
	private Control _sheets;
	private double _time;

	/// <summary>The picture while it is being built, and how long the words have stood there alone.</summary>
	private IEnumerator<Node> _coming;
	private double _alone;

	public override void _Ready()
	{
		this.Cover();
		Sound.Ambience("barn");
		Sound.Music("title");
		var newest = Enumerable.Range(1, SaveFiles.Slots).Where(SaveFiles.Exists).OrderByDescending(SaveFiles.Modified).FirstOrDefault();
		var state = newest > 0 ? SaveFiles.Read(newest) : null;
		var star = state == null ? null : Star(state);
		AddChild(_dawn = Morning(state, star));
		_coming = _dawn.Build().GetEnumerator();
		AddChild(_dark = new ColorRect { Color = new Color(0.035f, 0.035f, 0.075f), MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild(new ColorRect { Material = _night = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Screens/night.gdshader") }, MouseFilter = MouseFilterEnum.Ignore }.Place(0, 0, 0, 1, 0, 0, 1000, 0));

		_name = Skin.Text("Untitled\nHorse Game", Skin.TitleHeavy, 112, Colors.White);
		_name.AddThemeConstantOverride("shadow_outline_size", 16);
		_name.AddThemeConstantOverride("shadow_offset_x", 0);
		_name.AddThemeConstantOverride("shadow_offset_y", 3);
		_name.AddThemeColorOverride("font_shadow_color", new Color(0.10f, 0.07f, 0.20f, 0.20f));
		_name.Material = _light = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Screens/title.gdshader") };
		_about = Skin.Text("A year at the track: a few horses,\na deck of training cards, and Saturday.", Skin.TitleItalic, 23, Skin.Paper).OverPicture();
		AddChild(_cover = Lay.Column(6, Lay.Row(10, Say.Data("OFFICIAL PROGRAM", 17, Skin.Paper), Lay.Push(), Say.Data("ONE SEASON", 17, Skin.Paper)), new ColorRect { Color = new Color(Skin.Paper, 0.5f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore }, _name, _about));

		AddChild(_card = Lay.Column(0));
		_card.Alignment = BoxContainer.AlignmentMode.End;
		if (state != null)
			Add("Continue", () => Load(newest), Describe(state));
		Add("New season", () => Main.Go(new NewSeasonScreen()));
		if (newest > 0)
			Add("Seasons on the desk", () => Put(Slots()));
		if (SaveFiles.HallOfFame().Count > 0)
			Add("Past seasons", () => Put(PlaqueSheet.Open()));
		Add("How to play", () => Put(HelpSheet.Open()));
		Add("Options", () => Put(OptionsSheet.Open()));
		Add("Quit", () => GetTree().Quit());

		if (star != null)
			AddChild(Lay.Row(0, Lay.Push(), Lay.Column(4, Plate.Of(star.Name, 23, 230), Skin.Text(Did(star), Skin.Data, 17, Skin.Paper, HorizontalAlignment.Center).OverPicture())).Place(1, 1, 1, 1, -500, -92, -34, -24));
		AddChild(_sheets = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		Resized += Arrange;
		Arrange();
	}

	public override void _ExitTree() => Sound.Race(0, 0, "dirt");

	/// <summary>Puts a line on the card. Whoever points at it sees the horse wear its number.</summary>
	private void Add(string text, Action pressed, string more = "")
	{
		var number = _card.GetChildCount() + 1;
		var line = new Entry { Number = number, Text = text, More = more };
		line.Pressed += () =>
		{
			Sound.Play("click");
			pressed();
		};
		line.MouseEntered += () => _dawn.Number = number;
		line.FocusEntered += () => _dawn.Number = number;
		_card.AddChild(line);
	}

	/// <summary>In a low window the words are smaller. The horse has what they leave free.</summary>
	private void Arrange()
	{
		var low = Size.Y < 820;
		var wide = low ? 505 : 640;
		_name.AddThemeFontSizeOverride("font_size", low ? 88 : 112);
		_name.AddThemeConstantOverride("line_spacing", low ? -34 : -44);
		_about.AddThemeFontSizeOverride("font_size", low ? 20 : 23);
		_light.SetShaderParameter("wide", wide);
		_cover.Place(0, 0, 0, 0, Edge, low ? 30 : 56, Edge + wide, 400);
		_card.Place(0, 0, 0, 1, Edge, 330, Edge + 420, low ? -28 : -56);
		foreach (var line in _card.GetChildren().OfType<Entry>())
			line.Fit(low);
		_dawn.Aside = 0.92f * (Edge + wide) / Size.Y;
	}

	public override void _Process(double delta)
	{
		// The first pictures take long. Nothing of the sunrise is lost over them.
		var step = Math.Min(delta, 0.05);
		if (_coming != null)
		{
			// The words are there at once. What is behind them comes when the curtain is up: the first time it takes a second.
			if ((_alone += step) > 0.25 && !_coming.MoveNext())
				_coming = null;
			return;
		}
		_time += step;
		if (_time > _dawn.Lasts)
			_time = 0;
		_dawn.ShowAt(Settings.CalmMotion ? Daybreak.Best : _time);
		// It comes out of the dark, and when nobody has done anything for seven minutes it is night once more and dawns again.
		_dark.Color = new Color(_dark.Color, Settings.CalmMotion ? 0 : Math.Max(1 - Daybreak.Ease(0, 1.3, _time), Daybreak.Ease(_dawn.Lasts - 2.5, _dawn.Lasts - 0.2, _time)));
		_light.SetShaderParameter("risen", _dawn.Risen);
		_night.SetShaderParameter("risen", _dawn.Risen);
		if (!Settings.CalmMotion)
			Sound.Race(_dawn.Hooves, 0, "dirt");
	}

	// ---- Who is out this morning ----

	private static List<RaceLine> Raced(Horse horse) => [.. horse.Lines.Where(l => l.Week >= 1 && l.StableWas == SeasonState.Mine)];

	/// <summary>The horse that has won most for you this season. One that has time off stays in its stall.</summary>
	private static Horse Star(SeasonState state) => state.MyHorses.OrderBy(h => h.Off).ThenByDescending(h => Raced(h).Sum(l => l.Earned)).ThenByDescending(h => h.Career().Earnings).FirstOrDefault();

	private static string Did(Horse horse)
	{
		var runs = Raced(horse);
		return runs.Count == 0 ? Words.Kind(horse) : $"{Words.Count(runs.Count, "start")} for you, {Words.Count(runs.Count(l => l.Finish == 1), "win")}";
	}

	/// <summary>The track where your barn is now. Before the first season it is summer by the lake, and the colours are those a new stable is offered first.</summary>
	private static Daybreak Morning(SeasonState state, Horse star)
	{
		var content = Game.Content;
		var meet = content.Meet(Math.Max(1, state?.Week ?? 9));
		var look = star?.Look ?? new HorseLook { Coat = Coat.Chestnut, Shade = 0.4, Face = FaceMark.Blaze, FaceSize = 0.5 };
		return Daybreak.Of(content.Track(meet.Track), Foliage.Of(meet.Id), look, state?.Me.Silks ?? content.Barns[0].Silks, star?.LastRace?.Jockey is { Length: > 0 } rider ? rider : content.Jockeys[0].Name, star?.Blinkers ?? false);
	}

	/// <summary>A line of the card: its number on a saddlecloth, and what it is.</summary>
	private sealed partial class Entry : Button
	{
		public int Number { get; init; }

		/// <summary>In small letters under it.</summary>
		public string More { get; init; } = "";

		private bool _low;

		/// <summary>What most will want stands first and larger.</summary>
		private bool First => Number == 1;

		private float High => First ? _low ? 54 : 64 : _low ? 40 : 46;

		public override void _Ready()
		{
			Alignment = HorizontalAlignment.Left;
			MouseDefaultCursorShape = CursorShape.PointingHand;
			AddThemeFontOverride("font", Skin.DataBold);
			foreach (var state in new[] { "normal", "focus", "hover", "pressed", "hover_pressed" })
			{
				// Pointed at, it is printed on paper.
				var bare = state is "normal" or "focus";
				var box = Skin.Box(bare ? new Color(0, 0, 0, 0) : new Color(Skin.Paper, state == "hover" ? 0.95f : 1), 3, state == "focus" ? Skin.BrassLight : null, state == "focus" ? 2 : 0);
				(box.ContentMarginLeft, box.ContentMarginTop, box.ContentMarginRight, box.ContentMarginBottom) = (70, 4, 12, More != "" ? 28 : 5);
				AddThemeStyleboxOverride(state, box);
				AddThemeColorOverride(state == "normal" ? "font_color" : $"font_{state}_color", bare ? Skin.Paper : Skin.Ink);
			}
			MouseEntered += QueueRedraw;
			MouseExited += QueueRedraw;
		}

		public void Fit(bool low)
		{
			_low = low;
			AddThemeFontSizeOverride("font_size", First ? low ? 32 : 38 : low ? 23 : 25);
			CustomMinimumSize = new Vector2(420, High + (More != "" ? 24 : 0));
		}

		public override void _Draw()
		{
			DrawRect(new Rect2(0, 0, Size.X, this.Thin()), new Color(Skin.Paper, 0.35f));
			var (cloth, ink) = Skin.Cloth(Number);
			var (wide, high, size) = First ? (46f, 40f, 31) : (34f, 29f, 22);
			var (left, middle) = (10 + (46 - wide) / 2, High / 2);
			DrawStyleBox(Skin.Box(cloth, 3, new Color(Skin.Paper, 0.30f)), new Rect2(left, middle - high / 2, wide, high));
			DrawString(Skin.DataBold, new Vector2(left, middle + (Skin.DataBold.GetAscent(size) - Skin.DataBold.GetDescent(size)) / 2), Number.ToString(), HorizontalAlignment.Center, wide, size, ink);
			if (More != "")
				DrawString(Skin.Data, new Vector2(70, High + 9), More, HorizontalAlignment.Left, Size.X - 74, 17, new Color(IsHovered() ? Skin.Ink : Skin.Paper, 0.9f));
		}
	}

	private Overlay Put(Overlay sheet)
	{
		Sound.Play("page", 0.8f);
		_sheets.AddChild(sheet);
		return sheet;
	}

	private static string Describe(SeasonState state) => $"{state.Me.Name}, week {state.Week}, {Words.Money(state.Money)}, {Words.Count(state.MyHorses.Count(), "horse")}";

	private static void Load(int slot)
	{
		BookPage.Forget();
		if (Game.Load(slot))
			Main.Go(Game.S.Phase == Phase.Over ? new EndScreen() : new SeasonFrame(), slow: Game.S.Phase == Phase.Planning && Stage.Open);
	}

	/// <summary>The three places a season can be kept.</summary>
	private Overlay Slots()
	{
		Overlay sheet = null;
		sheet = Overlay.Of(() =>
		{
			var column = Lay.Column(10, Lay.Row(8, Say.Title("Seasons on the desk", 26), Lay.Push(), Buttons.Quiet("Close", () => sheet.Close(), "cross")), Sheet.Rule());
			for (var slot = 1; slot <= SaveFiles.Slots; slot++)
			{
				var number = slot;
				var state = SaveFiles.Read(slot);
				var row = Lay.Row(12, Say.Bold(number.ToString(), 22, Skin.Burgundy).Sized(20));
				if (state == null)
					row.AddChild(Say.Quote("Empty", 18));
				else
				{
					row.AddChild(Badge.Of(state.Me.Silks, 40));
					row.AddChild(Say.Data(Describe(state), 18).Wide());
					row.AddChild(Buttons.Quiet("Tear up", () => Put(Ask.Open("Tear it up?", $"The season of {state.Me.Name} is gone for good.", "Tear it up", () =>
					{
						SaveFiles.Delete(number);
						sheet.Rebuild();
					})), "trash"));
					row.AddChild(Buttons.Primary("Go on", () => Load(number)));
				}
				column.AddChild(Lay.Panel(Skin.Box(new Color(Skin.PaperShade, 0.4f), 4, Skin.PaperEdge, 1, 10), row));
			}
			return Sheet.Of(column, 24);
		}, new Vector2(720, 330));
		return sheet;
	}
}

/// <summary>Finished seasons on the wall. Only a record: it gives no advantage.</summary>
public static class PlaqueSheet
{
	public static Overlay Open()
	{
		Overlay sheet = null;
		sheet = Overlay.Of(() =>
		{
			var rows = Lay.Column(8);
			foreach (var plaque in SaveFiles.HallOfFame().AsEnumerable().Reverse())
			{
				var barn = Game.Content.Barns.Find(b => b.Id == plaque.Barn)?.Name ?? plaque.Barn;
				var text = Lay.Column(0, Lay.Row(8, Say.Bold(plaque.Stable, 20), Say.Data($"{barn}, class {plaque.Class}, season {plaque.Seed}", 16, Skin.InkSoft)), Say.Bold(Words.EndingTitle(plaque.Ending), 18, plaque.Ending >= Ending.LeadingTrainer ? Skin.Burgundy : Skin.InkSoft),
					Say.Data($"{Words.Count(plaque.Wins, "win")}, {Words.Count(plaque.StakesWins, "stakes win")}, {Words.Money(plaque.Earnings)} in purses{(plaque.BestHorse != "" ? $". Best horse: {plaque.BestHorse} ({plaque.BestRecord})" : "")}", 17)).Wide();
				rows.AddChild(Lay.Panel(Skin.Box(new Color(Skin.PaperShade, 0.45f), 4, plaque.Ending >= Ending.LeadingTrainer ? Skin.Brass : Skin.PaperEdge, plaque.Ending >= Ending.LeadingTrainer ? 2 : 1, 12), Lay.Row(12, Icons.Icon(plaque.Ending >= Ending.CupWinner ? "cup" : plaque.Ending == Ending.LeadingTrainer ? "star" : "horse", 34, plaque.Ending >= Ending.LeadingTrainer ? Skin.Brass : Skin.InkSoft), text, Say.Data(plaque.Date, 15, Skin.InkSoft))));
			}
			return Sheet.Of(Lay.Column(10, Lay.Row(8, Say.Title("Past seasons", 26), Lay.Push(), Buttons.Quiet("Close", () => sheet.Close(), "cross")), Sheet.Rule(), Lay.Scroll(Lay.Pad(rows, 0, 0, 8, 0)).Tall()), 24);
		}, new Vector2(860, 640));
		return sheet;
	}
}
