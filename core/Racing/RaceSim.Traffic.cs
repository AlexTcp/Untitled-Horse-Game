using System;

namespace HorseGame.Core.Racing;

/// <summary>Horses are solid: finding a path, waiting for room, and never running through each other.</summary>
public sealed partial class RaceSim
{
	/// <summary>How far ahead a rider looks for horses in the way.</summary>
	private const double LookAhead = 24;

	/// <summary>What a horse can do when it has to: metres per second lost per second, and metres sideways per second.</summary>
	private const double HardestCheck = 6.0, FastestShift = 1.7;

	/// <summary>Horses keep straight for this many metres out of the gate.</summary>
	private const double Straight = 25;

	/// <summary>Clear of the horse in front by this much, one may slide in behind it.</summary>
	private const double HeelRoom = 0.12;

	/// <summary>Room to the side a horse needs before it will go into a gap, beyond its own width.</summary>
	private static double Elbow(Runner r) => 0.16 - 0.11 * r.P.Bold;

	/// <summary>
	/// The progress a horse can make behind the one in front of it, in metres of race per second, and the clear distance to it.
	/// Also notes who is giving it cover.
	/// </summary>
	private (double Allowed, double Near) Following(Runner r)
	{
		var allowed = double.MaxValue;
		var near = 99.0;
		r.Behind = null;
		r.CoverGap = 99;
		r.Hemmed = 0;
		var inside = 1 - Num.Share(r.D, RailGap, RailGap + 1.5); // the rail is a wall too
		var front = 0.0;
		foreach (var other in _order)
		{
			if (other == r)
				continue;
			var gap = other.S - r.S - Body;
			var outside = other.D - r.D;
			if (outside is > 0 and < 2 && gap is < 0 and > -2 * Body)
				r.Hemmed = Math.Max(r.Hemmed, 1 - Math.Abs(gap + Body) / Body);
			var aside = Math.Abs(outside);
			if (outside is < 0 and > -2 && gap is < 0 and > -2 * Body)
				inside = Math.Max(inside, 1 - Math.Abs(gap + Body) / Body);
			else if (aside < 0.8 && gap is >= 0 and < 2.5)
				front = 0.3;
			if (gap < -Body * 0.5 || gap > LookAhead)
				continue;
			if (aside < 0.8 && gap < r.CoverGap && gap > -0.2)
				r.CoverGap = Math.Max(0, gap);
			if (aside >= Berth * 0.95)
				continue;
			// Close the gap smoothly and settle a little off its heels.
			var room = gap - 0.45;
			var progress = other.Rate + (room > 0 ? room / 0.9 : room / 0.35);
			if (progress < allowed)
			{
				allowed = Math.Max(0, progress);
				near = gap;
				r.Behind = other;
			}
		}
		r.Tight = Math.Min(1, r.Hemmed * (0.4 + 0.6 * inside) + front);
		return (allowed, near);
	}

	/// <summary>
	/// Picks a path by what each would cost in metres: ground given away on the turns ahead, time stuck behind slower
	/// horses, and the trouble of getting there.
	/// </summary>
	private void ChooseLane(Runner r, double left)
	{
		if (r.Entrant.HoldPath is { } hold)
		{
			r.LaneTarget = hold;
			return;
		}
		if (r.S < Straight)
		{
			r.LaneTarget = r.D; // keep straight out of the gate
			return;
		}
		// Even on a straight nobody stays out in the middle of the track for nothing.
		var turning = Math.Max(TurnAhead(r.S, 430), 0.22);
		var best = r.LaneTarget;
		var bestCost = LaneCost(r, best, left, turning) - 0.40;
		for (var k = -4; k <= 4; k++)
		{
			var lane = Math.Clamp(r.D + k * 0.95, RailGap, _outside);
			var cost = LaneCost(r, lane, left, turning);
			if (cost < bestCost)
			{
				bestCost = cost;
				best = lane;
			}
		}
		r.LaneTarget = best;
	}

	/// <summary>Metres the deep going along the rail would cost over the ground a rider looks ahead. Everyone has walked the track.</summary>
	private double DeepGoing(double lane) =>
		lane >= RailDeep ? 0 : Setup.RailDepth * 143 * (1 - (lane - RailGap) / (RailDeep - RailGap));

	/// <summary>Metres that dirt in the face would cost this horse over the ground ahead, so far behind another.</summary>
	private double SprayAhead(Runner r, double gap) =>
		_dirt ? _tuning.ClearAhead * _tuning.KickbackCost * r.P.Kickback * r.P.Kickback * (1 - gap / CoverReach) : 0;

	/// <summary>The same for a timid horse with another on its outside.</summary>
	private double CrowdAhead(Runner r) => _tuning.ClearAhead * _tuning.Crowd * 0.6 * Math.Max(0, -r.P.Bold);

	private double LaneCost(Runner r, double lane, double left, double turning)
	{
		var cost = turning * lane * r.GroundCare + DeepGoing(lane) * r.DeepCare + Math.Abs(lane - r.D) * 0.13;
		var asking = left <= r.MoveAt + 150 * r.Rider.Tactics;
		// How long being stuck would last.
		var wait = Math.Min(asking || r.Clear ? 7 : 4, left / 16);
		var pace = asking ? Math.Max(r.Want, r.Even * 1.01) : r.Want;
		var direction = lane > r.D ? 1 : -1;
		var spray = _dirt ? r.P.Kickback : 0;
		var crowd = 0;
		foreach (var other in _runners)
		{
			if (other == r || Time < other.GateTime)
				continue;
			var ahead = other.S - r.S;
			if (ahead > LookAhead + Body || ahead < -7)
				continue;
			var aside = Math.Abs(other.D - lane);

			// In the way.
			if (ahead > Body * 0.6 && aside < Berth)
			{
				var gap = ahead - Body;
				var close = 1 - Num.Share(gap, 1, LookAhead);
				var stuck = Math.Max(0, pace - other.V) * wait + (asking ? 0.7 : 0);
				cost += stuck * close * r.StuckCare;
				// Early on, a horse just ahead going the right speed is good cover, unless dirt in the face bothers this one.
				if (!asking && gap is > 0.5 and < 6)
					cost += r.Clear ? 0.2 + SprayAhead(r, gap) + 0.3 * CrowdAhead(r) : 1.6 * spray - 0.45;
			}

			// Alongside: the way across is shut.
			if (ahead < Body + HeelRoom && ahead > -Body - 0.35)
			{
				var across = (other.D - r.D) * direction;
				if (across > -0.2 && across < Math.Abs(lane - r.D) + Berth + Elbow(r))
					cost += lane == r.D ? 0 : 7;
				if (aside < Berth + 0.5)
					crowd++;
				// A horse on the outside shuts the door. Told to stay clear, a rider wants to be the one out there.
				if (r.Clear && aside < Berth + 0.9 && other.D > lane)
					cost += _tuning.ClearAhead * _tuning.Hemmed * (1 - 0.6 * r.P.Bold) + CrowdAhead(r);
			}
			// Do not cross in front of a horse that is coming.
			else if (ahead < 0 && aside < Berth && other.V > r.V + 0.1 && Math.Abs(lane - r.D) > 0.3)
				cost += (other.V - r.V) * 2.5 + 0.4;
		}
		if (crowd >= 2)
			cost += 0.5 - 1.1 * r.P.Bold;
		if (lane < RailGap + 1.1)
			cost += r.P.RailShy * 4 * (1 - Num.Share(lane, RailGap, RailGap + 1.1));
		if (lane < RailGap + 0.3 && crowd >= 1)
			cost += Math.Max(0, -r.P.Bold) * 0.7;
		return cost;
	}

	/// <summary>Radians of turn in the next stretch of track.</summary>
	private double TurnAhead(double s, double metres)
	{
		var until = Math.Min(s + metres, _distance);
		double sum = 0;
		foreach (var segment in Path.Segments)
		{
			if (segment.Bend == 0 || segment.End <= s || segment.Start >= until)
				continue;
			sum += (Math.Min(segment.End, until) - Math.Max(segment.Start, s)) * segment.Bend;
		}
		return sum;
	}

	/// <summary>Moves sideways toward the chosen path, only as far as there is room.</summary>
	private void MoveAcross(Runner r)
	{
		var error = r.LaneTarget - r.D;
		var most = r.V < 6 ? 0 : r.S < 200 ? 1.0 : 1.25;
		var wanted = Math.Clamp(error * 1.1, -most, most);
		r.U = Num.Toward(r.U, wanted, 1.9 * Step);
		if (Math.Abs(r.U) < 0.01 && Math.Abs(error) < 0.02)
		{
			r.U = 0;
			return;
		}
		var move = r.U * Step;
		foreach (var other in _order)
		{
			if (other == r)
				continue;
			if (other.S - r.S is >= Body + 0.04 or <= -Body - 0.2)
				continue;
			var across = other.D - r.D;
			if (across * move <= 0)
				continue; // on the other side
			var room = Math.Abs(across) - Berth;
			if (room < Math.Abs(move))
			{
				move = room > 0 ? Math.Sign(move) * room * 0.5 : 0;
				r.U = move / Step;
			}
		}
		r.D = Math.Clamp(r.D + move, RailGap, _outside);
	}

	/// <summary>
	/// The last word on solidity. Riders avoid contact on their own, so what is left is small: two horses moving into the
	/// same gap in one step, or one checking hard. Each pair is eased apart, sideways if they are abreast, lengthways if
	/// one is on the other's heels.
	/// </summary>
	private void Separate()
	{
		PushApart();
		// However tight it gets, a horse can only check and shift so fast.
		foreach (var r in _runners)
		{
			r.V = Math.Max(r.V, r.WasV - HardestCheck * Step);
			r.D = Math.Clamp(r.D, r.WasD - FastestShift * Step, r.WasD + FastestShift * Step);
		}
	}

	private void PushApart()
	{
		const double width = Berth * 0.94;
		for (var pass = 0; pass < 3; pass++)
		{
			var clean = true;
			for (var i = 0; i < _order.Length; i++)
			{
				var a = _order[i];
				for (var j = i + 1; j < _order.Length; j++)
				{
					var b = _order[j];
					var along = Math.Abs(a.S - b.S);
					if (along >= Body)
						continue;
					var across = Math.Abs(a.D - b.D);
					if (across >= width || Time < a.GateTime && Time < b.GateTime)
						continue;
					clean = false;
					var heels = Body - along;
					if (heels < 0.55 && across < width * 0.8)
					{
						var (front, rear) = a.S >= b.S ? (a, b) : (b, a);
						rear.S -= Math.Min(heels, 0.12);
						rear.V = Math.Max(rear.V - 0.4, Math.Min(rear.V, front.V));
						continue;
					}
					var push = Math.Min((width - across) * 0.5 + 0.002, 0.04);
					var (inner, outer) = a.D < b.D || a.D == b.D && a.Index < b.Index ? (a, b) : (b, a);
					if (pass == 0 && Math.Abs(inner.U - outer.U) > 0.55)
						Bump(inner, outer);
					var give = Math.Min(push, inner.D - RailGap);
					inner.D -= give;
					outer.D = Math.Min(outer.D + push + (push - give), _outside);
					if (inner.U > 0)
						inner.U = 0;
					if (outer.U < 0)
						outer.U = 0;
				}
			}
			if (clean)
				return;
		}
	}

	private void Bump(Runner a, Runner b)
	{
		foreach (var r in (ReadOnlySpan<Runner>)[a, b])
		{
			r.V *= 0.988;
			r.Bumps++;
		}
		if (a.Bumps <= 2 || b.Bumps <= 2)
			Say(RaceEventKind.Bumped, a.Index, b.Index);
	}
}
