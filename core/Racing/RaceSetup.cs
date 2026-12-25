using System;
using System.Collections.Generic;

namespace HorseGame.Core.Racing;

public enum RunStyle { FrontRunner, Stalker, MidPack, Closer }

public enum Going { Fast, Good, Muddy, Sloppy, Firm, Yielding, Soft }

/// <summary>Where the trainer wants the horse early on.</summary>
public enum PositionCall { JockeysCall, Lead, Stalk, Settle, DropIn }

public enum PathCall { JockeysCall, SaveGround, StayClear }

/// <summary>When to ask for the run.</summary>
public enum MoveCall { JockeysCall, Early, OnTheTurn, Wait }

/// <summary>What the trainer tells the jockey in the paddock. The rider carries it out as well as rider and horse allow.</summary>
public sealed class Tactics
{
	public PositionCall Position { get; set; }
	public PathCall Path { get; set; }
	public MoveCall Move { get; set; }

	public Tactics Copy() => new() { Position = Position, Path = Path, Move = Move };

	/// <summary>The call that starts a horse's one run, so many metres long, about where it will just last to the wire (`lab orderscan`).</summary>
	public static MoveCall MoveFor(double run) => run switch
	{
		> 560 => MoveCall.Early,
		> 425 => MoveCall.OnTheTurn,
		< 255 => MoveCall.Wait,
		_ => MoveCall.JockeysCall,
	};
}

/// <summary>A rider's skill, each 0 to 1.</summary>
public readonly record struct JockeySkill(double Tactics, double Hands, double Drive)
{
	/// <summary>An ordinary professional. Better riders save a horse energy, poorer ones cost it some.</summary>
	public const double Usual = 0.65;

	public static readonly JockeySkill Average = new(Usual, Usual, Usual);
}

/// <summary>
/// What one horse brings to one race, in physical terms: ability, condition, surface, weight and the day are already in
/// these numbers. The simulation knows nothing about horses beyond this.
/// </summary>
public sealed class RunnerProfile
{
	public double Cruise = Physiology.Cruise(60, 60);
	public double Top = Physiology.Top(60);
	public double Reserve = Physiology.Reserve(60);
	public double Fade = Physiology.Fade(60);
	public double Quickness = Physiology.Quickness(60);

	/// <summary>Its one run for home: how many metres it goes on, and what it is worth in metres of even effort.</summary>
	public double RunLength = Physiology.RunLength(0);
	public double RunWorth = Physiology.RunWorth(0);

	/// <summary>Price of running, 1 for ideal. Surface, weight, fitness and the day's form raise or lower it.</summary>
	public double Cost = 1;

	/// <summary>Leaving the gate: seconds late on average, and the chance of a poor start.</summary>
	public double GateDelay = 0.16;
	public double PoorStart = 0.06;

	/// <summary>0 to 1: settles, waits for room, answers the rider.</summary>
	public double Sense = 0.6;

	/// <summary>Where the horse likes to be early: 0 in front, 1 at the back.</summary>
	public double Early = 0.5;

	/// <summary>0 to 1: pulls when held back.</summary>
	public double Keen = 0.25;

	/// <summary>0 to 1: does too little when nothing is near it.</summary>
	public double Idle;

	/// <summary>-1 timid in a crowd to 1 happy in a tight gap.</summary>
	public double Bold;

	/// <summary>0 to 1: dislikes dirt in its face.</summary>
	public double Kickback = 0.15;

	/// <summary>0 to 1: gives up when it is not in front early.</summary>
	public double NeedsLead;

	/// <summary>0 to 1: loses interest once it hits the front in the stretch.</summary>
	public double Hangs;

	/// <summary>0 to 1: will not stay down on the rail.</summary>
	public double RailShy;

	/// <summary>-1 to 1: how a horse answers when another draws alongside late.</summary>
	public double Fight;

	/// <summary>A profile straight from attributes, in neutral conditions. Used by tests, pars and the lab.</summary>
	public static RunnerProfile FromAttributes(double speed, double foot, double stamina, double gate = 60, double sense = 60, double early = 0.5) => new()
	{
		Cruise = Physiology.Cruise(speed, stamina),
		Top = Physiology.Top(speed),
		Reserve = Physiology.Reserve(speed),
		Fade = Physiology.Fade(stamina),
		Quickness = Physiology.Quickness(foot),
		RunLength = Physiology.RunLength(Physiology.Sharpness(foot, speed, stamina)),
		RunWorth = Physiology.RunWorth(Physiology.Sharpness(foot, speed, stamina)),
		GateDelay = GateDelayOf(gate),
		PoorStart = PoorStartOf(gate),
		Sense = sense / 100,
		Early = early,
	};

	/// <summary>Seconds from the bell to the first jump. From a green one to a cork it is a fifth of a second: about a length and a half.</summary>
	public static double GateDelayOf(double gate) => 0.162 - 0.0046 * (gate - 60);

	/// <summary>Chance of a bad start: a stumble, a look at the crowd, a wall of horses closing in front.</summary>
	public static double PoorStartOf(double gate) => Math.Max(0.01, 0.061 - 0.0022 * (gate - 60));

	public RunnerProfile Copy() => (RunnerProfile)MemberwiseClone();
}

/// <summary>One horse in one race.</summary>
public sealed class Entrant
{
	/// <summary>The horse's id in the season, or any number in a test.</summary>
	public int HorseId;
	public string Name = "";
	public RunnerProfile Profile = new();
	public JockeySkill Jockey = JockeySkill.Average;

	/// <summary>0 to 1: how well this rider knows this horse.</summary>
	public double Partnership;
	public Tactics Tactics = new();

	/// <summary>Experiments only: hold the horse this many metres off the rail for the whole race.</summary>
	public double? HoldPath;
}

/// <summary>Everything a race needs. Entrants stand in the gate in list order, the first on the rail.</summary>
public sealed class RaceSetup
{
	public RacePath Path;
	public Going Going = Going.Fast;

	/// <summary>How much more running costs right on the rail than out in the track, as a share. It changes from week to week.</summary>
	public double RailDepth = RaceTuning.FairRail;
	public List<Entrant> Entrants = [];
	public ulong Seed;
	public RaceTuning Tuning = RaceTuning.Standard;
}
