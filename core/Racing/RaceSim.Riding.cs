using System;

namespace HorseGame.Core.Racing;

/// <summary>What the jockeys do: how fast to go, when to ask, and how the horse takes it.</summary>
public sealed partial class RaceSim
{
	/// <summary>Metres of the first rush for position.</summary>
	private const double Rush = 280;

	/// <summary>Turns the trainer's instructions, the horse's habits and the rider's skill into a plan.</summary>
	private void PlanRide(Runner r)
	{
		var p = r.P;
		var tactics = r.Entrant.Tactics;
		var asked = tactics.Position switch
		{
			PositionCall.Lead => 0.0,
			PositionCall.Stalk => 0.30,
			PositionCall.Settle => 0.60,
			PositionCall.DropIn => 1.0,
			_ => p.Early,
		};
		// Instructions work as far as the rider can deliver them and the horse will take them.
		r.Compliance = Num.Clamp01(0.38 + 0.30 * r.Rider.Hands + 0.28 * p.Sense + 0.12 * r.Entrant.Partnership - 0.18 * p.Keen);
		r.Plan = Num.Lerp(p.Early, asked, r.Compliance);

		// Drawn wide with the first turn close, a rider goes at once or takes back at once. Staying out there loses either way.
		var wide = Num.Share(r.D, 4.5, 11) * (1 - Num.Share(FirstTurn(), 100, 420));
		if (tactics.Position == PositionCall.JockeysCall)
			r.Plan = Num.Clamp01(r.Plan + (r.Plan < 0.22 ? -0.15 : _tuning.WideTakeBack) * wide);

		// Wanting the lead: natural front-runners do, and so does anyone sent for it.
		var willing = 1 - Num.Share(r.Plan, 0.05, 0.32);
		r.Commit = Num.Clamp01(willing * (tactics.Position == PositionCall.Lead ? 1.0 : 0.75) + 0.35 * p.NeedsLead);

		var field = Num.Remap(_order?.Length ?? Setup.Entrants.Count, 5, 12, 0.75, 1.15);
		r.GapWanted = _tuning.BackGap * r.Plan * Math.Sqrt(r.Plan) * field;

		r.MoveAt = tactics.Move switch
		{
			MoveCall.Early => _tuning.MoveEarly,
			MoveCall.OnTheTurn => _tuning.MoveOnTurn,
			MoveCall.Wait => _tuning.MoveWait,
			// Left alone, a good rider finds out something about the horse on the way.
			_ => _tuning.MoveAt - _tuning.MoveLater * r.Plan + _tuning.MoveFeel * r.Rider.Tactics * (p.RunLength - _tuning.MoveAt),
		};
		r.MoveAt = Math.Min(r.MoveAt, _distance * 0.62) + _rng.Normal(0, _tuning.MissTheMove - _tuning.MissSkill * r.Rider.Tactics);

		r.Clear = tactics.Path == PathCall.StayClear;
		(r.GroundCare, r.StuckCare, r.DeepCare) = tactics.Path switch
		{
			PathCall.SaveGround => (_tuning.SaveCare, _tuning.SaveStuck, _tuning.SaveDeep),
			PathCall.StayClear => (_tuning.ClearCare, _tuning.ClearStuck, 1.0),
			_ => (_tuning.Care + _tuning.CareSkill * r.Rider.Tactics, 1.0, 1.0),
		};

		// Asking a horse to run against its nature costs something either way.
		var restrained = Math.Max(0, Num.Lerp(p.Early, asked, r.Compliance) - p.Early);
		var hustled = Math.Max(0, p.Early - r.Plan);
		r.PullBase = Num.Clamp01((p.Keen + 0.55 * restrained) * (_tuning.Pull - _tuning.PullHands * r.Rider.Hands) * (1.2 - 0.45 * p.Sense));
		r.Waste = 0;
		r.PaceTax = 0.014 * hustled * (1.2 - 0.5 * r.Rider.Hands);
		NewJudgement(r);
	}

	/// <summary>Metres from the start to the first turn.</summary>
	private double FirstTurn()
	{
		foreach (var segment in Path.Segments)
			if (segment.Bend > 0)
				return segment.Start;
		return _distance;
	}

	/// <summary>Nobody has a perfect clock in their head. Better riders are closer.</summary>
	private void NewJudgement(Runner r)
	{
		r.Judgement = _rng.Normal(1, 0.015 + 0.085 * (1 - r.Rider.Tactics), 0.75, 1.25);
		r.NextJudgement = Time + 9 + 4 * _rng.Next();
	}

	private void Ride(Runner r)
	{
		if (Time >= r.NextJudgement)
			NewJudgement(r);
		var left = _distance - r.S;
		var cruise = CruiseNow(r);
		// The effort the rider thinks will just last to the wire. A good rider allows for how the horse will tire.
		var s = Math.Max(0, r.S);
		var ahead = r.P.Cruise * (1 - r.P.Fade * (_distance * _distance + _distance * s + s * s) / 3);
		var expected = Num.Lerp(cruise, ahead, 0.45 + 0.55 * r.Rider.Tactics);
		var debt = 1 + _tuning.Debt * (1 - 0.45 * r.Reserve / r.P.Reserve);
		r.Even = cruise * Physiology.EvenEffort(r.Reserve * r.Judgement, expected, r.P.Cost * debt * (r.SaidAsked ? Running(r, left) : 1), left);
		var leader = Leader();
		var asking = left <= r.MoveAt;

		double want;
		if (asking)
			want = Drive(r, left);
		else if (r.S < Rush)
			want = r.Even * (1 + RushPace(r, leader));
		else if (leader == r)
			want = LeadPace(r);
		else
			want = TrackPace(r, leader, left);

		if (!asking)
			TuckIn(r, leader, ref want);
		Settle(r, ref want, asking, leader == r);
		r.Want = want;
		ChooseLane(r, left);
		ChangeLead(r, left);
	}

	private Runner Leader()
	{
		Runner leader = null;
		foreach (var r in _runners)
			if (!r.Home && (leader == null || r.S > leader.S))
				leader = r;
		return leader;
	}

	/// <summary>Out of the gate: front-runners hustle, closers take back.</summary>
	private double RushPace(Runner r, Runner leader)
	{
		var rush = Num.Lerp(_tuning.RushFront, _tuning.RushBack, Num.Share(r.Plan, 0, 0.8));
		if (r.Commit < 0.35 && r.S > 60)
		{
			// Already closer than planned: take a hold and let the speed go on.
			var error = leader.S - r.S - r.GapWanted;
			if (error < 0 && SpeedOutside(r))
				rush = Math.Max(-0.045, rush + 0.006 * error);
		}
		if (r.Commit > 0.4)
		{
			// Clear already? Then there is no need to spend more. Beaten for it? Then press on while it is still worth it.
			if (leader == r && SecondBehind(r) > 4)
				rush = 0.015;
			else if (leader != r)
				rush += _tuning.RushBeaten * r.Commit;
		}
		return rush;
	}

	/// <summary>In front: slow it down when left alone, and answer when challenged.</summary>
	private double LeadPace(Runner r)
	{
		var pressure = Pressure(r);
		var breather = _tuning.LeadAlone - _tuning.LeadAloneSkill * r.Rider.Tactics;
		if (r.Commit < 0.35)
			return r.Even * (1 + (SpeedOutside(r) ? -0.040 : breather)); // never meant to be in front: let someone else do the work
		var answer = _tuning.LeadPressed + _tuning.LeadPressedCommit * r.Commit;
		return r.Even * (1 + breather + (answer - breather) * pressure);
	}

	/// <summary>Behind: keep the place the plan asks for, without spending more than it is worth.</summary>
	private double TrackPace(Runner r, Runner leader, double left)
	{
		var gap = leader.S - r.S;
		var leadSpeed = leader.Rate * Stretching(r);
		if (r.Commit > 0.5 && gap < 9 && left > _distance * 0.42)
		{
			// Two horses want the same lead. Good riders stop fighting for it sooner.
			r.Commit -= _tuning.GiveUp * (0.25 + r.Rider.Tactics);
			var most = r.Even * (1 + _tuning.Contest + _tuning.ContestCommit * r.Commit);
			return Math.Min(most, leadSpeed + 0.55);
		}
		var error = gap - r.GapWanted;
		if (error > 0)
			r.GapWanted += error * _tuning.Accept; // no sense in chasing a place that is lost: settle where it is
		if (leadSpeed < r.Even * 0.99)
			r.GapWanted = Math.Max(-2.5, r.GapWanted - _tuning.Creep * r.Rider.Tactics); // they are walking up front: a good rider creeps closer, and past
		var follow = leadSpeed + 0.11 * error;
		var dearest = _tuning.ChaseMost + _tuning.ChaseMostPoorRider * (1 - r.Rider.Tactics);
		return Math.Clamp(follow, r.Even * (1 - _tuning.RestrainMost), r.Even * (1 + dearest));
	}

	/// <summary>
	/// Caught wide with a turn coming and horses inside, a rider takes back a length or two and drops in behind them,
	/// when that saves more ground than the place is worth.
	/// </summary>
	private void TuckIn(Runner r, Runner leader, ref double want)
	{
		r.Tucking = false;
		if (r.S < 0 || r.D < RailGap + 1.4 || r.Commit > 0.5 && r.S < Rush || r.Entrant.HoldPath != null)
			return;
		var turning = TurnAhead(r.S, _tuning.TuckAhead);
		if (turning < 0.1)
			return;
		var care = r.GroundCare + (r.Clear ? 0 : _tuning.TuckCare);
		var spare = r.GapWanted - (leader.S - r.S); // room to drop back without losing the planned place
		double back = 0, best = 0.6, drop = 0;
		Runner inTheWay = null, last = null;
		for (var lane = r.D - Berth; lane > RailGap - Berth * 0.5; lane -= Berth)
		{
			// How far back is the way across to this path clear?
			for (var clear = false; !clear;)
			{
				clear = true;
				foreach (var other in _runners)
				{
					if (other == r || other.D >= r.D || other.D <= lane - Berth || other.S - r.S + back is >= Body + HeelRoom or <= -Body - 0.4)
						continue;
					back = r.S - other.S + Body + HeelRoom + 0.02;
					inTheWay = other;
					clear = false;
				}
			}
			if (back > 14)
				break;
			var saved = turning * (r.D - lane) * care - (DeepGoing(lane) - DeepGoing(r.D)) * r.DeepCare - 0.10 * back - 0.16 * Math.Max(0, back - Math.Max(0, spare))
				- (r.Clear ? SprayAhead(r, 1.5) + CrowdAhead(r) : 0);
			if (saved <= best)
				continue;
			(best, drop, last) = (saved, back, inTheWay);
		}
		if (drop <= 0.05 || last == null)
			return;
		r.Tucking = true;
		want = Math.Min(want, Math.Max(last.V - Math.Clamp(0.2 + 0.12 * drop, 0.3, _tuning.TuckEase), r.Even * (1 - _tuning.TuckMost)));
	}

	/// <summary>The run for home: build from the move, then everything that will last to the wire.</summary>
	private double Drive(Runner r, double left)
	{
		if (!r.SaidAsked)
		{
			r.SaidAsked = true;
			Say(RaceEventKind.Asked, r.Index);
		}
		var building = Num.Share(r.MoveAt - left, 0, 110);
		var want = r.Even * (1 + _tuning.MoveOver * building + 0.006 * r.Rider.Drive);

		// Company: some horses find more when challenged, some give way, some stop trying once in front.
		var (ahead, beside) = Company(r);
		if (beside)
			want *= 1 + 0.005 * r.P.Fight;
		else if (!ahead)
		{
			want *= 1 - 0.011 * r.P.Idle * (1.1 - 0.7 * r.Rider.Drive);
			if (left < 330)
				want *= 1 - 0.014 * r.P.Hangs * (1.1 - 0.5 * r.Rider.Drive);
		}
		return want;
	}

	/// <summary>What running costs over the next metres while the horse is on its one run, and once that is over.</summary>
	private double Running(Runner r, double metres)
	{
		var part = Num.Clamp01((r.P.RunLength - r.Run) / metres);
		return 1 - r.P.RunWorth / r.P.RunLength * part + _tuning.Flat * (1 - part);
	}

	/// <summary>A keen horse held back fights: it goes faster than asked and wastes energy doing it.</summary>
	private void Settle(Runner r, ref double want, bool asking, bool leading)
	{
		// A horse that must lead sulks when it cannot.
		var sulking = !leading && r.S > Rush ? _tuning.Sulk * r.P.NeedsLead : 0;
		if (asking || r.S < 60)
		{
			r.Waste = r.PaceTax * (r.S < Rush ? 1 : 0.4) + sulking;
			return;
		}
		var natural = r.Even * 1.030;
		var held = Num.Share(natural - want, 0, r.Even * 0.05);
		// It gets easier as the race goes on, with cover, or once in front.
		var fading = 1 - Num.Share(r.S, _distance * 0.30, _distance * 0.62);
		var pull = r.PullBase * held * fading * (r.CoverGap < 5 ? 0.6 : 1) * (leading ? 0.45 : 1) * (r.Tucking ? 0.35 : 1);
		if (want < natural)
			want += (natural - want) * 0.38 * pull;
		r.Waste = 0.034 * pull + r.PaceTax + sulking;
		if (r.Waste > 0.014 && !r.SaidPulling)
		{
			r.SaidPulling = true;
			Say(RaceEventKind.Pulling, r.Index);
		}
	}

	/// <summary>Is a horse that wants to be further forward than this one close behind it?</summary>
	private bool SpeedOutside(Runner r)
	{
		foreach (var other in _runners)
			if (other != r && !other.Home && other.Plan < r.Plan - 0.08 && other.S > r.S - 14)
				return true;
		return false;
	}

	/// <summary>
	/// How hard the leader is being pushed: 1 for one rival at the girth, more when several take turns. A rival that wants
	/// the lead is felt from lengths away. A stalker sitting still behind is no threat until it is at the girth.
	/// </summary>
	private double Pressure(Runner r)
	{
		double most = 0, all = 0;
		foreach (var other in _runners)
		{
			if (other == r || other.Home || other.S > r.S)
				continue;
			var margin = r.S - other.S;
			var push = other.Commit > 0.45 ? 1 - Num.Share(margin, 1.0, 6.5) : 0.6 * (1 - Num.Share(margin, 0.4, 2.2));
			most = Math.Max(most, push);
			all += push;
		}
		return Math.Min(2, most + _tuning.PressedByMore * (all - most));
	}

	/// <summary>Metres back to the next horse, whatever its path.</summary>
	private double SecondBehind(Runner r)
	{
		var margin = 99.0;
		foreach (var other in _runners)
			if (other != r && !other.Home && other.S <= r.S)
				margin = Math.Min(margin, r.S - other.S);
		return margin;
	}

	/// <summary>Is anyone in front, and is anyone close alongside?</summary>
	private (bool Ahead, bool Beside) Company(Runner r)
	{
		bool ahead = false, beside = false;
		foreach (var other in _runners)
		{
			if (other == r)
				continue;
			var gap = other.S - r.S;
			if (gap > 0.6)
				ahead = true;
			if (Math.Abs(gap) < Body && Math.Abs(other.D - r.D) < 3)
				beside = true;
		}
		return (ahead, beside);
	}

	/// <summary>Left lead round the turns, right lead on the straights. A sensible horse changes promptly.</summary>
	private void ChangeLead(Runner r, double left)
	{
		var wantsRight = r.Bend == 0;
		if (wantsRight == r.RightLead)
		{
			r.ChangeLeadAt = 0;
			return;
		}
		if (r.ChangeLeadAt == 0)
			r.ChangeLeadAt = Time + 0.3 + 2.2 * (1 - r.P.Sense) * _rng.Next();
		else if (Time >= r.ChangeLeadAt)
		{
			r.RightLead = wantsRight;
			r.ChangeLeadAt = 0;
		}
	}
}
