using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using HorseGame.Core;
using HorseGame.Core.Bots;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;

namespace HorseGame.Tests;

/// <summary>The rules of a season: who may run, what a claim does, what a card does, and that nobody can get stuck.</summary>
public static class SeasonTests
{
	private static Horse Runner(int starts = 6, int wins = 2, int openWins = 0, int age = 4, Sex sex = Sex.Gelding) => new()
	{
		Id = 1, Name = "Test Pilot", Age = age, Sex = sex, Before = new CareerTotals { Starts = starts, Wins = wins, OpenWins = openWins }, Freshness = 90, Fitness = 80, Edge = 50,
	};

	[Test]
	public static void ConditionsAreRead()
	{
		RaceCard Race(RaceType type, string ages = "3up", bool fillies = false, int tag = 0) => new() { Type = type, Ages = ages, Fillies = fillies, Tag = tag, Week = 5 };
		string Bar(Horse h, RaceCard r, bool forTag = false) => Conditions.Bar(h, r, forTag);

		var maiden = Runner(3, 0);
		var winner = Runner(6, 2);
		var once = Runner(8, 3, 1);
		var twice = Runner(12, 5, 2);
		Check.That(Bar(maiden, Race(RaceType.MaidenSpecial)) == null, "a maiden runs in a maiden race");
		Check.That(Bar(winner, Race(RaceType.MaidenSpecial)) != null, "a winner does not");
		Check.That(Bar(maiden, Race(RaceType.Claiming, tag: 16000)) != null, "a maiden waits for its maiden win");
		Check.That(Bar(winner, Race(RaceType.Allowance1)) == null, "claiming wins do not use up allowance conditions");
		Check.That(Bar(once, Race(RaceType.Allowance1)) != null, "an allowance winner is out of the first condition");
		Check.That(Bar(once, Race(RaceType.Allowance2)) == null, "and into the second");
		Check.That(Bar(twice, Race(RaceType.Allowance2)) != null, "two open wins are too many for the second");
		Check.That(Bar(twice, Race(RaceType.OptionalClaiming, tag: 40000)) != null && Bar(twice, Race(RaceType.OptionalClaiming, tag: 40000), true) == null, "an optional claimer takes it for the tag only");
		Check.That(Conditions.NeedsTag(twice, Race(RaceType.OptionalClaiming, tag: 40000)) && !Conditions.NeedsTag(once, Race(RaceType.OptionalClaiming, tag: 40000)), "and says so");
		Check.That(Bar(maiden, Race(RaceType.Stakes)) == null, "a stakes race is open to anyone brave");
		Check.That(Bar(winner, Race(RaceType.Claiming, "3yo", tag: 16000)) != null, "a four-year-old is not three");
		Check.That(Bar(winner, Race(RaceType.Claiming, fillies: true, tag: 16000)) != null && Bar(Runner(sex: Sex.Female), Race(RaceType.Claiming, fillies: true, tag: 16000)) == null, "fillies' races are for fillies");
		var claimed = Runner();
		claimed.JailTag = 20000;
		claimed.JailUntil = 8;
		Check.That(Bar(claimed, Race(RaceType.Claiming, tag: 16000)) != null && Bar(claimed, Race(RaceType.Claiming, tag: 25000)) == null, "a claimed horse steps up for a month");
		var off = Runner();
		off.Setback = new Setback { Name = "a cough", Weeks = 1 };
		Check.That(Bar(off, Race(RaceType.Stakes)) != null, "a horse that is off stays home");
	}

	[Test]
	public static void EveryCardCanBePlayed()
	{
		var content = Shared.Content;
		foreach (var refined in new[] { false, true })
			foreach (var def in content.Cards)
			{
				var engine = Shared.FirstMorning(5, "nursery");
				var s = engine.S;
				if (s.Event != null)
					engine.Choose(engine.EventNow.Choices.FindIndex(c => c.Cost == 0));
				var first = s.MyHorses.First();
				if (def.Needs == "off")
					first.Watch = true;
				if (def.Effects.Any(e => e.Kind == "repeat"))
				{
					s.Hand.Add(new Card { Id = 9000, Def = "steady_gallop" });
					Check.Equal(null, engine.Play(9000, s.MyHorses.Last().Id), "a gallop first");
				}
				s.Sets = 5;
				s.Hand.Add(new Card { Id = 9001, Def = def.Id, Refined = refined });
				var hand = s.Hand.Count;
				var horses = def.Target switch { CardTarget.Horse => new[] { first.Id }, CardTarget.Several => [first.Id], _ => [] };
				Check.Equal(null, engine.Play(9001, horses), $"{def.Id} {(refined ? "refined " : "")}can be played");
				Check.That(!s.Hand.Exists(c => c.Id == 9001), $"{def.Id} leaves the hand");
				Check.Equal(!def.Once, s.Spent.Exists(c => c.Id == 9001), $"{def.Id} is put aside for the week unless it is used up");
				Check.That(s.MyHorses.All(h => h.Fitness is >= 0 and <= 100 && h.Freshness is >= 0 and <= 100 && h.Edge is >= 0 and <= 100), $"{def.Id} keeps condition in its scale");
				_ = hand;
			}
	}

	[Test]
	public static void EveryEventCanBeAnswered()
	{
		var content = Shared.Content;
		foreach (var def in content.Events)
		{
			Check.That(def.Choices.Count >= 2 && def.Choices.Exists(c => c.Cost == 0), $"{def.Id} is a real choice, and one costs nothing");
			for (var choice = 0; choice < def.Choices.Count; choice++)
			{
				var engine = Shared.FirstMorning(3);
				engine.S.Event = new PendingEvent { Def = def.Id };
				engine.S.Money = 500000;
				var before = engine.S.Money;
				Check.Equal(null, engine.Choose(choice), $"{def.Id}, choice {choice + 1}");
				Check.That(engine.Choose(choice) != null, $"{def.Id} is answered once");
				Check.That(engine.S.Money <= before + 60000, $"{def.Id} is not a gold mine");
				Check.Equal(null, engine.GoRacing(), "and the week goes on");
			}
		}
	}

	[Test]
	public static void ThePreviewTellsTheTruth()
	{
		var engine = Shared.NewSeason(8);
		var s = engine.S;
		if (s.Event != null)
			engine.Choose(engine.EventNow.Choices.FindIndex(c => c.Cost == 0));
		foreach (var id in new[] { "steady_gallop", "breeze_four", "hand_graze", "two_minute_lick" })
		{
			// A horse nobody knows yet may surprise everyone. One the barn knows does not.
			var horse = s.MyHorses.First();
			horse.Known.Temper = 1;
			foreach (var quirk in horse.Quirks)
				horse.Known.Quirks[quirk] = 1;
			s.Log.Clear();
			s.Sets = 5;
			var card = new Card { Id = 9100, Def = id };
			s.Hand.Add(card);
			var promised = engine.Look(horse, Routine.Easy, card);
			engine.SetRoutine(horse.Id, Routine.Easy);
			engine.Play(9100, horse.Id);
			var after = engine.Look(horse, Routine.Easy);
			Check.Near(promised.Fitness, after.Fitness, 1e-6, $"{id}: fitness as shown");
			Check.Near(promised.Freshness, after.Freshness, 1e-6, $"{id}: freshness as shown");
			Check.Near(promised.Edge, after.Edge, 1e-6, $"{id}: edge as shown");
			horse.Setback = null;
		}
	}

	[Test]
	public static void ABreakCanAlwaysBeLeft()
	{
		// The worst case: a full barn, three stalls at the next track, and every horse on the vet's list.
		var engine = SeasonEngine.Start(Shared.Content, new SeasonOptions { Seed = 3, Barn = "claiming", Class = 5 });
		var s = engine.S;
		s.Phase = Phase.Break;
		s.Week = 8;
		s.Stalls = 3;
		foreach (var horse in s.MyHorses)
			horse.Setback = new Setback { Name = "a cough", Weeks = 4 };
		Check.That(engine.LeaveBreak() != null, "too many horses for the stalls: some have to go");
		foreach (var horse in s.MyHorses.Skip(3).ToList())
			Check.That(engine.Sell(horse.Id) == null, "a horse that is off can be sold as it is");
		Check.That(engine.LeaveBreak() == null && s.Phase == Phase.Planning, "and then the vans leave");
	}

	[Test]
	public static void RestIsAlwaysThere()
	{
		var engine = Shared.NewSeason(12);
		var s = engine.S;
		if (s.Event != null)
			engine.Choose(engine.EventNow.Choices.FindIndex(c => c.Cost == 0));
		s.Hand.Clear();
		s.Sets = 0;
		foreach (var horse in s.MyHorses)
		{
			horse.Freshness = 30;
			Check.Equal(null, engine.SetRoutine(horse.Id, Routine.Rest), "rest needs no card and no set");
		}
		engine.GoRacing();
		Check.That(s.MyHorses.All(h => h.Freshness >= 48), "and a week of it helps a tired horse a lot");
	}

	/// <summary>Running a horse as often as the vet allows must not be the way to win: it comes back slower every time.</summary>
	[Test]
	public static void RacingOftenSlowsRecovery()
	{
		double Rest(double raced) => Condition.For(new Horse { Freshness = 40, Fitness = 75, Age = 4, Raced = raced }, Condition.Of(Routine.Rest), Shared.Content).Freshness;
		Check.That(Rest(1) < Rest(0) * 0.8 && Rest(2) < Rest(1) * 0.8, $"every race in its legs makes rest do less: {Rest(0):0}, {Rest(1):0}, {Rest(2):0}");
		Check.That(Rest(9) > 6, "but a week of rest always helps");
		var rested = new Horse { Raced = 3 };
		for (var week = 0; week < 8; week++)
			Condition.PassWeek(rested);
		Check.That(Condition.Comeback(rested) > 0.9, "and after quiet weeks it is forgotten");

		// In a season: nobody starts with the winter in its legs, and a race on Saturday is there on Monday, a quarter less.
		var engine = Shared.FirstMorning(1);
		var s = engine.S;
		Check.That(s.MyHorses.All(h => h.Raced == 0), "a new season starts with quiet legs");
		s.Event = null;
		var (horse, race) = (from h in s.MyHorses from r in s.ThisWeek where engine.WhyNotEnter(h, r) == null select (h, r)).First();
		engine.Enter(horse.Id, race.Id);
		engine.GoRacing();
		engine.EndRaceDay();
		Check.Near(1, horse.Raced, 1e-9, "one race");
		if (s.Offer.Count > 0)
			engine.SkipCard();
		Check.Equal(null, engine.NextWeek(), "on to Monday");
		Check.Near(Condition.RacedKept, horse.Raced, 1e-9, "a quarter less a week later");
	}

	[Test]
	public static void TiredHorsesGetHurtAndFreshOnesHardlyEver()
	{
		double Risk(double freshness) => Condition.Risk(new Horse { Freshness = freshness, Fitness = 75, Age = 4 }, 1, Shared.Content);
		Check.That(Risk(85) < 0.008, $"a fresh horse works safely: {Risk(85):0.0%}");
		Check.That(Risk(20) > 0.08, $"working a tired one is asking for trouble: {Risk(20):0.0%}");
		Check.That(Risk(20) < 0.25, "but it is never a certainty");
	}

	/// <summary>A horse nobody wants to ride still gets a rider, and never one who has a ride already.</summary>
	[Test]
	public static void SomebodyAlwaysRides()
	{
		var engine = Shared.FirstMorning(1);
		var s = engine.S;
		var horse = s.MyHorses.First();
		foreach (var race in s.Book.Where(r => r.Week == s.Week && r.Entries.Count > 0))
		{
			s.Me.Reputation = -400; // nobody has heard of you, and what they have heard is bad
			for (var i = 0; i < race.Entries.Count; i++)
				race.Entries[i].Jockey = i;
			var rider = engine.BestRider(horse, race);
			Check.That(race.Entries.All(e => e.Jockey != rider), "a free rider");
		}
	}

	[Test]
	public static void AClaimChangesTheStable()
	{
		// Find a claiming race in some first weeks and take a horse out of it.
		for (ulong seed = 1; seed < 40; seed++)
		{
			var engine = Shared.NewSeason(seed, "claiming");
			var s = engine.S;
			if (s.Event != null)
				engine.Choose(engine.EventNow.Choices.FindIndex(c => c.Cost == 0));
			var race = s.ThisWeek.FirstOrDefault(r => r.ForSale && r.Tag <= 40000);
			if (race == null)
				continue;
			var horse = s.Horse(race.Entries[0].Horse);
			var money = s.Money;
			Check.Equal(null, engine.PlaceClaim(race.Id, horse.Id), "a claim goes in");
			Check.Equal(money - race.Tag, s.Money, "the money is held");
			Check.That(engine.PlaceClaim(race.Id, race.Entries[1].Horse) != null, "one claim in a race");
			engine.GoRacing();
			race.Claims.RemoveAll(c => c.Stable != SeasonState.Mine);
			var from = horse.Stable;
			var purse = s.Stables[from].Earnings;
			var outcome = engine.Run(race.Id, record: false);
			if (horse.Off)
			{
				Check.Equal(from, horse.Stable, "a hurt horse is not sold");
				continue;
			}
			Check.Equal(SeasonState.Mine, horse.Stable, "it goes home with you");
			Check.Equal(purse + outcome.Lines.Where(l => l.StableWas == from).Sum(l => l.Earned), s.Stables[from].Earnings, "the old owner keeps the purse");
			Check.That(horse.JailTag > race.Tag && horse.JailUntil > s.Week, "and it must step up for a month");
			return;
		}
		Check.That(false, "no claiming race in forty first weeks");
	}

	[Test]
	public static void StakesPayAndPointsFollowTheClass()
	{
		int Points(RaceType type, int grade = 0, bool cup = false, int tag = 16000) => SeasonEngine.Points(new RaceCard { Type = type, Grade = grade, Cup = cup, Tag = tag }, 1);
		Check.That(Points(RaceType.Claiming) < Points(RaceType.Allowance1) && Points(RaceType.Allowance1) < Points(RaceType.Allowance2) && Points(RaceType.Allowance2) < Points(RaceType.Stakes), "higher class, more points");
		Check.That(Points(RaceType.Stakes) < Points(RaceType.Stakes, 3) && Points(RaceType.Stakes, 3) < Points(RaceType.Stakes, 1) && Points(RaceType.Stakes, 1) < Points(RaceType.Stakes, 1, true), "and the Cup most of all");
	}

	[Test]
	public static void TheHorsesAreKnownBeforeTheDoorsOpen()
	{
		foreach (var barn in Shared.Content.Barns)
			foreach (var seed in new ulong[] { 1, 4711, 999_983 })
			{
				var promised = SeasonEngine.HorsesOf(Shared.Content, barn.Id, seed);
				var came = Shared.FirstMorning(seed, barn.Id).S.MyHorses.ToList();
				Check.Equal(string.Join(", ", promised.Select(h => $"{h.Id} {h.Name}")), string.Join(", ", came.Select(h => $"{h.Id} {h.Name}")), $"{barn.Name}, season {seed}: the same horses");
				Check.Equal(JsonSerializer.Serialize(promised.Select(h => h.Look)), JsonSerializer.Serialize(came.Select(h => h.Look)), $"{barn.Name}, season {seed}: and they look the same");
			}
	}

	[Test]
	public static void ASaveGoesOnExactlyWhereItWas()
	{
		var content = Shared.Content;
		foreach (var stop in new[] { 7, 25, 40 })
		{
			var plan = Shared.Plan("careful");
			var engine = Shared.NewSeason(21);
			var bot = new SeasonBot(engine, plan, 21);
			for (var i = 0; i < stop && engine.S.Phase != Phase.Over; i++)
				bot.Step();
			var text = Saves.Write(engine.S);
			var again = SeasonEngine.Resume(content, Saves.Read(text));
			Check.Equal(text, Saves.Write(again.S), "a save read and written is the same save");
			// The same play from both gives the same season.
			var one = new SeasonBot(engine, plan, 500);
			var two = new SeasonBot(again, plan, 500);
			for (var i = 0; i < 9 && engine.S.Phase != Phase.Over; i++)
			{
				one.Step();
				two.Step();
			}
			Check.Equal(Saves.Write(engine.S), Saves.Write(again.S), $"loaded after {stop} steps, the season goes on the same");
		}
	}

	[Test]
	public static void BadSavesAreRefused()
	{
		Check.Equal(null, Saves.Read("not a save"), "nonsense");
		Check.Equal(null, Saves.Read("{}"), "an empty document");
		Check.Equal(null, Saves.Read("{\"Version\": 99, \"Week\": 3}"), "a save from the future");
	}
}
