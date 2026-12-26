using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core.Bots;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Figures;
using HorseGame.Mornings;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Road;
using HorseGame.Sales;
using HorseGame.Screens;
using HorseGame.Ui;

namespace HorseGame.Tests;

/// <summary>
/// Boots the real game and goes through it the way a player does: title page, every sheet, a new season, a week played by
/// clicking the actual controls, save and load, and then a whole season with every page opened in every phase. Any error
/// the engine or a script reports fails the test. Saves go to a folder of their own.
/// </summary>
public partial class SmokeTest : Node
{
	private readonly Watch _watch = new();
	private readonly List<string> _failures = [];
	private Main _main;

	/// <summary>Collects what would otherwise only scroll by in the console.</summary>
	private sealed partial class Watch : Logger
	{
		public readonly List<string> Errors = [];

		public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> backtraces)
		{
			if (errorType == (int)ErrorType.Warning)
				return;
			lock (Errors)
				Errors.Add($"{file}:{line} {code} {rationale}");
		}
	}

	public override async void _Ready()
	{
		OS.AddLogger(_watch);
		SaveFiles.Root = "user://smoke";
		foreach (var slot in Enumerable.Range(1, SaveFiles.Slots))
			SaveFiles.Delete(slot);
		SaveFiles.ForgetFame();
		Settings.CalmMotion = true;
		var started = Time.GetTicksMsec();
		try
		{
			await Title();
			await Week();
			await SaveAndLoad();
			await Mornings();
			await WholeSeason();
		}
		catch (Exception e)
		{
			_failures.Add(e.ToString());
		}
		_failures.AddRange(_watch.Errors.Distinct().Take(20));
		foreach (var failure in _failures)
			GD.Print("  FAIL ", failure);
		GD.Print(_failures.Count == 0 ? $"SMOKE PASS in {(Time.GetTicksMsec() - started) / 1000.0:0.0} s" : $"SMOKE FAIL: {_failures.Count}");
		GetTree().Quit(_failures.Count == 0 ? 0 : 1);
	}

	private void Check(bool good, string what)
	{
		if (!good)
			_failures.Add(what);
	}

	private async Task Frames(int count = 2)
	{
		for (var i = 0; i < count; i++)
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
	}

	/// <summary>Waits until something is there. By the clock: without a window, frames pass faster than the curtain falls.</summary>
	private async Task<T> Until<T>(Func<T> find, string what) where T : class
	{
		var end = Time.GetTicksMsec() + 20000;
		while (Time.GetTicksMsec() < end)
		{
			await Frames(1);
			if (find() is { } found)
			{
				await Frames(2);
				return found;
			}
		}
		throw new InvalidOperationException($"{what} never came");
	}

	/// <summary>Waits for a screen to come up behind the curtain.</summary>
	private Task<T> Screen<T>() where T : Control => Until(() => _main.GetChildren().OfType<T>().LastOrDefault(s => !s.IsQueuedForDeletion()), typeof(T).Name);

	private static IEnumerable<Button> ButtonsOf(Node node) => node.FindChildren("*", "Button", true, false).OfType<Button>().Where(b => !b.IsQueuedForDeletion() && b.IsVisibleInTree());

	private async Task Escape()
	{
		foreach (var down in new[] { true, false })
			GetTree().Root.PushInput(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = down });
		await Frames();
	}

	/// <summary>Presses the button with this text, as a click would.</summary>
	private async Task Press(Node inside, string text)
	{
		var button = ButtonsOf(inside).LastOrDefault(b => b.Text.StartsWith(text)) ?? throw new InvalidOperationException($"No button \"{text}\" on {inside.GetType().Name}");
		Check(!button.Disabled, $"\"{text}\" is barred: {button.TooltipText}");
		button.EmitSignal(BaseButton.SignalName.Pressed);
		await Frames();
	}

	/// <summary>Leafs through the catalogue: whoever's page is open is in the ring.</summary>
	private async Task Leaf(SeasonFrame frame)
	{
		var ring = frame.FindChildren("SalesRing", "", true, false).OfType<SalesRing>().Single();
		var lots = Game.S.Market.Select(m => m.Horse).ToList();
		Check(lots.Count > 1, "Hardly anything is for sale in the first week");
		for (var i = 0; i < lots.Count; i++)
		{
			if (i > 0)
				await Press(frame, (i + 1).ToString());
			Check(ring.Shown == lots[i], $"Lot {i + 1} is not in the ring");
		}
	}

	/// <summary>Reads the board with the leading trainers, and every leaf of what lies beside it.</summary>
	private async Task Read(SeasonFrame frame)
	{
		await Press(frame, "Standings");
		foreach (var leaf in new[] { "Horses to beat", "Results", "What you are playing for" })
		{
			ButtonsOf(frame).Single(b => b.TooltipText.StartsWith(leaf)).EmitSignal(BaseButton.SignalName.Pressed);
			await Frames();
		}
		var board = frame.FindChildren("NamesBoard", "", true, false).OfType<NamesBoard>().Single();
		board.ShowAt(60);
		Check(board.Hung.SequenceEqual(Game.S.Standings().Where(x => !x.Small)), "The names do not hang in the order of the standings");
	}

	/// <summary>Turns over the leaves of a horse's album, looks up a relative and comes back, and walks round the horse.</summary>
	private async Task Browse(SeasonFrame frame, Horse horse)
	{
		frame.OpenHorse(horse.Id);
		await Frames();
		HorseAlbum Album() => frame.FindChildren("HorseAlbum*", "", true, false).OfType<HorseAlbum>().Single(a => !a.IsQueuedForDeletion());
		var table = Album().FindChildren("Turntable", "", true, false).OfType<Turntable>().Single();
		table.Look(120, 10, 0.8f);
		await Frames(2);
		ButtonsOf(Album()).Single(b => b.TooltipText.StartsWith("Its family")).EmitSignal(BaseButton.SignalName.Pressed);
		await Frames();
		var kin = Game.S.Horses.Where(h => h.Id != horse.Id && (h.Sire == horse.Sire || h.DamSire == horse.DamSire)).ToList();
		var tree = Album().FindChildren("*", "Control", true, false).OfType<FamilyTree>().Single();
		if (kin.Count > 0)
		{
			tree.Visit(kin[0].Id);
			await Frames();
			await Press(Album(), $"Back to {horse.Name}");
			Check(Album().FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text.Contains(horse.Dam)), "The album did not come back from a relative");
		}
		if (horse.Lines.Count > 0)
		{
			Album().Enlarge(horse.Lines.Count - 1);
			await Frames();
			await Press(frame, "Back to the album");
		}
		await Press(frame, "Close");
	}

	/// <summary>Every kind of card in the deck hangs in the tack room, equal ones over each other.</summary>
	private void OnTheWall(SeasonFrame frame)
	{
		var room = frame.FindChildren("*", "Node3D", true, false).OfType<TackRoom>().Single(r => !r.IsQueuedForDeletion());
		Check(room.Board.Piles.Count == Game.Engine.Deck.Select(c => (c.Def, c.Refined)).Distinct().Count(), $"{room.Board.Piles.Count} piles of cards hang in the tack room");
	}

	/// <summary>Lets the first of the crew go, by the slip on the bench. The card that came along leaves the wall.</summary>
	private async Task LetGo(SeasonFrame frame)
	{
		frame.Open("Deck & Crew");
		await Frames();
		OnTheWall(frame);
		var (crew, cards) = (Game.S.Staff.Count, Game.Engine.Deck.Count());
		await Press(frame, "Let go");
		await Press(frame, "Let them go");
		Check(Game.S.Staff.Count == crew - 1 && Game.Engine.Deck.Count() == cards - 1, "Nobody was let go");
		OnTheWall(frame);
	}

	/// <summary>The picture behind the title is built bit by bit once the words are there. Then the horse wears the number of whatever is pointed at.</summary>
	private async Task Daybreak(TitleScreen title)
	{
		await Until(() => title.FindChildren("Camera", nameof(Camera3D), true, false).FirstOrDefault(), "The picture behind the title");
		await Frames(20);
		foreach (var line in ButtonsOf(title))
			line.EmitSignal(Control.SignalName.MouseEntered);
		await Frames();
	}

	private async Task Title()
	{
		_main = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Main>();
		GetTree().Root.CallDeferred(Node.MethodName.AddChild, _main);
		await Frames(3);
		var title = await Screen<TitleScreen>();
		await Daybreak(title);
		foreach (var sheet in new[] { "How to play", "Options" })
		{
			await Press(title, sheet);
			await Press(title, "Close");
		}
		await Press(title, "New season");
		var setup = await Screen<NewSeasonScreen>();
		await Escape();
		await Until(() => IsInstanceValid(setup) ? null : _main, "Leaving the choice of a barn with Escape");
		title = await Screen<TitleScreen>();
		await Press(title, "New season");
		setup = await Screen<NewSeasonScreen>();
		// Every barn is looked at, and the first one taken.
		var yard = setup.FindChildren("Fitting", "", true, false).OfType<Fitting>().Single();
		for (var i = Game.Content.Barns.Count - 1; i >= 0; i--)
		{
			setup.Choose(Game.Content.Barns[i]);
			await Frames();
			Check(yard.Names.Count == Game.Content.Barns[i].Horses.Count, $"{Game.Content.Barns[i].Name} shows {yard.Names.Count} horses");
		}
		foreach (var pattern in ButtonsOf(setup).Where(b => b.Text == "" && b.Icon != null).ToList())
			pattern.EmitSignal(BaseButton.SignalName.Pressed);
		// Always the same season, so that a failure can be looked at again.
		var number = setup.FindChildren("*", "LineEdit", true, false).OfType<LineEdit>().Last(f => f.IsVisibleInTree());
		number.Text = "4711";
		var before = yard.Names[0];
		number.EmitSignal(LineEdit.SignalName.TextChanged, "4711");
		await Until(() => yard.Names[0] != before ? yard : null, "The horses of another season number");
		var promised = yard.Names.ToList();
		await Press(setup, "Open the barn");
		await Screen<SeasonFrame>();
		Check(Game.S.Seed == 4711, $"The season number was not taken: {Game.S.Seed}");
		Check(Game.S.MyHorses.Select(h => h.Name).SequenceEqual(promised), $"Other horses came than stood at the doors: {string.Join(", ", promised)}");
	}

	private async Task Week()
	{
		var frame = await Screen<SeasonFrame>();
		Check(SaveFiles.Exists(1), "The new season was not saved");
		var s = Game.S;

		// The foreman's notes, one after another.
		for (var i = 0; i < 3; i++)
			await Press(frame, "All right");

		// Play every card that can be played, on the first horse that may have it, by clicking card and horse.
		var barn = frame.FindChildren("*", "Control", true, false).OfType<BarnPage>().First();
		var played = 0;
		foreach (var card in s.Hand.ToList())
		{
			if (Game.Engine.WhyNot(card) != null)
				continue;
			var target = Game.Engine.Def(card).Target;
			var horses = s.MyHorses.Where(h => Game.Engine.WhyNot(card, h) == null).ToList();
			if (target is Core.Content.CardTarget.Horse or Core.Content.CardTarget.Several && horses.Count == 0)
				continue;
			frame.FindChildren("*", "Control", true, false).OfType<CardView>().First(v => v.Card == card).Pressed();
			await Frames();
			if (target == Core.Content.CardTarget.Horse)
				barn.Click(horses[0]);
			else if (target == Core.Content.CardTarget.Several)
			{
				foreach (var horse in horses.Take(Game.Engine.Def(card).Count))
					barn.Click(horse);
				if (s.Hand.Contains(card))
					await Press(barn, "Send them out");
			}
			else
				await Press(barn, "Play it");
			await Frames();
			Check(!s.Hand.Contains(card), $"{card.Def} was clicked but not played");
			played++;
		}
		Check(played > 0, "Not one card could be played in the first week");

		// Enter a horse from the condition book, and look at everything on the way.
		foreach (var tab in new[] { "Sales", "Standings", "Deck & Crew", "Condition Book" })
		{
			await Press(frame, tab);
			if (tab == "Sales")
				await Leaf(frame);
			if (tab == "Standings")
				await Read(frame);
			if (tab == "Deck & Crew")
				OnTheWall(frame);
		}
		foreach (var part in new[] { "Stakes calendar", "Week 2", "This week", "The field", "Your horses" })
			await Press(frame, part);
		var (race, runner) = (from r in s.ThisWeek from h in s.MyHorses where Game.Engine.WhyNotEnter(h, r) == null orderby Core.Season.Advice.Margin(h, r) descending select (r, h)).First();
		frame.OpenRace(race.Id, runner.Id);
		await Frames();
		// Every horse that may run has a button. This runner's is on the panel with its name.
		var panel = frame.FindChildren("*", "PanelContainer", true, false).Where(p => p.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == runner.Name) && ButtonsOf(p).Any(b => b.Text.StartsWith("Enter"))).MinBy(p => ButtonsOf(p).Count());
		await Press(panel ?? frame, "Enter");
		if (s.EnteredIn(runner.Id) == null)
			await Press(frame, "Enter anyway"); // a tag well below what the horse is worth is asked about first
		Check(s.EnteredIn(runner.Id) == race, "The entry was not taken");
		await Browse(frame, runner);

		await Press(frame, "Barn");
		await Press(frame, "Go racing");
		if (s.Phase == Phase.Planning)
			await Press(frame, "Go on to Saturday");
		Check(s.Phase == Phase.RaceDay, "Saturday did not come");
		// In the paddock the rider can still be told something else.
		var orders = race.Entries.First(e => e.Horse == runner.Id).Tactics;
		var other = orders.Position == PositionCall.Settle ? ("Sit close", PositionCall.Stalk) : ("Settle", PositionCall.Settle);
		await Press(frame, other.Item1);
		Check(race.Entries.First(e => e.Horse == runner.Id).Tactics.Position == other.Item2, "The rider did not take the order");
		await WatchRace(frame, "Riders up");
		Check(Game.Engine.Outcomes.Count == 1, "The race was not run");
		await WatchRace(frame, "Watch it again");
		Check(Game.Engine.Outcomes.Count == 1, "Watching a race again ran it again");
		// The index at the edge of the program: another race, and back.
		foreach (var number in new[] { s.ThisWeek.First(r => r != race).Number, race.Number })
			await Press(frame, number.ToString());
		await Press(frame, "Home to the barn");
		Check(s.Phase == Phase.Evening, "The evening did not come");
		// The paper is about the race of today, and says so in its largest type.
		var paper = Paper.Of(s, Game.Content.Track(Game.Content.Meet(s.Week).Track).Name);
		Check(paper.Horse?.Id == runner.Id, $"The paper is about {paper.Horse?.Name ?? "nobody"}");
		Check(frame.FindChildren("*", "Label", true, false).Cast<Label>().Any(l => l.Text.Replace('\n', ' ') == paper.Headline), $"\"{paper.Headline}\" is not on the front page");
		await Read(frame);
		await Press(frame, "Evening");
		if (s.Offer.Count > 0)
			await Press(frame, "None of these");
		await Press(frame, "On to week 2");
		Check(s.Week == 2 && s.Phase == Phase.Planning, "Week 2 did not come");
	}

	/// <summary>Looks at a race: some of the start, a bit from every camera, the end, a replay, and the result board.</summary>
	private async Task WatchRace(SeasonFrame frame, string button)
	{
		await Press(frame, button);
		var race = await Until(() => frame.FindChildren("*", "Control", true, false).OfType<RaceView>().FirstOrDefault(), "The race");
		await Frames(20);
		race.Speed = 4;
		foreach (var camera in Enum.GetValues<CameraChoice>())
		{
			race.Camera = camera;
			foreach (var at in new[] { -1.0, 3, 20, 45 })
			{
				race.Seek(at);
				await Frames(3);
			}
		}
		await Press(race, "To the end");
		await Press(race, "Replay");
		await Press(race, "To the end");
		await Press(race, "Continue");
		await Until(() => IsInstanceValid(race) ? null : ButtonsOf(frame).FirstOrDefault(b => b.Text == "Watch it again"), "The chart after the race");
	}

	private async Task SaveAndLoad()
	{
		var frame = await Screen<SeasonFrame>();
		var before = Saves.Write(Game.S);
		frame.Put(MenuSheet.Open(frame));
		await Frames();
		await Press(frame, "Save and go to the title page");
		var title = await Screen<TitleScreen>();
		await Daybreak(title);
		await Press(title, "Continue");
		await Screen<SeasonFrame>();
		Check(Saves.Write(Game.S) == before, "The season that was loaded is not the one that was saved");
	}

	/// <summary>Every training card is played at its place, for a horse, for two and for a barn without any. An error of the engine fails the test.</summary>
	private async Task Mornings()
	{
		foreach (var name in Game.Content.Cards.Select(c => c.Id).Concat(Game.Content.Events.Select(e => "letters/" + e.Id)).Append("letters/no_runners")
			.Concat(Game.Content.Stakes.Select(d => Prints.Race(d.Name))).Concat(Game.Content.Meets.Where(m => m.FirstWeek > 0).Select(m => "courses/" + m.Track)))
			Check(Prints.Of(name) != null, $"{name} has no print");
		foreach (var person in Game.Content.Trainers.Select(t => t.Trainer).Concat(Game.Content.Jockeys.Select(j => j.Name)).Concat(Game.Content.Names.People).Append("Dot").Append(Portrait.You))
			Check(Faces.All.Contains(person) && Prints.Of("faces/" + Faces.File(person)) != null, $"{person} has no portrait");
		var (meet, mine) = (Game.Content.Meet(Game.S.Week), Lodger.Mine);
		var cards = Game.Content.Cards.ToLookup(c => Scenes.Of(c.Id));
		foreach (var where in Enum.GetValues<Where>())
		{
			var place = Scenes.Build(where, Game.Content.Track(meet.Track), Foliage.Of(meet.Id), YardPlan.Now, mine);
			AddChild(place);
			Check(cards[where].Any(), $"No card is played at the place {where}");
			foreach (var (card, i) in cards[where].Select((c, i) => (c, i)))
			{
				var horses = i % 3;
				place.Play(card.Id, new Party(mine[..horses], horses == 0 ? [] : mine[horses..], Game.S.Me.Silks, 5));
				Check(place.Scene.Seconds is > 2 and < 6, $"The scene of {card.Id} takes {place.Scene.Seconds} s");
				foreach (var at in new[] { 0, 1.6, place.Scene.Seconds + 0.3 })
					place.ShowAt(at);
			}
			await Frames(1);
			place.Rest();
			place.QueueFree();
		}
	}

	/// <summary>Lays a letter aside, takes it up again from the barn and answers it.</summary>
	private async Task Letter(SeasonFrame frame)
	{
		var (engine, def) = (Game.Engine, Game.Engine.EventNow);
		await Press(frame, "Look at the horses first");
		Check(ButtonsOf(frame).All(b => !b.Text.StartsWith("Go racing") && !b.Text.StartsWith("End the week")), "The week can be ended with a letter unanswered");
		await Press(frame, $"Answer: {def.Title}");
		var choice = Enumerable.Range(0, def.Choices.Count).Last(i => engine.WhyNotChoose(i) == null);
		var row = frame.FindChildren("*", "PanelContainer", true, false).OfType<PanelContainer>().Last(p => p.MouseDefaultCursorShape == Control.CursorShape.PointingHand && p.FindChildren("*", "Label", true, false).OfType<Label>().Any(l => l.Text == def.Choices[choice].Text));
		row.EmitSignal(Control.SignalName.GuiInput, new InputEventMouseButton { Pressed = true, ButtonIndex = MouseButton.Left });
		await Frames();
		Check(Game.S.Event.Choice == choice, $"\"{def.Choices[choice].Text}\" was clicked and not chosen");
		if (Game.S.Offer.Count > 0)
			engine.SkipCard();
	}

	/// <summary>Takes on whoever can be paid, from the papers on the map between two meets, looks at the whole way, and loads the vans.</summary>
	private async Task Road(SeasonFrame frame)
	{
		frame.Open("Between Meets");
		await Frames();
		var map = frame.FindChildren("RoadMap", "", true, false).OfType<RoadMap>().Single(m => !m.IsQueuedForDeletion());
		foreach (var seconds in new[] { 0.5f, 4, 7.5f, 10.4f })
		{
			map.ShowTrip(seconds);
			await Frames(1);
		}
		var (crew, cards) = (Game.S.Staff.Count, Game.Engine.Deck.Count());
		while (ButtonsOf(frame).LastOrDefault(b => b.Text == "Hire") is { Disabled: false })
			await Press(frame, "Hire");
		Check(Game.S.Staff.Count > crew && Game.Engine.Deck.Count() - cards == Game.S.Staff.Count - crew, "Nobody was hired");
		await Press(frame, "Refine a card");
		await Press(frame, "Close");
		var week = Game.S.Week;
		await Press(frame, "Load the vans");
		await Until(() => Game.S.Phase == Phase.Planning ? frame : null, "The next meet");
		Check(Game.S.Week == week + 1 && frame.TabNames.Contains("Barn"), "The vans did not arrive at the next track");
	}

	/// <summary>A bot plays on while every page of every phase is drawn, from the first morning to the yearbook.</summary>
	private async Task WholeSeason()
	{
		var bot = new SeasonBot(Game.Engine, BotPlan.All.First(p => p.Name == "careful"), 11);
		int steps = 0, letters = 0;
		bool gone = false, driven = false;
		while (Game.S.Phase != Phase.Over && steps++ < 400)
		{
			var frame = new SeasonFrame();
			AddChild(frame);
			await Frames(1);
			if (Game.S.Event is { Choice: < 0 } && letters++ < 3)
				await Letter(frame);
			foreach (var tab in frame.TabNames.ToList())
			{
				frame.Open(tab);
				if (steps % 3 == 0)
					await Frames(1);
			}
			if (!gone && Game.S.Phase == Phase.Planning && Game.S.Staff.Count > 1)
			{
				await LetGo(frame);
				gone = true;
			}
			// Once by hand; the other time the bot hires people and works on the deck.
			if (!driven && Game.S.Phase == Phase.Break && Game.S.Week >= SeasonEngine.Breaks[^1] && Game.S.MyHorses.Count() <= Game.S.Stalls)
			{
				await Road(frame);
				driven = true;
			}
			foreach (var horse in Game.S.MyHorses.Take(2))
				frame.OpenHorse(horse.Id);
			await Frames(1);
			frame.QueueFree();
			bot.Step();
		}
		Check(Game.S.Phase == Phase.Over, "The season never ended");
		Check(letters > 0, "Not one letter came in a whole season");
		Check(gone, "There was never a crew to let anybody go from");
		Check(driven, "The vans were never loaded by hand");
		GD.Print($"  season: {Game.S.Ending} in week {Game.S.Week}, {Game.S.Me.Wins} wins, {steps} steps");
		var end = new EndScreen();
		AddChild(end);
		await Frames(3);
		Check(SaveFiles.HallOfFame().Count == 1, "No plaque for the finished season");
		for (var leaf = 2; leaf >= 0; leaf--)
		{
			end.Turn(leaf);
			await Frames(1);
		}
		Check(Game.S.Pictures.Count == Game.S.Me.Wins, $"{Game.S.Pictures.Count} photos for the wall, but {Game.S.Me.Wins} wins");
		foreach (var index in Enumerable.Range(0, Game.S.Pictures.Count).Where(i => i == 0 || i == Game.S.Pictures.Count - 1))
		{
			end.Enlarge(index);
			await Frames(1);
		}
		end.QueueFree();
	}
}
