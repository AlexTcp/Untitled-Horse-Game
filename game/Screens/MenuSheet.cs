using System;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>The menu during a season.</summary>
public static class MenuSheet
{
	public static Overlay Open(SeasonFrame frame)
	{
		Overlay sheet = null;
		sheet = Overlay.Of(() =>
		{
			var column = Lay.Column(10, Say.Title("Taking a moment", 28), Sheet.Rule());
			void Add(string text, string icon, Action act, string kind = "")
			{
				var button = Buttons.Make(text, act, kind, icon);
				button.CustomMinimumSize = new Vector2(300, 44);
				column.AddChild(button);
			}
			Add("Back to the barn", "right", () => sheet.Close(), Theming.Primary);
			Add("How to play", "question", () => frame.Put(HelpSheet.Open()));
			Add("Options", "gear", () => frame.Put(OptionsSheet.Open()));
			Add("Save and go to the title page", "left", () =>
			{
				Game.Save();
				Main.Go(new TitleScreen());
			});
			Add("Save and quit", "cross", () =>
			{
				Game.Save();
				frame.GetTree().Quit();
			});
			column.AddChild(Say.Data("The season saves itself after everything you do.", 15, Skin.InkSoft, HorizontalAlignment.Center));
			return Sheet.Of(column, 26, ruled: true);
		}, new Vector2(380, 400));
		return sheet;
	}
}

/// <summary>Sound, screen and pace of the game.</summary>
public static class OptionsSheet
{
	public static Overlay Open()
	{
		Overlay sheet = null;
		sheet = Overlay.Of(() =>
		{
			var column = Lay.Column(12, Lay.Row(8, Say.Title("Options", 28), Lay.Push(), Buttons.Quiet("Close", () => sheet.Close(), "cross")), Sheet.Rule(), Say.Head("Sound"),
				Volume("Everything", Settings.Master, v => Settings.Master = v), Volume("Effects", Settings.Effects, v => Settings.Effects = v), Volume("Music", Settings.Music, v => Settings.Music = v), Volume("Surroundings", Settings.Ambience, v => Settings.Ambience = v),
				Sheet.Hair(), Say.Head("Screen"),
				Choice("Window", [("Window", ""), ("Full screen", "")], Settings.Fullscreen ? 1 : 0, i => Settings.Fullscreen = i == 1),
				Choice("Size of everything", [("Normal", ""), ("Larger", ""), ("Largest", "")], Settings.TextSize < 1.05f ? 0 : Settings.TextSize < 1.15f ? 1 : 2, i => Settings.TextSize = 1 + i * 0.1f),
				Choice("Movement", [("Full", "Moving cameras and sliding paper"), ("Calm", "Steadier cameras, no sliding or fading")], Settings.CalmMotion ? 1 : 0, i => Settings.CalmMotion = i == 1),
				Sheet.Hair(), Say.Head("Game"),
				Choice("Training", [("Shown", "A card you play cuts to the horse for a few seconds. A click ends it."), ("Only told", "Cards are played without leaving the yard")], Settings.ShowTraining ? 0 : 1, i => Settings.ShowTraining = i == 0),
				Choice("Races start at", [("1×", ""), ("2×", ""), ("4×", "")], Settings.RaceSpeed switch { 2 => 1, 4 => 2, _ => 0 }, i => Settings.RaceSpeed = 1 << i),
				Choice("The foreman's advice", [("On", "Explains things during the first weeks"), ("Off", "")], Settings.Guide ? 0 : 1, i => Settings.Guide = i == 0));
			return Sheet.Of(Lay.Scroll(column), 26);
		}, new Vector2(620, 680));
		return sheet;
	}

	private static Control Line(string name, Control control) => Lay.Row(12, Say.Data(name, 18).Sized(190), control.Wide());

	private static Control Volume(string name, float value, Action<float> set)
	{
		var slider = new HSlider { MinValue = 0, MaxValue = 1, Step = 0.05, Value = value, CustomMinimumSize = new Vector2(240, 24), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
		slider.ValueChanged += v =>
		{
			set((float)v);
			Settings.Save();
		};
		return Line(name, slider);
	}

	private static Control Choice(string name, (string, string)[] options, int chosen, Action<int> set) => Line(name, Buttons.Choices(options, chosen, i =>
	{
		set(i);
		Settings.Save();
	}));
}

/// <summary>How to play in a few paragraphs, and what the words mean.</summary>
public static class HelpSheet
{
	private static readonly (string Head, string Text)[] Pages =
	[
		("The season", "Twenty-four weeks at three tracks. You win it by being leading trainer of the Fall Meet, which goes to whoever wins most races there, or by winning a Cup race on the last Saturday. After weeks 8 and 16 the barn moves to the next track, and your standing decides how many stalls you are given. One win is enough for three stalls the first time. With less there are none, and the season ends there."),
		("The week", "Every Monday you draw five cards from your training deck. Your crew has time for four sets, and most cards cost one. Cards marked FREE cost none. Play a card by clicking it and then a horse, or drag it across. A horse can take two cards a week, and only one of them a Work. Whatever you draw, every horse also has a routine: gallops, easy days or rest."),
		("Condition", "Fitness is built slowly and matters over a distance. Freshness is what a horse has left to give: works and races take it, rest brings it back. The more often a horse has raced lately, the slower it comes back: two races in a row can be good business, but after that it needs quiet weeks. Edge is sharpness for one race: works raise it and a week lowers it. Around 80 fit, 80 fresh and 60 sharp is a horse ready to run its best: those are the marks on the bars. A tired horse runs badly and may pick up a setback, so rest is never wasted."),
		("Knowing a horse", "Nobody can see a horse's ability. The green bands show what the crew believes, and they narrow with every work and race. Temperament, habits and favourite surfaces show themselves in time. Watch the races: the reason a horse was beaten is often the way to win next time."),
		("Picking a race", "The condition book says who may run. Horses that have never won go in maiden races. In a claiming race every runner is for sale, yours too. Allowance races are for horses that have not won too often. Stakes are open to all and much harder. A horse in the right race wins for the same work that finishes sixth in the wrong one. Two-year-olds start racing in week 6, and have a Cup of their own that a good one can win."),
		("Reading a line", "Past performances have a line for every race: track, trip and going, the class, the place at each call, the finish, lengths behind the winner, and the speed figure. MCl and MSW are maiden races, with a tag and without. Clm is claiming. N1X and N2X are allowance races, for horses with none or at most one win outside maiden and claiming races. OC is an optional claimer, Stk a stakes race, G3 to G1 the graded ones."),
		("What a horse is worth", "Buyers go by the last three figures, the best of them most of all, and by age. They have never seen your horse work. One good race can double a price, and three poor ones halve it, whatever the horse really is: that is when to sell, and when to buy."),
		("The race", "Every horse runs its own race: it breaks, finds a place, spends energy and looks for room. Three speed horses in one field wear each other out, and something comes from behind. One alone in front may never come back. Tell the rider what you want, and pick a rider who can do it."),
		("Money", $"Feed and stalls cost {Words.Money(Core.Season.SeasonEngine.Upkeep)} a horse every week. The first five in a race share the purse, and the winner takes 60%. Below nothing for two weeks running, and the season is over."),
	];

	private static int _view;

	public static Overlay Open()
	{
		Overlay sheet = null;
		sheet = Overlay.Of(() =>
		{
			var body = Lay.Column(10);
			if (_view == 0)
				foreach (var (head, text) in Pages)
					body.AddChild(Lay.Column(2, Say.Head(head), Say.Para(text, 18)));
			else
				foreach (var term in Game.Content.Terms)
					body.AddChild(Lay.Row(14, Say.Bold(term.Term, 18, Skin.Burgundy).Sized(180).Top(), Say.Para(term.Text, 17)));
			if (_view == 1)
				foreach (var label in body.FindChildren("*", "Label", true, false).OfType<Label>().Where(l => l.CustomMinimumSize.X == 180))
					label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			var tabs = Buttons.Choices([("How to play", ""), ("Words of the trade", "")], _view, i =>
			{
				_view = i;
				sheet.Rebuild();
			});
			return Sheet.Of(Lay.Column(10, Lay.Row(12, Say.Title("Help", 28), tabs, Lay.Push(), Buttons.Quiet("Close", () => sheet.Close(), "cross")), Sheet.Rule(), Lay.Scroll(Lay.Pad(body, 0, 0, 12, 0)).Tall()), 26);
		}, new Vector2(860, 720));
		return sheet;
	}
}
