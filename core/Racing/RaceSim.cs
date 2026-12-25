using System;
using System.Collections.Generic;

namespace HorseGame.Core.Racing;

/// <summary>
/// Runs a race step by step: every horse has a place on the track, a speed and an energy reserve, and its jockey keeps
/// deciding how fast to go and where. The order of finish is whatever comes out. Nothing here knows who should win.
///
/// The same seed and entrants give the same race on every machine: fixed steps, one random stream, and only
/// + - * / and square roots in the loop.
///
/// This file: state, the step, movement and energy. Riding decisions are in RaceSim.Riding.cs, traffic in RaceSim.Traffic.cs.
/// </summary>
public sealed partial class RaceSim
{
	/// <summary>Seconds of race time in one step.</summary>
	public const double Step = 0.1;

	/// <summary>Length of track a galloping horse fills.</summary>
	public const double Body = 2.4;

	/// <summary>Width two horses need to run side by side, centre to centre.</summary>
	public const double Berth = 0.95;

	/// <summary>Closest a horse's centre line gets to the rail.</summary>
	public const double RailGap = 0.75;

	/// <summary>Metres behind another horse at which there is still a little shelter from the wind, and a little dirt.</summary>
	private const double CoverReach = 6.5;

	/// <summary>How far out the deeper going along the rail reaches: nothing is left of it three paths off.</summary>
	private const double RailDeep = 3.2;

	/// <summary>Centre to centre of two stalls in the gate.</summary>
	public const double StallWidth = 1.1;

	/// <summary>A race that is not over by then is broken; the slowest real one takes under three minutes.</summary>
	private const double TimeLimit = 260;

	private sealed class Runner
	{
		public int Index;
		public Entrant Entrant;
		public RunnerProfile P;
		public JockeySkill Rider;

		// Motion.
		public double S, D, V, U;
		public double Rate;        // metres of race covered per second
		public double WasV, WasD;  // at the start of the step
		public int Segment;
		public double Bend;        // of the track here, 0 on a straight
		public double GateTime;    // when it leaves
		public bool Home;          // past the finish line
		public double FinishTime;
		public double WireSpeed, WireReserve; // as it crossed the line: what comes after does not count
		public int WireBumps;
		public double WireRun;
		public int Place;          // now, 0 = leading

		// Energy.
		public double Reserve;
		public double Waste;       // extra cost from fighting the rider, this step

		// The ride. See RaceSim.Riding.cs.
		public double Plan;        // 0 lead .. 1 back
		public double Commit;      // how badly the pair wants the lead
		public double GapWanted;
		public double MoveAt;
		public double GroundCare;
		public double Run;         // metres since it was asked to run
		public double StuckCare;   // how much it minds being behind horses that are in the way
		public double DeepCare;    // how much of the deep going along the rail it reckons with
		public bool Clear;         // told to stay clear of traffic
		public double Compliance;
		public double Judgement = 1;
		public double NextJudgement;
		public double Want;
		public double LaneTarget;
		public bool Tucking;       // easing back to drop in behind
		public double PullBase;
		public double PaceTax;     // extra cost of being hustled along faster than it likes
		public double Even;
		public bool RightLead;
		public double ChangeLeadAt;

		// Surroundings, refreshed as it moves.
		public Runner Behind;      // the horse it is stuck behind, if any
		public double CoverGap = 99;
		public double Hemmed;      // 0 to 1: a horse lapped on its outside
		public double Tight;       // 0 to 1: a horse on its outside, another inside it or right in front
		public double BlockedFor;
		public RunnerFlags Flags;

		// For the chart.
		public double Extra, Held, Fought, PeakSpeed, GateLoss, Bogged, Sprayed, Crowded, Seat;
		public double ReserveAtHalf = 1, ReserveAtTurn = 1;
		public bool SaidBlocked, SaidTiring, SaidAsked, SaidPulling, SlowAway;
		public double WideTurnMetres, TurnMetres;
		public int Bumps;
		public readonly List<PointOfCall> Calls = [];
	}

	public RaceSetup Setup { get; }
	public RacePath Path { get; }
	public double Time { get; private set; }
	public bool Done { get; private set; }

	/// <summary>Frames and events, or null when the race is only run for its result.</summary>
	public RaceRecording Recording { get; }

	private readonly RaceTuning _tuning;
	private readonly Runner[] _runners;
	private readonly Runner[] _order;
	private readonly Rng _rng;
	private readonly double _distance;
	private readonly double _outside;
	private readonly bool _dirt;
	private readonly double[] _calls;
	private int _nextCall;
	private int _tick;
	private int _home;
	private int _leader = -1;
	private double _endAt = double.MaxValue;
	private double _clock = -1;
	private readonly List<double> _fractions = [];

	public RaceSim(RaceSetup setup, bool record = false)
	{
		Setup = setup;
		Path = setup.Path;
		_tuning = setup.Tuning;
		_distance = Path.Distance;
		_outside = Path.Course.Width - 1.0;
		_dirt = Path.Course.Surface == Surface.Dirt;
		_rng = new Rng(setup.Seed);
		_calls = CallPoints(Path.Furlongs);
		_runners = new Runner[setup.Entrants.Count];
		for (var i = 0; i < _runners.Length; i++)
		{
			var entrant = setup.Entrants[i];
			var p = entrant.Profile;
			var r = new Runner
			{
				Index = i,
				Entrant = entrant,
				P = p,
				Rider = entrant.Jockey,
				S = -RacePath.RunUp,
				D = RailGap + 0.35 + i * StallWidth,
				Reserve = p.Reserve,
				Place = i,
			};
			r.LaneTarget = r.D;
			r.GateTime = Math.Max(0.02, _rng.Normal(p.GateDelay, 0.035));
			if (_rng.Chance(p.PoorStart))
				r.GateTime += _rng.Range(0.22, 0.75);
			r.SlowAway = r.GateTime > 0.42;
			r.GateLoss = (r.GateTime - 0.12) * 15;
			PlanRide(r);
			_runners[i] = r;
		}
		_order = (Runner[])_runners.Clone();
		if (record)
		{
			Recording = new RaceRecording(Path, _runners.Length);
			WriteFrame();
			Say(RaceEventKind.Off, -1);
		}
	}

	/// <summary>Runs a whole race.</summary>
	public static RaceResult Run(RaceSetup setup) => new RaceSim(setup).ToEnd();

	/// <summary>Runs a whole race and keeps every frame.</summary>
	public static (RaceResult Result, RaceRecording Recording) RunRecorded(RaceSetup setup)
	{
		var sim = new RaceSim(setup, record: true);
		return (sim.ToEnd(), sim.Recording);
	}

	public RaceResult ToEnd()
	{
		while (Advance())
		{
		}
		return BuildResult();
	}

	/// <summary>Points of call in metres run: each quarter mile, the eighth pole and the wire.</summary>
	public static double[] CallPoints(double furlongs)
	{
		var points = new List<double>();
		for (double f = 2; f < furlongs - 1.01; f += 2)
			points.Add(Units.Metres(f));
		points.Add(Units.Metres(furlongs - 1));
		points.Add(Units.Metres(furlongs));
		return points.ToArray();
	}

	/// <summary>One step of the race. False once it is over and the horses are pulled up.</summary>
	public bool Advance()
	{
		if (Done)
			return false;
		Time += Step;
		_tick++;
		SortByPosition();

		foreach (var r in _runners)
		{
			if (Time < r.GateTime)
				continue;
			if (r.Home)
				PullUp(r);
			else if ((_tick + r.Index) % 3 == 0 || r.Want == 0) // the first decision comes as the gate opens, whatever the post
				Ride(r);
		}
		// Leaders move first, so a horse behind reacts to where the one in front now is.
		foreach (var r in _order)
		{
			r.WasV = r.V;
			r.WasD = r.D;
			Move(r);
		}
		Separate();
		CheckCalls();
		CheckFinish();
		if (Recording != null)
			WriteFrame();
		if (Time >= _endAt || Time > TimeLimit)
			Done = true;
		return !Done;
	}

	private void SortByPosition()
	{
		// Insertion sort: the order hardly changes from one step to the next.
		for (var i = 1; i < _order.Length; i++)
		{
			var r = _order[i];
			var j = i - 1;
			while (j >= 0 && _order[j].S < r.S)
			{
				_order[j + 1] = _order[j];
				j--;
			}
			_order[j + 1] = r;
		}
		for (var i = 0; i < _order.Length; i++)
			_order[i].Place = i;
	}

	/// <summary>Cruising speed now: it slips the further the horse has gone.</summary>
	private static double CruiseNow(Runner r) => r.S <= 0 ? r.P.Cruise : r.P.Cruise * (1 - r.P.Fade * r.S * r.S);

	/// <summary>How much further the outside of a turn is: metres run per metre of race.</summary>
	private static double Stretching(Runner r) => 1 + r.Bend * (r.D - RacePath.MeasuredOff);

	private void Move(Runner r)
	{
		r.Flags = RunnerFlags.None;
		if (Time < r.GateTime)
		{
			r.Flags = RunnerFlags.InGate;
			return;
		}
		if (r.SlowAway && r.S > 0)
		{
			r.SlowAway = false;
			Say(RaceEventKind.SlowStart, r.Index, r.GateLoss);
		}
		r.Segment = Path.SegmentAt(r.S, r.Segment);
		r.Bend = Path.Segments[r.Segment].Bend;
		var stretching = Stretching(r);

		// Speed: what the rider wants, unless a horse in front is in the way.
		var free = r.Want;
		var (allowed, near) = Following(r);
		allowed *= stretching;
		var limit = Physiology.SpeedLimit(r.Reserve / r.P.Reserve, r.P.Top, CruiseNow(r), SpentFloor(r));
		if (r.SaidAsked && r.Run < r.P.RunLength)
			limit *= 1 + _tuning.RunLift * r.P.RunWorth / r.P.RunLength;
		free = Math.Min(free, limit);
		var target = Math.Min(free, allowed);
		var blocked = allowed < free - 0.12;

		var push = r.P.Quickness * (1 - r.V / (r.P.Top * 1.03));
		var change = (target - r.V) / 0.5;
		// A rider steadies a horse gently; only a closing gap makes it check hard.
		var brake = near < 0.35 ? -4.5 : near < 1.2 ? -3.0 : -1.6;
		change = Math.Clamp(change, brake, Math.Max(0.05, push));
		var before = r.V;
		r.V = Math.Max(0, r.V + change * Step);
		if (r.V > r.PeakSpeed)
			r.PeakSpeed = r.V;

		MoveAcross(r);

		var forward = r.U == 0 ? r.V : Math.Sqrt(Math.Max(0, r.V * r.V - r.U * r.U));
		r.Rate = forward / stretching;
		r.S += r.Rate * Step;

		if (r.Home)
		{
			r.Flags |= RunnerFlags.Finished;
			r.Reserve = Math.Min(r.P.Reserve, r.Reserve + 0.1 * Step);
			return;
		}
		Spend(r, before, blocked ? free - r.V : 0);
	}

	/// <summary>Energy for one step, and what the chart will want to know about it.</summary>
	private void Spend(Runner r, double before, double heldBack)
	{
		var cost = r.P.Cost;
		if (r.Bend > 0)
		{
			// Part of the push goes into turning, more on a tight bend.
			var radius = 1 / r.Bend + r.D - RacePath.MeasuredOff;
			var lean = r.V * r.V / (radius * 9.81);
			cost *= 1 + 0.25 * lean * lean;
			r.TurnMetres += r.Rate * Step;
			r.WideTurnMetres += r.Rate * Step * (r.D - RailGap);
		}
		// The ground is deeper down on the inside, where everyone runs and the water drains to.
		if (r.D < RailDeep)
		{
			var deep = Setup.RailDepth * (1 - (r.D - RailGap) / (RailDeep - RailGap));
			cost *= 1 + deep;
			r.Bogged += deep / 3 * r.V * Step; // speed goes with the cube root of effort
		}
		// Inside another horse there is no way out and no rest. The one on the outside has the say.
		if (r.Hemmed > 0 && r.S > 45)
		{
			var shut = _tuning.Hemmed * r.Hemmed * (1 - 0.6 * r.P.Bold);
			cost *= 1 + shut;
			r.Crowded += shut / 3 * r.V * Step;
		}
		if (r.Tight > 0 && r.P.Bold < 0 && r.S > 45)
		{
			var fear = _tuning.Crowd * -r.P.Bold * r.Tight;
			cost *= 1 + fear;
			r.Crowded += fear / 3 * r.V * Step;
		}
		var seat = r.SaidAsked ? _tuning.SeatDrive * (JockeySkill.Usual - r.Rider.Drive) : _tuning.SeatTactics * (JockeySkill.Usual - r.Rider.Tactics);
		cost *= 1 + seat;
		r.Seat += seat / 3 * r.V * Step;
		if (r.SaidAsked)
		{
			cost *= Running(r, 1);
			r.Run += r.Rate * Step;
		}
		else
			cost *= 1 + _tuning.Restless * (0.6 - r.P.Sense); // a sensible horse relaxes until it is asked
		// A natural front-runner loose on the lead drops its head and enjoys itself.
		if (r.Place == 0 && r.S > 45 && SecondBehind(r) > 3)
			cost *= 1 - _tuning.Loose * Math.Max(0, 1 - 2 * r.P.Early);
		if (r.CoverGap < CoverReach)
		{
			var close = 1 - r.CoverGap / CoverReach;
			cost *= 1 - (_dirt ? _tuning.CoverDirt : _tuning.Cover) * close;
			if (_dirt)
			{
				var spray = _tuning.KickbackCost * r.P.Kickback * r.P.Kickback * close;
				cost *= 1 + spray;
				r.Sprayed += spray / 3 * r.V * Step;
			}
			r.Flags |= RunnerFlags.Covered;
		}
		cost *= (1 + r.Waste) * (1 + _tuning.Debt * (1 - r.Reserve / r.P.Reserve));
		var drain = Physiology.Drain(r.V, CruiseNow(r), cost);
		if (drain < 0)
			drain *= 0.3; // a horse gets its breath back slowly
		if (r.V > before)
			drain += Physiology.SurgeCost * (r.V - before) / Step * r.V;
		r.Reserve = Math.Clamp(r.Reserve - drain * Step, 0, r.P.Reserve);

		var share = r.Reserve / r.P.Reserve;
		r.Extra += r.V * Step - r.Rate * Step;
		r.Fought += r.Waste * Step;
		if (r.S < _distance * 0.5)
			r.ReserveAtHalf = share;
		if (r.S < Path.StretchStart)
			r.ReserveAtTurn = share;

		if (heldBack > 0 && r.S > 60)
		{
			// Sitting behind horses early is no loss. Once the rider has asked, every metre is.
			if (_distance - r.S < r.MoveAt)
				r.Held += heldBack * Step;
			r.BlockedFor += Step;
			r.Flags |= RunnerFlags.Blocked;
			if (r.BlockedFor > 2.5 && !r.SaidBlocked && _distance - r.S < 700)
			{
				r.SaidBlocked = true;
				Say(RaceEventKind.Blocked, r.Index);
			}
		}
		else
		{
			if (r.SaidBlocked && r.BlockedFor > 0)
				Say(RaceEventKind.Clear, r.Index);
			if (r.BlockedFor > 0)
				r.SaidBlocked = false;
			r.BlockedFor = 0;
		}
		if (share < 0.12)
		{
			r.Flags |= RunnerFlags.Tiring;
			if (!r.SaidTiring && _distance - r.S > 60)
			{
				r.SaidTiring = true;
				Say(RaceEventKind.Tiring, r.Index);
			}
		}
		if (r.Waste > 0.006)
			r.Flags |= RunnerFlags.Pulling;
		if (_distance - r.S < r.MoveAt)
			r.Flags |= RunnerFlags.Asked;
	}

	/// <summary>How slow a spent horse gets, as a share of its cruising speed. Fighters hold on better.</summary>
	private double SpentFloor(Runner r) => _tuning.SpentFloor + 0.008 * r.P.Fight;

	/// <summary>After the wire: ease down over a furlong or two and keep turning left.</summary>
	private void PullUp(Runner r)
	{
		var past = r.S - _distance;
		r.Want = Math.Max(7.5, 15.5 - past * 0.028);
		r.Waste = 0;
		r.LaneTarget = Math.Clamp(r.D, RailGap + 0.6, _outside);
	}

	private void CheckCalls()
	{
		if (_clock < 0)
			foreach (var r in _runners)
				if (r.S >= 0)
				{
					var passed = Time - r.S / Math.Max(1, r.Rate);
					if (_clock < 0 || passed < _clock)
						_clock = passed;
					if (Recording != null)
						Recording.ClockStart = _clock;
				}
		// The wire is the last point of call and is taken care of by CheckFinish.
		while (_nextCall < _calls.Length - 1)
		{
			Runner first = null;
			foreach (var r in _runners)
				if (first == null || r.S > first.S)
					first = r;
			if (first == null || first.S < _calls[_nextCall])
				return;
			var time = Time - (first.S - _calls[_nextCall]) / Math.Max(1, first.Rate);
			_fractions.Add(time - _clock);
			SortByPosition();
			foreach (var r in _runners)
				r.Calls.Add(new PointOfCall(r.Place + 1, (first.S - r.S) / Units.Length));
			Say(RaceEventKind.Call, first.Index, time - _clock);
			_nextCall++;
		}
	}

	private void CheckFinish()
	{
		foreach (var r in _runners)
		{
			if (r.Home || r.S < _distance)
				continue;
			r.Home = true;
			r.FinishTime = Time - (r.S - _distance) / Math.Max(1, r.Rate);
			(r.WireSpeed, r.WireReserve, r.WireBumps, r.WireRun) = (r.V, r.Reserve, r.Bumps, r.Run);
			_home++;
			Say(RaceEventKind.Finish, r.Index, r.FinishTime - _clock);
		}
		if (_home == _runners.Length && _endAt > TimeLimit)
			_endAt = Time + (Recording != null ? 9 : 0);

		if (Recording == null)
			return;
		var leader = _order[0];
		foreach (var r in _runners)
			if (r.S > leader.S)
				leader = r;
		if (leader.Index != _leader && leader.S > 90 && leader.S < _distance)
		{
			// Only a clear change of lead is worth saying.
			if (_leader < 0 || leader.S - _runners[_leader].S > 0.5)
			{
				_leader = leader.Index;
				Say(RaceEventKind.Lead, _leader, leader.S);
			}
		}
	}

	private void Say(RaceEventKind kind, int runner, double value = 0) =>
		Recording?.Events.Add(new RaceEvent(Time, kind, runner, value));

	private void WriteFrame()
	{
		var frame = new RunnerFrame[_runners.Length];
		for (var i = 0; i < frame.Length; i++)
		{
			var r = _runners[i];
			var flags = r.Flags;
			if (r.RightLead)
				flags |= RunnerFlags.RightLead;
			if (Time < r.GateTime)
				flags |= RunnerFlags.InGate;
			frame[i] = new RunnerFrame
			{
				S = (float)r.S,
				D = (float)r.D,
				V = (float)r.V,
				Reserve = (float)(r.Reserve / r.P.Reserve),
				Effort = (float)Num.Share(r.V, r.P.Cruise * 0.9, r.P.Top),
				Flags = flags,
			};
		}
		Recording.Frames.Add(frame);
	}

	private RaceResult BuildResult()
	{
		var result = new RaceResult { Path = Path, Fractions = [.. _fractions] };
		var placed = (Runner[])_runners.Clone();
		// Equal times (hardly ever) are split by the ground covered.
		Array.Sort(placed, (a, b) =>
		{
			var byTime = Finish(a).CompareTo(Finish(b));
			return byTime != 0 ? byTime : a.Index.CompareTo(b.Index);
		});
		var winner = Finish(placed[0]);
		result.Fractions.Add(winner);
		for (var i = 0; i < placed.Length; i++)
		{
			var r = placed[i];
			if (!r.Home)
				(r.WireSpeed, r.WireReserve, r.WireBumps, r.WireRun) = (14, r.Reserve, r.Bumps, r.Run);
			var time = Finish(r);
			// Lengths behind at the wire, at the speed the horse had there.
			var behind = (time - winner) * Math.Max(12, r.WireSpeed) / Units.Length;
			if (i > 0)
				behind = Math.Max(behind, result.Runners[i - 1].Behind);
			r.Calls.Add(new PointOfCall(i + 1, behind));
			result.Runners.Add(new RunnerResult
			{
				Entrant = r.Entrant,
				Index = r.Index,
				Position = i + 1,
				Time = time,
				Behind = behind,
				Calls = r.Calls,
				ExtraGround = r.Extra,
				DeepGoing = r.Bogged,
				Kickback = r.Sprayed,
				Crowded = r.Crowded,
				HeldUp = r.Held,
				GateLoss = r.GateLoss,
				Fought = r.Fought, Riding = -r.Seat,
				PeakSpeed = r.PeakSpeed,
				ReserveAtHalf = r.ReserveAtHalf,
				ReserveAtStretch = r.ReserveAtTurn,
				ReserveLeft = r.WireReserve / r.P.Reserve,
				PathsWide = r.TurnMetres > 1 ? r.WideTurnMetres / r.TurnMetres / StallWidth : 0,
				Bumps = r.WireBumps,
				PlannedEarly = r.Plan,
				MovedAt = r.MoveAt,
				RunUnused = r.P.RunWorth / 3 * Math.Max(0, 1 - r.WireRun / r.P.RunLength),
				RunSpent = _tuning.Flat / 3 * Math.Max(0, r.WireRun - r.P.RunLength),
			});
		}
		return result;

		double Finish(Runner r) => (r.Home ? r.FinishTime : TimeLimit + (_distance - r.S)) - _clock;
	}
}

/// <summary>Where a horse was when the leader reached a point of call.</summary>
public readonly record struct PointOfCall(int Position, double Behind);

/// <summary>How one horse ran, in the terms a chart uses.</summary>
public sealed class RunnerResult
{
	public Entrant Entrant;
	public int Index;
	public int Position;
	public double Time;

	/// <summary>Lengths behind the winner.</summary>
	public double Behind;
	public List<PointOfCall> Calls;

	/// <summary>Metres run beyond the race distance, by going wide or weaving.</summary>
	public double ExtraGround;

	/// <summary>About how many metres the deeper ground near the rail cost.</summary>
	public double DeepGoing;

	/// <summary>The same for dirt in the face, and for racing with a horse on the outside and no way out.</summary>
	public double Kickback, Crowded;

	/// <summary>Metres lost while held up in traffic after being asked to run.</summary>
	public double HeldUp;

	/// <summary>Metres lost leaving the gate, against a clean break.</summary>
	public double GateLoss;

	/// <summary>Energy wasted fighting the rider.</summary>
	public double Fought;

	/// <summary>Metres the rider's skill saved the horse against an ordinary professional, or cost it.</summary>
	public double Riding;
	public double PeakSpeed;
	public double ReserveAtHalf, ReserveAtStretch, ReserveLeft;

	/// <summary>Average path on the turns, 0 on the rail.</summary>
	public double PathsWide;
	public int Bumps;
	public double PlannedEarly;
	public double MovedAt;

	/// <summary>About how many metres were lost because the run for home was asked for too late, and because it was over too soon.</summary>
	public double RunUnused, RunSpent;
}

public sealed class RaceResult
{
	public RacePath Path;

	/// <summary>In order of finish.</summary>
	public List<RunnerResult> Runners = [];

	/// <summary>The leader's time at each point of call, the last one being the final time.</summary>
	public List<double> Fractions = [];

	public double FinalTime => Fractions[^1];
}
