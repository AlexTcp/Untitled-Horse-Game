using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;

namespace HorseGame.Tests;

/// <summary>What anyone at a racetrack knows must hold in the simulation too. Small, seeded experiments; the lab has the big ones.</summary>
public static class RacingTruthTests
{
	private const int Races = 220;

	private static double WinShare(Func<ulong, RaceSetup> race, Func<int, bool> who, int races = Races) =>
		Enumerable.Range(1, races).Select(seed => who(RaceSim.Run(race((ulong)seed)).Runners[0].Entrant.HorseId)).Share();

	private static double AverageTime(Func<ulong, RaceSetup> race, int id, int races = 60) =>
		Enumerable.Range(1, races).Average(seed => RaceSim.Run(race((ulong)seed)).Runners.First(r => r.Entrant.HorseId == id).Time);

	[Test]
	public static void SprintersSprintAndStayersStay()
	{
		RaceSetup Meeting(double furlongs, ulong seed) => Shared.Drawn(furlongs, seed, rng =>
			Enumerable.Range(0, 8).Select(i => i % 2 == 0 ? Shared.OnTheDay(rng, 70, 50, rng.Next(), i) : Shared.OnTheDay(rng, 50, 70, rng.Next(), i)));
		var sprint = WinShare(seed => Meeting(5.5, seed), id => id % 2 == 0);
		var route = WinShare(seed => Meeting(12, seed), id => id % 2 == 0);
		Check.That(sprint > 0.85, $"speed wins short races: {sprint:0%}");
		Check.That(route < 0.15, $"stamina wins long ones: speed won {route:0%}");
	}

	/// <summary>Eight equal horses, some of them front-runners, horse 0 a closer or a front-runner.</summary>
	private static RaceSetup Pace(int fronts, double mine, ulong seed) => Shared.Drawn(8.5, seed, rng =>
		Enumerable.Range(0, 8).Select(i => Shared.OnTheDay(rng, 60, 60, i == 0 ? mine : i <= fronts ? 0.02 : 0.4 + 0.08 * (i % 5), i)));

	[Test]
	public static void ASpeedDuelSetsItUpForACloser()
	{
		var quiet = WinShare(seed => Pace(0, 0.97, seed), id => id == 0, 500);
		var hot = WinShare(seed => Pace(4, 0.97, seed), id => id == 0, 500);
		Check.That(hot > quiet + 0.05, $"the closer wins {quiet:0.0%} off a quiet pace and {hot:0.0%} off a duel");
	}

	[Test]
	public static void ALoneLeaderIsDangerousAndADuelHurts()
	{
		var alone = WinShare(seed => Pace(0, 0.02, seed), id => id == 0, 400);
		var duel = WinShare(seed => Pace(3, 0.02, seed), id => id == 0, 400);
		Check.That(alone > 0.17, $"alone in front it wins {alone:0%}, a fair share being 12.5%");
		Check.That(duel < alone * 0.65, $"with three others for the lead it wins {duel:0%} against {alone:0%} alone");
		var faded = Enumerable.Range(1, 120).Count(seed => RaceSim.Run(Pace(3, 0.02, (ulong)seed)).Runners.First(r => r.Calls[0].Position == 1).Position >= 4);
		Check.That(faded >= 48, $"the early leader of a duel is often out of the first three at the end: {faded} of 120");
	}

	[Test]
	public static void GoingWideCostsGround()
	{
		double Lost(double rail)
		{
			double Time(double path) => Enumerable.Range(1, 12).Average(seed =>
			{
				var setup = Shared.Race(8.5, (ulong)seed, new Entrant { Profile = RunnerProfile.FromAttributes(60, 60, 60), HoldPath = path });
				setup.RailDepth = rail;
				return RaceSim.Run(setup).FinalTime;
			});
			return (Time(RaceSim.RailGap + 3 * RaceSim.StallWidth) - Time(RaceSim.RailGap)) * 16.4 / Units.Length;
		}
		Check.Between(7, 11, Lost(0), "lengths lost by running four wide round two turns on an even track (geometry says 8.3)");
		Check.Between(1.5, 6, Lost(RaceTuning.FairRail), "and against a rail that is a little deeper, as it usually is");
		Check.That(Lost(0.05) < 0, "on a day when the rail is a bog, the outside is the place to be");
	}

	[Test]
	public static void SavingGroundRisksTrouble()
	{
		// The same good horse in the same races, told to save ground or to stay clear.
		(double Ground, double Held) Ride(PathCall call)
		{
			var runs = Enumerable.Range(1, 160).Select(seed => RaceSim.Run(Shared.Drawn(8, (ulong)seed, rng =>
				Enumerable.Range(0, 12).Select(i =>
				{
					var horse = Shared.OnTheDay(rng, i == 0 ? 68 : 58, i == 0 ? 66 : 57, i == 0 ? 0.6 : rng.Next(), i);
					horse.Tactics.Path = i == 0 ? call : PathCall.JockeysCall;
					return horse;
				}))).Runners.First(r => r.Entrant.HorseId == 0)).ToList();
			return (runs.Average(r => r.ExtraGround), runs.Average(r => r.HeldUp));
		}
		var (save, clear) = (Ride(PathCall.SaveGround), Ride(PathCall.StayClear));
		Check.That(save.Ground < clear.Ground - 3, $"extra metres run: {save.Ground:0.0} saving ground, {clear.Ground:0.0} staying clear");
		Check.That(save.Held > clear.Held, $"metres lost held up: {save.Held:0.00} saving ground, {clear.Held:0.00} staying clear");
	}

	/// <summary>Lengths one horse gains in the same races when its rider is told each of these, against being left alone.</summary>
	private static double[] Gained(Action<RunnerProfile> nature, double rail, params Tactics[] told)
	{
		double Behind(Tactics tactics) => Enumerable.Range(1, 140).Average(seed =>
		{
			var setup = Shared.Drawn(8, (ulong)seed, rng => Enumerable.Range(0, 9).Select(i =>
			{
				var horse = Shared.OnTheDay(rng, 60, 60, rng.Next(), i);
				if (i == 0)
				{
					nature(horse.Profile);
					horse.Tactics = tactics;
				}
				return horse;
			}));
			setup.RailDepth = rail;
			return RaceSim.Run(setup).Runners.First(r => r.Entrant.HorseId == 0).Behind;
		});
		var alone = Behind(new Tactics());
		return [.. told.Select(t => alone - Behind(t))];
	}

	[Test]
	public static void AHorseHasOneRun()
	{
		static void Sharp(RunnerProfile p) => (p.RunLength, p.RunWorth) = (Physiology.RunLength(20), Physiology.RunWorth(20));
		static void Grinder(RunnerProfile p) => (p.RunLength, p.RunWorth) = (Physiology.RunLength(-22), Physiology.RunWorth(-22));
		static void Stops(RunnerProfile p) => (p.Hangs, p.RunLength) = (0.9, p.RunLength * Preparation.StopsEarly);
		var (early, wait) = (new Tactics { Move = MoveCall.Early }, new Tactics { Move = MoveCall.Wait });
		var sharp = Gained(Sharp, RaceTuning.FairRail, wait, early);
		Check.That(sharp[0] > 0.08 && sharp[1] < -0.4, $"a horse with a short, sharp run gains {sharp[0]:+0.00;-0.00} lengths by waiting and {sharp[1]:+0.00;-0.00} by moving early");
		var stops = Gained(Stops, RaceTuning.FairRail, wait, early);
		Check.That(stops[0] > 0.05 && stops[1] < -0.4, $"one that stops in front gains {stops[0]:+0.00;-0.00} by waiting and {stops[1]:+0.00;-0.00} by moving early");
		var grinder = Gained(Grinder, RaceTuning.FairRail, early, wait);
		Check.That(grinder[0] > 0.08 && grinder[1] < -0.1, $"one that takes an age to get going gains {grinder[0]:+0.00;-0.00} by moving early and {grinder[1]:+0.00;-0.00} by waiting");
	}

	[Test]
	public static void ThePathDependsOnTheHorseAndTheRail()
	{
		var (clear, save) = (new Tactics { Path = PathCall.StayClear }, new Tactics { Path = PathCall.SaveGround });
		var (hates, minds) = (Gained(p => p.Kickback = 0.9, RaceTuning.QuickRail, clear)[0], Gained(p => { }, RaceTuning.QuickRail, clear, save));
		Check.That(hates > 0.5 && minds[0] < 0.15, $"staying clear gains a horse that hates dirt in its face {hates:+0.00;-0.00} lengths, and an ordinary one {minds[0]:+0.00;-0.00}");
		var (deep, quick) = (Gained(p => { }, RaceTuning.DeepRail, save)[0], minds[1]);
		Check.That(deep < -0.1 && quick > deep + 0.2, $"saving ground gains {deep:+0.00;-0.00} when the rail is deep and {quick:+0.00;-0.00} when it is quick");
	}

	[Test]
	public static void AGoodRiderIsWorthTheWeight()
	{
		double Behind(JockeySkill skill, double pounds) => Enumerable.Range(1, 200).Average(seed => RaceSim.Run(Shared.Drawn(8, (ulong)seed, rng => Enumerable.Range(0, 9).Select(i =>
		{
			var horse = Shared.OnTheDay(rng, 60, 60, rng.Next(), i);
			horse.Jockey = i == 0 ? skill : JockeySkill.Average;
			horse.Profile.Cost *= i == 0 ? 1 - 0.0007 * pounds : 1;
			return horse;
		}))).Runners.First(r => r.Entrant.HorseId == 0).Behind);
		var usual = Behind(JockeySkill.Average, 0);
		var (best, light, poor) = (usual - Behind(new JockeySkill(0.92, 0.85, 0.85), 0), usual - Behind(new JockeySkill(0.4, 0.55, 0.55), 7), usual - Behind(new JockeySkill(0.4, 0.45, 0.45), 0));
		Check.That(best > light + 0.25 && light > poor + 0.25, $"against an ordinary rider the best one gains {best:+0.00;-0.00} lengths, an apprentice with seven pounds off {light:+0.00;-0.00}, a poor one {poor:+0.00;-0.00}");
	}

	[Test]
	public static void EveryAttributeCounts()
	{
		foreach (var attr in new[] { Attr.Foot, Attr.Gate, Attr.Sense }) // speed and stamina have tests of their own
		{
			double Behind(double value) => Enumerable.Range(1, 160).Average(seed => RaceSim.Run(Shared.Drawn(8, (ulong)seed, rng => Enumerable.Range(0, 9).Select(i =>
			{
				var horse = Shared.OnTheDay(rng, 60, 60, rng.Next(), i);
				if (i == 0)
				{
					double Of(Attr a) => a == attr ? value : 60;
					var (cost, keen) = (horse.Profile.Cost, horse.Profile.Keen);
					horse.Profile = RunnerProfile.FromAttributes(60, Of(Attr.Foot), 60, Of(Attr.Gate), Of(Attr.Sense), horse.Profile.Early);
					(horse.Profile.Cost, horse.Profile.Keen) = (cost, keen);
				}
				return horse;
			}))).Runners.First(r => r.Entrant.HorseId == 0).Behind);
			var (poor, good) = (Behind(46), Behind(74));
			Check.That(poor - good > 0.2, $"{attr}: beaten {poor:0.00} lengths with 46 of it and {good:0.00} with 74");
		}
	}

	[Test]
	public static void TheBestHorseWinsOftenButNotAlways()
	{
		RaceSetup Strong(double better, ulong seed) => Shared.Drawn(8, seed, rng => Enumerable.Range(0, 8).Select(i => Shared.OnTheDay(rng, i == 0 ? 60 + better : 60, i == 0 ? 60 + better : 60, rng.Next(), i)));
		var little = WinShare(seed => Strong(4, seed), id => id == 0, 300);
		var much = WinShare(seed => Strong(12, seed), id => id == 0, 300);
		Check.Between(0.24, 0.50, little, "wins of a horse four points better");
		Check.Between(0.65, 0.97, much, "wins of a horse twelve points better");
	}

	[Test]
	public static void InstructionsChangeTheRide()
	{
		double Early(PositionCall call) => Enumerable.Range(1, 60).Average(seed =>
		{
			var setup = Shared.Race(8.5, (ulong)seed, [Shared.Horse(60, 60, 0.52, 0, new Tactics { Position = call }), .. Enumerable.Range(1, 7).Select(i => Shared.Horse(60, 60, 0.3 + 0.08 * i, i))]);
			return RaceSim.Run(setup).Runners.First(r => r.Entrant.HorseId == 0).Calls[0].Position;
		});
		var (lead, asked, back) = (Early(PositionCall.Lead), Early(PositionCall.JockeysCall), Early(PositionCall.DropIn));
		Check.That(lead + 0.8 < asked && asked + 0.8 < back, $"average early place: sent {lead:0.0}, left alone {asked:0.0}, taken back {back:0.0}");
	}

	[Test]
	public static void ConditionShowsInTheRace()
	{
		var race = new RaceCard { Surface = Surface.Dirt, Furlongs = 8, Track = "cinder", Type = RaceType.Allowance1 };
		double Time(double fitness, double freshness, double edge)
		{
			var horse = new Horse { Now = [60, 60, 60, 60, 60], Fitness = fitness, Freshness = freshness, Edge = edge, Seen = ["cinder", "Dirt"] };
			var profile = Preparation.Profile(Shared.Content, horse, race, Going.Fast, 120, 0, 1);
			return Enumerable.Range(1, 10).Average(seed => RaceSim.Run(Shared.Race(8, (ulong)seed, new Entrant { Profile = profile.Copy() })).FinalTime);
		}
		double Lengths(double worse, double better) => (worse - better) * 16.4 / Units.Length;
		var ready = Time(90, 92, 65);
		Check.Between(1.2, 6, Lengths(Time(62, 92, 65), ready), "lengths a short horse gives away");
		Check.Between(1.5, 7, Lengths(Time(90, 50, 65), ready), "lengths a tired horse gives away");
		Check.Between(0.7, 5, Lengths(Time(90, 92, 10), ready), "lengths a dull horse gives away");
	}

	[Test]
	public static void WhoWalkedTheCourseIsFasterOnTheGrassOnly()
	{
		double Time(Surface surface, double walked)
		{
			var race = new RaceCard { Surface = surface, Furlongs = 8, Track = "alder", Type = RaceType.Allowance1 };
			var horse = new Horse { Now = [60, 60, 60, 60, 60], Fitness = 85, Freshness = 90, Edge = 60, Seen = ["alder", "Turf", "Dirt"], NextRace = { ["grass"] = walked } };
			var profile = Preparation.Profile(Shared.Content, horse, race, surface == Surface.Turf ? Going.Firm : Going.Fast, 120, 0, 1);
			return Enumerable.Range(1, 10).Average(seed => RaceSim.Run(Shared.Race(8, (ulong)seed, new Entrant { Profile = profile.Copy() })).FinalTime);
		}
		double Walk(bool refined) => Effects.Resolve(Shared.Content.Card("walk_the_course"), refined).Effects.Single().Amount;
		double Lengths(double walked) => (Time(Surface.Turf, 0) - Time(Surface.Turf, walked)) * 16.4 / Units.Length;
		Check.Between(0.7, 1.5, Lengths(Walk(false)), "about a length, as the card says");
		Check.Between(1.2, 1.8, Lengths(Walk(true)), "a length and a half when it is refined");
		Check.Equal(Time(Surface.Dirt, 0), Time(Surface.Dirt, Walk(true)), "and nothing on dirt");
	}

	[Test]
	public static void SurfaceAndWetGroundMatter()
	{
		double Time(double turf, double wet, Going going)
		{
			var race = new RaceCard { Surface = Surface.Turf, Furlongs = 8, Track = "alder", Type = RaceType.Allowance1 };
			var horse = new Horse { Now = [60, 60, 60, 60, 60], Fitness = 85, Freshness = 90, Edge = 60, Turf = turf, Wet = wet, Seen = ["alder", "Turf"] };
			var profile = Preparation.Profile(Shared.Content, horse, race, going, 120, 0, 1);
			return Enumerable.Range(1, 10).Average(seed => RaceSim.Run(Shared.Race(8, (ulong)seed, new Entrant { Profile = profile.Copy() })).FinalTime);
		}
		Check.That(Time(-0.7, 0, Going.Firm) - Time(0.6, 0, Going.Firm) > 0.35, "a horse that hates grass is well beaten on it");
		Check.That(Time(0.3, 0, Going.Soft) - Time(0.3, 0, Going.Firm) > 1, "soft ground is slow for everyone");
		Check.That(Time(0.3, -0.7, Going.Soft) - Time(0.3, 0.7, Going.Soft) > 0.35, "and worse for a horse that dislikes it");
	}
}
