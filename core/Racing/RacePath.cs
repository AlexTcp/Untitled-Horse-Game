using System;
using System.Collections.Generic;

namespace HorseGame.Core.Racing;

public enum Surface { Dirt, Turf, Synthetic }

/// <summary>One course of a racetrack: an oval of two straights and two half-circle turns, run counter-clockwise.</summary>
public sealed class Course
{
	public Surface Surface { get; set; }

	/// <summary>Length of one lap in furlongs, measured where a horse on the rail runs.</summary>
	public double Furlongs { get; set; }

	/// <summary>Radius of the inside rail on the turns, in metres.</summary>
	public double TurnRadius { get; set; }

	/// <summary>From the end of the far turn to the finish line, in metres.</summary>
	public double Stretch { get; set; }

	public double Width { get; set; } = 22;

	/// <summary>Length of each straight.</summary>
	public double Straight => (Units.Metres(Furlongs) - 2 * Math.PI * (TurnRadius + RacePath.MeasuredOff)) / 2;
}

/// <summary>
/// The way a race runs round its course: straights and turns from the gate to the finish line and past it.
/// Positions are (s, d): s metres run along the measured line, d metres out from the inside rail.
/// The curvature is all the simulation needs; <see cref="Place"/> turns (s, d) into the world for drawing.
/// World axes: +X along the home stretch in running order, +Z from the infield toward the grandstand, centre of the oval at 0.
/// </summary>
public sealed class RacePath
{
	/// <summary>Races are measured this far out from the rail.</summary>
	public const double MeasuredOff = 0.9;

	/// <summary>A gate may stand in a chute at most this far behind the bend. Any longer and the race starts on the turn.</summary>
	private const double LongestChute = 330;

	/// <summary>The gate stands this far behind the point where the distance and the clock start, as in real racing.</summary>
	public const double RunUp = 14;

	/// <summary>Track kept after the finish line, for galloping out.</summary>
	public const double GallopOut = 700;

	public readonly struct Segment(double start, double length, double bend, double x, double z, double heading)
	{
		public readonly double Start = start;
		public readonly double Length = length;

		/// <summary>One over the measured radius on a turn, 0 on a straight.</summary>
		public readonly double Bend = bend;

		/// <summary>World point of the inside rail where the segment starts, and the direction of travel there (radians, 0 = +X, toward -Z).</summary>
		public readonly double X = x, Z = z, Heading = heading;

		public double End => Start + Length;
	}

	public Course Course { get; }
	public double Furlongs { get; }
	public double Distance { get; }

	/// <summary>Where the last straight begins.</summary>
	public double StretchStart => Distance - Course.Stretch;

	/// <summary>Length of the chute the gate stands in, 0 when it stands on the oval.</summary>
	public double Chute { get; private set; }

	public IReadOnlyList<Segment> Segments => _segments;
	private readonly List<Segment> _segments = [];

	public RacePath(Course course, double furlongs)
	{
		Course = course;
		Furlongs = furlongs;
		Distance = Units.Metres(furlongs);
		Build();
	}

	private void Build()
	{
		var radius = Course.TurnRadius + MeasuredOff;
		var turn = Math.PI * radius;
		var straight = Course.Straight;

		// Walk back from the finish line until the distance is used up.
		var pieces = new List<(double Length, bool Turn, bool HomeSide)>();
		var left = Distance;
		var isTurn = false;
		var home = true;
		var available = Course.Stretch;
		while (true)
		{
			if (left <= available + 1e-6)
			{
				if (isTurn && left <= LongestChute && pieces.Count > 0)
				{
					// The gate goes in a chute: the straight that follows is extended backwards.
					var next = pieces[^1];
					pieces[^1] = (next.Length + left, next.Turn, next.HomeSide);
					Chute = left;
				}
				else
					pieces.Add((left, isTurn, home));
				break;
			}
			pieces.Add((available, isTurn, home));
			left -= available;
			// Before the home straight comes the far turn, before that the backstretch, then the clubhouse turn.
			if (!isTurn)
			{
				isTurn = true;
				available = turn;
			}
			else
			{
				isTurn = false;
				home = !home;
				available = straight;
			}
		}
		pieces.Reverse();

		// Straights lie on z = +R (home, running +X) and z = -R (back, running -X). Turn centres are at x = +-straight / 2.
		double s = 0;
		for (var i = 0; i < pieces.Count; i++)
		{
			var (length, turning, homeSide) = pieces[i];
			Add(s, length, turning, homeSide, i, pieces, straight, turn);
			s += length;
		}

		// Past the wire: the rest of the home straight, the clubhouse turn, and some backstretch.
		var after = straight - Course.Stretch;
		var railX = -straight / 2 + Course.Stretch;
		_segments.Add(new Segment(s, after, 0, railX, Course.TurnRadius, 0));
		s += after;
		_segments.Add(new Segment(s, turn, 1 / radius, straight / 2, Course.TurnRadius, 0));
		s += turn;
		_segments.Add(new Segment(s, straight, 0, straight / 2, -Course.TurnRadius, Math.PI));
	}

	private void Add(double s, double length, bool turning, bool homeSide, int index, List<(double Length, bool Turn, bool HomeSide)> pieces, double straight, double turn)
	{
		var r = Course.TurnRadius;
		if (!turning)
		{
			// Where a straight ends is fixed: the wire for the last one, the bend for the others.
			var last = index == pieces.Count - 1;
			var endX = homeSide ? (last ? -straight / 2 + Course.Stretch : straight / 2) : -straight / 2;
			_segments.Add(homeSide
				? new Segment(s, length, 0, endX - length, r, 0)
				: new Segment(s, length, 0, endX + length, -r, Math.PI));
			return;
		}
		// A turn belongs to the straight that follows it: before the home straight it is the far turn (x < 0).
		var beforeHome = homeSide;
		var skipped = (turn - length) / turn * Math.PI;
		var (centre, from) = beforeHome ? (-straight / 2, Math.PI) : (straight / 2, 0.0);
		var heading = from + skipped;
		// On a turn the rail point is a quarter turn to the right of travel, seen from the centre.
		var x = centre + r * Math.Sin(heading);
		var z = r * Math.Cos(heading);
		_segments.Add(new Segment(s, length, 1 / (r + MeasuredOff), x, z, heading));
	}

	/// <summary>The segment holding s, found from the one used last time so that steady progress is cheap.</summary>
	public int SegmentAt(double s, int hint = 0)
	{
		var i = Math.Clamp(hint, 0, _segments.Count - 1);
		while (i < _segments.Count - 1 && s >= _segments[i].End)
			i++;
		while (i > 0 && s < _segments[i].Start)
			i--;
		return i;
	}

	/// <summary>World position and heading of a point on the track. Heading 0 looks along +X and grows toward -Z.</summary>
	public (double X, double Z, double Heading) Place(double s, double d)
	{
		var segment = _segments[SegmentAt(s)];
		var along = s - segment.Start;
		if (segment.Bend == 0)
		{
			var (cos, sin) = (Math.Cos(segment.Heading), Math.Sin(segment.Heading));
			// Outward is to the right of travel.
			return (segment.X + cos * along + sin * d, segment.Z - sin * along + cos * d, segment.Heading);
		}
		var heading = segment.Heading + along * segment.Bend;
		var centreX = segment.X - Course.TurnRadius * Math.Sin(segment.Heading);
		var centreZ = segment.Z - Course.TurnRadius * Math.Cos(segment.Heading);
		var radius = Course.TurnRadius + d;
		return (centreX + radius * Math.Sin(heading), centreZ + radius * Math.Cos(heading), heading);
	}
}
