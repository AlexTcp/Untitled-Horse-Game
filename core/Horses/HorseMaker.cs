using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;

namespace HorseGame.Core.Horses;

/// <summary>What is asked for when a horse is made. Anything left open is drawn.</summary>
public sealed class HorseOrder
{
	public int Age = 3;
	public double Level = 58;
	public double Tilt;
	public double TiltSpread = 6;
	public Sex? Sex;
	public HorseGame.Core.Racing.Surface? Surface;
	public Growth? Growth;
	public Temperament? Temperament;
	public bool Star, Front;

	/// <summary>More than 1 for a horse somebody believes in: more room to get better than most have.</summary>
	public double Promise = 1;

	/// <summary>Weeks into the season: a two-year-old in the fall is further along than one in the spring.</summary>
	public int Week = 1;
}

/// <summary>Makes horses. A horse is its family, its luck and its age, in that order.</summary>
public sealed class HorseMaker(GameContent content)
{
	private readonly HashSet<string> _names = [];

	/// <summary>Names already in use, so that no two horses share one.</summary>
	public void Reserve(IEnumerable<string> names) => _names.UnionWith(names);

	public Horse Make(Rng rng, HorseOrder order)
	{
		var horse = new Horse { Age = order.Age };
		var sire = rng.Pick(content.Sires, s => Fits(s, order));
		horse.Sire = sire.Name;
		horse.Dam = rng.Pick(content.Names.Dams);
		horse.DamSire = rng.Pick(content.Names.OldSires);
		horse.Sex = order.Sex ?? (rng.Chance(0.47) ? Sex.Female : order.Age >= 4 && rng.Chance(0.72) || order.Age == 3 && rng.Chance(0.35) || rng.Chance(0.12) ? Sex.Gelding : Sex.Male);

		// Ability. Level is what a grown horse of this class would show at its best distance.
		var tilt = order.Tilt + (sire.Speed - sire.Stamina) * 0.45 + rng.Normal(0, order.TiltSpread);
		tilt = Math.Clamp(tilt, -16, 16);
		var quality = order.Level + sire.Class * 0.35 - Math.Abs(tilt) * 0.40 + rng.Normal(0, 1.5);
		horse.Growth = order.Growth ?? (rng.Chance(0.55) ? sire.Growth : (Growth)rng.Int(0, 3));
		double[] top =
		[
			quality + tilt,
			quality * 0.55 + 27 + tilt * 0.35 + rng.Normal(0, 7),
			quality - tilt,
			quality * 0.35 + 38 + rng.Normal(0, 9),
			quality * 0.45 + 33 + rng.Normal(0, 8),
		];
		// Room beyond the present level: young horses have more of it, and some never use it.
		// Most have a little, a few have a great deal, and nobody can tell which by looking.
		var short_ = ShortOf(horse.Age, horse.Growth, order.Week);
		var luck = rng.Next();
		var hidden = Math.Min(18, order.Promise * 3.2 * (order.Age <= 3 ? 5.0 : order.Age == 4 ? 2.8 : 1.3) * luck * luck * luck);
		for (var i = 0; i < 5; i++)
		{
			var now = Math.Clamp(top[i], 20, 97);
			var spare = 0.5 + hidden * rng.Range(0.6, 1.4);
			horse.Ceiling[i] = Math.Clamp(now + spare, 22, 99);
			horse.Now[i] = Math.Clamp(now - short_ * rng.Range(0.75, 1.25), 15, 97);
		}

		// Nature.
		horse.Temperament = order.Temperament ?? (rng.Chance(0.5) ? sire.Temperament : (Temperament)rng.Int(0, 6));
		horse.Response = rng.Normal(1, 0.18, 0.6, 1.5);
		horse.Consistency = rng.Normal(horse.Temperament == Temperament.Professional ? 0.72 : horse.Temperament == Temperament.Nervous ? 0.42 : 0.55, 0.16, 0.05, 0.98);
		horse.Adaptability = rng.Normal(0.5, 0.2, 0.02, 0.98);
		horse.Dirt = Liking(rng, 0.20 - sire.Turf * 0.5);
		horse.Turf = Liking(rng, -0.10 + sire.Turf);
		horse.Synthetic = Liking(rng, -0.05 + sire.Synthetic);
		horse.Wet = Liking(rng, sire.Wet);
		switch (order.Surface)
		{
			case Racing.Surface.Turf:
				horse.Turf = rng.Range(0.35, 0.8);
				horse.Dirt = rng.Range(-0.7, -0.1);
				horse.Synthetic = rng.Range(-0.05, 0.4);
				break;
			case Racing.Surface.Synthetic:
				horse.Synthetic = rng.Range(0.35, 0.8);
				break;
			case Racing.Surface.Dirt:
				horse.Dirt = rng.Range(0.25, 0.7);
				break;
		}

		// Style leans on speed: quick horses are handier to the pace.
		var early = 0.52 - tilt * 0.028 - (horse.Ceiling[(int)Attr.Gate] - 60) * 0.006 + rng.Normal(0, 0.24);
		if (order.Front)
			early = rng.Range(0.0, 0.14);
		horse.Early = Num.Clamp01(early);

		AddQuirks(rng, horse, order.Star);
		horse.Look = MakeLook(rng, sire);
		horse.Name = MakeName(rng, horse);
		horse.BarnName = MakeBarnName(rng, horse);

		horse.Fitness = rng.Range(58, 78);
		horse.Freshness = rng.Range(72, 96);
		horse.Edge = rng.Range(25, 50);
		return horse;
	}

	/// <summary>How far a horse of this age still is from its grown-up level.</summary>
	public static double ShortOf(int age, Growth growth, int week)
	{
		// Points short at the start of the season and at its end.
		var (spring, fall) = (age, growth) switch
		{
			(<= 2, Growth.Early) => (13.0, 6.0),
			(<= 2, Growth.Average) => (18.0, 10.0),
			(<= 2, _) => (23.0, 16.0),
			(3, Growth.Early) => (3.0, 0.5),
			(3, Growth.Average) => (6.5, 2.0),
			(3, _) => (11.0, 3.5),
			(4, Growth.Early) => (0.0, 0.0),
			(4, Growth.Average) => (1.5, 0.0),
			(4, _) => (3.5, 0.5),
			_ => (0.0, 0.0),
		};
		return Num.Lerp(spring, fall, Num.Share(week, 1, 24));
	}

	private static double Fits(SireDef sire, HorseOrder order)
	{
		// A buyer looking for a sprinter shops among sprinters' sires.
		var weight = 1.0;
		var lean = sire.Speed - sire.Stamina;
		if (order.Tilt >= 4)
			weight *= lean > 2 ? 2.5 : lean < -2 ? 0.3 : 1;
		if (order.Tilt <= -4)
			weight *= lean < -2 ? 2.5 : lean > 2 ? 0.3 : 1;
		if (order.Surface == Racing.Surface.Turf)
			weight *= sire.Turf > 0.15 ? 3 : sire.Turf < 0 ? 0.2 : 1;
		if (order.Growth is { } growth && sire.Growth == growth)
			weight *= 1.8;
		if (order.Level > 70 && sire.Class >= 2)
			weight *= 2;
		return weight;
	}

	private static double Liking(Rng rng, double lean) => rng.Normal(lean, 0.30, -0.95, 0.95);

	private void AddQuirks(Rng rng, Horse horse, bool star)
	{
		var count = rng.Chance(0.35) ? 2 : rng.Chance(0.75) ? 1 : 0;
		for (var i = 0; i < count; i++)
		{
			var quirk = rng.Pick(content.Quirks, q => horse.Quirks.Contains(q.Id) || horse.Quirks.Any(have => Clash(have, q.Id)) || star && q.Good < 0 && i == 0
				? 0 : q.Weight * (q.Id == "needs_lead" ? horse.Early < 0.2 ? 2.5 : 0 : 1));
			horse.Quirks.Add(quirk.Id);
		}
	}

	private static readonly string[][] Opposites =
	[
		["mudlark", "mudhater"], ["fighter", "easily_beaten", "hangs"], ["morning_glory", "saves_it"], ["big_day", "stage_fright"], ["good_doer", "poor_doer"],
		["iron_horse", "delicate"], ["quick_fit", "slow_fit"], ["herd_bound", "claustrophobic"],
	];

	private static bool Clash(string a, string b) => Opposites.Any(group => group.Contains(a) && group.Contains(b));

	private static HorseLook MakeLook(Rng rng, SireDef sire)
	{
		var coat = rng.Chance(0.42) ? sire.Coat : rng.Pick<(Coat Coat, double Weight)>(
			[(Coat.Bay, 44), (Coat.DarkBay, 20), (Coat.Chestnut, 24), (Coat.Grey, 7), (Coat.Black, 3), (Coat.Roan, 2)], c => c.Weight).Coat;
		var look = new HorseLook
		{
			Coat = coat,
			Shade = rng.Next(),
			Face = rng.Pick<(FaceMark Mark, double Weight)>(
				[(FaceMark.None, 30), (FaceMark.Star, 26), (FaceMark.Snip, 8), (FaceMark.StarAndSnip, 9), (FaceMark.Strip, 14), (FaceMark.Blaze, coat == Coat.Chestnut ? 22 : 11)], m => m.Weight).Mark,
			FaceSize = rng.Next(),
			Dapple = coat is Coat.Grey ? rng.Range(0.2, 1) : rng.Chance(0.12) ? rng.Range(0.1, 0.35) : 0,
			Height = rng.Normal(1, 0.018, 0.955, 1.05),
			Build = rng.Normal(0.1, 0.4, -1, 1),
		};
		var chrome = coat == Coat.Chestnut ? 0.42 : 0.27;
		for (var leg = 0; leg < 4; leg++)
			if (rng.Chance(leg < 2 ? chrome * 0.75 : chrome * 1.25))
				look.Socks[leg] = rng.Pick([0.12, 0.25, 0.4, 0.4, 0.6, 0.85]);
		return look;
	}

	/// <summary>A registered name: at most 18 characters, never used twice, often with an echo of the parents.</summary>
	private string MakeName(Rng rng, Horse horse)
	{
		var names = content.Names;
		for (var i = 0; i < 200; i++)
		{
			string name;
			var roll = rng.Next();
			if (roll < 0.22)
				name = rng.Pick(names.Whole);
			else if (roll < 0.40)
			{
				// Something of the sire or the dam.
				var parent = rng.Chance(0.5) ? horse.Sire : horse.Dam;
				var word = parent.Split(' ').Last().Replace("'s", "");
				name = rng.Chance(0.5) ? $"{rng.Pick(names.First)} {word}" : $"{word} {rng.Pick(names.Second)}";
			}
			else
				name = $"{rng.Pick(names.First)} {rng.Pick(names.Second)}";
			var words = name.Split(' ');
			if (name.Length <= 18 && words.Distinct().Count() == words.Length && !words.Any((horse.Sex == Sex.Female ? names.His : names.Hers).Contains) && !Famous.Contains(name) && _names.Add(name))
				return name;
		}
		return $"Number {_names.Count + 1}";
	}

	/// <summary>A name for a horse that is only heard of, like the winner of a race somewhere else. It stays free.</summary>
	public string NameElsewhere(Rng rng)
	{
		while (true)
		{
			var name = rng.Chance(0.3) ? rng.Pick(content.Names.Whole) : $"{rng.Pick(content.Names.First)} {rng.Pick(content.Names.Second)}";
			if (name.Length <= 18 && name.Split(' ').Distinct().Count() == name.Split(' ').Length && !Famous.Contains(name) && !_names.Contains(name))
				return name;
		}
	}

	/// <summary>Real champions these word lists could spell. Everything in the game is invented.</summary>
	private static readonly HashSet<string> Famous = ["Early Voting", "Honest Pleasure", "Noble Dancer", "Gallant Fox", "Northern Dancer", "Noble Bird", "Silent Witness", "Double Jay", "Gallant Man", "Midnight Lute", "Country House"];

	/// <summary>What the crew calls it: a short piece of the name, or something that stuck.</summary>
	private static string MakeBarnName(Rng rng, Horse horse)
	{
		string[] plain = ["Buddy", "Biscuit", "Pickle", "Sarge", "Moose", "Bean", "Peanut", "Rocket", "Teapot", "Waffles", "Duke", "Hank", "Otis", "Ziggy", "Goose", "Noodle", "Captain", "Turnip", "Murphy", "Scout"];
		string[] hers = ["Duchess", "Honey", "Pearl", "Birdie", "Dolly", "Mabel", "Button", "Olive", "Penny", "Maisie", "Bee", "Clover", "Queenie", "Tilly", "Ruby", "Plum"];
		if (rng.Chance(0.45))
		{
			var words = horse.Name.Replace("'s", "").Split(' ').Where(w => w.Length is >= 3 and <= 8 && w is not ("the" or "for" or "and" or "Who" or "This" or "Not" or "Out")).ToArray();
			if (words.Length > 0)
				return rng.Pick(words);
		}
		return rng.Pick(horse.Sex == Sex.Female ? hers : plain);
	}
}
