using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace HorseGame.Core.Horses;

public enum Sex { Male, Gelding, Female }

/// <summary>The five trainable attributes, 0 to 100.</summary>
public enum Attr { Speed, Foot, Stamina, Gate, Sense }

public enum Temperament { Kind, Keen, Nervous, Bold, Idle, Professional }

/// <summary>When a horse comes to itself.</summary>
public enum Growth { Early, Average, Late }

/// <summary>What the horse does each morning besides the cards. Always available, whatever was drawn.</summary>
public enum Routine { Gallops, Easy, Rest }

/// <summary>
/// One horse: who it is, what it can do, what it is like and how it feels today. The true numbers here are hidden from
/// the player; screens go through <see cref="Knowledge"/>.
/// </summary>
public sealed class Horse
{
	public int Id { get; set; }
	public string Name { get; set; } = "";
	public string BarnName { get; set; } = "";
	public int Age { get; set; } = 3;
	public Sex Sex { get; set; }
	public HorseLook Look { get; set; } = new();
	public string Sire { get; set; } = "";
	public string Dam { get; set; } = "";
	public string DamSire { get; set; } = "";

	/// <summary>How it came to its present barn, in words.</summary>
	public string Origin { get; set; } = "";

	/// <summary>The stable it belongs to.</summary>
	public int Stable { get; set; }

	// Ability: now, and as good as it will ever get.
	public double[] Now { get; set; } = new double[5];
	public double[] Ceiling { get; set; } = new double[5];

	// Nature. Fixed at birth.
	public Temperament Temperament { get; set; }
	public Growth Growth { get; set; }

	/// <summary>How fast work turns into ability: 0.6 slow to 1.5 quick.</summary>
	public double Response { get; set; } = 1;

	/// <summary>0 to 1: how close to its best it runs every time.</summary>
	public double Consistency { get; set; } = 0.5;

	/// <summary>0 to 1: how little a new track or an unsuited surface costs it.</summary>
	public double Adaptability { get; set; } = 0.5;

	/// <summary>Liking for each surface and for wet ground, -1 to 1.</summary>
	public double Dirt { get; set; }
	public double Turf { get; set; }
	public double Synthetic { get; set; }
	public double Wet { get; set; }

	/// <summary>Where it likes to be early in a race: 0 in front, 1 at the back.</summary>
	public double Early { get; set; } = 0.5;
	public List<string> Quirks { get; set; } = [];

	// Condition, 0 to 100.
	public double Fitness { get; set; } = 60;
	public double Freshness { get; set; } = 85;
	public double Edge { get; set; } = 30;

	/// <summary>Racing that is still in its legs: one for every race, and a quarter less every week.</summary>
	public double Raced { get; set; }

	/// <summary>What is wrong with it, or null. A horse with a setback cannot work or race until it is over.</summary>
	public Setback Setback { get; set; }

	/// <summary>The vet has asked for an easy week.</summary>
	public bool Watch { get; set; }

	public Routine Routine { get; set; } = Routine.Gallops;
	public bool Blinkers { get; set; }

	/// <summary>Blinkers cut down so that the horse sees a little behind it, and does not pull for them.</summary>
	public bool HalfCups { get; set; }

	/// <summary>Improvement this week, by attribute. Shown on the page as recent progress.</summary>
	public double[] GainedLately { get; set; } = new double[5];

	/// <summary>How much of a bad habit has been schooled out of it, 0 to 1, by quirk.</summary>
	public Dictionary<string, double> Taught { get; set; } = [];

	/// <summary>0 to 1: nerves and keenness calmed by schooling.</summary>
	public double Settled { get; set; }

	/// <summary>The week it is being pointed for, 0 for none.</summary>
	public int PointedAt { get; set; }

	/// <summary>Help prepared for its next race only, by kind.</summary>
	public Dictionary<string, double> NextRace { get; set; } = [];

	/// <summary>Tracks and surfaces it has run or trained on.</summary>
	public HashSet<string> Seen { get; set; } = [];

	/// <summary>After a claim it must run for at least this tag, until this week.</summary>
	public int JailTag { get; set; }
	public int JailUntil { get; set; }

	/// <summary>Rides together, by jockey id.</summary>
	public Dictionary<int, int> Riders { get; set; } = [];

	/// <summary>Career before the recorded races, and every race run since the game knows it, newest last.</summary>
	public CareerTotals Before { get; set; } = new();
	public List<RaceLine> Lines { get; set; } = [];
	public Knowledge Known { get; set; } = new();

	/// <summary>Weeks in the player's barn, wins for the player, and what it cost. For the horse's page and the season's end.</summary>
	public int WeeksHere { get; set; }
	public int PaidFor { get; set; }

	public double this[Attr attr]
	{
		get => Now[(int)attr];
		set => Now[(int)attr] = value;
	}

	[JsonIgnore] public bool Off => Setback != null;

	/// <summary>Colt, gelding, filly, horse or mare, by sex and age.</summary>
	[JsonIgnore]
	public string SexName => Sex switch
	{
		Sex.Gelding => "gelding",
		Sex.Male => Age < 5 ? "colt" : "horse",
		_ => Age < 5 ? "filly" : "mare",
	};

	[JsonIgnore]
	public string CoatName => Look.Coat switch
	{
		Coat.Bay => "bay",
		Coat.DarkBay => "dark bay",
		Coat.Chestnut => "chestnut",
		Coat.Grey => "grey",
		Coat.Black => "black",
		_ => "roan",
	};

	/// <summary>"he" or "she", for sentences about the horse.</summary>
	[JsonIgnore] public string He => Sex == Sex.Female ? "she" : "he";
	[JsonIgnore] public string His => Sex == Sex.Female ? "her" : "his";
	[JsonIgnore] public string Him => Sex == Sex.Female ? "her" : "him";

	[JsonIgnore] public RaceLine LastRace => Lines.Count > 0 ? Lines[^1] : null;

	public CareerTotals Career()
	{
		var total = Before.Copy();
		foreach (var line in Lines)
			total.Add(line);
		return total;
	}
}

/// <summary>Time off for a problem. Never worse than that.</summary>
public sealed class Setback
{
	public string Name { get; set; } = "";
	public int Weeks { get; set; }

	/// <summary>Found on race day: the weeks off begin on Monday.</summary>
	public bool New { get; set; }
}

public sealed class CareerTotals
{
	public int Starts { get; set; }
	public int Wins { get; set; }
	public int Seconds { get; set; }
	public int Thirds { get; set; }
	public int Earnings { get; set; }

	/// <summary>Wins that count against allowance conditions: not maiden, not claiming.</summary>
	public int OpenWins { get; set; }
	public int StakesWins { get; set; }

	public void Add(RaceLine line)
	{
		Starts++;
		Earnings += line.Earned;
		if (line.Finish == 2)
			Seconds++;
		if (line.Finish == 3)
			Thirds++;
		if (line.Finish != 1)
			return;
		Wins++;
		if (line.CountsOpen)
			OpenWins++;
		if (line.Stakes)
			StakesWins++;
	}

	public CareerTotals Copy() => (CareerTotals)MemberwiseClone();

	/// <summary>"14: 3-2-1".</summary>
	public override string ToString() => $"{Starts}: {Wins}-{Seconds}-{Thirds}";
}
