using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;

namespace HorseGame.Lab;

/// <summary>Whether speed figures say what a horse is worth: against its attributes, and against the state of the track.</summary>
public static class FigureLab
{
	private static readonly Course Dirt = new() { Surface = Surface.Dirt, Furlongs = 8, TurnRadius = 128, Stretch = 320 };
	private static readonly Course Turf = new() { Surface = Surface.Turf, Furlongs = 7, TurnRadius = 110, Stretch = 300 };

	/// <summary>Seven ordinary horses and one to look at, which is horse 0. The same company for every version of it.</summary>
	private static RaceSetup Company(Course course, double furlongs, ulong seed, double rail, Func<Rng, RunnerProfile> look, Tactics tactics = null)
	{
		var rng = Rng.Stream(seed, "company");
		var setup = new RaceSetup { Path = new RacePath(course, furlongs), Seed = seed, RailDepth = rail };
		var post = rng.Int(0, 8);
		for (var i = 0; i < 8; i++)
		{
			var early = rng.Next();
			var profile = RunnerProfile.FromAttributes(60, rng.Normal(60, 6), 60, rng.Normal(60, 6), rng.Normal(60, 6), early);
			profile.Cost = rng.Normal(1, 0.009, 0.975, 1.03);
			profile.Keen = rng.Range(0.1, 0.45);
			if (i == post)
			{
				var (cost, keen) = (profile.Cost, profile.Keen);
				profile = look(Rng.Stream(seed, "early"));
				(profile.Cost, profile.Keen) = (cost, keen);
			}
			setup.Entrants.Add(new Entrant { HorseId = i == post ? 0 : i + 1, Name = "", Profile = profile, Jockey = new JockeySkill(0.65, 0.65, 0.65), Tactics = i == post && tactics != null ? tactics : new Tactics() });
		}
		return setup;
	}

	/// <summary>
	/// What ten points of an attribute are worth in company, in points of the speed figure, against what
	/// <see cref="Figures.Rating"/> counts for them.
	/// </summary>
	public static void Worth(Options options)
	{
		var races = options.Whole("races", 1200);
		string[] names = ["Speed", "Turn of Foot", "Stamina", "Gate", "Racing Sense"];
		double[] trips = [6, 8.5, 10];
		Console.WriteLine($"Points of the figure gained by ten more points of one attribute (50 to 60 / 60 to 70), {races} races each against equals");
		Console.WriteLine($"{"",-14}" + string.Concat(trips.Select(f => $"{Units.ShortDistance(f) + ", rider's choice",26}{"best order",16}{"counted",9}")));
		var cells = (from attribute in Enumerable.Range(0, 5) from trip in trips from own in new[] { false, true } select (attribute, trip, own)).ToList();
		var table = Lab.Many(cells.Count, n =>
		{
			var (attribute, trip, own) = cells[(int)n - 1];
			double Average(double points)
			{
				var a = new double[] { 60, 60, 60, 60, 60 };
				a[attribute] = points;
				RunnerProfile Look(Rng rng) => RunnerProfile.FromAttributes(a[0], a[1], a[2], a[3], a[4], rng.Next());
				var order = own ? new Tactics { Move = Tactics.MoveFor(Look(new Rng(1)).RunLength) } : null;
				return Enumerable.Range(1, races).Average(seed =>
				{
					var setup = Company(Dirt, trip, (ulong)seed, RaceTuning.FairRail, Look, order);
					return Figures.Of(RaceSim.Run(setup).Runners.First(r => r.Entrant.HorseId == 0).Time, setup.Path, Going.Fast, setup.RailDepth);
				});
			}
			var (low, middle, high) = (Average(50), Average(60), Average(70));
			return (Low: middle - low, High: high - middle);
		});
		for (var attribute = 0; attribute < 5; attribute++)
		{
			var row = $"{names[attribute],-14}";
			foreach (var trip in trips)
			{
				var (free, best) = (table[cells.IndexOf((attribute, trip, false))], table[cells.IndexOf((attribute, trip, true))]);
				var (even, more) = (new double[] { 60, 60, 60, 60, 60 }, new double[] { 60, 60, 60, 60, 60 });
				more[attribute] = 70;
				row += $"{free.Low,17:+0.00;-0.00} /{free.High,6:+0.00;-0.00}{best.Low,8:+0.00;-0.00} /{best.High,6:+0.00;-0.00}{Figures.Rating(more, trip) - Figures.Rating(even, trip),9:+0.00;-0.00}";
			}
			Console.WriteLine(row);
		}
	}

	/// <summary>The average figure of ordinary fields by the state of the rail. A figure should not depend on the week it was run in.</summary>
	public static void Variant(Options options)
	{
		var races = options.Whole("races", 500);
		double[] rails = [RaceTuning.QuickRail, 0.014, 0.016, RaceTuning.FairRail, 0.035, RaceTuning.DeepRail];
		(string Name, Course Course, double Trip)[] trips = [("dirt 5f", Dirt, 5), ("dirt 6f", Dirt, 6), ("dirt 1m", Dirt, 8), ("dirt 1 1/16m", Dirt, 8.5), ("dirt 1 1/4m", Dirt, 10), ("dirt 1 1/2m", Dirt, 12), ("turf 1m", Turf, 8), ("turf 1 1/8m", Turf, 9)];
		Console.WriteLine($"Average figure of fields of eight ordinary horses, {races} races each, by the depth of the rail (quick {RaceTuning.QuickRail}, fair {RaceTuning.FairRail}, deep {RaceTuning.DeepRail}, synthetic 0.016)");
		Console.WriteLine($"{"",-14}" + string.Concat(rails.Select(r => $"{r,9:0.000}")) + "   points for 0.01: quick, deep");
		var table = Lab.Many(trips.Length * rails.Length, n =>
		{
			var (trip, rail) = (trips[((int)n - 1) / rails.Length], rails[((int)n - 1) % rails.Length]);
			return Enumerable.Range(1, races).Average(seed =>
			{
				var setup = Company(trip.Course, trip.Trip, (ulong)seed, rail, rng => RunnerProfile.FromAttributes(60, 60, 60, 60, 60, rng.Next()));
				return RaceSim.Run(setup).Runners.Average(r => Figures.Of(r.Time, setup.Path, Going.Fast, rail));
			});
		});
		for (var i = 0; i < trips.Length; i++)
		{
			var row = table.Skip(i * rails.Length).Take(rails.Length).ToList();
			Console.WriteLine($"{trips[i].Name,-14}" + string.Concat(row.Select(v => $"{v,9:0.0}")) + $"   {(row[0] - row[3]) / 2.0:0.00}, {(row[3] - row[5]) / 2.2:0.00}");
		}
	}
}
