using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;

namespace HorseGame.Core.Training;

/// <summary>What the barn adds to every card: staff and the starting barn's gift.</summary>
public sealed class BarnHelp(Func<string, double> perk)
{
	public double this[string name] => perk(name);
}

/// <summary>
/// What cards do to a horse. One place for every effect kind, so that the preview on the screen and the real thing
/// cannot disagree: a preview runs the same code on a copy.
/// </summary>
public static class Effects
{
	/// <summary>The card as it reads now, refined or not.</summary>
	public static CardDef Resolve(CardDef card, bool refined)
	{
		if (!refined || card.Refined is not { } better)
			return card;
		return new CardDef
		{
			Id = card.Id, Name = better.Name ?? card.Name, Family = card.Family, Rarity = card.Rarity, Sets = better.Sets ?? card.Sets, Target = card.Target,
			Count = better.Count ?? card.Count, Rule = better.Rule ?? card.Rule, About = card.About, Effects = better.Effects ?? card.Effects, Themes = card.Themes,
			Once = card.Once, Needs = card.Needs, Refined = card.Refined,
		};
	}

	/// <summary>Does a card's "when" hold for this horse this week?</summary>
	public static bool Holds(string when, Horse horse, bool racing) => when switch
	{
		"" => true,
		"raceWeek" => racing,
		"young" => horse.Age <= 3,
		"old" => horse.Age >= 5,
		"idle" => horse.Temperament == Temperament.Idle || horse.Quirks.Contains("herd_bound"),
		"anxious" => horse.Temperament is Temperament.Nervous or Temperament.Keen,
		_ => throw new ArgumentException($"unknown 'when': {when}"),
	};

	/// <summary>The condition change of a whole card on one horse, before it is applied.</summary>
	public static Condition.Change ConditionOf(CardDef card, Horse horse, bool racing, BarnHelp help, GameContent content)
	{
		double fitness = 0, freshness = 0, edge = 0;
		foreach (var e in card.Effects)
		{
			if (!Holds(e.When, horse, racing))
				continue;
			if (e.Kind == "fitness")
				fitness += e.Amount;
			else if (e.Kind == "freshness")
				freshness += e.Amount;
			else if (e.Kind == "edge")
				edge += e.Amount;
		}
		if (freshness > 0)
			freshness *= 1 + help["recovery"] + (card.Family == CardFamily.Care ? help["care"] : 0);
		else if (card.Family == CardFamily.Gallop)
			freshness *= 1 - help["gallopEase"];
		else if (card.Family == CardFamily.Work)
			freshness *= 1 - help["workEase"];
		return Condition.For(horse, new Condition.Change(fitness, freshness, edge), content);
	}

	/// <summary>How hard the card is on the legs: 0 for walking, 1 for an ordinary work.</summary>
	public static double Hardness(CardDef card)
	{
		var gentle = card.Effects.FirstOrDefault(e => e.Kind == "gentle")?.Amount ?? 1;
		var hard = card.Effects.FirstOrDefault(e => e.Kind == "hard")?.Amount ?? 1;
		return card.Family switch { CardFamily.Work => 1, CardFamily.Gallop => 0.45, CardFamily.School => 0.15, _ => 0 } * gentle * hard;
	}

	/// <summary>
	/// Does a card to one horse: training, readings, manners. Condition and risk are handled by the engine around it.
	/// Returns notes worth telling the player.
	/// </summary>
	public static List<string> Apply(CardDef card, Horse horse, Rng rng, int week, BarnHelp help, GameContent content)
	{
		var notes = new List<string>();
		var known = horse.Known;
		foreach (var e in card.Effects)
		{
			switch (e.Kind)
			{
				case "train":
					foreach (var attr in e.Attrs)
					{
						var boost = 1.0 + (horse.Age <= 3 ? help["trainYoung"] : 0) + (attr == Attr.Gate ? help["trainGate"] : 0) + (attr == Attr.Foot ? help["trainFoot"] : 0);
						Development.Train(horse, attr, e.Amount, boost);
					}
					break;
				case "look":
					foreach (var attr in e.Attrs)
					{
						var noise = e.Noise * (1 - help["look"]);
						// Some horses are never quite themselves in the morning.
						var shown = horse[attr] + (card.Family == CardFamily.Work ? content.QuirkSum(horse, "morning") : 0);
						known.Now[(int)attr].Read(rng.Normal(shown, noise), noise);
						known.Ceiling[(int)attr].Read(rng.Normal(horse.Ceiling[(int)attr], noise * 2.2), noise * 2.2);
						Order(known, (int)attr);
					}
					break;
				case "lookCeiling":
					for (var i = 0; i < 5; i++)
					{
						known.Ceiling[i].Read(rng.Normal(horse.Ceiling[i], e.Noise), e.Noise);
						Order(known, i);
					}
					break;
				case "lookSurfaces":
					known.Dirt.Read(rng.Normal(horse.Dirt, e.Noise), e.Noise);
					known.Turf.Read(rng.Normal(horse.Turf, e.Noise), e.Noise);
					known.Synthetic.Read(rng.Normal(horse.Synthetic, e.Noise), e.Noise);
					known.Wet.Read(rng.Normal(horse.Wet, e.Noise * 1.2), e.Noise * 1.2);
					break;
				case "surface":
					var turf = e.What == "Turf";
					var amount = e.Amount * (turf ? 1 + help["turfWork"] : 1);
					var first = horse.Seen.Add(e.What);
					if (turf)
					{
						horse.Turf = Math.Min(0.95, horse.Turf + Room(horse.Turf) * amount * (0.5 + horse.Adaptability));
						known.Turf.Read(rng.Normal(horse.Turf, e.Noise), e.Noise);
					}
					else
					{
						horse.Synthetic = Math.Min(0.95, horse.Synthetic + Room(horse.Synthetic) * amount * (0.5 + horse.Adaptability));
						known.Synthetic.Read(rng.Normal(horse.Synthetic, e.Noise), e.Noise);
					}
					var liking = turf ? horse.Turf : horse.Synthetic;
					if (first)
						notes.Add($"First time on the {(turf ? "grass" : "synthetic")}: {(liking > 0.3 ? $"{horse.He} floated over it" : liking > -0.1 ? $"{horse.He} handled it fine" : $"{horse.He} never let {(horse.Sex == Sex.Female ? "herself" : "himself")} down on it")}.");
					break;
				case "settle":
					horse.Settled = Num.Clamp01(horse.Settled + e.Amount);
					break;
				case "teach":
					var quirk = content.Quirks.Find(q => q.Id == e.What);
					if (horse.Quirks.Contains(quirk.Id))
					{
						horse.Taught[quirk.Id] = Math.Min(0.9, horse.Taught.GetValueOrDefault(quirk.Id) + e.Amount);
						if (known.Learn(quirk.Id, 0.6))
							notes.Add(Speak(horse, quirk.Hint));
					}
					break;
				case "nature":
					notes.AddRange(Study(horse, e.Amount * (1 + help["nature"]), "", content));
					break;
				case "nextRace":
					horse.NextRace[e.What] = Math.Max(horse.NextRace.GetValueOrDefault(e.What), e.Amount);
					break;
				case "blinkers":
					horse.Blinkers = true;
					horse.HalfCups = e.Amount > 0;
					break;
				case "point":
					horse.PointedAt = week + 2;
					horse.NextRace["window"] = e.Amount;
					break;
				case "sound":
					horse.Watch = false;
					if (horse.Setback != null && e.Amount > 0)
					{
						horse.Setback.Weeks -= (int)e.Amount;
						if (horse.Setback.Weeks <= 0)
						{
							horse.Setback = null;
							notes.Add("Jogged sound this morning. Back in work.");
						}
					}
					break;
				case "stayHome":
					horse.NextRace["home"] = week;
					break;
			}
		}
		return notes;
	}

	private static double Room(double liking) => liking < 0 ? 1 : 1 - liking;

	/// <summary>A ceiling is never thought to be below what the horse already shows.</summary>
	public static void Order(Knowledge known, int i)
	{
		if (known.Ceiling[i].Mean < known.Now[i].Mean + 1)
			known.Ceiling[i].Mean = known.Now[i].Mean + 1;
	}

	/// <summary>
	/// Time spent with a horse shows what it is like. Evidence adds up; when it is enough, the crew says so.
	/// </summary>
	/// <param name="seen">"barn" and "work" quirks show at home, "race" ones need a race. "" is any of them.</param>
	public static List<string> Study(Horse horse, double amount, string seen, GameContent content)
	{
		var notes = new List<string>();
		var known = horse.Known;
		var knew = known.KnowsTemper;
		known.Temper += amount;
		if (!knew && known.KnowsTemper)
			notes.Add(Speak(horse, TemperLine(horse.Temperament)));
		foreach (var id in horse.Quirks)
		{
			var quirk = content.Quirk(id);
			var weight = seen == "" || quirk.Seen == seen ? 1.0 : 0;
			if (weight > 0 && known.Learn(id, amount * 0.8))
				notes.Add(Speak(horse, quirk.Hint));
		}
		Slow(ref notes, known.Growth, known.Growth += amount * 0.45, horse.Age <= 4 ? horse.Growth switch
		{
			Growth.Early => "He is a man against boys already. There may not be much more to come.",
			Growth.Late => "He is still growing into himself. Give him time.",
			_ => "He is coming along the way they should.",
		} : null);
		Slow(ref notes, known.Response, known.Response += amount * 0.4, horse.Response > 1.12 ? "Shows him something once and he has it." : horse.Response < 0.88 ? "Everything has to be done twice with him." : null);
		Slow(ref notes, known.Consistency, known.Consistency += amount * 0.4, horse.Consistency > 0.68 ? "He brings the same race every time." : horse.Consistency < 0.42 ? "You never know which horse will come out of the stall." : null);
		Slow(ref notes, known.Adaptability, known.Adaptability += amount * 0.35, horse.Adaptability > 0.68 ? "New places do not bother him a bit." : horse.Adaptability < 0.32 ? "He likes what he knows, and only that." : null);
		return notes;

		void Slow(ref List<string> list, double before, double after, string line)
		{
			if (before < 1 && after >= 1 && line != null)
				list.Add(Speak(horse, line));
		}
	}

	private static string TemperLine(Temperament temperament) => temperament switch
	{
		Temperament.Keen => "He is keen. Wants to do everything at once, and yesterday.",
		Temperament.Nervous => "He is a worrier. Watches every bucket and every bird.",
		Temperament.Bold => "Nothing frightens him. He would walk through a wall if you asked nicely.",
		Temperament.Idle => "He does exactly what is needed and not one step more.",
		Temperament.Professional => "He knows his job better than most of the people here.",
		_ => "He is the kindest horse in the barn. A child could lead him.",
	};

	/// <summary>Lines are written about a "he"; this turns them round for a filly or a mare.</summary>
	public static string Speak(Horse horse, string text)
	{
		if (horse.Sex != Sex.Female)
			return text;
		var words = text.Split(' ');
		for (var i = 0; i < words.Length; i++)
		{
			var core = words[i].TrimEnd('.', ',', '!', '?', ':', ';', '"');
			var tail = words[i][core.Length..];
			words[i] = core switch
			{
				"He" => "She", "he" => "she", "His" => "Her", "his" => "her", "Him" => "Her", "him" => "her", "himself" => "herself", "He's" => "She's", "he's" => "she's",
				"man" => "woman", "boys" => "girls",
				_ => core,
			} + tail;
		}
		return string.Join(' ', words);
	}
}
