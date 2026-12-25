using System;
using HorseGame.Core.Content;

namespace HorseGame.Core.Horses;

/// <summary>How a horse gets better: a little by growing up, more by the right work at the right time.</summary>
public static class Development
{
	/// <summary>A week of growing up. Early horses have mostly done it, late ones do it in the fall.</summary>
	public static void Grow(Horse horse, int week, Rng rng)
	{
		var pull = (horse.Age, horse.Growth) switch
		{
			(<= 2, Growth.Early) => 0.026,
			(<= 2, Growth.Average) => 0.022,
			(<= 2, _) => Num.Lerp(0.010, 0.030, Num.Share(week, 6, 22)),
			(3, Growth.Early) => 0.014,
			(3, Growth.Average) => 0.020,
			(3, _) => Num.Lerp(0.010, 0.042, Num.Share(week, 8, 20)),
			(4, Growth.Late) => 0.018,
			(4, _) => 0.008,
			_ => 0.002,
		};
		for (var i = 0; i < 5; i++)
		{
			var gain = (horse.Ceiling[i] - horse.Now[i]) * pull * rng.Range(0.5, 1.5);
			if (horse.Age >= 7 && i is (int)Attr.Speed or (int)Attr.Foot)
				gain = -0.05 * (horse.Age - 6);
			Add(horse, i, gain, seen: 0.7);
		}
	}

	/// <summary>
	/// How fast an attribute is learned. Manners come quicker than legs: a few mornings at the gate make a racehorse of a
	/// green one, while speed takes a season. A lesson of any kind is so worth about the same (`lab worth`).
	/// </summary>
	public static double Quick(Attr attr) => attr switch { Attr.Gate or Attr.Sense => 2.5, Attr.Foot => 1.8, _ => 1 };

	/// <summary>
	/// Work turns into ability by how the horse responds, how much room it has left, and whether it is fresh enough to
	/// take anything in.
	/// </summary>
	public static double Train(Horse horse, Attr attr, double amount, double help = 1)
	{
		var i = (int)attr;
		var room = Num.Clamp01((horse.Ceiling[i] - horse.Now[i]) / 14) * 1.25;
		var fresh = Num.Remap(horse.Freshness, 15, 60, 0.35, 1);
		var temper = horse.Temperament switch
		{
			Temperament.Professional => 1.10,
			Temperament.Nervous => attr is Attr.Gate or Attr.Sense ? 0.85 : 1,
			Temperament.Idle => 0.92,
			_ => 1.0,
		};
		var gain = amount * Quick(attr) * horse.Response * room * fresh * temper * help;
		Add(horse, i, gain, seen: 0.85);
		return gain;
	}

	/// <summary>A race teaches too, most of all a first one.</summary>
	public static void Learn(Horse horse, int racesBefore)
	{
		var fresh = racesBefore == 0 ? 1.05 : racesBefore < 4 ? 0.55 : 0.14;
		Train(horse, Attr.Sense, fresh);
		Train(horse, Attr.Gate, fresh * 0.8);
	}

	private static void Add(Horse horse, int i, double gain, double seen)
	{
		var before = horse.Now[i];
		horse.Now[i] = Math.Clamp(horse.Now[i] + gain, 10, horse.Ceiling[i]);
		gain = horse.Now[i] - before;
		horse.GainedLately[i] += gain;
		// Those who work with it every day notice most of it.
		horse.Known.Now[i].Shift(gain * seen);
	}
}
