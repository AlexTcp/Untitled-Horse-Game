using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Barn;
using HorseGame.Core;
using HorseGame.Core.Season;
using HorseGame.Figures;
using HorseGame.Mornings;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>One page of the season. It shows the state as it is and is rebuilt after every change.</summary>
public abstract partial class Page : Control
{
	public SeasonFrame Frame;

	/// <summary>The barn itself is seen behind this page, instead of the desk.</summary>
	public virtual bool ShowsBarn => false;

	/// <summary>This page has a place of its own in 3D behind it at the moment.</summary>
	public virtual bool ShowsPlace => false;

	/// <summary>The season has changed: show it.</summary>
	public abstract void Refresh();
}

/// <summary>
/// The frame round every page of a season: the board along the top with stable, week and money, the pages the present
/// phase offers, and the sheets laid over them. All commands to the season go through <see cref="Do"/>.
/// </summary>
public partial class SeasonFrame : Control
{
	/// <summary>Page to open first, and the horse or race it is about. For pictures.</summary>
	public string Opening = "";
	public int Focus;

	private static readonly (string Name, Func<Page> Make)[] Planning =
		[("Barn", () => new BarnPage()), ("Condition Book", () => new BookPage()), ("Sales", () => new SalesPage()), ("Standings", () => new StandingsPage()), ("Deck & Crew", () => new DeckPage())];
	private static readonly (string Name, Func<Page> Make)[] RaceDay = [("Race Day", () => new RaceDayPage()), ("Standings", () => new StandingsPage()), ("Deck & Crew", () => new DeckPage())];
	private static readonly (string Name, Func<Page> Make)[] Evening = [("Evening", () => new EveningPage()), ("Standings", () => new StandingsPage()), ("Deck & Crew", () => new DeckPage())];
	private static readonly (string Name, Func<Page> Make)[] Break = [("Between Meets", () => new BreakPage()), ("Sales", () => new SalesPage()), ("Standings", () => new StandingsPage()), ("Deck & Crew", () => new DeckPage())];

	private (string Name, Func<Page> Make)[] _tabs;
	private Phase _phase;
	private int _week;
	private Page _page;
	private string _open = "";
	private Control _desk, _bar, _holder, _advice, _sheets;
	private Toasts _toasts;
	private Yard _barn;
	private readonly Stage _stage = new();
	private RaceScreen _race;
	private bool _visited, _alone;

	public override void _Ready()
	{
		this.Cover();
		AddChild(_desk = Sheet.Desk());
		AddChild(_holder = new Control { MouseFilter = MouseFilterEnum.Ignore }.Place(0, 0, 1, 1, 0, 58, 0, 0));
		AddChild(_advice = new Control { MouseFilter = MouseFilterEnum.Ignore }.Place(0, 0, 1, 1, 0, 58, 0, 0));
		AddChild(_bar = new Control().Place(0, 0, 1, 0, 0, 0, 0, 58));
		AddChild(_sheets = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		AddChild(_toasts = new Toasts());
		AddChild(_stage);
		Resized += Room;
		Turn();
		if (Opening == "Horse")
			OpenHorse(Focus > 0 ? Focus : Game.S.MyHorses.First().Id);
		else if (_tabs.Any(t => t.Name == Opening))
			Open(Opening);
	}

	/// <summary>The pages there are at the moment.</summary>
	public IEnumerable<string> TabNames => _tabs.Select(t => t.Name);

	/// <summary>Sets up the pages of the present phase and opens its first one.</summary>
	private void Turn()
	{
		var s = Game.S;
		if (s.Phase == Phase.Over)
		{
			Main.Go(new EndScreen());
			return;
		}
		(_phase, _week) = (s.Phase, s.Week);
		_tabs = s.Phase switch { Phase.RaceDay => RaceDay, Phase.Evening => Evening, Phase.Break => Break, _ => Planning };
		Sound.Ambience(s.Phase != Phase.RaceDay ? "barn" : s.Wet >= 3 ? "rain" : "track");
		Sound.Music(s.Phase switch { Phase.RaceDay => "", Phase.Evening => "evening", _ => "morning" });
		if (s.Phase == Phase.Planning)
			_stage.Prepare();
		Open(_tabs[0].Name);
		// Also when the letter was answered with a choice of cards, and the game closed before one was taken.
		if (s.Phase == Phase.Planning && s.Event != null && (s.Event.Choice < 0 || s.Offer.Count > 0))
			Put(EventLetter.Open(this));
	}

	public void Open(string name)
	{
		_open = name;
		_holder.Clear();
		_page = _tabs.First(t => t.Name == name).Make();
		_page.Frame = this;
		_holder.AddChild(_page);
		_page.Cover();
		Behind();
		_page.Refresh();
		Bar();
		Guide.Show(_advice, _open);
	}

	/// <summary>What is seen behind the page: the stable yard, a place of the page's own, or the desk, which spares the graphics card the 3D picture.</summary>
	public void Behind()
	{
		if (_page.ShowsBarn && _barn == null)
		{
			_barn = Yard.Of(YardPlan.Now, BarnView.Mine);
			Room();
			AddChild(_barn);
			MoveChild(_barn, 0);
		}
		else if (_phase != Phase.Planning && _barn != null)
		{
			// Races use the same 3D world.
			RemoveChild(_barn);
			_barn.QueueFree();
			(_barn, _visited) = (null, false);
		}
		var place = _page.ShowsBarn || _page.ShowsPlace;
		_desk.Visible = !place;
		if (_barn != null)
			(_barn.Visible, _barn.ProcessMode) = (_page.ShowsBarn, _page.ShowsBarn ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled);
		GetViewport().Disable3D = !place;
	}

	/// <summary>The yard is composed for what the page leaves free, whatever the window and the size of the interface.</summary>
	private void Room()
	{
		var size = GetViewportRect().Size;
		_barn?.Frame(BarnPage.Free(size), size);
		(_page as BarnPage)?.Arrange();
	}

	/// <summary>The yard behind the barn page, or null while there is none.</summary>
	public Yard Yard => _barn;

	/// <summary>Where the training cards are shown.</summary>
	public Stage Stage => _stage;

	/// <summary>The page shows a picture that covers the yard and all its notes, or no longer.</summary>
	public void Away(bool away)
	{
		_advice.Visible = !away;
		if (_barn != null)
			(_barn.Visible, _barn.ProcessMode) = (!away, away ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit);
		GetViewport().Disable3D = away;
	}

	/// <summary>The page wants the whole screen for a while: the board along the top and the foreman step back.</summary>
	public void Alone(bool alone)
	{
		(_alone, _advice.Visible) = (alone, !alone);
		_bar.MouseFilter = alone ? MouseFilterEnum.Ignore : MouseFilterEnum.Stop;
		_bar.ProcessMode = alone ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
		CreateTween().TweenProperty(_bar, "position:y", alone ? -_bar.Size.Y : 0, 0.45f).SetTrans(Tween.TransitionType.Cubic).SetEase(alone ? Tween.EaseType.In : Tween.EaseType.Out);
	}

	/// <summary>Goes and stands with a horse.</summary>
	public void Visit(int horse)
	{
		_stage.Sync();
		_barn?.Sync(Game.S.Stalls, BarnView.Mine);
		_barn?.Visit(horse, atOnce: !_visited);
		_visited = true;
	}

	public override void _ExitTree() => GetViewport().Disable3D = false;

	/// <summary>
	/// Every command comes back here: what the engine answered, null when it was done. Then all pages show the new state
	/// and it is written down.
	/// </summary>
	public bool Do(string refused, string sound = "")
	{
		if (refused != null)
		{
			Sound.Play("cant");
			_toasts.Say(refused + (refused.EndsWith('.') ? "" : "."), trouble: true);
			return false;
		}
		if (sound != "")
			Sound.Play(sound);
		Game.Save();
		if (Game.S.Phase != _phase || Game.S.Week != _week)
		{
			_sheets.Clear();
			Turn();
			return true;
		}
		_page.Refresh();
		foreach (var sheet in _sheets.GetChildren().OfType<Overlay>().Where(o => !o.IsQueuedForDeletion()).ToList())
			sheet.Rebuild();
		Bar();
		Guide.Show(_advice, _open);
		return true;
	}

	public void Tell(string text) => _toasts.Say(text);

	/// <summary>Whether a sheet or a race lies over the page.</summary>
	public bool Covered => _sheets.GetChildCount() > 0 || _race != null;

	/// <summary>Lays a sheet over the page.</summary>
	public Overlay Put(Overlay sheet)
	{
		Sound.Play("page", 0.8f);
		_sheets.AddChild(sheet);
		return sheet;
	}

	public void OpenHorse(int id) => Put(HorsePage.Open(this, id));

	/// <summary>The condition book at one race, looked at for one of your horses.</summary>
	public void OpenRace(int raceId, int horseId = 0)
	{
		BookPage.Remember(raceId, horseId);
		foreach (var sheet in _sheets.GetChildren().OfType<Overlay>())
			sheet.QueueFree();
		if (_tabs.Any(t => t.Name == "Condition Book"))
			Open("Condition Book");
	}

	/// <summary>Shows a race that has been run. The pages wait out of sight, already knowing the result.</summary>
	public void Watch(RaceOutcome outcome)
	{
		var show = RaceShow.From(Game.Engine, outcome);
		Main.Cut(() =>
		{
			// The page gives up its place: races use the same 3D world.
			_page.Refresh();
			Pages(false);
			GetViewport().Disable3D = false;
			AddChild(_race = RaceScreen.Of(show, outcome.Race.Surface, () => Main.Cut(Back)));
		});
	}

	/// <summary>From the race back to its chart.</summary>
	private void Back()
	{
		RemoveChild(_race);
		_race.QueueFree();
		_race = null;
		Pages(true);
		Behind();
	}

	private void Pages(bool shown)
	{
		foreach (var part in new[] { _holder, _advice, _bar, _sheets, _toasts })
			part.Visible = shown;
		_desk.Visible = shown && !_page.ShowsBarn && !_page.ShowsPlace;
	}

	// ---- The board along the top ----

	private void Bar()
	{
		_bar.Clear();
		var s = Game.S;
		var strip = Skin.Box(Skin.GreenDeep, 0, null, 0, 0, 10);
		_bar.AddChild(Lay.Panel(strip, null).Cover());
		_bar.AddChild(new ColorRect { Color = Skin.Brass, MouseFilter = MouseFilterEnum.Ignore }.Place(0, 1, 1, 1, 0, -2, 0, 0));

		var meet = Game.Content.Meet(s.Week);
		var track = Game.Content.Track(meet.Track);
		var name = Lay.Column(-4, Say.Title(s.Me.Name, 20, Skin.Paper),
			Say.Data(s.Phase == Phase.Break ? $"After week {s.Week} of {SeasonState.LastWeek}" : $"Week {s.Week} of {SeasonState.LastWeek}  ·  {meet.Name}, {track.Name}", 16, Skin.BrassLight));
		name.SizeFlagsVertical = SizeFlags.ShrinkCenter;

		var tabs = Lay.Row(2);
		tabs.SizeFlagsVertical = SizeFlags.ShrinkEnd;
		foreach (var (tab, _) in _tabs)
		{
			var button = Buttons.Make(tab, () => Open(tab), Theming.Tab, sound: "page");
			button.ToggleMode = true;
			button.ButtonPressed = tab == _open;
			button.SizeFlagsVertical = SizeFlags.ShrinkEnd;
			tabs.AddChild(button);
		}

		var horses = s.MyHorses.Count();
		var money = Figure("coin", Words.Money(s.Money), s.Money < 0 ? Skin.BurgundyLight.Lightened(0.35f) : Skin.Paper, MoneyHint());
		var stalls = Figure("stall", $"{horses}/{s.Stalls}", horses > s.Stalls ? Skin.BurgundyLight.Lightened(0.35f) : Skin.Paper, $"{Words.Count(horses, "horse")} in {Words.Count(s.Stalls, "stall")}.");
		var place = Figure("cup", s.Me.MeetWins == 0 ? "–" : SeasonEngine.Ordinal(Game.Engine.Rank), Skin.Paper, $"Training title of the {meet.Name}: {Words.Count(s.Me.MeetWins, "win")} so far.");
		var menu = Buttons.Make("", () => Put(MenuSheet.Open(this)), Theming.Tab, "gear", "Menu (Esc)");
		menu.SizeFlagsVertical = SizeFlags.ShrinkCenter;

		var row = Lay.Row(14, Badge.Of(s.Me.Silks, 42), name, Lay.Push(), tabs, Lay.Push(), place, money, stalls, menu);
		_bar.AddChild(Lay.Pad(row, 14, 4, 8, 2).Cover());
	}

	private static Control Figure(string icon, string text, Color color, string hint) =>
		Lay.Row(6, Icons.Icon(icon, 20, Skin.BrassLight), Say.Bold(text, 21, color)).Hint(hint);

	/// <summary>What the week will cost, so that nobody is surprised on Monday.</summary>
	private static string MoneyHint()
	{
		var s = Game.S;
		var feed = SeasonEngine.Upkeep * s.MyHorses.Count();
		var wages = s.Staff.Sum(m => Game.Content.StaffMember(m.Def).Wage);
		return $"Due on Monday: {Words.Money(feed)} for feed and stalls{(wages > 0 ? $" and {Words.Money(wages)} in wages" : "")}.";
	}

	public override void _UnhandledKeyInput(InputEvent input)
	{
		if (input is not InputEventKey { Pressed: true, Echo: false } key || Covered || _alone)
			return;
		if (key.Keycode == Key.Escape)
			Put(MenuSheet.Open(this));
		else if (key.Keycode is >= Key.F1 and <= Key.F5 && key.Keycode - Key.F1 < _tabs.Length)
			Open(_tabs[(int)(key.Keycode - Key.F1)].Name);
		else
			return;
		GetViewport().SetInputAsHandled();
	}
}
