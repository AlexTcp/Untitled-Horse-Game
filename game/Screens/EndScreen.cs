using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>The yearbook: how the season ended, its pictures, and what became of every horse.</summary>
public partial class EndScreen : Control
{
	private static SeasonState S => Game.S;

	public override void _Ready()
	{
		this.Cover();
		AddChild(Sheet.Desk());
		Sound.Ambience("");
		Sound.Music("evening");
		// One plaque for each season, also when the page is opened again.
		if (Game.Slot > 0 && !S.Shown.Contains("plaque"))
		{
			S.Shown.Add("plaque");
			SaveFiles.Remember(S);
			Game.Save();
		}
		var left = Lay.Column(12, Say.Head($"Yearbook of {S.Me.Name}"), Say.Title(Words.EndingTitle(S.Ending), 42, Skin.Burgundy), Sheet.Rule(), Say.Para(Story(), 19), Sheet.Hair(), Numbers(), Sheet.Hair(), Titles(), Lay.Push(),
			Lay.Row(10, Buttons.Make("Title page", () => Leave(new TitleScreen()), icon: "left"), Buttons.Primary("Another season", () => Leave(new NewSeasonScreen()), "right")));
		AddChild(Sheet.Of(Lay.Pad(left, 8), 24, ruled: true).Place(0, 0, 0.42f, 1, 20, 20, -8, -20));

		var right = Lay.Column(10, Say.Title("Pictures", 26));
		var wall = Lay.Flow(10);
		foreach (var picture in S.Pictures.OrderByDescending(p => p.Big).ThenByDescending(p => p.Earned).Take(12))
			wall.AddChild(Picture(picture));
		right.AddChild(S.Pictures.Count > 0 ? wall : Say.Quote("No winner's circle this time. The hook on the wall stays where it is.", 18));
		right.AddChild(Sheet.Rule());
		right.AddChild(Say.Title("What became of them", 26));
		foreach (var horse in S.MyHorses)
			right.AddChild(Lay.Row(12, HorsePicture.Of(horse, 96, 72), Lay.Column(0, Say.Bold(horse.Name, 19), Say.Para(Game.Engine.Epilogue(horse), 17)).Wide()));
		AddChild(Sheet.Of(Lay.Scroll(Lay.Pad(right, 0, 0, 10, 0)), 24).Place(0.42f, 0, 1, 1, 8, 20, -20, -20));
	}

	private static void Leave(Control next)
	{
		SaveFiles.Delete(Game.Slot);
		Main.Go(next);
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

	private static Control Numbers()
	{
		var me = S.Me;
		var grid = Lay.Grid(2, 18, 2);
		void Line(string what, string text)
		{
			grid.AddChild(Say.Data(what, 18, Skin.InkSoft));
			grid.AddChild(Say.Bold(text, 18));
		}
		Line("Record", $"{me.Starts} starts: {me.Wins}-{me.Seconds}-{me.Thirds}");
		Line("Stakes wins", me.StakesWins.ToString());
		Line("Purses", Words.Money(me.Earnings));
		Line("In the account", Words.Money(S.Money));
		var best = S.Horses.SelectMany(h => h.Lines.Where(l => l.Week >= 1 && l.StableWas == SeasonState.Mine).Select(l => (h.Name, l))).OrderByDescending(x => x.l.Figure).FirstOrDefault();
		if (best.l != null)
			Line("Best race", $"{best.Name}, a {best.l.Figure} at {Units.ShortDistance(best.l.Furlongs)}");
		Line("Class", $"{S.Class} of 5");
		Line("Season number", S.Seed.ToString());
		return grid;
	}

	private static Control Titles()
	{
		var column = Lay.Column(3, Say.Head("Training titles"));
		foreach (var meet in S.Meets)
			column.AddChild(Lay.Row(8, Icons.Icon("cup", 18, meet.Mine ? Skin.Brass : Skin.InkSoft), Say.Data(meet.Mine ? $"{meet.Meet}: yours, with {Words.Count(meet.Wins, "win")}" : $"{meet.Meet}: {meet.Trainer} ({meet.Wins}). You were {SeasonEngine.Ordinal(meet.MyRank)} ({meet.MyWins})", 17)));
		return column;
	}

	private static Control Picture(WinPicture picture) =>
		Lay.Panel(Skin.Box(Skin.Paper.Lightened(0.3f), 2, Skin.PaperEdge, 1, 8, 6), Lay.Column(2, HorsePicture.Of(S.Horse(picture.Horse), 196, 130, Barn.Shot.Win, picture.Week), Say.Cell(picture.Name, 196, 18, Skin.Burgundy, HorizontalAlignment.Center, true), Say.Cell(picture.Race.Replace("Allowance Optional", "Optional"), 196, 15, Skin.InkSoft, HorizontalAlignment.Center), Say.Cell($"Week {picture.Week}, {picture.Jockey} up", 196, 15, Skin.InkSoft, HorizontalAlignment.Center)));
}
