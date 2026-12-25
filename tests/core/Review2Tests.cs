using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;

namespace HorseGame.Tests;

/// <summary>
/// Defects found by the second review of December 2026, one test each. Each fails while its defect is there and says what a
/// player would meet.
/// </summary>
public static class Review2Tests
{
	// ---- Saves ----

	/// <summary>
	/// Orders may be changed until the gate opens, so also after the first race of the day. When the horse is claimed out of
	/// that race it is nobody's business any more, but the race that is run again from the save must still be the same race.
	/// </summary>
	[Test]
	public static void ARaceMyHorseWasClaimedFromStaysRun()
	{
		int claimed = 0, other = 0, money = 0;
		var told = "";
		for (ulong seed = 1; seed <= 80 && claimed < 10; seed++)
		{
			var engine = Shared.FirstMorning(seed, "claiming");
			var s = engine.S;
			engine.KeepsMorning = true;
			foreach (var horse in s.MyHorses.ToList())
				if (s.ThisWeek.Where(r => r.ForSale && engine.WhyNotEnter(horse, r) == null).MaxBy(r => Rivals.ClaimRisk(s, Shared.Content, horse, r)) is { } spot)
					engine.Enter(horse.Id, spot.Id);
			engine.GoRacing();
			var race = s.ThisWeek.FirstOrDefault(r => r.Claims.Exists(c => s.Horse(c.Horse).Stable == SeasonState.Mine));
			if (race == null)
				continue;
			var mine = race.Claims.Select(c => s.Horse(c.Horse)).First(h => h.Stable == SeasonState.Mine);
			engine.Run(s.ThisWeek.First(r => r != race).Id);
			Check.Equal(null, engine.SetTactics(mine.Id, new Tactics { Position = PositionCall.Lead, Path = PathCall.StayClear, Move = MoveCall.Early }), "orders before the horse's own race");
			var seen = engine.Run(race.Id).Result.Runners.First(r => r.Entrant.HorseId == mine.Id);
			if (mine.Stable == SeasonState.Mine)
				continue; // hurt, so not sold
			claimed++;
			var again = SeasonEngine.Resume(Shared.Content, Saves.Read(Saves.Write(engine.Document())));
			var now = again.Outcomes[race.Id].Result.Runners.First(r => r.Entrant.HorseId == mine.Id);
			if (now.Position == seen.Position && now.Time == seen.Time)
				continue;
			other++;
			money += again.S.Money != s.Money ? 1 : 0;
			if (told == "" && again.S.Money != s.Money)
				told = $"; with seed {seed} {mine.Name} ran {SeasonEngine.Ordinal(seen.Position)} and is {SeasonEngine.Ordinal(now.Position)} after loading, and the account says ${again.S.Money:N0} instead of ${s.Money:N0}";
		}
		Check.That(claimed >= 10, $"only {claimed} horses were claimed: the test shows nothing");
		Check.That(other == 0, $"{other} of {claimed} races out of which my horse was claimed have another result after saving and loading, {money} of them other prize money{told}");
	}

	// ---- Money ----

	/// <summary>"The first week in advance" is the first week. A member of the crew who works eight weeks is paid eight times.</summary>
	[Test]
	public static void NobodyIsPaidTwiceForTheFirstWeek()
	{
		var engine = Shared.FirstMorning(1, "claiming");
		var s = engine.S;
		(s.Phase, s.Week, s.Money) = (Phase.Break, SeasonEngine.Breaks[0], 200_000);
		s.Book.Clear();
		s.Applicants.Add(new StaffMember { Def = "agent", Name = "Agent", Since = s.Week + 1 });
		Check.Equal(null, engine.Hire("agent"), "hiring");
		Check.Equal(null, engine.LeaveBreak(), "leaving the break");
		var worked = 0;
		while (s.Phase != Phase.Break && s.Phase != Phase.Over)
		{
			s.Event = null;
			worked++;
			Check.Equal(null, engine.GoRacing(), "going racing");
			engine.EndRaceDay();
			(s.Me.Points, s.Money) = (99, 200_000);
			engine.NextWeek();
		}
		var wage = Shared.Content.StaffMember("agent").Wage;
		var paid = -s.Books.SelectMany(b => b.Items).Where(i => i.What == "Wages").Sum(i => i.Amount);
		var first = -s.Books.Where(b => b.Week <= SeasonEngine.Breaks[0] + 1).SelectMany(b => b.Items).Where(i => i.What == "Wages").Sum(i => i.Amount);
		Check.That(paid <= worked * wage, $"an agent at ${wage:N0} a week worked {worked} weeks and was paid for {paid / (double)wage:0}: ${first:N0} had gone out by the first Monday");
	}

	// ---- What the screens say about a career ----

	/// <summary>Record and last races stand side by side in the book. Wins, places and beaten races must fit into the starts.</summary>
	[Test]
	public static void ACareerHasRoomForItsRaces()
	{
		var away = Shared.Content.Tracks.Find(t => t.Away).Code;
		var wrong = new List<string>();
		var all = 0;
		for (ulong seed = 1; seed <= 3; seed++)
			foreach (var horse in Shared.FirstMorning(seed).S.Horses.Where(h => h.Lines.Exists(l => l.Track == away)))
			{
				all++;
				var career = horse.Career();
				if (career.Wins + career.Seconds + career.Thirds + horse.Lines.Count(l => l.Finish > 3) > career.Starts)
					wrong.Add($"{horse.Name}, {horse.Age}, {career.Starts}: {career.Wins}-{career.Seconds}-{career.Thirds}, last races {string.Join(" ", horse.Lines.Select(l => l.Finish))}");
			}
		Check.That(wrong.Count == 0, $"{wrong.Count} of {all} horses from elsewhere have been beaten more often than their record has room for: {string.Join("; ", wrong.Take(3))}");
	}

	/// <summary>A horse of mine with a record has races to read, like everybody else's, or is not called a horse that has never run.</summary>
	[Test]
	public static void MyHorsesHaveRunWhatTheirRecordSays()
	{
		var wrong = new List<string>();
		var all = 0;
		// Found by going through every barn with the seeds 1 to 20: 5 of 365 horses.
		foreach (var (barn, seed) in new[] { ("homebred", 11ul), ("grass", 12ul), ("grass", 20ul) })
		{
			var engine = Shared.FirstMorning(seed, barn);
			foreach (var horse in engine.S.MyHorses.Where(h => h.Career().Starts > 0))
			{
				all++;
				var race = engine.S.Book.First(r => r.Week == engine.S.Week);
				if (Advice.Remarks(horse, race, null, Shared.Content).Contains("It would be " + horse.His + " first race."))
					wrong.Add($"{horse.Name} ({barn}, seed {seed}): {horse.Career().Starts} starts, {horse.Career().Wins} wins");
			}
		}
		Check.That(wrong.Count == 0, $"{wrong.Count} of {all} horses of mine that have raced before are told \"It would be his first race.\": {string.Join("; ", wrong.Take(3))}");
	}

	/// <summary>"Buyers go by a horse's last three figures and its age, not by what your barn knows." They have never seen it work.</summary>
	[Test]
	public static void BuyersDoNotKnowWhatMyBarnKnows()
	{
		var engine = Shared.FirstMorning(1, "nursery");
		var wrong = new List<string>();
		foreach (var horse in engine.S.MyHorses.Where(h => h.Career().Starts == 0))
		{
			var before = engine.SalePrice(horse);
			// The refined card that looks at what a horse may become reads this closely.
			for (var i = 0; i < horse.Ceiling.Length; i++)
				horse.Known.Ceiling[i].Read(horse.Ceiling[i], 4);
			if (engine.SalePrice(horse) != before)
				wrong.Add($"{horse.Name} ${before:N0} before and ${engine.SalePrice(horse):N0} after");
		}
		Check.That(wrong.Count == 0, $"the price of an unraced horse changes when only my own barn has had a good look at it: {string.Join("; ", wrong)}");
	}

	// ---- What Dot and the help page say ----

	/// <summary>"Below so many points there are none for us, and that would be the end of it. One win is enough."</summary>
	[Test]
	public static void OneWinIsEnoughForStalls()
	{
		var short_ = new List<string>();
		foreach (var level in Enumerable.Range(1, 5))
		{
			var engine = Shared.FirstMorning(1);
			engine.S.Class = level;
			var least = engine.StallSteps(SeasonEngine.Breaks[0])[0].Points;
			var win = Math.Min(SeasonEngine.Points(new RaceCard { Type = RaceType.MaidenClaiming, Tag = 16000 }, 1), SeasonEngine.Points(new RaceCard { Type = RaceType.Claiming, Tag = 16000 }, 1));
			if (engine.Application(SeasonEngine.Breaks[0], win).Stalls == 0)
				short_.Add($"in class {level} a win for a tag under $20,000 brings {win} points and stalls take {least}");
		}
		Check.That(short_.Count == 0, string.Join("; ", short_) + ": the season is over with the win that was \"enough\"");
	}

	/// <summary>
	/// "Around 80 fit, 80 fresh and 60 sharp is a horse ready to run its best": the help page, and the marks on the three bars.
	/// </summary>
	[Test]
	public static void AHorseOnTheMarksIsReadyToRunItsBest()
	{
		var points = Advice.Readiness(new Outlook(Condition.Ready.Fitness, Condition.Ready.Freshness, Condition.Ready.Edge, 0));
		Check.That(points > -0.7, $"by the barn's own reckoning a horse with all three bars on their marks runs {-points:0.0} points below an ordinary race day, about {-points / 1.165:0} lengths over a mile");
	}

	// ---- Orders ----

	/// <summary>Schooling takes a habit away in the race. The advice for the rider has to notice.</summary>
	[Test]
	public static void AdviceKnowsWhatHasBeenSchooledAway()
	{
		var engine = Shared.FirstMorning(1);
		var horse = engine.S.MyHorses.First();
		(horse.Now, horse.Quirks, horse.Temperament) = ([60, 60, 60, 60, 60], ["hangs"], Temperament.Kind);
		horse.Known.Now = [.. horse.Now.Select(v => new Estimate(v, 1))];
		horse.Known.Quirks["hangs"] = 1;
		// Two refined "Switch Leads, on the Word": all the schooling there is.
		horse.Taught["hangs"] = 0.9;
		var race = new RaceCard { Type = RaceType.Allowance1, Surface = Surface.Dirt, Furlongs = 8, Track = "cinder" };
		var real = Preparation.Profile(Shared.Content, horse, race, Going.Fast, 120, 0, 1).RunLength;
		var told = Advice.Run(horse) ?? 0;
		Check.That(Tactics.MoveFor(real) == Tactics.MoveFor(told),
			$"after all the schooling the horse's run lasts {real:0} m, which calls for \"{Tactics.MoveFor(real)}\", but the barn still says {told:0} m and \"{Advice.ForTheRider(horse, race, RaceTuning.FairRail, 1).FirstOrDefault()}\"");
	}

	/// <summary>There is one order for the path. The page shows the first two pieces of advice, so they must not ask for two.</summary>
	[Test]
	public static void TheAdviceNamesOnePath()
	{
		var race = new RaceCard { Type = RaceType.Allowance1, Surface = Surface.Dirt, Furlongs = 8, Track = "cinder" };
		var wrong = new List<string>();
		foreach (var other in new[] { "kickback", "claustrophobic" })
		{
			var horse = new Horse { Quirks = [other, "inside_shy"] };
			horse.Quirks.ForEach(quirk => horse.Known.Quirks[quirk] = 1);
			var advice = Advice.ForTheRider(horse, race, RaceTuning.FairRail, 1).Take(2).ToList();
			if (advice.Exists(a => a.Contains("keep him clear")) && advice.Exists(a => a.Contains("save ground")))
				wrong.Add($"\"{string.Join(" ", advice)}\"");
		}
		Check.That(wrong.Count == 0, $"the barn wants the rider in two places: {string.Join("; ", wrong)}");
	}

	/// <summary>"He takes a while to get going" is what the horse's page says of a long run. A horse like most horses was only asked too late.</summary>
	[Test]
	public static void AnOrdinaryHorseIsNotCalledSlowToGetGoing()
	{
		const int races = 60;
		var card = new RaceCard { Id = 1, Type = RaceType.Allowance1, Surface = Surface.Dirt, Furlongs = 8, Track = "cinder" };
		var horse = new Horse { Id = 1, Now = [60, 60, 60, 60, 60], Seen = ["cinder", "Dirt"], Fitness = 85, Freshness = 88, Edge = 50 };
		horse.Known.Now = [.. horse.Now.Select(v => new Estimate(v, 1))];
		var said = Enumerable.Range(1, races).Count(seed =>
		{
			double day = 0;
			var setup = Shared.Drawn(8, (ulong)seed, rng =>
			{
				day = Preparation.Day(rng, horse);
				var mine = new Entrant { HorseId = 1, Name = "It", Profile = Preparation.Profile(Shared.Content, horse, card, Going.Fast, 120, day, 1), Tactics = new Tactics { Move = MoveCall.Wait } };
				return Enumerable.Range(2, 7).Select(i => Shared.OnTheDay(rng, 60, 60, rng.Next(), i)).Append(mine);
			});
			var result = RaceSim.Run(setup);
			var review = Reviews.Of(Shared.Content, horse, card, Going.Fast, RaceTuning.FairRail, 120, day, 1, result, result.Runners.First(r => r.Entrant.HorseId == 1));
			return review.Reasons.Exists(r => r.Text.Contains("takes a while to get going"));
		});
		Check.That(said == 0, $"told to wait for the stretch, a horse whose page says \"{Advice.RunText(horse)}\" is said to take a while to get going after {said} of {races} races");
	}
}
