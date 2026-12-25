using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Bots;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;

namespace HorseGame.Tests;

/// <summary>
/// Defects found by the review of December 2026, one test each. Each fails while its defect is there and says what a
/// player would meet.
/// </summary>
public static class ReviewTests
{
	private static Horse Mine(SeasonEngine engine) => engine.S.MyHorses.First();

	private static Card Deal(SeasonEngine engine, string def, bool refined = false)
	{
		var card = new Card { Id = engine.S.NextCard++, Def = def, Refined = refined };
		engine.S.Hand.Add(card);
		return card;
	}

	// ---- Dead ends ----

	/// <summary>An event has to be answered before anything else can be done, so there must always be an answer.</summary>
	[Test]
	public static void EveryEventCanBeAnsweredInDebt()
	{
		var stuck = new List<string>();
		foreach (var def in Shared.Content.Events)
		{
			var engine = Shared.FirstMorning(1);
			engine.S.Money = -300;
			engine.S.Event = new PendingEvent { Def = def.Id };
			if (Enumerable.Range(0, def.Choices.Count).All(i => engine.WhyNotChoose(i) != null))
				stuck.Add(def.Id);
		}
		Check.That(stuck.Count == 0, $"with $300 of debt {stuck.Count} of {Shared.Content.Events.Count} events have no answer left, not even the free ones");
	}

	/// <summary>The same as it comes about in play: the feed bill takes the account below zero on the morning of a letter.</summary>
	[Test]
	public static void TheWeekToPutItRightCanBePlayed()
	{
		int overdrawn = 0, stuck = 0;
		for (ulong seed = 1; seed <= 40; seed++)
		{
			var engine = Shared.FirstMorning(seed);
			engine.GoRacing();
			engine.EndRaceDay();
			engine.S.Money = 1500;
			engine.NextWeek();
			if (engine.S.Phase != Phase.Planning || engine.S.Money >= 0)
				continue;
			overdrawn++;
			for (var i = 0; engine.EventNow != null && i < engine.EventNow.Choices.Count; i++)
				engine.Choose(i);
			if (engine.GoRacing() != null)
				stuck++;
		}
		Check.That(stuck == 0, $"on {stuck} of {overdrawn} mornings with the account just overdrawn the week cannot be played at all");
	}

	/// <summary>The first two refinements of a break cost nothing, so debt is no reason to refuse them.</summary>
	[Test]
	public static void FreeRefinementsAreFreeInDebt()
	{
		var engine = Shared.FirstMorning(1);
		engine.S.Phase = Phase.Break;
		engine.S.Refinements = 2;
		engine.S.Money = -300;
		Check.Equal(0, engine.RefineCost, "price of the first refinement");
		Check.Equal(null, engine.Refine(engine.Deck.First(c => c.Def == "steady_gallop").Id), "refining for nothing");
	}

	// ---- The same decisions, the same season ----

	/// <summary>Margins feed what a race takes out of a horse, what is learned from it, and the win pictures.</summary>
	[Test]
	public static void WatchingARaceDoesNotChangeItsMargins()
	{
		double worst = 0, quiet = 0, watched = 0;
		for (ulong seed = 1; seed <= 20; seed++)
		{
			var a = RaceSim.Run(Shared.Field(8, seed));
			var b = RaceSim.RunRecorded(Shared.Field(8, seed)).Result;
			for (var i = 1; i < a.Runners.Count; i++)
			{
				worst = Math.Max(worst, Math.Abs(a.Runners[i].Behind - b.Runners[i].Behind));
				quiet += a.Runners[i].Behind;
				watched += b.Runners[i].Behind;
			}
		}
		Check.That(worst < 0.01, $"the same race, watched and not: margins differ by up to {worst:0.0} lengths, and are {1 - watched / quiet:0%} smaller when watched");
	}

	[Test]
	public static void WatchingRaceDayDoesNotChangeTheSeason()
	{
		var engine = Shared.FirstMorning(5);
		new SeasonBot(engine, Shared.Plan("careful"), 5).PlanWeek();
		engine.GoRacing();
		var morning = Saves.Write(engine.S);
		SeasonEngine Day(bool watch)
		{
			var day = SeasonEngine.Resume(Shared.Content, Saves.Read(morning));
			foreach (var race in day.S.ThisWeek.ToList())
				day.Run(race.Id, watch);
			day.EndRaceDay();
			return day;
		}
		var (watched, not) = (Day(true), Day(false));
		var apart = watched.S.Horses.Zip(not.S.Horses).Count(p => Math.Abs(p.First.Freshness - p.Second.Freshness) > 1e-6);
		Check.That(Saves.Write(watched.S) == Saves.Write(not.S), $"the same race day, watched and skipped, leaves {apart} horses with another freshness");
	}

	/// <summary>Saved, closed and opened again at every step, the season goes on as if nothing had happened.</summary>
	[Test]
	public static void ASeasonSurvivesBeingClosedAtEveryStep()
	{
		foreach (var name in new[] { "claiming", "young" })
		{
			var plan = Shared.Plan(name);
			var straight = Shared.NewSeason(31, plan.Barn);
			var closed = SeasonEngine.Resume(Shared.Content, Saves.Read(Saves.Write(straight.S)));
			for (ulong step = 1; straight.S.Phase != Phase.Over && step < 200; step++)
			{
				var where = $"{name}, week {straight.S.Week}, {straight.S.Phase}";
				if (straight.S.Phase == Phase.Planning)
				{
					// The bot's own dice are fresh every step, so both seasons see the same decisions.
					new SeasonBot(straight, plan, step).PlanWeek();
					new SeasonBot(closed, plan, step).PlanWeek();
					closed = SeasonEngine.Resume(Shared.Content, Saves.Read(Saves.Write(closed.S)));
					straight.GoRacing();
					closed.GoRacing();
				}
				else
				{
					new SeasonBot(straight, plan, step).Step();
					new SeasonBot(closed, plan, step).Step();
				}
				var (a, b) = (Saves.Write(straight.S), Saves.Write(closed.S));
				Check.That(a == b, $"{where}: closed and opened again it is another season, at {Apart(a, b)}");
				closed = SeasonEngine.Resume(Shared.Content, Saves.Read(b));
			}
		}
	}

	private static string Apart(string a, string b)
	{
		var i = 0;
		while (i < a.Length && i < b.Length && a[i] == b[i])
			i++;
		var from = Math.Max(0, i - 60);
		return $"\"{a.Substring(from, Math.Min(120, a.Length - from))}\" / \"{b.Substring(from, Math.Min(120, b.Length - from))}\"";
	}

	/// <summary>Closing the game in the middle of race day must not give a race another try with other orders.</summary>
	[Test]
	public static void ARaceThatWasRunStaysRun()
	{
		var engine = Shared.FirstMorning(5);
		engine.KeepsMorning = true;
		var bot = new SeasonBot(engine, Shared.Plan("careful"), 5);
		bool Ours(RaceCard race) => race.Entries.Exists(e => engine.S.Horse(e.Horse).Stable == SeasonState.Mine);
		while (engine.S.Phase != Phase.RaceDay || !engine.S.ThisWeek.Any(Ours))
			bot.Step();
		var race = engine.S.ThisWeek.First(Ours);
		var horse = race.Entries.First(e => engine.S.Horse(e.Horse).Stable == SeasonState.Mine).Horse;
		engine.SetTactics(horse, new Tactics { Position = PositionCall.Lead });
		var seen = engine.Run(race.Id);
		var again = SeasonEngine.Resume(Shared.Content, Saves.Read(Saves.Write(engine.Document())));
		Check.That(again.Outcomes.TryGetValue(race.Id, out var same) && same.Recording != null && same.Reviews.Count == seen.Reviews.Count, "opened again, the race is run and can be watched");
		Check.That(again.SetTactics(horse, new Tactics()) != null, "and its orders stand");
		Check.That(Saves.Write(engine.Document()) == Saves.Write(again.Document()), "saved again it is the same save");
		engine.EndRaceDay();
		again.EndRaceDay();
		Check.That(Saves.Write(engine.S) == Saves.Write(again.S), "and the day ends the same way");
	}

	/// <summary>A horse claimed on Saturday must not be sold on Monday for more than it cost: that was money for nothing.</summary>
	[Test]
	public static void ANewHorseIsNotAQuickProfit()
	{
		var engine = Shared.FirstMorning(1);
		var horse = Mine(engine);
		var plain = engine.SalePrice(horse);
		(horse.PaidFor, horse.WeeksHere) = (plain / 2, 1);
		Check.Equal(plain / 2, engine.SalePrice(horse), "for a month nobody pays more than you did");
		horse.WeeksHere = 5;
		Check.Equal(plain, engine.SalePrice(horse), "after that it is worth what it is worth");
	}

	// ---- What the screen says ----

	/// <summary>The stall card shows the chance of a setback before a card is played. It should be the chance that is taken.</summary>
	[Test]
	public static void TheShownRiskIsTheRiskTaken()
	{
		var told = new List<string>();
		foreach (var (def, fresh) in new[] { ("breeze_five", 60.0), ("breeze_five", 50.0), ("bullet_work", 50.0) })
		{
			var engine = Shared.FirstMorning(3);
			var s = engine.S;
			var horse = s.MyHorses.First(h => h.Age > 2);
			horse.Quirks.Clear();
			s.Event = null;
			double shown = 0;
			var hurt = 0;
			const int mornings = 6000;
			for (var i = 0; i < mornings; i++)
			{
				(horse.Fitness, horse.Freshness, horse.Edge, horse.Setback, horse.Watch) = (72, fresh, 40, null, false);
				s.Hand.Clear();
				s.Discard.Clear();
				// Another length of the log is another roll of the dice.
				s.Log.Clear();
				for (var n = 0; n < i; n++)
					s.Log.Add(new Played { Card = "steady_gallop" });
				s.Sets = 5;
				var card = Deal(engine, def);
				shown = engine.Look(horse, null, card).Risk;
				Check.Equal(null, engine.Play(card.Id, horse.Id), "playing the work");
				if (horse.Setback != null)
					hurt++;
			}
			var taken = hurt / (double)mornings;
			if (Math.Abs(taken - shown) > 0.01)
				told.Add($"{def} at freshness {fresh:0}: {shown:0.0%} on the screen, {taken:0.0%} in {mornings} mornings");
		}
		Check.That(told.Count == 0, string.Join("; ", told));
	}

	/// <summary>A horse that lost lengths by its condition did not come to the race "exactly right".</summary>
	[Test]
	public static void AConditionThatCostTheRaceIsNotExactlyRight()
	{
		var wrong = new List<string>();
		for (ulong seed = 1; seed <= 12; seed++)
		{
			var engine = Shared.FirstMorning(seed);
			var s = engine.S;
			s.Event = null;
			foreach (var horse in s.MyHorses.ToList())
			{
				if (s.ThisWeek.FirstOrDefault(r => engine.WhyNotEnter(horse, r) == null) is not { } race || engine.Enter(horse.Id, race.Id) != null)
					continue;
				horse.Routine = Routine.Easy;
				(horse.Fitness, horse.Freshness, horse.Edge) = (63, 85, 74);
			}
			engine.GoRacing();
			foreach (var race in s.ThisWeek.ToList())
				foreach (var review in engine.Run(race.Id, record: false).Reviews)
					if (review.Reasons.Find(r => r.What == "Condition") is { Lengths: < 0 } reason && reason.Text.StartsWith("Came to the race exactly right"))
						wrong.Add($"{reason.Lengths:0.0} lengths: \"{reason.Text}\"");
		}
		Check.That(wrong.Count == 0, $"{wrong.Count} reviews like {wrong.FirstOrDefault()}");
	}

	/// <summary>"Half Cups" is sold as blinkers without the drawback.</summary>
	[Test]
	public static void HalfCupsDoNotMakeAHorsePull()
	{
		double Keen(bool worn, bool refined)
		{
			var engine = Shared.FirstMorning(2);
			engine.S.Event = null;
			engine.S.Sets = 5;
			var horse = Mine(engine);
			if (worn)
				Check.Equal(null, engine.Play(Deal(engine, "blinkers", refined).Id, horse.Id), "fitting them");
			var race = engine.S.ThisWeek.First();
			return Preparation.Profile(engine.Content, horse, race, Going.Fast, 120, 0, 1).Keen;
		}
		Check.That(Effects.Resolve(Shared.Content.Card("blinkers"), false).Rule.Contains("settles less easily") && !Effects.Resolve(Shared.Content.Card("blinkers"), true).Rule.Contains("settle"), "the refined card no longer says that the horse settles less easily");
		Check.Near(Keen(false, false), Keen(true, true), 0.001, $"pull in half cups (full ones give {Keen(true, false):0.00})");
	}

	/// <summary>"Five youngsters who have never seen a starting gate."</summary>
	[Test]
	public static void TheNurseryHasNeverSeenAStartingGate()
	{
		int raced = 0, won = 0, starts = 0, horses = 0;
		for (ulong seed = 1; seed <= 12; seed++)
			foreach (var horse in Shared.FirstMorning(seed, "nursery").S.MyHorses)
			{
				horses++;
				raced += horse.Lines.Count > 0 ? 1 : 0;
				starts += horse.Lines.Count;
				won += horse.Career().Wins > 0 ? 1 : 0;
			}
		Check.That(raced == 0, $"on the first morning {raced} of the {horses} unraced youngsters of 12 nurseries have {starts} starts behind them, and {won} have already won");
	}

	/// <summary>"A week off", says the vet on Saturday night. On Monday the horse should still be off.</summary>
	[Test]
	public static void AWeekOffIsAWeekOff()
	{
		int coughs = 0, away = 0;
		for (ulong seed = 1; seed <= 10; seed++)
		{
			var engine = Shared.FirstMorning(seed);
			engine.S.CoughRisk = 2; // everybody catches it
			engine.GoRacing();
			engine.EndRaceDay();
			var ill = engine.S.MyHorses.Where(h => h.Setback is { Name: "a cough", Weeks: 1 }).ToList();
			coughs += ill.Count;
			engine.NextWeek();
			away += ill.Count(h => h.Off);
		}
		Check.That(coughs > 0 && away == coughs, $"of {coughs} horses that caught the cough and got a week off on Saturday, {coughs - away} are back in work on Monday and may race that week: \"Coughing Next Door\" threatens nothing");
	}

	/// <summary>"The number is where Saturday finds it", says the stall card.</summary>
	[Test]
	public static void EveryCareerCanBeRead()
	{
		int blank = 0, seen = 0, away = 0, won = 0;
		for (ulong seed = 1; seed <= 4; seed++)
		{
			var plan = BotPlan.All[(int)seed % BotPlan.All.Length];
			var engine = SeasonEngine.Start(Shared.Content, new SeasonOptions { Seed = seed, Barn = plan.Barn });
			var bot = new SeasonBot(engine, plan, seed);
			while (engine.S.Phase != Phase.Over && engine.S.Week <= 9)
			{
				if (engine.S.Phase == Phase.Planning)
					foreach (var horse in engine.S.ThisWeek.SelectMany(r => r.Entries).Select(e => e.Horse).Concat(engine.S.Market.Select(m => m.Horse)).Distinct().Select(engine.S.Horse))
					{
						var elsewhere = horse.Lines.Where(l => l.Track == "LRK").ToList();
						seen++;
						blank += horse.Career().Starts > 0 && horse.Lines.Count == 0 ? 1 : 0;
						away += elsewhere.Count > 0 ? 1 : 0;
						won += elsewhere.Count(l => l.Finish == 1);
					}
				bot.Step();
			}
		}
		Check.That(blank == 0, $"{blank} of {seen} horses in the program and at the sales have a career nobody can read");
		Check.That(away > 0 && won == 0, $"{away} of them have run elsewhere, and none of those races was a win: {won}");
	}

	[Test]
	public static void SaturdayFindsTheHorseWhereTheBarnSays()
	{
		var apart = new List<string>();
		foreach (var way in new[] { "a Blowout played before the entry", "the second week of a refined Point for a Race" })
		{
			var engine = Shared.FirstMorning(1);
			var s = engine.S;
			while (s.Week < 3)
			{
				s.Event = null;
				engine.GoRacing();
				engine.EndRaceDay();
				engine.NextWeek();
			}
			s.Event = null;
			s.Sets = 5;
			var (horse, race) = (from h in s.MyHorses from r in s.ThisWeek where engine.WhyNotEnter(h, r) == null select (h, r)).First();
			(horse.Fitness, horse.Freshness, horse.Edge, horse.Routine) = (60, 80, 20, Routine.Easy);
			// The card says what the barn knows. Habits that nobody has noticed yet may still make a difference.
			horse.Known.Temper = 1;
			foreach (var quirk in horse.Quirks)
				horse.Known.Quirks[quirk] = 1;
			if (way.StartsWith("a Blowout"))
				engine.Play(Deal(engine, "blowout").Id, horse.Id);
			else
			{
				engine.Play(Deal(engine, "point_for_race", refined: true).Id, horse.Id);
				horse.PointedAt = s.Week - 1; // it did not run after two weeks, and this is the third
			}
			engine.Enter(horse.Id, race.Id);
			var said = engine.Look(horse);
			engine.GoRacing();
			if (Math.Abs(said.Edge - horse.Edge) > 0.5 || Math.Abs(said.Fitness - horse.Fitness) > 0.5 || Math.Abs(said.Freshness - horse.Freshness) > 0.5)
				apart.Add($"after {way} the card says fitness {said.Fitness:0}, freshness {said.Freshness:0}, edge {said.Edge:0}, and the horse runs with {horse.Fitness:0}, {horse.Freshness:0}, {horse.Edge:0}");
		}
		Check.That(apart.Count == 0, string.Join("; ", apart));
	}

	/// <summary>The vet will not pass a horse below 35 to race, whenever it was entered.</summary>
	[Test]
	public static void NobodyRunsAHorseTheVetWouldScratch()
	{
		var engine = Shared.FirstMorning(1);
		var s = engine.S;
		s.Event = null;
		var (horse, race) = (from h in s.MyHorses from r in s.ThisWeek where engine.WhyNotEnter(h, r) == null select (h, r)).First();
		(horse.Freshness, horse.Routine) = (18, Routine.Gallops);
		Check.That(engine.WhyNotEnter(horse, race) != null, "at freshness 18 and on gallops the vet says no");
		engine.SetRoutine(horse.Id, Routine.Rest);
		Check.Equal(null, engine.Enter(horse.Id, race.Id), "entered while on rest");
		engine.SetRoutine(horse.Id, Routine.Gallops);
		engine.GoRacing();
		Check.That(s.EnteredIn(horse.Id) == null || horse.Freshness >= Condition.FitToRun, $"entered on rest and put back to gallops, it goes to the gate with freshness {horse.Freshness:0}, below the {Condition.FitToRun:0} the vet asks for");
	}

	/// <summary>Somebody hired between meets who is let go before the first Monday was never paid, but has done the job.</summary>
	[Test]
	public static void StaffAreNotForNothing()
	{
		var engine = Shared.FirstMorning(1, "claiming");
		var s = engine.S;
		s.Phase = Phase.Break;
		s.Applicants.Add(new StaffMember { Def = "agent", Name = "Agent" });
		var horse = s.MyHorses.MaxBy(engine.SalePrice);
		var (before, money) = (engine.SalePrice(horse), s.Money);
		engine.Hire("agent");
		var after = engine.SalePrice(horse);
		engine.Sell(horse.Id);
		engine.LetGo("agent");
		Check.That(after == before || s.Money < money + after, $"hired for the afternoon and let go again for nothing, the agent sells a ${before:N0} horse for ${after:N0}");
	}

	// ---- The player must not be told what nobody knows ----

	/// <summary>Holding a card over a horse whose temperament nobody knows yet must not give it away.</summary>
	[Test]
	public static void APreviewDoesNotTellTheTemperament()
	{
		var shown = new Dictionary<string, List<Temperament>>();
		foreach (var temper in Enum.GetValues<Temperament>())
		{
			var engine = Shared.FirstMorning(4);
			var s = engine.S;
			var horse = s.MyHorses.First(h => !h.Known.KnowsTemper);
			horse.Quirks.Clear();
			horse.Temperament = temper;
			(horse.Fitness, horse.Freshness, horse.Edge) = (62, 80, 30);
			var look = engine.Look(horse, null, Deal(engine, "breeze_four"));
			var line = $"Freshness {look.Freshness:0}, Edge {look.Edge:0}";
			if (!shown.TryGetValue(line, out var list))
				shown[line] = list = [];
			list.Add(temper);
		}
		Check.That(shown.Count == 1, $"Breeze Four held over an unknown horse: {string.Join("; ", shown.Select(x => $"{x.Key} means {string.Join(" or ", x.Value)}"))}");
	}

	// ---- Money ----

	/// <summary>One buy-in's worth of money buys one place on Cup Day.</summary>
	[Test]
	public static void CupPlacesArePaidWithMoneyYouHave()
	{
		var engine = Shared.FirstMorning(1, "claiming");
		var s = engine.S;
		s.Week = SeasonState.LastWeek;
		s.Event = null;
		s.Book.Clear();
		BookWriter.Write(s, engine.Content, s.Week);
		var cups = s.ThisWeek.Where(r => r.Cup).ToList();
		s.Money = cups.Max(SeasonEngine.CupFee);
		var had = s.Money;
		var entered = 0;
		foreach (var horse in s.MyHorses.ToList())
		{
			(horse.Fitness, horse.Freshness) = (80, 90);
			if (cups.FirstOrDefault(r => r.Entries.All(e => s.Horse(e.Horse).Stable != SeasonState.Mine) && engine.WhyNotEnter(horse, r) == null) is { } race && engine.Enter(horse.Id, race.Id) == null)
				entered++;
		}
		engine.GoRacing();
		Check.That(s.Money >= 0, $"${had:N0} in the bank bought {entered} Cup places and left ${s.Money:N0}, on the last day, when nobody asks any more");
	}

	/// <summary>A hand of cards must come to an end: one copy of a card is one morning's work.</summary>
	[Test]
	public static void ACardIsPlayedOnceAWeek()
	{
		var told = "";
		var closed = 0;
		for (ulong seed = 1; seed <= 10; seed++)
		{
			var engine = Shared.FirstMorning(seed, "star");
			var s = engine.S;
			s.Event = null;
			(s.Hand, s.Draw, s.Discard) = ([], [], []);
			// The star barn's eleven cards less the four that two breaks can drop, and four taken on Saturday nights.
			foreach (var def in new[] { "steady_gallop", "breeze_four", "breeze_five", "hand_graze", "massage", "point_for_race" })
				s.Draw.Add(new Card { Id = s.NextCard++, Def = def });
			foreach (var (def, refined) in new[] { ("early_start", true), ("early_start", true), ("extra_set", true), ("owners_breakfast", false), ("hand_graze", false) })
				Deal(engine, def, refined);
			s.Sets = SeasonEngine.SetsAWeek;
			var (money, plays) = (s.Money, new Dictionary<int, int>());
			for (var guard = 0; guard < 400; guard++)
			{
				Card Held(string def) => s.Hand.Find(c => c.Def == def && engine.WhyNot(c) == null);
				// First the whole deck into the hand. Then one card for money or sets, and Lights On brings both back.
				var next = s.Draw.Count + s.Discard.Count > 0 ? Held("early_start") ?? Held("extra_set") : s.Sets > 1 ? Held("owners_breakfast") : Held("extra_set");
				if (next == null || engine.Play(next.Id) != null)
					break;
				plays[next.Id] = plays.GetValueOrDefault(next.Id) + 1;
			}
			if (plays.Values.Sum() < 400)
				continue;
			closed++;
			told = $"one copy was played {plays.Values.Max()} times in one morning, and ${s.Money - money:N0} came in with {s.MyHorses.Count()} horses before the test gave up after 400 plays";
		}
		Check.That(closed == 0, $"in {closed} of 10 weeks the hand never ends: {told}");
	}
}
