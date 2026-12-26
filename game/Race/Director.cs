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
	/// <summary>Seconds before the start at which the picture goes from the stand to the gate.</summary>
	public const double ToTheGate = 4;

	private const double Step = 0.1;

	/// <summary>Seconds before the start from which there is something to see.</summary>
	private const double Before = 10;

	/// <summary>Where the player's own camera rides, in metres from the horse.</summary>
	private const double Behind = 8.4, Outside = 3.0;

	private readonly record struct Shot(double From, Func<double, View> Look);

	private readonly RacePath _path;
	private readonly RaceField _field;
	private readonly Racetrack _track;
	private readonly float _width;
	private readonly int _mine;
	private readonly List<Shot> _shots = [];

	// Every tenth of a second from Before: the middle of the action, how many metres of it to show, how far out it runs, how
	// far out the widest horse is, and for the player's own camera whether others run under it or before it (0 to 1).
	private readonly double[] _middle, _span, _out, _widest, _leader, _follow, _followOut, _inTheWay;

	/// <param name="mine">The runner the player's own camera follows.</param>
	public Director(RaceShow show, RaceField field, Racetrack track, int mine)
	{
		(_path, _field, _track, _width, _mine) = (show.Recording.Path, field, track, (float)show.Recording.Path.Course.Width, mine);
		var count = (int)((field.End + Before) / Step) + 1;
		(_middle, _span, _out, _widest) = (new double[count], new double[count], new double[count], new double[count]);
		(_leader, _follow, _followOut, _inTheWay) = (new double[count], new double[count], new double[count], new double[count]);
		Study();
		Plan(show);
	}

	public View Look(double time, CameraChoice choice) => choice switch
	{
		_ when time < -ToTheGate => Opening(time),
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
		var stances = new Stance[runners];
		for (var i = 0; i < _middle.Length; i++)
		{
			var time = i * Step - Before;
			double across = 0;
			for (var r = 0; r < runners; r++)
			{
				var stance = stances[r] = _field.At(time, r);
				along[r] = stance.Along;
				across += stance.Across / runners;
				_widest[i] = Math.Max(_widest[i], stance.Across);
			}
			(_follow[i], _followOut[i]) = (stances[_mine].Along, stances[_mine].Across);
			foreach (var other in stances)
			{
				// From the heels of the player's horse to somewhat behind the camera, along the line of sight.
				var gap = _follow[i] - other.Along;
				var aside = other.Across - _followOut[i] - Outside * Math.Clamp(gap / Behind, 0, 1);
				var near = Mathf.SmoothStep(1.0, 2.6, gap) * (1 - Mathf.SmoothStep(Behind + 3, Behind + 7, gap));
				_inTheWay[i] = Math.Max(_inTheWay[i], near * (1 - Mathf.SmoothStep(1.4, 3.4, Math.Abs(aside))));
			}
			var own = along[_mine];
			Array.Sort(along);
			var lead = along[^1];
			// From the leader back to the player's horse. When that one is out of reach, to the last who is not.
			var back = own;
			for (var r = 0; lead - back > 24 && r < runners; r++)
				back = along[r];
			_leader[i] = lead;
			_span[i] = Math.Clamp(Math.Max(lead - back, lead - along[Math.Max(0, runners - 3)]) + 8, 19, 32);
			_middle[i] = lead + 3.4 - _span[i] / 2;
			_out[i] = across;
		}
		Smooth(_middle, 9);
		Smooth(_span, 22);
		Smooth(_out, 18);
		Smooth(_widest, 18);
		Smooth(_leader, 6);
		Smooth(_follow, 4);
		Smooth(_followOut, 9);
		Smooth(_inTheWay, 12);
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
		var turn = home - Math.PI * (_path.Course.TurnRadius + RacePath.MeasuredOff);
		var finish = _path.Distance;
		var firstPass = finish - Units.Metres(_path.Course.Furlongs);

		_shots.Add(new Shot(double.MinValue, Gate));
		Cut(3.6, Beside);
		if (firstPass > 150)
		{
			// Past the stand for the first time, with the crowd behind them.
			Cut(When(firstPass - 120), Facing);
			Cut(When(firstPass + 40), Beside);
		}
		if (turn > 480)
		{
			// Time enough down the backstretch to see their faces.
			Cut(When(turn - 330), Facing);
			Cut(When(turn - 170), Beside);
		}
		Cut(When(turn + 45), High);
		Cut(When(home - 34), TopOfTheStretch);
		Cut(When(home + 36), Beside);
		Cut(When(finish - 24), AtTheWire);
		Cut(When(finish + 46), Facing);
	}

	/// <summary>Starts a shot, unless the one before it would be too short to take in.</summary>
	private void Cut(double from, Func<double, View> look)
	{
		if (from - _shots[^1].From > 2.6)
			_shots.Add(new Shot(from, look));
	}

	// ---- The shots ----

	/// <summary>Before anything else: along the stand from the inner rail, slowly, to see where they are today.</summary>
	private View Opening(double time)
	{
		var (half, middle) = Stand.Extent(_track);
		var on = (float)((time + Before) / (Before - ToTheGate));
		Vector3 Spot(float along, float up, float before) => new(middle + along, up, _track.StandFront - before);
		// The long stand is seen along its front, the short one more from before. The finish post stays behind the camera.
		var whole = Mathf.Clamp((66 - half) / 36, 0, 1);
		return new View(Spot(half * 0.80f - 13 * on, 2.6f + 2.0f * on, 31 + 2 * on), Spot(half * 0.16f - 10 * on, 7.2f + half * 0.030f, 0), 50 + 8 * whole);
	}

	/// <summary>On the track before the gate, a little outside: the doors open and they come past.</summary>
	private View Gate(double time)
	{
		var (first, last) = (_field.At(0, 0).Across, _field.At(0, _field.Now.Length - 1).Across);
		// All of the gate to begin with. As soon as they jump the camera turns with them.
		var lead = At(_leader, time);
		var go = Mathf.SmoothStep(-15, -8, lead);
		var eye = Place(2.5, last + 8, 2.3);
		var target = Place(Mathf.Lerp(-14, lead - 0.5, go), Mathf.Lerp((first + last) / 2, At(_out, time), go), 1.6);
		return new View(eye, target, Mathf.Lerp(Wide(eye, Place(-14, (first + last) / 2, 1.6), (last - first) * 0.8 + 8.5), 42, (float)go));
	}

	/// <summary>Level with the middle of the action, a little above the riders. The horses run low in the picture, with the country over them.</summary>
	private View Beside(double time)
	{
		var (s, target) = (At(_middle, time), Middle(time, 3.1));
		// Along the stand it rises, to look over the heads of the people at the rail.
		var toTheWire = _path.Distance - s;
		if (toTheWire > Units.Metres(_path.Course.Furlongs) - 200)
			toTheWire -= Units.Metres(_path.Course.Furlongs);
		var over = Mathf.SmoothStep(170, 105, toTheWire) * (1 - Mathf.SmoothStep(-46, -100, toTheWire));
		var eye = Place(s + 1.5, _width + 13, 3.7 + 1.7 * over);
		return new View(eye, target, Wide(eye, target, At(_span, time)));
	}

	/// <summary>On the track in front of the leaders, giving way before them: their faces, and what they come from.</summary>
	private View Facing(double time)
	{
		var lead = At(_leader, time);
		var eye = Place(lead + 18, At(_widest, time) + 5, 2.4);
		return new View(eye, Place(lead - 5, At(_out, time) + 0.8, 2.0), 27);
	}

	/// <summary>From a tower outside the turn: the field strung out along the bend, and the country beyond.</summary>
	private View High(double time)
	{
		var target = Place(At(_middle, time) + 1, At(_out, time), 3.3);
		var eye = Place(At(_middle, time) + 13, _width + 23, 7);
		return new View(eye, target, Wide(eye, target, At(_span, time) * 1.12));
	}

	/// <summary>Low by the rail where the turn ends: they swing out of the bend toward you, and the lens opens as they come.</summary>
	private View TopOfTheStretch(double time)
	{
		var eye = Place(_path.StretchStart + 34, Math.Max(_width - 0.8, At(_widest, time) + 5), 1.35);
		var target = Place(At(_middle, time) + 3, At(_out, time), 1.75);
		var far = eye.DistanceTo(target);
		return new View(eye, target, Mathf.RadToDeg(2 * Mathf.Atan((4.4f + 0.02f * far) / far)));
	}

	/// <summary>High on the finish line, over the heads of the crowd.</summary>
	private View AtTheWire(double time)
	{
		var eye = Place(_path.Distance + 0.3, _width + 11, 5.8);
		// Let them run into the picture, hold the wire while they come to it, then turn after them.
		var past = At(_middle, time) - _path.Distance;
		var s = _path.Distance + Math.Clamp(past, -16, 0) * 0.72 + Math.Max(0, past - 3) * 0.85;
		return new View(eye, Place(s, At(_out, time) * 0.5 + 2, 2.7), 25);
	}

	/// <summary>Behind the player's horse and a little outside. While others run there it rises, to look over them.</summary>
	private View MyHorse(double time)
	{
		var (s, d, over) = (At(_follow, time), At(_followOut, time), At(_inTheWay, time));
		// Behind them stands the gate until they are well away from it.
		return s < 0 ? Gate(time) : new View(Place(s - Behind, d + Outside, 3.1 + 2.4 * over), Place(s + 7 - 3.5 * over, d - 0.4, 1.5), 52);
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
