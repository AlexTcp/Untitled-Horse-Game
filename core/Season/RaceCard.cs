using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;

namespace HorseGame.Core.Season;

public enum RaceType { MaidenClaiming, MaidenSpecial, Claiming, Allowance1, Allowance2, OptionalClaiming, Stakes }

/// <summary>One race in the condition book: who may run, over what, for how much, and who is in.</summary>
public sealed class RaceCard
{
	public int Id { get; set; }
	public int Week { get; set; }
	public int Number { get; set; }
	public string Track { get; set; } = "";
	public RaceType Type { get; set; }

	/// <summary>Claiming price, or the optional tag. 0 when nobody is for sale.</summary>
	public int Tag { get; set; }

	/// <summary>0 for ungraded.</summary>
	public int Grade { get; set; }
	public string Name { get; set; } = "";
	public Surface Surface { get; set; }
	public double Furlongs { get; set; }

	/// <summary>"2yo", "3yo", "3up" or "4up".</summary>
	public string Ages { get; set; } = "3up";
	public bool Fillies { get; set; }
	public int Purse { get; set; }
	public int Fee { get; set; }
	public bool Cup { get; set; }
	public string Berth { get; set; } = "";

	/// <summary>Written because you asked for it.</summary>
	public bool ByRequest { get; set; }
	public List<Entry> Entries { get; set; } = [];
	public List<Claim> Claims { get; set; } = [];
	public bool Run { get; set; }

	[JsonIgnore] public bool ForSale => Type is RaceType.MaidenClaiming or RaceType.Claiming;
	[JsonIgnore] public bool Maiden => Type is RaceType.MaidenClaiming or RaceType.MaidenSpecial;
	[JsonIgnore] public bool Sprint => Furlongs < 7.6;

	public const int MostRunners = 12;
	public const int FewestRunners = 5;
}

public sealed class Entry
{
	public int Horse { get; set; }

	/// <summary>Index into the jockey list, or -1 while none is named.</summary>
	public int Jockey { get; set; } = -1;
	public Tactics Tactics { get; set; } = new();
	public int Post { get; set; }
	public int Weight { get; set; }

	/// <summary>In an optional claiming race: entered for the tag.</summary>
	public bool ForTag { get; set; }
}

/// <summary>A claim in the box: this stable wants that horse.</summary>
public sealed class Claim
{
	public int Horse { get; set; }
	public int Stable { get; set; }
	public int Price { get; set; }
}

/// <summary>Who may run in what, and how the book says it.</summary>
public static class Conditions
{
	/// <summary>Why a horse may not run, or null when it may. The same rule for every stable.</summary>
	public static string Bar(Horse horse, RaceCard race, bool forTag = false)
	{
		if (horse.Off)
			return $"Off with {horse.Setback.Name}";
		if (horse.Watch)
			return "On the vet's list this week";
		if (!AgeFits(horse.Age, race.Ages))
			return $"For {AgeName(race.Ages, race.Fillies)} only";
		if (race.Fillies && horse.Sex != Sex.Female)
			return "Fillies and mares only";
		var career = horse.Career();
		switch (race.Type)
		{
			case RaceType.MaidenClaiming or RaceType.MaidenSpecial when career.Wins > 0:
				return "For horses that have never won";
			case RaceType.Allowance1 when career.OpenWins >= 1:
				return "Has already won its first allowance condition";
			case RaceType.Allowance2 when career.OpenWins >= 2:
				return "Has already won two races beyond maiden and claiming";
			case RaceType.OptionalClaiming when career.OpenWins >= 2 && !forTag:
				return "Only for the tag: it has won too many open races";
		}
		if (race.Type is RaceType.Allowance1 or RaceType.Allowance2 or RaceType.OptionalClaiming or RaceType.Claiming && career.Wins == 0)
			return "Still a maiden: win a maiden race first";
		var forSale = race.ForSale || forTag && race.Type == RaceType.OptionalClaiming;
		if (forSale && race.Week < horse.JailUntil && race.Tag < horse.JailTag)
			return $"Claimed lately: must run for {horse.JailTag:N0} or more until week {horse.JailUntil}";
		return null;
	}

	public static bool AgeFits(int age, string ages) => ages switch
	{
		"2yo" => age == 2,
		"3yo" => age == 3,
		"4up" => age >= 4,
		_ => age >= 3,
	};

	/// <summary>An optional claimer that has outrun its condition can still come in for the tag.</summary>
	public static bool NeedsTag(Horse horse, RaceCard race) => race.Type == RaceType.OptionalClaiming && horse.Career().OpenWins >= 2;

	private static string AgeName(string ages, bool fillies) => (ages, fillies) switch
	{
		("2yo", false) => "two-year-olds",
		("2yo", true) => "fillies, two years old",
		("3yo", false) => "three-year-olds",
		("3yo", true) => "fillies, three years old",
		("4up", false) => "four-year-olds and upward",
		("4up", true) => "fillies and mares, four years old and upward",
		(_, true) => "fillies and mares, three years old and upward",
		_ => "three-year-olds and upward",
	};

	/// <summary>"Maiden Special Weight", "Claiming $16,000", "Viaduct Sprint (G3)".</summary>
	public static string Title(RaceCard race) => race.Type switch
	{
		RaceType.MaidenClaiming => $"Maiden Claiming ${race.Tag:N0}",
		RaceType.MaidenSpecial => "Maiden Special Weight",
		RaceType.Claiming => $"Claiming ${race.Tag:N0}",
		RaceType.Allowance1 => "Allowance, First Level",
		RaceType.Allowance2 => "Allowance, Second Level",
		RaceType.OptionalClaiming => $"Allowance Optional Claiming ${race.Tag:N0}",
		_ => race.Grade > 0 ? $"{race.Name} (G{race.Grade})" : race.Name,
	};

	/// <summary>Short class for past performances: "MCl 16k", "MSW", "Clm 16k", "N1X", "OC 40k", "Stk", "G2".</summary>
	public static string Short(RaceCard race) => race.Type switch
	{
		RaceType.MaidenClaiming => $"MCl {Thousands(race.Tag)}",
		RaceType.MaidenSpecial => "MSW",
		RaceType.Claiming => $"Clm {Thousands(race.Tag)}",
		RaceType.Allowance1 => "Alw N1X",
		RaceType.Allowance2 => "Alw N2X",
		RaceType.OptionalClaiming => $"OC {Thousands(race.Tag)}",
		_ => race.Grade > 0 ? $"G{race.Grade}" : "Stk",
	};

	public static string Thousands(int money) => money % 1000 == 0 ? $"{money / 1000}k" : $"{money / 1000.0:0.#}k";

	/// <summary>The race as a condition book prints it.</summary>
	public static string Print(RaceCard race)
	{
		var who = AgeName(race.Ages, race.Fillies).ToUpperInvariant();
		var trip = $"{Units.DistanceName(race.Furlongs)}{(race.Surface == Surface.Turf ? ", on the turf" : race.Surface == Surface.Synthetic ? ", all weather" : "")}.";
		var purse = $"Purse ${race.Purse:N0}.";
		return race.Type switch
		{
			RaceType.MaidenClaiming => $"MAIDEN CLAIMING. {purse} For maidens, {who}. Claiming price ${race.Tag:N0}. {trip}",
			RaceType.MaidenSpecial => $"MAIDEN SPECIAL WEIGHT. {purse} For maidens, {who}. {trip}",
			RaceType.Claiming => $"CLAIMING. {purse} For {who}. Claiming price ${race.Tag:N0}. {trip}",
			RaceType.Allowance1 => $"ALLOWANCE. {purse} For {who} which have never won a race other than maiden, claiming or starter. {trip}",
			RaceType.Allowance2 => $"ALLOWANCE. {purse} For {who} which have never won two races other than maiden, claiming or starter. {trip}",
			RaceType.OptionalClaiming => $"ALLOWANCE OPTIONAL CLAIMING. {purse} For {who} which have never won two races other than maiden, claiming or starter, or optional claiming price ${race.Tag:N0}. {trip}",
			_ => $"THE {race.Name.ToUpperInvariant()}{(race.Grade > 0 ? $" (GRADE {race.Grade})" : "")}. ${race.Purse:N0} guaranteed. For {who}. Entry ${race.Fee:N0}. {trip}",
		};
	}

	/// <summary>The same in plain words.</summary>
	public static string Plain(RaceCard race)
	{
		var who = race.Type switch
		{
			RaceType.MaidenClaiming => $"Horses that have never won. Every runner is for sale at ${race.Tag:N0}.",
			RaceType.MaidenSpecial => "Horses that have never won. Nobody is for sale.",
			RaceType.Claiming => $"Winners, all for sale at ${race.Tag:N0}. Somebody may take yours.",
			RaceType.Allowance1 => "Horses with no win yet outside maiden and claiming races. Nobody is for sale.",
			RaceType.Allowance2 => "Horses with at most one win outside maiden and claiming races. Nobody is for sale.",
			RaceType.OptionalClaiming => $"Horses with at most one open win, or any winner entered for sale at ${race.Tag:N0}.",
			_ => race.Cup ? "A championship race. The best records get in." : race.Grade > 0 ? $"A Grade {race.Grade}. Open to all of the right age." : "Open to all of the right age. A step up from allowance company.",
		};
		if (race.Berth != "")
			who += $" The winner earns a place in the {race.Berth}.";
		return who;
	}

	/// <summary>Weight to carry: by age, sex and conditions.</summary>
	public static int Weight(Horse horse, RaceCard race)
	{
		var weight = 122;
		if (horse.Age == 2)
			weight = 119;
		else if (horse.Age == 3 && race.Ages is "3up")
			weight -= race.Week < 14 ? 6 : 4;
		if (horse.Sex == Sex.Female && !race.Fillies)
			weight -= 3;
		if (!race.Maiden && race.Type != RaceType.Stakes && horse.LastRace?.Finish == 1)
			weight += 2;
		return Math.Clamp(weight, 110, 126);
	}
}
