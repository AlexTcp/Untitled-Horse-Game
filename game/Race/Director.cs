using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Race.Scenery;

namespace HorseGame.Race;

public enum CameraChoice { Broadcast, MyHorse, Overhead }

/// <summary>Where the camera stands, what it looks at and how wide it sees (degrees from bottom to top).</summary>
public readonly record struct View(Vector3 Eye, Vector3 Target, float Fov);

/// <summary>
/// Decides what is seen. The race is known before it is shown, so the shots are planned like those of a film: when each
/// begins, and a smooth path for the camera that already knows where the horses are going. Every view follows from the
/// time alone. The cameras stay outside the track, so the horses always run from left to right.
/// </summary>
public sealed class Director
{
	private const double Step = 0.1;

	/// <summary>Seconds before the start from which there is something to see.</summary>
	private const double Before = 10;

	private readonly record struct Shot(double From, Func<double, View> Look);

	private readonly RacePath _path;
	private readonly RaceField _field;
	private readonly float _width;
	private readonly int _mine;
	private readonly List<Shot> _shots = [];

	// Every tenth of a second from Before: the middle of the action, how many metres of it to show, and how far out it runs.
	private readonly double[] _middle, _span, _out, _leader, _follow, _followOut;

	/// <param name="mine">The runner the player's own camera follows.</param>
	public Director(RaceShow show, RaceField field, int mine)
	{
		(_path, _field, _width, _mine) = (show.Recording.Path, field, (float)show.Recording.Path.Course.Width, mine);
		var count = (int)((field.End + Before) / Step) + 1;
		(_middle, _span, _out, _leader, _follow, _followOut) = (new double[count], new double[count], new double[count], new double[count], new double[count], new double[count]);
		Study();
		Plan(show);
	}

	public View Look(double time, CameraChoice choice) => choice switch
	{
		CameraChoice.MyHorse => MyHorse(time),
		CameraChoice.Overhead => Overhead(time),
		_ => ShotAt(time).Look(time),
	};

	private Shot ShotAt(double time)
	{
		var now = _shots[0];
		foreach (var shot in _shots)
			if (shot.From <= time)
				now = shot;
		return now;
	}

	// ---- What there is to see ----

	private void Study()
	{
		var runners = _field.Now.Length;
		var along = new double[runners];
		for (var i = 0; i < _middle.Length; i++)
		{
			var time = i * Step - Before;
			double across = 0;
			for (var r = 0; r < runners; r++)
			{
				var stance = _field.At(time, r);
				along[r] = stance.Along;
				across += stance.Across / runners;
				if (r == _mine)
					(_follow[i], _followOut[i]) = (stance.Along, stance.Across);
			}
			var own = along[_mine];
			Array.Sort(along);
			var lead = along[^1];
			// From the leader back to the player's horse, or to the fifth when that one is nearer the front or out of reach.
			var fifth = along[Math.Max(0, runners - 5)];
			var back = own < fifth && lead - own < 40 ? own : fifth;
			_leader[i] = lead;
			_span[i] = Math.Clamp(lead - back + 9, 22, 42);
			_middle[i] = lead + 3.4 - _span[i] / 2;
			_out[i] = across;
		}
		Smooth(_middle, 9);
		Smooth(_span, 22);
		Smooth(_out, 18);
		Smooth(_leader, 6);
		Smooth(_follow, 4);
		Smooth(_followOut, 9);
	}

	/// <summary>Twice the mean over some frames to either side.</summary>
	private static void Smooth(double[] values, int reach)
	{
		for (var round = 0; round < 2; round++)
		{
			var old = (double[])values.Clone();
			for (var i = 0; i < values.Length; i++)
			{
				double sum = 0;
				for (var k = -reach; k <= reach; k++)
				{
					// Past the ends the values go on as they did, so that a moving target is not pulled back.
					var at = i + k;
					sum += at < 0 ? 2 * old[0] - old[Math.Min(-at, old.Length - 1)] : at >= old.Length ? 2 * old[^1] - old[Math.Max(0, 2 * old.Length - 2 - at)] : old[at];
				}
				values[i] = sum / (2 * reach + 1);
			}
		}
	}

	private static double At(double[] values, double time)
	{
		var exact = Math.Max(0, (time + Before) / Step);
		var i = Math.Min((int)exact, values.Length - 2);
		var t = exact - i;
		if (t > 1) // the horses walk on after the last frame
			return values[^1] + (values[^1] - values[^2]) * (t - 1);
		var (p0, p1, p2, p3) = (values[Math.Max(0, i - 1)], values[i], values[i + 1], values[Math.Min(values.Length - 1, i + 2)]);
		return p1 + 0.5 * t * (p2 - p0 + t * (2 * p0 - 5 * p1 + 4 * p2 - p3 + t * (3 * (p1 - p2) + p3 - p0)));
	}

	/// <summary>When the leader comes to a point of the course.</summary>
	private double When(double s)
	{
		for (var i = 1; i < _leader.Length; i++)
			if (_leader[i] >= s)
				return i * Step - Before;
		return _field.End;
	}

	/// <summary>A place over the track. The line is taken over some metres, so that a camera moving along it never jerks.</summary>
	private Vector3 Place(double s, double d, double height)
	{
		double x = 0, z = 0;
		for (var k = -2; k <= 2; k++)
		{
			var (px, pz, _) = _path.Place(s + k * 7, d);
			x += px / 5;
			z += pz / 5;
		}
		return new Vector3((float)x, (float)height, (float)z);
	}

	private Vector3 Middle(double time, double height = 1.3) => Place(At(_middle, time), At(_out, time), height);

	// ---- The plan ----

	private void Plan(RaceShow show)
	{
		var home = _path.StretchStart;
		var turnStart = home - Math.PI * (_path.Course.TurnRadius + RacePath.MeasuredOff);
		var finish = _path.Distance;

		_shots.Add(new Shot(double.MinValue, Gate));
		Cut(4.2, time => Beside(time, 15, 3.6));
		if (turnStart > 500)
		{
			// Time enough down the backstretch to see them from the front as well.
			Cut(When(turnStart - 330), time => Ahead(time));
			Cut(When(turnStart - 130), time => Beside(time, 17, 4.4));
		}
		Cut(When(turnStart + 45), time => High(time));
		Cut(When(home - 62), TopOfTheStretch);
		Cut(When(home + 34), time => Beside(time, 12, 3.4));
		Cut(When(finish - 26), AtTheWire);
		Cut(When(finish + 52), GallopOut);
	}

	/// <summary>Starts a shot, unless the one before it would be too short to take in.</summary>
	private void Cut(double from, Func<double, View> look)
	{
		if (from - _shots[^1].From > 2.6)
			_shots.Add(new Shot(from, look));
	}

	// ---- The shots ----

	/// <summary>In front of the gate and a little outside, low: the doors open and they come at you.</summary>
	private View Gate(double time)
	{
		var pass = Math.Max(0, At(_middle, time) + 14);
		var eye = Place(11.5, _width + 1.2, 1.9);
		var target = Place(-13 + pass * 0.94, Mathf.Lerp(6.2, At(_out, time), Math.Clamp(pass / 30, 0, 1)), 1.55);
		return new View(eye, target, (float)Mathf.Lerp(36, 40, Math.Clamp(pass / 25, 0, 1)));
	}

	/// <summary>Level with the middle of the action, a little above the riders.</summary>
	private View Beside(double time, double off, double height)
	{
		var target = Middle(time, 1.9);
		var eye = Place(At(_middle, time) + 1.5, _width + off, height);
		return new View(eye, target, Wide(eye, target, At(_span, time)));
	}

	/// <summary>In front of the leaders, looking back at their faces.</summary>
	private View Ahead(double time)
	{
		var target = Place(At(_middle, time) + 2, At(_out, time), 1.7);
		var eye = Place(At(_middle, time) + 25, _width + 3.5, 2.7);
		return new View(eye, target, 34);
	}

	/// <summary>From a tower outside the turn: the whole field strung out along the bend.</summary>
	private View High(double time)
	{
		var target = Place(At(_middle, time) - 1, At(_out, time), 1.0);
		var eye = Place(At(_middle, time) + 15, _width + 24, 11.5);
		return new View(eye, target, Wide(eye, target, At(_span, time) * 1.12));
	}

	/// <summary>Low by the rail where the turn ends: they swing out of the bend toward you.</summary>
	private View TopOfTheStretch(double time)
	{
		var eye = Place(_path.StretchStart + 38, _width + 1.3, 1.45);
		return new View(eye, Place(At(_middle, time) + 4, At(_out, time), 1.75), 30);
	}

	/// <summary>On the finish line.</summary>
	private View AtTheWire(double time)
	{
		var eye = Place(_path.Distance + 0.4, _width + 12, 4.2);
		// Let them run into the picture, then hold the wire until most are over it.
		var middle = At(_middle, time);
		var s = _path.Distance + Math.Clamp(middle - _path.Distance, -16, 0) * 0.72 + Math.Max(0, middle - _path.Distance - 9) * 0.5;
		return new View(eye, Place(s, At(_out, time) * 0.5 + 2, 1.9), 34);
	}

	/// <summary>With the winner as the riders stand up.</summary>
	private View GallopOut(double time)
	{
		var eye = Place(At(_middle, time) + 13, _width + 7, 3.4);
		return new View(eye, Middle(time, 1.6), 32);
	}

	private View MyHorse(double time)
	{
		var (s, d) = (At(_follow, time), At(_followOut, time));
		// Behind the gate it has to look over the frame.
		var above = 1.6 * Math.Clamp((8 - s) / 16, 0, 1);
		var eye = Place(s - 8.4, d + 3.0, 3.1 + above);
		return new View(eye, Place(s + 7, d - 0.4, 1.5), 52);
	}

	private View Overhead(double time)
	{
		var target = Place(At(_middle, time), At(_out, time), 0);
		var eye = Place(At(_middle, time), _width + 11, 30);
		return new View(eye, target, Wide(eye, target, At(_span, time) * 1.35));
	}

	/// <summary>The angle that shows so many metres of track from side to side on a wide screen.</summary>
	private static float Wide(Vector3 eye, Vector3 target, double metres) =>
		Mathf.RadToDeg(2 * Mathf.Atan((float)metres / 2 * 9 / 16 / eye.DistanceTo(target)));
}
