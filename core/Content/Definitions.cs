using System.Collections.Generic;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;

namespace HorseGame.Core.Content;

public enum CardFamily { Gallop, Work, School, Care, Office }

public enum Rarity { Starter, Common, Uncommon, Rare }

public enum CardTarget
{
	/// <summary>One horse of yours.</summary>
	Horse,
	/// <summary>Up to a number of your horses.</summary>
	Several,
	/// <summary>Every horse in the barn that is not off.</summary>
	All,
	/// <summary>The barn itself: no horse is chosen.</summary>
	Barn,
}

/// <summary>One thing a card, a staff member or an event does. The kinds are listed in Training/Effects.cs.</summary>
public sealed class EffectDef
{
	public string Kind { get; set; } = "";
	public double Amount { get; set; }
	public Attr[] Attrs { get; set; } = [];

	/// <summary>For readings: how far off the reading may be.</summary>
	public double Noise { get; set; }

	/// <summary>Only when this holds, like "raceWeek" or "young".</summary>
	public string When { get; set; } = "";

	/// <summary>Which surface, quirk or other thing it is about.</summary>
	public string What { get; set; } = "";
}

public sealed class CardDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public CardFamily Family { get; set; }
	public Rarity Rarity { get; set; } = Rarity.Common;
	public int Sets { get; set; } = 1;
	public CardTarget Target { get; set; }
	public int Count { get; set; } = 1;

	/// <summary>The special rule in words, when the effects alone do not say it.</summary>
	public string Rule { get; set; } = "";

	/// <summary>One line of colour: what this is at a real racetrack.</summary>
	public string About { get; set; } = "";
	public List<EffectDef> Effects { get; set; } = [];

	/// <summary>What kind of barn wants it: sprint, route, turf, young, claiming, care, info, big.</summary>
	public string[] Themes { get; set; } = [];

	/// <summary>Leaves the deck once played.</summary>
	public bool Once { get; set; }

	/// <summary>Which horses may take it: "" anyone sound, "off" a horse with a setback too, "young" up to three years old.</summary>
	public string Needs { get; set; } = "";

	/// <summary>The better version: anything left out stays the same.</summary>
	public CardUpgrade Refined { get; set; }
}

public sealed class CardUpgrade
{
	public string Name { get; set; }
	public int? Sets { get; set; }
	public int? Count { get; set; }
	public string Rule { get; set; }
	public List<EffectDef> Effects { get; set; }
}

public sealed class StaffDef
{
	public string Id { get; set; } = "";

	/// <summary>The job, like "Head Groom". People get a name when they apply.</summary>
	public string Role { get; set; } = "";
	public int Wage { get; set; }
	public string Text { get; set; } = "";
	public string About { get; set; } = "";

	/// <summary>Standing effects by name, read through SeasonState.Perk.</summary>
	public Dictionary<string, double> Perks { get; set; } = [];

	/// <summary>The card that comes with the person.</summary>
	public string Card { get; set; } = "";
	public string[] Themes { get; set; } = [];
}

public sealed class QuirkDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";

	/// <summary>1 helps, -1 hinders, 0 cuts both ways.</summary>
	public int Good { get; set; }
	public string Text { get; set; } = "";

	/// <summary>What a rider or groom says when they first notice.</summary>
	public string Hint { get; set; } = "";

	/// <summary>Where it shows: race, work, barn.</summary>
	public string Seen { get; set; } = "race";
	public double Weight { get; set; } = 1;
	public Dictionary<string, double> Effects { get; set; } = [];
}

public sealed class SireDef
{
	public string Name { get; set; } = "";
	public string Text { get; set; } = "";

	/// <summary>Added to his foals' ceilings for Speed and Stamina, and to quality all round.</summary>
	public double Speed { get; set; }
	public double Stamina { get; set; }
	public double Class { get; set; }
	public double Turf { get; set; }
	public double Synthetic { get; set; }
	public double Wet { get; set; }
	public Growth Growth { get; set; } = Growth.Average;
	public Temperament Temperament { get; set; }
	public Coat Coat { get; set; }
}

public sealed class CourseDef
{
	public Surface Surface { get; set; }
	public double Furlongs { get; set; }
	public double TurnRadius { get; set; }
	public double Stretch { get; set; }
	public double Width { get; set; } = 22;

	/// <summary>Distances races are written at here, in furlongs.</summary>
	public double[] Distances { get; set; } = [];

	public Course Build() => new() { Surface = Surface, Furlongs = Furlongs, TurnRadius = TurnRadius, Stretch = Stretch, Width = Width };
}

public sealed class TrackDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public string Code { get; set; } = "";
	public string About { get; set; } = "";

	/// <summary>No meet of the season is held here. Horses are shipped in from there, with their past performances.</summary>
	public bool Away { get; set; }

	/// <summary>Chance each week that the weather turns.</summary>
	public double Rain { get; set; } = 0.25;
	public List<CourseDef> Courses { get; set; } = [];
}

public sealed class MeetDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public string Track { get; set; } = "";
	public int FirstWeek { get; set; }
	public int LastWeek { get; set; }
	public Dictionary<string, int> Purses { get; set; } = [];

	/// <summary>How often each kind of race is written, as weights.</summary>
	public Dictionary<string, double> Mix { get; set; } = [];
	public int[] Tags { get; set; } = [];

	/// <summary>Share of races on each surface.</summary>
	public Dictionary<string, double> Surfaces { get; set; } = [];
	public int RacesAWeek { get; set; } = 8;
}

public sealed class StakesDef
{
	public string Name { get; set; } = "";
	public int Week { get; set; }

	/// <summary>0 for a listed or overnight stakes, otherwise the grade.</summary>
	public int Grade { get; set; }
	public Surface Surface { get; set; }
	public double Furlongs { get; set; }
	public int Purse { get; set; }

	/// <summary>"", "2yo", "3yo", "3up", "4up".</summary>
	public string Ages { get; set; } = "3up";
	public bool Fillies { get; set; }

	/// <summary>One of the championship races on Cup Day.</summary>
	public bool Cup { get; set; }

	/// <summary>Winning this gives a place in the named Cup race.</summary>
	public string Berth { get; set; } = "";
	public string About { get; set; } = "";
}

/// <summary>A rival trainer, or a small stable that fills fields.</summary>
public sealed class TrainerDef
{
	public string Id { get; set; } = "";
	public string Trainer { get; set; } = "";
	public string Stable { get; set; } = "";
	public string About { get; set; } = "";
	public Silks Silks { get; set; } = new();
	public bool Small { get; set; }
	public int Horses { get; set; } = 10;

	/// <summary>How many of them are stakes horses everyone will know by the end of the season.</summary>
	public int Stars { get; set; }

	/// <summary>Middle of the ability range this barn holds, and how wide it is.</summary>
	public double Level { get; set; } = 60;
	public double Spread { get; set; } = 6;

	/// <summary>Tastes: which races, surfaces, trips and horses the trainer likes, as weights around 1.</summary>
	public Dictionary<string, double> Likes { get; set; } = [];

	/// <summary>Weeks between races the trainer aims for.</summary>
	public double Rhythm { get; set; } = 3;

	/// <summary>0 cautious to 1 aggressive: spotting horses where they can win, claiming, and sending early.</summary>
	public double Boldness { get; set; } = 0.5;

	/// <summary>How the horses are ridden: "", "send", "patient".</summary>
	public string Riding { get; set; } = "";

	/// <summary>First-call jockey.</summary>
	public string Jockey { get; set; } = "";
}

public sealed class JockeyDef
{
	public string Name { get; set; } = "";
	public double Tactics { get; set; }
	public double Hands { get; set; }
	public double Drive { get; set; }

	/// <summary>Pounds off for an apprentice.</summary>
	public int Allowance { get; set; }
	public string About { get; set; } = "";
}

/// <summary>A starting barn.</summary>
public sealed class BarnDef
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public string About { get; set; } = "";
	public string Plan { get; set; } = "";
	public int Money { get; set; }
	public int Stalls { get; set; } = 6;
	public Silks Silks { get; set; } = new();
	public List<BarnHorseDef> Horses { get; set; } = [];
	public string[] Deck { get; set; } = [];
	public string[] Staff { get; set; } = [];
	public Dictionary<string, double> Perks { get; set; } = [];
	public string PerkText { get; set; } = "";
}

/// <summary>What sort of horse a starting barn holds. The horse itself is made fresh every season.</summary>
public sealed class BarnHorseDef
{
	public int Age { get; set; } = 3;
	public double Level { get; set; } = 58;

	/// <summary>Points of Speed over Stamina.</summary>
	public double Tilt { get; set; }
	public string Kind { get; set; } = "";
	public Surface? Surface { get; set; }
	public Growth? Growth { get; set; }
	public Temperament? Temperament { get; set; }
	public bool Raced { get; set; } = true;
	public string Origin { get; set; } = "";

	/// <summary>How well the barn knows it already, 0 to 1.</summary>
	public double Known { get; set; } = 0.4;
}

public sealed class EventDef
{
	public string Id { get; set; } = "";
	public string Title { get; set; } = "";
	public string Text { get; set; } = "";
	public string When { get; set; } = "";
	public double Weight { get; set; } = 1;
	public bool Once { get; set; }
	public List<ChoiceDef> Choices { get; set; } = [];
}

public sealed class ChoiceDef
{
	public string Text { get; set; } = "";
	public string Result { get; set; } = "";
	public int Cost { get; set; }
	public List<EffectDef> Effects { get; set; } = [];
}

public sealed class NamesDef
{
	public string[] Whole { get; set; } = [];
	public string[] First { get; set; } = [];
	public string[] Second { get; set; } = [];
	public string[] Dams { get; set; } = [];
	public string[] People { get; set; } = [];
	public string[] Surnames { get; set; } = [];
	public string[] OldSires { get; set; } = [];

	/// <summary>Words that only suit a filly or a mare, and those that only suit a colt or a gelding.</summary>
	public string[] Hers { get; set; } = [];
	public string[] His { get; set; } = [];
}

public sealed class TermDef
{
	public string Term { get; set; } = "";
	public string Text { get; set; } = "";
}

/// <summary>A small notice at the foot of the racing paper.</summary>
public sealed class NoticeDef
{
	public string Head { get; set; } = "";
	public string Text { get; set; } = "";
}
