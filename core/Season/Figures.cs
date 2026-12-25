using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;

namespace HorseGame.Core.Season;

/// <summary>
/// Speed figures, class levels and prices. A figure is on the same scale as the attributes: an ordinary racehorse runs
/// 60, and a horse ten points better at a trip runs ten points higher.
/// </summary>
public static class Figures
{
	private static readonly ConcurrentDictionary<(Surface, double, double, double, double, Going), double> Pars = [];

	/// <summary>How much of a race over this trip is Speed; the rest is Stamina. Measured with `lab weights`.</summary>
	public static double SpeedShare(double furlongs)
	{
		(double F, double Share)[] table = [(5, 0.79), (6, 0.72), (7, 0.64), (8, 0.57), (9, 0.49), (10, 0.42), (12, 0.31)];
		if (furlongs <= 5)
			return 0.79;
		for (var i = 1; i < table.Length; i++)
			if (furlongs <= table[i].F)
				return Num.Remap(furlongs, table[i - 1].F, table[i].F, table[i - 1].Share, table[i].Share);
		return 0.31;
	}

	/// <summary>Figure points for one per cent of the running time.</summary>
	public static double PerPercent(double furlongs) => furlongs <= 8 ? 7.5 : Num.Remap(furlongs, 8, 12, 7.5, 5.7);

	/// <summary>The time an ordinary horse needs over a course, in an ordinary race with this going.</summary>
	public static double Par(RacePath path, Going going)
	{
		var c = path.Course;
		return Pars.GetOrAdd((c.Surface, c.Furlongs, c.TurnRadius, c.Stretch, path.Furlongs, going), _ =>
		{
			double sum = 0;
			for (ulong seed = 1; seed <= 6; seed++)
			{
				var profile = RunnerProfile.FromAttributes(60, 60, 60, early: 0.3);
				profile.Cost *= Ground.Cost(c.Surface, going);
				sum += RaceSim.Run(new RaceSetup { Path = path, Going = going, Seed = seed, Entrants = [new Entrant { Profile = profile }] }).FinalTime;
			}
			// Company costs a little: traffic, ground and an uneven pace.
			return sum / 6 * 1.0035;
		});
	}

	/// <summary>
	/// What the state of the rail does to the times of a whole field, in points. Whoever makes figures takes it off: the
	/// same race is worth the same on a quick day and on a deep one. Measured with `lab variant`.
	/// </summary>
	public static double Variant(double rail) => (RaceTuning.FairRail - rail) * (rail < RaceTuning.FairRail ? 130 : 100);

	public static double Of(double time, RacePath path, Going going, double rail)
	{
		var par = Par(path, going);
		return 60 + PerPercent(path.Furlongs) * 100 * (par - time) / par - Variant(rail);
	}

	/// <summary>What a horse with these attributes would run at its best over a trip.</summary>
	public static double Rating(IReadOnlyList<double> now, double furlongs)
	{
		var share = SpeedShare(furlongs);
		// Too little turn of foot costs lengths. Plenty of it mostly decides when to make the run. Measured with `lab worth`.
		var foot = now[(int)Attr.Foot] - 60;
		return share * now[(int)Attr.Speed] + (1 - share) * now[(int)Attr.Stamina]
			+ (foot < 0 ? 0.14 : 0.04) * foot + (furlongs < 7.6 ? 0.05 : 0.03) * (now[(int)Attr.Gate] - 60) + 0.045 * (now[(int)Attr.Sense] - 60);
	}

	/// <summary>The figure it usually takes to win a race of this kind.</summary>
	public static double ClassPar(RaceCard race) => race.Type switch
	{
		RaceType.MaidenClaiming => ForPrice(race.Tag) - 3,
		RaceType.MaidenSpecial => race.Ages == "2yo" ? 60 : 65,
		RaceType.Claiming => ForPrice(race.Tag),
		RaceType.Allowance1 => 63,
		RaceType.Allowance2 => 67,
		RaceType.OptionalClaiming => 69,
		_ => (race.Ages == "2yo" ? -10 : race.Ages == "3yo" ? -5 : 0) + (race.Fillies ? -1.5 : 0) + race.Grade switch { 1 => 84, 2 => 82, 3 => 80, _ => 78 },
	};

	/// <summary>The figure that wins a claiming race for this tag.</summary>
	public static double ForPrice(double price) => price <= Knee ? 50.5 + Math.Log(price / 8000) / Math.Log(1.15) : 65.5 + Math.Log(price / Knee) / Math.Log(1.10);

	/// <summary>What a horse is worth that usually runs this figure: some points less than it takes to win for that tag.</summary>
	public static double PriceOf(double figure)
	{
		var wins = figure + 3.5;
		return wins <= 65.5 ? 8000 * Math.Pow(1.15, wins - 50.5) : Knee * Math.Pow(1.10, wins - 65.5);
	}

	/// <summary>Prices climb 15% a point up to allowance class and 10% above it.</summary>
	private static readonly double Knee = 8000 * Math.Pow(1.15, 15);

	/// <summary>A horse's best trip in furlongs by what is known or true of its Speed and Stamina.</summary>
	public static double BestTrip(IReadOnlyList<double> now)
	{
		double best = 6, most = -99;
		foreach (var f in Trips)
		{
			// Against others of its class, not against the clock: what it gains on an even horse.
			var rating = Rating(now, f) - 0.10 * Math.Abs(f - 7.5);
			if (rating > most)
				(best, most) = (f, rating);
		}
		return best;
	}

	public static readonly double[] Trips = [5, 5.5, 6, 6.5, 7, 8, 8.5, 9, 10, 12];

	/// <summary>What the market would give for a horse.</summary>
	public static int Value(Horse horse) => RoundPrice(PriceOf(InTheMarket(horse)));

	/// <summary>
	/// The figure buyers take a horse for: recent figures as anyone can read them, age, and the promise of the young.
	/// </summary>
	public static double InTheMarket(Horse horse)
	{
		double figure;
		if (horse.Lines.Count > 0)
		{
			// The best of the last three counts most, the average of them the rest.
			double best = 0, sum = 0;
			var n = Math.Min(3, horse.Lines.Count);
			for (var i = 0; i < n; i++)
			{
				var f = horse.Lines[^(i + 1)].Figure;
				best = Math.Max(best, f);
				sum += f;
			}
			figure = 0.6 * best + 0.4 * sum / n;
		}
		else
			figure = horse.Age <= 2 ? 53 : 51;
		// Promise: what the public hopes for from the young. It has not seen them work, and does not know what a barn knows.
		if (horse.Age <= 3)
			figure += horse.Lines.Count == 0 ? 5 : horse.Lines.Count < 6 ? 3 : 1;
		if (horse.Age >= 6)
			figure -= (horse.Age - 5) * 1.2;
		if (horse.Career().Wins == 0 && horse.Lines.Count >= 4)
			figure -= 2;
		if (horse.Off)
			figure -= 1 + horse.Setback.Weeks * 0.6;
		return figure;
	}

	/// <summary>Prices people actually say.</summary>
	public static int RoundPrice(double price)
	{
		var step = price < 10000 ? 500 : price < 50000 ? 1000 : price < 200000 ? 5000 : 25000;
		return Math.Max(2000, (int)(Math.Round(price / step) * step));
	}
}

/// <summary>What the state of the track does to everybody.</summary>
public static class Ground
{
	public static double Cost(Surface surface, Going going) => (surface switch { Surface.Turf => 0.998, Surface.Synthetic => 1.002, _ => 1.0 }) * going switch
	{
		Going.Good => 1.010,
		Going.Muddy => 1.020,
		Going.Sloppy => 1.014,
		Going.Yielding => 1.035,
		Going.Soft => 1.060,
		_ => 1.0,
	};

	/// <summary>How much a liking for wet ground matters, 0 to 1.</summary>
	public static double Wetness(Going going) => going switch
	{
		Going.Good => 0.35,
		Going.Muddy => 0.9,
		Going.Sloppy => 1,
		Going.Yielding => 0.7,
		Going.Soft => 1,
		_ => 0,
	};

	/// <summary>Weather to going: 0 dry, 1 damp, 2 wet, 3 soaking. Synthetic tracks drain.</summary>
	public static Going Of(Surface surface, int wet) => (surface, wet) switch
	{
		(Surface.Synthetic, _) => Going.Fast,
		(Surface.Turf, 0) => Going.Firm,
		(Surface.Turf, 1) => Going.Good,
		(Surface.Turf, 2) => Going.Yielding,
		(Surface.Turf, _) => Going.Soft,
		(_, 0) => Going.Fast,
		(_, 1) => Going.Good,
		(_, 2) => Going.Muddy,
		_ => Going.Sloppy,
	};
}
