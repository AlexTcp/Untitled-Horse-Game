using System;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Barn;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Mornings;
using HorseGame.Nature;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>The cover of the program.</summary>
public partial class TitleScreen : Control
{
	private Control _sheets;

	public override void _Ready()
	{
		this.Cover();
		Sound.Ambience("barn");
		Sound.Music("title");
		var menu = Lay.Column(8);
		var newest = Enumerable.Range(1, SaveFiles.Slots).Where(SaveFiles.Exists).OrderByDescending(SaveFiles.Modified).FirstOrDefault();
		AddChild(Morning(newest > 0 ? SaveFiles.Read(newest) : null));
		void Add(Button button)
		{
			button.CustomMinimumSize = new Vector2(330, 48);
			button.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
			button.AddThemeFontSizeOverride("font_size", 22);
			menu.AddChild(button);
		}
		if (newest > 0 && SaveFiles.Read(newest) is { } state)
		{
			Add(Buttons.Primary("Continue", () => Load(newest), "right"));
			menu.AddChild(Say.Data(Describe(state), 17, Skin.InkSoft, HorizontalAlignment.Center));
		}
		Add(Buttons.Make("New season", () => Main.Go(new NewSeasonScreen()), newest > 0 ? "" : Theming.Primary, "horse"));
		if (newest > 0)
			Add(Buttons.Make("Seasons on the desk", () => Put(Slots()), icon: "ledger"));
		if (SaveFiles.HallOfFame().Count > 0)
			Add(Buttons.Make("Past seasons", () => Put(PlaqueSheet.Open()), icon: "cup"));
		Add(Buttons.Make("How to play", () => Put(HelpSheet.Open()), icon: "question"));
		Add(Buttons.Make("Options", () => Put(OptionsSheet.Open()), icon: "gear"));
		Add(Buttons.Make("Quit", () => GetTree().Quit(), icon: "cross"));

		var name = Say.Title("Untitled\nHorse Game", 74, Skin.Green);
		name.HorizontalAlignment = HorizontalAlignment.Center;
		name.AddThemeFontOverride("font", Skin.TitleHeavy);
		name.AddThemeConstantOverride("line_spacing", -22);
		var price = Lay.Row(10, Say.Data("OFFICIAL PROGRAM", 17, Skin.InkSoft), Lay.Push(), Say.Data("ONE SEASON", 17, Skin.InkSoft));
		var cover = Lay.Column(14, price, Sheet.Rule(), name, Say.Quote("A year at the track: a few horses,\na deck of training cards, and Saturday.", 19), Sheet.Rule(), Lay.Gap(0, 4), menu);
		cover.GetChild<Label>(3).HorizontalAlignment = HorizontalAlignment.Center;
		AddChild(Lay.Middle(Sheet.Of(Lay.Pad(cover, 26, 14, 26, 14), 24, ruled: true, shadow: 26).Sized(600)).Place(0.5f, 0, 1, 1, 0, 0, 0, 0));
		AddChild(_sheets = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
	}

	/// <summary>The barn behind the cover: your own horses, once there is a season to go on with.</summary>
	private static BarnView Morning(SeasonState state)
	{
		var lodgers = state?.MyHorses.Select(h => new Lodger(h.Id, h.Name, h.Look, h.Off)).ToList() ?? [];
		if (lodgers.Count < 3)
			lodgers.AddRange(Company.Skip(lodgers.Count));
		return BarnView.Of(lodgers, lodgers.Count, state == null ? TimeOfYear.Summer : Foliage.Of(Game.Content.Meet(Math.Max(1, state.Week)).Id)).Seen(new Vector3(-3.0f, 1.72f, 2.45f), new Vector3(5.9f, -0.10f, -1.35f), 40);
	}

	private static readonly Lodger[] Company =
	[
		new(-1, "Quiet Thursday", new HorseLook { Coat = Coat.Bay, Shade = 0.35, Face = FaceMark.Star, FaceSize = 0.6, Build = 0.2 }, false),
		new(-2, "Tin Umbrella", new HorseLook { Coat = Coat.Grey, Shade = 0.45, Dapple = 0.8, Face = FaceMark.None }, false),
		new(-3, "Rosemary Toast", new HorseLook { Coat = Coat.Chestnut, Shade = 0.4, Face = FaceMark.Blaze, FaceSize = 0.5 }, false),
		new(-4, "Hat on Sunday", new HorseLook { Coat = Coat.DarkBay, Shade = 0.6, Face = FaceMark.Strip, FaceSize = 0.4 }, false),
		new(-5, "Button Jar", new HorseLook { Coat = Coat.Black, Shade = 0.5, Face = FaceMark.Snip, FaceSize = 0.4 }, false),
	];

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
