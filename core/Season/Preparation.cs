using System;
using System.Collections.Generic;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;

namespace HorseGame.Core.Season;

/// <summary>Things that make a horse run better or worse than its bare ability. Used to ask "what if" after a race.</summary>
[Flags]
public enum Factors { None = 0, Condition = 1, Ground = 2, Weight = 4, Day = 8, All = 15 }

/// <summary>Turns a horse as it is today into the physical profile the race simulation runs.</summary>
public static class Preparation
{
	/// <summary>Condition a horse is judged against: fit, fresh and reasonably sharp.</summary>
	private const double GoodFitness = 0.85, GoodFreshness = 0.90, GoodEdge = 0.65;

	/// <param name="day">This day's form as a change in the price of running: below 0 is a good day.</param>
	/// <param name="counted">Factors to include. The others are taken as neutral.</param>
	public static RunnerProfile Profile(GameContent content, Horse horse, RaceCard race, Going going, int weight, double day, int occasion, Factors counted = Factors.All)
	{
		var now = horse.Now;
		var p = RunnerProfile.FromAttributes(now[(int)Attr.Speed], now[(int)Attr.Foot], now[(int)Attr.Stamina],
			Math.Min(99, now[(int)Attr.Gate] + horse.NextRace.GetValueOrDefault("gate")), now[(int)Attr.Sense], horse.Early);

		var condition = counted.HasFlag(Factors.Condition);
		var fitness = condition ? horse.Fitness / 100 : GoodFitness;
		var fresh = condition ? horse.Freshness / 100 : GoodFreshness;
		var edge = condition ? horse.Edge / 100 : GoodEdge;
		p.Cruise *= 1 - 0.045 * (1 - fitness) * (1 - fitness);
		p.Reserve *= (1 - 0.30 * (1 - fresh) * (1 - fresh)) * (0.97 + 0.06 * edge);
		p.Top *= 0.996 + 0.008 * edge;
		p.Quickness *= 0.96 + 0.08 * edge;
		p.GateDelay -= 0.025 * (edge - 0.5);

		// Everyone runs on the same ground; how each likes it differs.
		p.Cost *= Ground.Cost(race.Surface, going);
		if (counted.HasFlag(Factors.Ground))
		{
			var liking = race.Surface switch { Surface.Turf => horse.Turf, Surface.Synthetic => horse.Synthetic, _ => horse.Dirt };
			p.Cost *= Suited(liking, horse.Adaptability);
			var wet = Ground.Wetness(going);
			if (wet > 0)
				p.Cost *= 1 + (Suited(Math.Clamp(horse.Wet + content.QuirkSum(horse, "wet"), -1, 1), horse.Adaptability) - 1) * wet;
			if (!horse.Seen.Contains(race.Track))
				p.Cost *= 1 + 0.004 * (1 - horse.Adaptability) + content.QuirkSum(horse, "newTrack");
			if (!horse.Seen.Contains(race.Surface.ToString()))
				p.Cost *= 1 + 0.004 * (1 - horse.Adaptability);
		}
		if (counted.HasFlag(Factors.Weight))
			p.Cost *= 1 + 0.0007 * (weight - 120);
		if (counted.HasFlag(Factors.Day))
			p.Cost *= 1 + day;

		// Nature.
		p.Cost *= 1 + content.QuirkSum(horse, "raceCost") - horse.NextRace.GetValueOrDefault("shoes");
		if (race.Surface == Surface.Turf)
			p.Cost *= 1 - horse.NextRace.GetValueOrDefault("grass");
		if (race.Type == RaceType.Stakes)
			p.Cost *= 1 + content.QuirkSum(horse, "stakes");
		if (race.Entries.Count >= 10)
			p.Cost *= 1 + content.QuirkSum(horse, "bigField");
		var calm = Num.Clamp01(horse.Settled + horse.NextRace.GetValueOrDefault("calm"));
		switch (horse.Temperament)
		{
			case Temperament.Keen:
				p.Keen = 0.78 * (1 - 0.6 * calm);
				break;
			case Temperament.Nervous:
				var nerves = (0.5 + 0.2 * occasion) * (1 - calm);
				p.Keen = 0.25 + 0.35 * nerves;
				p.GateDelay += 0.035 * nerves;
				p.PoorStart += 0.03 * nerves;
				p.Cost *= 1 + 0.004 * nerves;
				p.Bold = -0.25;
				break;
			case Temperament.Bold:
				p.Keen = 0.38;
				p.Bold = 0.65;
				break;
			case Temperament.Idle:
				p.Keen = 0.05;
				p.Idle = 0.65;
				break;
			case Temperament.Professional:
				p.Keen = 0.08;
				p.Bold = 0.2;
				p.Sense = Math.Min(1, p.Sense + 0.05);
				break;
			default:
				p.Keen = 0.15;
				break;
		}
		p.Kickback = Num.Clamp01(0.15 + content.QuirkSum(horse, "kickback"));
		p.NeedsLead = Num.Clamp01(content.QuirkSum(horse, "needsLead"));
		p.Hangs = Num.Clamp01(content.QuirkSum(horse, "hangs"));
		p.RunLength *= 1 - (1 - StopsEarly) * Math.Min(1, p.Hangs / 0.9);
		p.Fight = Math.Clamp(content.QuirkSum(horse, "fight"), -1, 1);
		p.Idle = Num.Clamp01(p.Idle + content.QuirkSum(horse, "idle"));
		p.Bold = Math.Clamp(p.Bold + content.QuirkSum(horse, "bold"), -1, 1);
		p.Early = Num.Clamp01(p.Early + content.QuirkSum(horse, "early"));
		p.GateDelay += content.QuirkSum(horse, "gateDelay");
		p.PoorStart += content.QuirkSum(horse, "poorStart");
		p.RailShy = Num.Clamp01(content.QuirkSum(horse, "railShy"));
		if (horse.Blinkers)
		{
			p.Early = Num.Clamp01(p.Early - 0.12);
			p.Idle *= 0.35;
			if (!horse.HalfCups)
				p.Keen = Num.Clamp01(p.Keen + 0.12);
		}
		return p;
	}

	/// <summary>How much of its run a horse makes that stops trying once it is in front.</summary>
	public const double StopsEarly = 0.50;

	/// <summary>Price of running for a liking from -1 to 1. A dislike costs more than a liking gives.</summary>
	private static double Suited(double liking, double adaptability) =>
		liking >= 0 ? 1 - 0.013 * liking : 1 - 0.026 * liking * (1.3 - 0.6 * adaptability);

	/// <summary>The day's form: a bell curve, narrow for a consistent horse, with bad days worse than good days are good.</summary>
	public static double Day(Rng rng, Horse horse)
	{
		var form = rng.Normal(0, Num.Lerp(0.019, 0.006, horse.Consistency));
		return form > 0 ? form * 1.25 : form;
	}

	/// <summary>How well this rider and horse know each other, 0 to 1.</summary>
	public static double Partnership(Horse horse, int jockey, double help) =>
		Num.Clamp01(0.18 * horse.Riders.GetValueOrDefault(jockey) + horse.NextRace.GetValueOrDefault("partner") + help);
}
