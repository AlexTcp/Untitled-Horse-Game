using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Barn;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// The end of a season: a winter evening in the trophy room, with the yearbook on your knees. It tells how the season ended,
/// lists every win, and says what became of every horse.
/// </summary>
public partial class EndScreen : Control
{
	/// <summary>How much of the screen the yearbook takes, with its index.</summary>
	private const float Paper = 486;

	private TrophyRoom _room;
	private Control _book, _over;
	private Keepsake _shown;
	private Vector2 _built;
	private int _leaf;
	private double _wait;

	private static SeasonState S => Game.S;

	public override void _Ready()
	{
		this.Cover();
		Sound.Ambience("");
		Sound.Music("evening");
		// One plaque for each season, also when the page is opened again.
		if (Game.Slot > 0 && !S.Shown.Contains("plaque"))
		{
			S.Shown.Add("plaque");
			SaveFiles.Remember(S);
			Game.Save();
		}
		AddChild(_book = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild(_over = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		// While the window is being drawn larger the room would be built over and over.
		Resized += () => _wait = 0.12;
		Build();
		Turn(0);
	}

	public override void _Process(double delta)
	{
		if (_wait > 0 && (_wait -= delta) <= 0)
			Build();
	}

	private void Build()
	{
		var size = GetViewportRect().Size;
		if (size == _built)
			return;
		_built = size;
		Look(null);
		_room?.QueueFree();
		AddChild(_room = TrophyRoom.Create(new DenPlan(S.Me.Silks, S.Pictures, [.. S.Meets.Where(m => m.Mine).Select(m => m.Meet)], Best(), S.Ending is Ending.NoStalls or Ending.Broke), size, Paper));
		MoveChild(_room, 0);
	}

	/// <summary>What a horse ran for you this season.</summary>
	private static IEnumerable<RaceLine> Raced(Horse horse) => horse.Lines.Where(l => l.Week >= 1 && l.StableWas == SeasonState.Mine);

	/// <summary>The horse of the season: the one that brought home the most.</summary>
	private static Horse Best() =>
		S.Horses.Select(h => (Horse: h, Earned: Raced(h).Sum(l => l.Earned))).Where(x => x.Earned > 0).OrderByDescending(x => x.Earned).Select(x => x.Horse).FirstOrDefault() ?? S.MyHorses.FirstOrDefault();

	/// <summary>The day one remembers of it, as somebody in the barn wrote it down.</summary>
	private static string Moment(Horse horse)
	{
		if (S.Pictures.Where(p => p.Horse == horse.Id).OrderByDescending(p => p.Cup).ThenByDescending(p => p.Big).ThenByDescending(p => p.Earned).FirstOrDefault() is { } win)
			return win.Big ? $"Week {win.Week}: the {win.Race}!" : $"Week {win.Week}: won by {Units.Margin(win.Margin)}!";
		var best = Raced(horse).Where(l => l.Finish > 0).OrderBy(l => l.Finish).ThenByDescending(l => l.Earned).FirstOrDefault();
		return best == null ? "Next year, then." : $"{SeasonEngine.Ordinal(best.Finish)} of {best.Field} in week {best.Week}. Next year, then.";
	}

	private static void Leave(Control next)
	{
		SaveFiles.Delete(Game.Slot);
		Main.Go(next);
	}

	// ---- In the room ----

	public override void _GuiInput(InputEvent input)
	{
		// The lines of the yearbook know for themselves what they are about.
		if (input is not InputEventMouse mouse || mouse.Position.X < Paper - ThumbIndex.Wide)
			return;
		var thing = _room.Under(GetGlobalTransform() * mouse.Position);
		if (mouse is InputEventMouseMotion)
			Look(thing);
		else if (thing != null && mouse is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
			Open(thing);
	}

	public override void _Notification(int what)
	{
		if ((long)what is NotificationMouseExit or NotificationMouseExitSelf && _room != null)
			Look(null);
	}

	/// <summary>The arrow keys leaf through the yearbook.</summary>
	public override void _UnhandledKeyInput(InputEvent input)
	{
		var by = input.IsActionPressed("ui_left") ? -1 : input.IsActionPressed("ui_right") ? 1 : 0;
		if (by == 0 || _leaf + by is < 0 or > 2)
			return;
		GetViewport().SetInputAsHandled();
		Sound.Play("page");
		Turn(_leaf + by);
	}

	/// <summary>Holds something a little nearer and says what it is.</summary>
	private void Look(Keepsake thing)
	{
		if (thing == _shown)
			return;
		_shown = thing;
		_over.Clear();
		_room?.Near(thing);
		MouseDefaultCursorShape = thing != null ? CursorShape.PointingHand : CursorShape.Arrow;
		if (thing == null)
			return;
		var slip = Lay.Panel(Skin.Box(Skin.Paper, 3, Skin.PaperEdge, 1, 11, 10), Lay.Column(-1, Say.Bold(thing.Name, 20, Skin.Burgundy), Say.Data(thing.About, 17), Say.Data(thing.More, 16, Skin.InkSoft)));
		slip.MouseFilter = MouseFilterEnum.Ignore;
		_over.AddChild(slip);
		var (spot, size, all) = (_room.On(thing), slip.GetCombinedMinimumSize(), GetViewportRect().Size);
		var above = spot.Position.Y - size.Y - 10;
		slip.Position = new Vector2(Mathf.Clamp(spot.GetCenter().X - size.X / 2, Paper + 6, all.X - size.X - 8), above > 6 ? above : Math.Min(spot.End.Y + 10, all.Y - size.Y - 8));
	}

	private void Open(Keepsake thing)
	{
		Sound.Play("page", 0.8f);
		if (thing.Win != null)
			Enlarge(S.Pictures.IndexOf(thing.Win));
		else if (thing.Portrait)
			Painting(Best());
	}

	/// <summary>The photo of a win, large. One can leaf on to the others from here.</summary>
	public void Enlarge(int index)
	{
		Look(null);
		var canvas = GetViewportRect().Size;
		var wide = Mathf.Floor(Math.Min(1020, Math.Min(canvas.X - 150, (canvas.Y - 270) * 1.5f)));
		Overlay sheet = null;
		sheet = Overlay.Of(() =>
		{
			var win = S.Pictures[index];
			void Leaf(int by)
			{
				index += by;
				sheet.Rebuild();
			}
			var race = Say.Title(win.Race, 26, win.Big ? Skin.Burgundy : null);
			Say.Fit(race, wide - 330, 26, 17);
			var told = Lay.Column(-1, Say.Bold(win.Name, 21), race, Say.Para($"Week {win.Week}, by {Units.Margin(win.Margin)}. {win.Jockey} up, {Words.Money(win.Earned)}.", 24, Skin.Navy, Skin.Hand));
			var foot = Lay.Row(8, Buttons.Make("Earlier", () => Leaf(-1), icon: "left", sound: "page").Unless(index == 0 ? "This was the first win of the season" : null), Buttons.Make("Later", () => Leaf(1), icon: "right", sound: "page").Unless(index == S.Pictures.Count - 1 ? "This was the last win of the season" : null), Buttons.Primary("Back", () => sheet.Close()));
			return Cabinet.Of(Lay.Column(10, HorsePicture.Of(S.Horse(win.Horse), wide, Mathf.Round(wide / 1.5f), Shot.Win, win.Week), Lay.Row(16, told.Wide(), foot.Level()).Sized(wide)));
		}, new Vector2(wide + 110, 880));
		AddChild(sheet);
	}

	/// <summary>The painting over the mantel, seen from close by.</summary>
	private void Painting(Horse horse)
	{
		Look(null);
		var high = Mathf.Floor(Math.Min(640, GetViewportRect().Size.Y - 250));
		Overlay sheet = null;
		sheet = Overlay.Of(() => Cabinet.Of(Lay.Column(8, HorsePicture.Of(horse, Mathf.Round(high * 0.8f), high), Lay.Row(12, Lay.Column(-2, Say.Title(horse.Name, 27, Skin.Burgundy), Say.Pencil("Horse of the season", 24, align: HorizontalAlignment.Left)).Wide(), Buttons.Primary("Back", () => sheet.Close()).Level()))), new Vector2(high * 0.8f + 110, high + 170));
		AddChild(sheet);
	}

	// ---- The yearbook ----

	/// <summary>Opens one of the three leaves: the season, the wins, the horses.</summary>
	public void Turn(int leaf)
	{
		_leaf = leaf;
		_book.Clear();
		var book = Booklet.Page(Yard.House(S.Me.Silks).Door);
		foreach (var (i, (name, icon)) in new[] { ("How the season ended", "ledger"), (S.Pictures.Count > 0 ? "Every win" : "The wins", "cup"), ("What became of them", "stall") }.Index())
			book.Tab("", Skin.Green, leaf == i, name, () => Turn(i), icon);
		_book.AddChild(book.Place(0, 0, 0, 1, 12, 12, Paper - ThumbIndex.Wide, -12));
		book.Right.AddChild((leaf switch { 1 => Wins(), 2 => Horses(), _ => Season(book.Low) }).Cover());
	}

	private Control Season(bool low)
	{
		var me = S.Me;
		var page = Lay.Column(5, Printed.Masthead(Words.EndingTitle(S.Ending), $"The yearbook of {me.Name}", low, 38), Lay.Gap(0, 2), Say.Para(Story(), 18), Lay.Gap(0, 2), Sheet.Hair(),
			Leader.Of($"Record, {Words.Count(me.Starts, "start")}", $"{me.Wins}-{me.Seconds}-{me.Thirds}"), Leader.Of("Stakes wins", me.StakesWins.ToString()), Leader.Of("Purses", Words.Money(me.Earnings)), Leader.Of("In the account", Words.Money(S.Money)));
		var best = S.Horses.SelectMany(h => h.Lines.Where(l => l.Week >= 1 && l.StableWas == SeasonState.Mine).Select(l => (h.Name, Line: l))).OrderByDescending(x => x.Line.Figure).FirstOrDefault();
		if (best.Line != null)
			page.AddChild(Leader.Of($"Best race, {best.Name}", $"{best.Line.Figure} at {Units.ShortDistance(best.Line.Furlongs)}"));
		page.AddChild(Leader.Of("Class of the barn", $"{S.Class} of 5"));
		page.AddChild(Leader.Of("Season number", S.Seed.ToString()));
		if (S.Meets.Count > 0)
		{
			page.AddChild(Lay.Gap(0, 1));
			page.AddChild(Between.Of("Training titles"));
			foreach (var meet in S.Meets)
				page.AddChild(Lay.Row(9, Icons.Icon("cup", 19, meet.Mine ? Skin.Brass : new Color(Skin.InkSoft, 0.55f)).Top(), Say.Para(meet.Mine ? $"{meet.Meet}: yours, with {Words.Count(meet.Wins, "win")}" : $"{meet.Meet}: {meet.Trainer} ({meet.Wins}). You were {SeasonEngine.Ordinal(meet.MyRank)} ({meet.MyWins})", 17, meet.Mine ? Skin.Burgundy : Skin.Ink, meet.Mine ? Skin.DataBold : Skin.Data).Wide()));
		}
		if (!low)
		{
			// Low windows have the painting over the mantel for it.
			if (Best() is { } star)
			{
				var lines = Raced(star).ToList();
				page.AddChild(Lay.Gap(0, 1));
				page.AddChild(Between.Of("Horse of the season"));
				page.AddChild(Lay.Row(14, HorsePicture.Of(star, 84, 105).Top(), Lay.Column(0, Say.Cell(star.Name, 60, 22, Skin.Burgundy, bold: true).Wide(), Say.Cell($"{Words.Count(lines.Count, "start")}, {lines.Count(l => l.Finish == 1)}-{lines.Count(l => l.Finish == 2)}-{lines.Count(l => l.Finish == 3)}, {Words.Money(lines.Sum(l => l.Earned))}", 60, 18).Wide(), Say.Para(Moment(star), 23, Skin.Navy, Skin.Hand)).Wide().Level()));
			}
			page.AddChild(Lay.Pad(Ornament.Of("tail", 40, new Color(Skin.Ink, 0.55f)), 0, 10, 0, 0));
		}
		return Lay.Column(8, Lay.Scroll(Lay.Pad(page, 0, 0, 8, 0)).Tall(), Lay.Row(8, Buttons.Make("Title page", () => Leave(new TitleScreen()), icon: "left"), Buttons.Primary("Another season", () => Leave(new NewSeasonScreen()), "right").Wide()));
	}

	private static string Story() => S.Ending switch
	{
		Ending.GrandSeason => "The title and the Cup in one fall. People who have been on the backstretch for forty years are trying to remember when that last happened.",
		Ending.CupWinner => "There were better barns and richer ones, and on the last Saturday of the season none of them had your horse.",
		Ending.LeadingTrainer => "Your name is on the board by the paddock. Nobody won more races at the Fall Meet than you did.",
		Ending.NoStalls => "The racing secretary at the next track had no room. The horses went to good homes, and you went home to think about the spring.",
		Ending.Broke => "The money ran out before the season did. The horses found good stalls elsewhere. You have done this before, and you know how it starts again: with one horse.",
		_ => "The vans are loaded. No title this year, no Cup, but every horse walked onto the van sound, and spring is not far off.",
	};

	/// <summary>Every win in its order. Whatever is under the mouse is held up on the wall.</summary>
	private Control Wins()
	{
		var list = Lay.Column(0);
		foreach (var (i, win) in S.Pictures.Index())
		{
			var title = Say.Cell(win.Name, 60, 19, win.Big ? Skin.Burgundy : null, bold: true).Wide();
			var row = Lay.Panel(Skin.Box(new Color(0, 0, 0, 0), 3, null, 0, 6, 0), Lay.Row(10, Lay.Column(-3, Say.Data("Week", 14, Skin.InkSoft, HorizontalAlignment.Center), Say.Bold(win.Week.ToString(), 21, Skin.InkSoft, HorizontalAlignment.Center)).Sized(36).Level(),
				Lay.Column(-2, Lay.Row(6, title, win.Big ? Icons.Icon("cup", 18, Skin.Brass).Level() : null, Say.Data(Words.Money(win.Earned), 17)), Say.Cell(win.Race.Replace("Allowance Optional", "Optional"), 60, 17).Wide(), Say.Cell($"by {Units.Margin(win.Margin)}, {win.Jockey} up", 60, 16, Skin.InkSoft).Wide()).Wide()));
			(row.MouseFilter, row.MouseDefaultCursorShape) = (MouseFilterEnum.Pass, CursorShape.PointingHand);
			row.MouseEntered += () =>
			{
				row.AddThemeStyleboxOverride("panel", Skin.Box(new Color(Skin.Brass, 0.18f), 3, null, 0, 6, 0));
				Look(_room.Of(win));
			};
			row.MouseExited += () =>
			{
				row.AddThemeStyleboxOverride("panel", Skin.Box(new Color(0, 0, 0, 0), 3, null, 0, 6, 0));
				Look(null);
			};
			row.GuiInput += input =>
			{
				if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
					return;
				Sound.Play("page", 0.8f);
				Enlarge(i);
			};
			list.AddChild(row);
			if (i + 1 < S.Pictures.Count)
				list.AddChild(Sheet.Hair());
		}
		if (S.Pictures.Count == 0)
			list.AddChild(Say.Quote("No winner's circle this time. The hook on the wall stays where it is.", 18));
		return Lay.Column(8, Engraved.Of(S.Pictures.Count == 0 ? "The wins" : Words.Count(S.Pictures.Count, "win"), 32, align: HorizontalAlignment.Center), Lay.Scroll(Lay.Pad(list, 0, 0, 8, 0)).Tall());
	}

	private static Control Horses()
	{
		var list = Lay.Column(10);
		foreach (var horse in S.MyHorses)
			list.AddChild(Lay.Row(12, HorsePicture.Of(horse, 84, 105).Top(), Lay.Column(0, Say.Bold(horse.Name, 19, Skin.Burgundy), Say.Para(Game.Engine.Epilogue(horse), 17)).Wide()));
		if (!S.MyHorses.Any())
			list.AddChild(Say.Quote("The stalls are empty. Somebody has swept them out for the spring.", 18));
		return Lay.Column(8, Engraved.Of("What became of them", 32, align: HorizontalAlignment.Center), Lay.Scroll(Lay.Pad(list, 0, 0, 8, 0)).Tall());
	}
}
