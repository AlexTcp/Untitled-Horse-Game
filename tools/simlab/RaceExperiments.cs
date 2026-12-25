using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core;
using HorseGame.Core.Racing;

namespace HorseGame.Lab;

/// <summary>Controlled experiments on the race model: one thing changes, everything else is drawn from the same seeds.</summary>
public static class RaceExperiments
{
	public static readonly double[] StyleEarly = [0.03, 0.30, 0.60, 1.0];
	private static readonly string[] StyleNames = ["front-runner", "stalker", "mid-pack", "closer"];

	/// <summary>An ordinary horse of a given level and style, with a little of the day in it.</summary>
	private static Entrant Horse(Rng rng, double speed, double stamina, int style, string name = "")
	{
		var profile = RunnerProfile.FromAttributes(speed, rng.Normal(60, 6), stamina, rng.Normal(60, 6), rng.Normal(60, 6), StyleEarly[style]);
		profile.Cost = rng.Normal(1, 0.009, 0.975, 1.03);
		profile.Keen = rng.Range(0.1, 0.45);
		profile.Bold = rng.Range(-0.3, 0.5);
		profile.Kickback = rng.Range(0, 0.4);
		return new Entrant { Name = name, Profile = profile, Jockey = new JockeySkill(rng.Range(0.35, 0.75), rng.Range(0.35, 0.75), rng.Range(0.35, 0.75)) };
	}

	/// <summary>Puts the entrants in the gate in random order and runs the race.</summary>
	private static RaceResult Race(Rng rng, double furlongs, List<Entrant> field)
	{
		rng.Shuffle(field);
		return RaceSim.Run(new RaceSetup { Path = new RacePath(RaceBasics.Mile, furlongs), Seed = rng.NextULong(), Entrants = field });
	}

	public static void Distance(Options options)
	{
		var races = options.Whole("races", 600);
		Console.WriteLine($"Field of eight: one sprinter (speed 72, stamina 48), one stayer (48, 72), six at 60/60. {races} races each. Fair share 12.5%");
		Console.WriteLine($"{"distance",-10}{"sprinter wins",16}{"stayer wins",16}   sprinter beats stayer   lengths between them");
		foreach (var f in new[] { 5.0, 6, 7, 8, 9, 10, 12 })
		{
			var results = Lab.Many(races, seed =>
			{
				var rng = Rng.Stream(seed, "distance");
				var field = new List<Entrant> { Horse(rng, 72, 48, rng.Int(0, 4), "sprinter"), Horse(rng, 48, 72, rng.Int(0, 4), "stayer") };
				for (var i = 0; i < 6; i++)
					field.Add(Horse(rng, 60, 60, rng.Int(0, 4)));
				var result = Race(rng, f, field);
				var (a, b) = (result.Runners.First(r => r.Entrant.Name == "sprinter"), result.Runners.First(r => r.Entrant.Name == "stayer"));
				return (a: a.Position == 1, b: b.Position == 1, ahead: a.Position < b.Position, gap: b.Behind - a.Behind);
			});
			Console.WriteLine($"{Units.ShortDistance(f),-10}{Lab.Share(results.Count(r => r.a), races),16}{Lab.Share(results.Count(r => r.b), races),16}   {Lab.Share(results.Count(r => r.ahead), races),18}     {Lab.Mean([.. results.Select(r => r.gap)], "0.0"),12}");
		}
	}

	public static void Pace(Options options)
	{
		var races = options.Whole("races", 800);
		var f = options.Number("distance", 8);
		Console.WriteLine($"Eight equal horses (60/60) over {Units.ShortDistance(f)}. The rest of the field is stalkers, mid-pack and closers. {races} races each. Fair share 12.5%");
		Console.WriteLine($"{"front-runners",-15}{"half in",9}{"last 2f",9}{"each front-runner",19}{"each stalker",16}{"each mid-pack",16}{"each closer",16}   closer lengths behind");
		foreach (var fronts in new[] { 0, 1, 2, 3, 4 })
		{
			var results = Lab.Many(races, seed =>
			{
				var rng = Rng.Stream(seed, "pace");
				var field = new List<Entrant>();
				for (var i = 0; i < 8; i++)
				{
					var style = i < fronts ? 0 : 1 + (i - fronts) % 3;
					field.Add(Horse(rng, 60, 60, style, style.ToString()));
				}
				var counts = Enumerable.Range(0, 4).Select(s => field.Count(e => e.Name == s.ToString())).ToArray();
				var result = Race(rng, f, field);
				return (winner: int.Parse(result.Runners[0].Entrant.Name), half: result.Fractions[1], last: result.FinalTime - result.Fractions[^3], counts,
					closer: result.Runners.Where(r => r.Entrant.Name == "3").Average(r => r.Behind));
			});
			string Each(int style)
			{
				var n = results[0].counts[style];
				return n == 0 ? "-" : Lab.Share(results.Count(r => r.winner == style), races * n);
			}
			Console.WriteLine($"{fronts,-15}{results.Average(r => r.half),9:0.00}{results.Average(r => r.last),9:0.00}{Each(0),19}{Each(1),16}{Each(2),16}{Each(3),16}   {results.Average(r => r.closer),10:0.0}");
		}
	}

	public static void Ground(Options options)
	{
		Console.WriteLine("The same horse alone, held to a path. Each path is 1.1 m. Lengths lost against the rail path (40 seeds)");
		Console.WriteLine($"{"distance",-10}{"turns",7}{"path 2",9}{"path 3",9}{"path 4",9}{"path 5",9}   geometry for path 4");
		foreach (var f in new[] { 6.0, 8, 9, 10 })
		{
			double Time(int path) => Enumerable.Range(1, 40).Average(seed => RaceSim.Run(RaceBasics.Setup(f, (ulong)seed,
				new Entrant { Profile = RunnerProfile.FromAttributes(60, 60, 60), HoldPath = RaceSim.RailGap + (path - 1) * RaceSim.StallWidth })).FinalTime);
			var rail = Time(1);
			var bend = new RacePath(RaceBasics.Mile, f).Segments.Where(s => s.Bend > 0 && s.Start < Units.Metres(f)).Sum(s => s.Length * s.Bend);
			Console.WriteLine($"{Units.ShortDistance(f),-10}{bend / Math.PI,7:0.0}{Lost(2),9:0.0}{Lost(3),9:0.0}{Lost(4),9:0.0}{Lost(5),9:0.0}   {bend * 3 * RaceSim.StallWidth / Units.Length,10:0.0}");
			double Lost(int path) => (Time(path) - rail) * 16.5 / Units.Length;
		}
	}

	public static void Strength(Options options)
	{
		var races = options.Whole("races", 800);
		Console.WriteLine($"One horse better by so many points in Speed and Stamina, in a field of eight at 60. {races} races each. Fair share 12.5%");
		Console.WriteLine($"{"better by",-11}{"wins 6f",16}{"in first three",17}{"wins 1m",16}{"in first three",17}{"wins 1 1/8m",16}");
		foreach (var better in new[] { -6, 0, 2, 4, 6, 9, 12, 18 })
		{
			var cells = new[] { 6.0, 8, 9 }.Select(f => Lab.Many(races, seed =>
			{
				var rng = Rng.Stream(seed, "strength");
				var field = new List<Entrant> { Horse(rng, 60 + better, 60 + better, rng.Int(0, 4), "it") };
				for (var i = 0; i < 7; i++)
					field.Add(Horse(rng, 60, 60, rng.Int(0, 4)));
				return Race(rng, f, field).Runners.First(r => r.Entrant.Name == "it").Position;
			})).ToArray();
			Console.WriteLine($"{better,-11}{Lab.Share(cells[0].Count(p => p == 1), races),16}{Lab.Share(cells[0].Count(p => p <= 3), races),17}{Lab.Share(cells[1].Count(p => p == 1), races),16}{Lab.Share(cells[1].Count(p => p <= 3), races),17}{Lab.Share(cells[2].Count(p => p == 1), races),16}");
		}
	}

	public static void Styles(Options options)
	{
		var races = options.Whole("races", 800);
		Console.WriteLine($"Random fields of six to twelve, all 60/60, styles drawn evenly. {races} races each");
		foreach (var f in new[] { 6.0, 8.5 })
		{
			var results = Lab.Many(races, seed =>
			{
				var rng = Rng.Stream(seed, "styles");
				var field = Enumerable.Range(0, rng.Int(6, 13)).Select(_ => { var s = rng.Int(0, 4); return Horse(rng, 60, 60, s, s.ToString()); }).ToList();
				var result = Race(rng, f, field);
				return result.Runners.Select(r => (style: int.Parse(r.Entrant.Name), first: r.Calls[0], half: r.Calls[1], r.Position, r.Behind, size: field.Count, r.PathsWide, r.HeldUp)).ToArray();
			}).SelectMany(r => r).ToArray();
			Console.WriteLine($"{Units.ShortDistance(f)}: {"",-10}{"back at 1/4",12}{"place there",12}{"back at 1/2",12}{"wins per fair share",21}{"beaten by",11}{"paths wide",11}{"held up, m",11}");
			for (var s = 0; s < 4; s++)
			{
				var mine = results.Where(r => r.style == s).ToArray();
				var fair = mine.Sum(r => 1.0 / r.size);
				Console.WriteLine($"    {StyleNames[s],-14}{mine.Average(r => r.first.Behind),8:0.0}{mine.Average(r => (r.first.Position - 1.0) / (r.size - 1)),12:0%}{mine.Average(r => r.half.Behind),12:0.0}{mine.Count(r => r.Position == 1) / fair,17:0.00}{mine.Average(r => r.Behind),15:0.0}{mine.Average(r => r.PathsWide),11:0.0}{mine.Average(r => r.HeldUp),11:0.0}");
			}
		}
	}

	public static void Orders(Options options)
	{
		var races = options.Whole("races", 500);
		var f = options.Number("distance", 8);
		Console.WriteLine($"Your horse (60/60) in a field of eight equals over {Units.ShortDistance(f)}: average lengths behind the winner by instruction. {races} races each, about ±0.25");
		foreach (var (scene, fronts) in new[] { ("no other speed", 0), ("two others want the lead", 2) })
		{
			Console.WriteLine($"{scene,-26}" + string.Concat(Enum.GetNames<PositionCall>().Select(n => $"{n,13}")) + "   " + string.Concat(Enum.GetNames<MoveCall>().Select(n => $"{n,13}")));
			for (var style = 0; style < 4; style++)
			{
				var s = style;
				double Try(Tactics tactics) => Lab.Many(races, seed =>
				{
					var rng = Rng.Stream(seed, "orders");
					var mine = Horse(rng, 60, 60, s, "mine");
					mine.Tactics = tactics;
					var field = new List<Entrant> { mine };
					for (var i = 0; i < 7; i++)
						field.Add(Horse(rng, 60, 60, i < fronts ? 0 : 1 + i % 3));
					return Race(rng, f, field).Runners.First(r => r.Entrant.Name == "mine").Behind;
				}).Average();
				Console.WriteLine($"  {StyleNames[s],-24}" + string.Concat(Enum.GetValues<PositionCall>().Select(p => $"{Try(new Tactics { Position = p }),13:0.00}"))
					+ "   " + string.Concat(Enum.GetValues<MoveCall>().Select(m => $"{Try(new Tactics { Move = m }),13:0.00}")));
			}
		}
	}
}
