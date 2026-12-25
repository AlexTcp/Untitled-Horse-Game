using System;
using HorseGame.Core.Content;

namespace HorseGame.Core.Horses;

/// <summary>
/// How work, rest and racing move a horse's fitness, freshness and edge, and what may go wrong. The same rules hold for
/// the player's horses and every rival's.
/// </summary>
public static class Condition
{
	/// <summary>Below this freshness the vet will not pass a horse to race.</summary>
	public const double FitToRun = 35;

	/// <summary>
	/// The marks on the bars: with all three there a horse runs within half a point of its best. What it loses below them
	/// was measured with `lab condition`, and <see cref="Season.Advice.Readiness"/> says the same.
	/// </summary>
	public static readonly Change Ready = new(80, 80, 60);

	/// <summary>Edge that is still there a week later.</summary>
	public const double EdgeKept = 0.78;

	/// <summary>Of the racing in a horse's legs, what is still there a week later.</summary>
	public const double RacedKept = 0.75;

	/// <summary>How much of its power to recover a race costs, as long as it is in the legs. The lab tries other values.</summary>
	public static double RaceCost { get; set; } = 0.30;

	/// <summary>
	/// How well rest and care take, 1 for a horse that has not raced lately. The more it runs, the slower it comes back,
	/// and only weeks without a race put that right. Without this rule the best plan was to run every horse as often as
	/// the vet allowed (`lab plans --rhythm 1 --racecost 0`).
	/// </summary>
	public static double Comeback(Horse horse) => Math.Max(0.3, 1 - RaceCost * horse.Raced);

	public readonly record struct Change(double Fitness, double Freshness, double Edge);

	/// <summary>What a week of a routine does, before the horse's own nature is counted in.</summary>
	public static Change Of(Routine routine) => routine switch
	{
		Routine.Rest => new(-7, 25, -9),
		Routine.Easy => new(-3, 14, -3),
		_ => new(5, 4, 3),
	};

	/// <summary>The change this horse would really see: recovery and conditioning differ by horse, and both slow down near the top.</summary>
	public static Change For(Horse horse, Change change, GameContent content)
	{
		var fitness = change.Fitness;
		if (fitness > 0)
			fitness *= content.QuirkSum(horse, "fitnessGain", 1) * Num.Remap(horse.Fitness, 60, 100, 1, 0.2) * Num.Remap(horse.Freshness, 20, 60, 0.4, 1);
		var freshness = change.Freshness;
		if (freshness > 0)
			freshness *= content.QuirkSum(horse, "recovery", 1) * (horse.Age <= 2 ? 1.08 : horse.Age >= 7 ? 0.90 : 1) * Comeback(horse);
		else
			freshness *= horse.Temperament == Temperament.Keen ? 1.10 : horse.Temperament == Temperament.Professional ? 0.92 : 1;
		var edge = change.Edge;
		if (edge > 0)
			edge *= horse.Temperament switch { Temperament.Keen => 1.25, Temperament.Idle => 0.80, _ => 1 } * Num.Remap(horse.Edge, 60, 100, 1, 0.45);
		return new(fitness, freshness, edge);
	}

	/// <summary>What a week takes away by itself: some of the edge, and some of the racing in the legs.</summary>
	public static void PassWeek(Horse horse)
	{
		horse.Edge *= EdgeKept;
		horse.Raced *= RacedKept;
	}

	public static void Apply(Horse horse, Change change)
	{
		horse.Fitness = Math.Clamp(horse.Fitness + change.Fitness, 20, 100);
		horse.Freshness = Math.Clamp(horse.Freshness + change.Freshness, 0, 100);
		horse.Edge = Math.Clamp(horse.Edge + change.Edge, 0, 100);
	}

	/// <summary>
	/// Chance that hard work today brings on a problem. Small for a fresh horse, serious for a tired one: the rules pay
	/// for rest.
	/// </summary>
	public static double Risk(Horse horse, double hardness, GameContent content)
	{
		var tired = 1 - Num.Share(horse.Freshness, 15, 70);
		var risk = 0.004 + 0.13 * tired * tired;
		if (horse.Fitness < 45)
			risk += 0.02 * (45 - horse.Fitness) / 25; // hard work on an unfit horse
		if (horse.Watch)
			risk += 0.06;
		if (horse.Age <= 2)
			risk *= 1.15;
		return Num.Clamp01(risk * hardness * content.QuirkSum(horse, "risk", 1));
	}

	/// <summary>A new problem: how long it lasts depends on what it is.</summary>
	public static Setback Problem(Rng rng) => rng.Pick(Problems, p => p.Weight) switch
	{
		var p => new Setback { Name = p.Name, Weeks = rng.Int(p.Low, p.High + 1) },
	};

	private static readonly (string Name, int Low, int High, double Weight)[] Problems =
	[
		("a cough", 1, 2, 4),
		("a stone bruise", 1, 2, 4),
		("sore shins", 2, 3, 3),
		("a tight back", 1, 2, 3),
		("a pulled muscle", 2, 3, 2),
		("heat in an ankle", 3, 4, 2),
		("a quarter crack", 3, 5, 1),
	];

	/// <summary>In a word, for lists: how the horse would come to a race today.</summary>
	public static string Word(Horse horse)
	{
		if (horse.Off)
			return "Off";
		if (horse.Freshness < FitToRun)
			return "Tired";
		if (horse.Freshness < 55)
			return "Dull";
		if (horse.Fitness < 50)
			return "Short of work";
		if (horse.Edge >= Ready.Edge && horse.Freshness >= Ready.Freshness && horse.Fitness >= Ready.Fitness)
			return "Spot on";
		return horse.Edge >= 58 ? "Sharp" : horse.Freshness >= 80 ? "Fresh" : "Well";
	}
}
