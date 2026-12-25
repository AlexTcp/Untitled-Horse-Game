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

	/// <summary>
	/// Figure points a horse gains or gives away by its condition, against one that is fit, fresh and fairly sharp.
	/// Measured with `lab condition`.
	/// </summary>
	public static double Readiness(Outlook day)
	{
		var (unfit, tired, dull) = Short(day.Fitness, day.Freshness, day.Edge);
		return -unfit - tired - dull;
	}

	/// <summary>The points it gives away by each of the three. A sharp horse gains by its edge, so that one can be below nothing.</summary>
	public static (double Unfit, double Tired, double Dull) Short(double fitness, double freshness, double edge)
	{
		var (unfit, tired) = (Math.Max(0, 85 - fitness), Math.Max(0, 88 - freshness));
		return (unfit * (0.06 + 0.0032 * unfit), tired * (0.028 + 0.0016 * tired), 0.034 * (50 - edge));
	}

	/// <summary>Readiness of a horse as it usually goes to the races: a little short of its sharpest.</summary>
	public const double Usual = -0.7;

	/// <summary>
	/// The figures it will run in two races of three. Even a horse the barn knows well misses its best on most days, by
	/// the pace, the trip and the company: 3.5 points on average, give or take 5.4 (`lab estimates`).
	/// </summary>
	/// <param name="day">Condition on race day, when it can be foreseen.</param>
	public static (double Low, double High) Likely(Horse horse, double furlongs, Surface surface, Outlook? day = null)
	{
		var middle = Expected(horse, furlongs, surface) - 2.7 + (day is { } known ? Readiness(known) : Usual);
		var (doubt, luck) = (Doubt(horse, furlongs), 5.4);
		var either = Math.Sqrt(doubt * doubt + luck * luck);
		return (middle - either, middle + either);
	}

	/// <summary>Points above or below what it usually takes to win such a race.</summary>
	public static double Margin(Horse horse, RaceCard race) => Expected(horse, race.Furlongs, race.Surface) - Figures.ClassPar(race);

	/// <param name="day">Condition on race day, when it can be foreseen: a tired horse does not fit anywhere.</param>
	public static Fit FitFor(Horse horse, RaceCard race, Outlook? day = null) => (Margin(horse, race) + (day is { } known ? Math.Min(0, Readiness(known) - Usual) : 0)) switch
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

	/// <summary>"six furlongs to a mile" in short, or that it is all the same to the horse.</summary>
	public static string TripWords(Horse horse)
	{
		var (low, high) = Trips(horse);
		return high - low >= 5 ? "any distance" : low == high ? Units.ShortDistance(low) : $"{Units.ShortDistance(low)} to {Units.ShortDistance(high)}";
	}

	/// <summary>What the crew would mention about sending this horse to this race. The worrying things first.</summary>
	/// <param name="day">Condition on race day. Nothing for a race further off: much can change until then.</param>
	public static List<string> Remarks(Horse horse, RaceCard race, Outlook? day, GameContent content)
	{
		var list = new List<string>();
		var known = horse.Known;
		if (day is { Freshness: < 55 })
			list.Add("He would come to it tired.");
		else if (day is { Fitness: < 58 })
			list.Add("He is short of work for a race.");
		var longest = horse.Lines.Count == 0 ? 0 : horse.Lines.Max(l => l.Furlongs);
		if (horse.Career().Starts == 0)
			list.Add("It would be his first race.");
		else if (longest > 0 && race.Furlongs > longest + 0.9)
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

	/// <summary>How many metres the horse's one run for home seems to last. Nothing while the barn cannot tell yet.</summary>
	public static double? Run(Horse horse)
	{
		var now = horse.Known.Now;
		if (now[(int)Attr.Foot].Sigma > 6.5)
			return null;
		var run = Physiology.RunLength(Physiology.Sharpness(now[(int)Attr.Foot].Mean, now[(int)Attr.Speed].Mean, now[(int)Attr.Stamina].Mean));
		return horse.Quirks.Contains("hangs") && horse.Known.KnowsQuirk("hangs") ? run * (1 - (1 - Preparation.StopsEarly) * (1 - horse.Taught.GetValueOrDefault("hangs"))) : run;
	}

	/// <summary>
	/// What the barn knows that matters for the orders to the rider: habits that have shown themselves, how long the horse's
	/// run lasts, and the rail this week. The best reason first. Each is borne out by `lab orderscan` (docs/VALIDATION.md).
	/// </summary>
	/// <param name="fronts">How many others in the race usually run in front.</param>
	public static List<string> ForTheRider(Horse horse, RaceCard race, double rail, int fronts)
	{
		var list = new List<string>();
		// A habit that is mostly schooled away is nothing to ride around.
		bool Knows(string quirk) => horse.Quirks.Contains(quirk) && horse.Known.KnowsQuirk(quirk) && horse.Taught.GetValueOrDefault(quirk) < 0.5;
		// There is one order for the path, so only one is asked for.
		var clear = Knows("claustrophobic") || Knows("kickback") && race.Surface == Surface.Dirt;
		var deep = race.Surface != Surface.Synthetic && rail >= RaceTuning.DeepRail;
		if (Knows("needs_lead"))
			list.Add(fronts == 0 ? "He sulks unless he is in front, and nobody else wants the lead: send him there." : "He sulks unless he is in front, and he will have company up there.");
		if (Knows("kickback") && race.Surface == Surface.Dirt)
			list.Add("He hates dirt in his face: keep him clear.");
		if (Knows("claustrophobic"))
			list.Add("He backs out of tight spots: keep him clear of the others.");
		if (Knows("inside_shy") && !deep && !clear)
			list.Add("He drifts off the rail by himself: tell the rider to save ground.");
		if (Knows("hangs") && Tactics.MoveFor(Run(horse) ?? 0) == MoveCall.Wait)
			list.Add("He stops once he is in front: wait for the stretch.");
		else if (Run(horse) is { } run)
			switch (Tactics.MoveFor(run))
			{
				case MoveCall.Early: list.Add("He takes an age to get going: move early."); break;
				case MoveCall.OnTheTurn: list.Add("He needs a long run at it: ask on the turn."); break;
				case MoveCall.Wait: list.Add("He has one short, sharp run: wait for the stretch."); break;
			}
		if (deep)
			list.Add("The rail is deep this week: this is no day to save ground.");
		else if (race.Surface != Surface.Synthetic && rail <= RaceTuning.QuickRail && !clear)
			list.Add("The rail is quick this week: saving ground pays.");
		return [.. list.Select(text => Training.Effects.Speak(horse, text))];
	}

	/// <summary>The horse's one run for home in words, or nothing while the barn cannot tell yet.</summary>
	public static string RunText(Horse horse) => Run(horse) switch
	{
		null => null,
		> 560 => "One long, even run of about three furlongs. He has to be asked early.",
		> Reviews.LongRun => "One run of about two and a half furlongs. He takes a while to get going.",
		< 255 => "One short, sharp run of about a furlong. It has to wait for the stretch.",
		_ => "One run of a furlong and a half or two, like most horses.",
	};

	/// <summary>Ability of an average horse at the trip, taken off: how much the trip itself suits, best at 0.</summary>
	public static List<(double Furlongs, double Points)> TripCurve(Horse horse)
	{
		var now = Now(horse);
		var worths = Figures.Trips.Select(f => (f, Figures.Rating(now, f) - 0.10 * Math.Abs(f - 7.5))).ToList();
		var best = worths.Max(x => x.Item2);
		return [.. worths.Select(x => (x.f, x.Item2 - best))];
	}

	/// <summary>A liking in words, or that nobody knows yet.</summary>
	public static string SurfaceWord(Estimate liking, bool tried) => liking.Sigma > 0.42 ? tried ? "Hard to say yet" : "Not tried" : liking.Mean switch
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
