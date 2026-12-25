using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;

namespace HorseGame.Core.Season;

/// <summary>How well a race suits a horse, as far as the barn can tell.</summary>
public enum Fit { Outclassed, UpAgainstIt, HasAChance, FitsWell, StandsOut }

/// <summary>
/// What the barn makes of a horse from what it knows, never from the truth. Screens and season bots both ask here, so
/// a bot is told no more than the player.
/// </summary>
public static class Advice
{
	/// <summary>Present ability as the barn believes it.</summary>
	public static double[] Now(Horse horse) => [.. horse.Known.Now.Select(e => e.Mean)];

	public static double[] Ceiling(Horse horse) => [.. horse.Known.Ceiling.Select(e => e.Mean)];

	public static Estimate On(Horse horse, Surface surface) => surface switch
	{
		Surface.Turf => horse.Known.Turf,
		Surface.Synthetic => horse.Known.Synthetic,
		_ => horse.Known.Dirt,
	};

	/// <summary>Figure points a liking is worth. A dislike costs more than a liking gains.</summary>
	private static double Liking(double liking) => liking >= 0 ? liking * 3.5 : liking * 7;

	/// <summary>The figure it should run on a good day over this trip and surface.</summary>
	public static double Expected(Horse horse, double furlongs, Surface surface) => Figures.Rating(Now(horse), furlongs) + Liking(On(horse, surface).Mean);

	/// <summary>How far off that figure may be, two times in three.</summary>
	public static double Doubt(Horse horse, double furlongs)
	{
		var share = Figures.SpeedShare(furlongs);
		var (speed, stamina) = (horse.Known.Now[(int)Attr.Speed].Sigma * share, horse.Known.Now[(int)Attr.Stamina].Sigma * (1 - share));
		return Math.Sqrt(speed * speed + stamina * stamina);
	}

	/// <summary>Points above or below what it usually takes to win such a race.</summary>
	public static double Margin(Horse horse, RaceCard race) => Expected(horse, race.Furlongs, race.Surface) - Figures.ClassPar(race);

	public static Fit FitFor(Horse horse, RaceCard race) => Margin(horse, race) switch
	{
		>= 4 => Fit.StandsOut,
		>= 0 => Fit.FitsWell,
		>= -4.5 => Fit.HasAChance,
		>= -9 => Fit.UpAgainstIt,
		_ => Fit.Outclassed,
	};

	public static string Word(Fit fit) => fit switch
	{
		Fit.StandsOut => "Stands out",
		Fit.FitsWell => "Fits well",
		Fit.HasAChance => "Has a chance",
		Fit.UpAgainstIt => "Up against it",
		_ => "Outclassed",
	};

	/// <summary>Trips within a point or so of its best one.</summary>
	public static (double Low, double High) Trips(Horse horse)
	{
		var now = Now(horse);
		double Worth(double f) => Figures.Rating(now, f) - 0.10 * Math.Abs(f - 7.5);
		var best = Figures.Trips.Max(Worth);
		var good = Figures.Trips.Where(f => Worth(f) > best - 1.6).ToList();
		return (good[0], good[^1]);
	}

	/// <summary>What the crew would mention about sending this horse to this race. The worrying things first.</summary>
	public static List<string> Remarks(Horse horse, RaceCard race, Outlook day, GameContent content)
	{
		var list = new List<string>();
		var known = horse.Known;
		if (day.Freshness < 55)
			list.Add("He would come to it tired.");
		else if (day.Fitness < 58)
			list.Add("He is short of work for a race.");
		var longest = horse.Lines.Count == 0 ? 0 : horse.Lines.Max(l => l.Furlongs);
		if (horse.Lines.Count == 0)
			list.Add("It would be his first race.");
		else if (race.Furlongs > longest + 0.9)
			list.Add($"He has never gone further than {Units.DistanceName(longest).ToLowerInvariant()}.");
		var (low, high) = Trips(horse);
		if (race.Furlongs < low - 0.4)
			list.Add("It looks short for him.");
		else if (race.Furlongs > high + 0.4)
			list.Add("It looks far for him.");
		var on = On(horse, race.Surface);
		if (race.Surface != Surface.Dirt && !horse.Seen.Contains(race.Surface.ToString()))
			list.Add($"He has never set foot on {(race.Surface == Surface.Turf ? "the grass" : "a synthetic track")}.");
		else if (on.Mean < -0.25)
			list.Add($"He does not care for {(race.Surface == Surface.Turf ? "grass" : race.Surface == Surface.Synthetic ? "synthetic tracks" : "dirt")}.");
		else if (on.Mean > 0.3)
			list.Add($"He loves {(race.Surface == Surface.Turf ? "the grass" : race.Surface == Surface.Synthetic ? "synthetic tracks" : "dirt")}.");
		foreach (var quirk in horse.Quirks.Where(known.KnowsQuirk))
			if (quirk == "big_day" && race.Type == RaceType.Stakes)
				list.Add($"{content.Quirk(quirk).Name}: he likes an occasion.");
		return [.. list.Take(3).Select(text => Training.Effects.Speak(horse, text))];
	}

	/// <summary>Ability of an average horse at the trip, taken off: how much the trip itself suits, best at 0.</summary>
	public static List<(double Furlongs, double Points)> TripCurve(Horse horse)
	{
		var now = Now(horse);
		var worths = Figures.Trips.Select(f => (f, Figures.Rating(now, f) - 0.10 * Math.Abs(f - 7.5))).ToList();
		var best = worths.Max(x => x.Item2);
		return [.. worths.Select(x => (x.f, x.Item2 - best))];
	}

	/// <summary>A liking in words, or that nobody knows yet.</summary>
	public static string SurfaceWord(Estimate liking) => liking.Sigma > 0.42 ? "Not tried" : liking.Mean switch
	{
		> 0.4 => "Loves it",
		> 0.15 => "Likes it",
		> -0.15 => "Handles it",
		> -0.4 => "Not his favourite",
		_ => "Hates it",
	};

	public static string TemperText(Temperament temper) => temper switch
	{
		Temperament.Kind => "Kind: takes things as they come. Easy to train and to ride.",
		Temperament.Keen => "Keen: sharpens on very little, and pulls when held back.",
		Temperament.Nervous => "Nervous: crowds, strangers and the gate upset him. Schooling helps.",
		Temperament.Bold => "Bold: happy in a tight gap, and hard to pass.",
		Temperament.Idle => "Idle: does no more than he must. Wants company and a strong rider.",
		_ => "Professional: does his job wherever you send him.",
	};

	/// <summary>How sure the barn is of a horse, 0 to 1.</summary>
	public static double Sureness(Horse horse) => 1 - Num.Share(horse.Known.Now.Average(e => e.Sigma), 2.5, 10.5);
}
