using System;
using System.Collections.Generic;
using Godot;
using HorseGame.App;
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
	private readonly (double S, Vector3 Eye)? _grooms;
	private readonly List<Shot> _shots = [];

	// Every tenth of a second from Before: the middle of the action, how many metres of it to show, how far out it runs, how
	// far out the widest horse is, and for the player's own camera whether others run under it or before it (0 to 1).
	private readonly double[] _middle, _span, _out, _widest, _leader, _follow, _followOut, _inTheWay;

	/// <summary>The way of every runner, evened out.</summary>
	private readonly double[][] _runs;

	/// <param name="mine">The runner the player's own camera follows.</param>
	/// <param name="grooms">A place behind people who watch from the rail of the backstretch, if there is one.</param>
	public Director(RaceShow show, RaceField field, Racetrack track, int mine, Vector3? grooms)
	{
		(_path, _field, _track, _width, _mine) = (show.Recording.Path, field, track, (float)show.Recording.Path.Course.Width, mine);
		var count = (int)((field.End + Before) / Step) + 1;
		(_middle, _span, _out, _widest) = (new double[count], new double[count], new double[count], new double[count]);
		(_leader, _follow, _followOut, _inTheWay) = (new double[count], new double[count], new double[count], new double[count]);
		_runs = new double[field.Now.Length][];
		for (var r = 0; r < _runs.Length; r++)
			_runs[r] = new double[count];
		Study();
		if (grooms is { } eye)
			_grooms = (Nearest(eye), eye);
		Plan();
	}

	public View Look(double time, CameraChoice choice) => choice switch
	{
		_ when _field.Parade?.On(time) == true => Passing(time),
		_ when time < -ToTheGate => Opening(time + (_field.Parade?.Length ?? 0)),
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
				_runs[r][i] = along[r] = stance.Along;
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
			_span[i] = Math.Clamp(Math.Max(lead - back, lead - along[Math.Max(0, runners - 3)]) + 6, 16, 29);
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
		foreach (var run in _runs)
			Smooth(run, 6);
	}

	/// <summary>The runner at the head of the thickest bunch at a time, or of the thickest that chases the leader.</summary>
	private int Bunch(double time, bool chasing)
	{
		var (best, most) = (_mine, 0.0);
		for (var r = 0; r < _runs.Length; r++)
		{
			var own = At(_runs[r], time);
			var ahead = At(_leader, time) - own;
			if (chasing && ahead < 5)
				continue;
			var near = 1 - ahead / 200;
			foreach (var other in _runs)
				near += own - At(other, time) is > -0.1 and < 8 ? 1 : 0;
			if (near > most)
				(best, most) = (r, near);
		}
		return best;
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

	/// <summary>How far along the course a place beside it is.</summary>
	private double Nearest(Vector3 at)
	{
		var (best, far) = (0.0, double.MaxValue);
		for (double s = 0; s < _path.Distance; s += 1)
		{
			var (x, z, _) = _path.Place(s, _width);
			var d = (x - at.X) * (x - at.X) + (z - at.Z) * (z - at.Z);
			if (d < far)
				(best, far) = (s, d);
		}
		return best;
	}

	private Vector3 Middle(double time, double height = 1.3) => Place(At(_middle, time), At(_out, time), height);

	// ---- The plan ----

	private void Plan()
	{
		var course = _path.Course;
		var home = _path.StretchStart;
		var turn = home - Math.PI * (course.TurnRadius + RacePath.MeasuredOff);
		var finish = _path.Distance;
		var firstPass = finish - Units.Metres(course.Furlongs);

		_shots.Add(new Shot(double.MinValue, Gate));
		_shots.Add(new Shot(-1.0, Burst));
		_shots.Add(new Shot(2.5, Beside));
		// In between the fixed points of the race the picture goes from close by to all of them and back.
		var free = 8.0;
		if (firstPass > 150)
		{
			// Past the stand for the first time, with the crowd behind them.
			Fill(free, When(firstPass - 120));
			Cut(When(firstPass - 120), PastTheStand);
			Cut(When(firstPass + 40), Leading);
			free = When(firstPass + 40) + 5;
		}
		if (_grooms is { } rail && rail.S > 60 && rail.S < turn - 10)
		{
			Fill(free, When(rail.S - 50));
			Cut(When(rail.S - 50), OverTheRail);
			free = When(rail.S + 24);
		}
		Fill(free, When(turn + 45));
		Cut(When(turn + 45), High);
		Fill(When(turn + 45) + 5.4, When(home - 34));
		Cut(When(home - 34), TopOfTheStretch);
		Cut(When(home + 36), Leading);
		Cut(When(finish - 30), AtTheWire);
		Cut(When(finish + 46), PullingUp);
	}

	/// <summary>Shots for a stretch of the race in which nothing in particular happens.</summary>
	private void Fill(double from, double until)
	{
		var long_ = until - from;
		if (long_ < 3)
			return;
		// As many shots of about five seconds as there is room for.
		var count = Math.Max(1, (int)Math.Round(long_ / 5.2));
		for (var i = 0; i < count; i++)
		{
			var (start, end) = (from + long_ * i / count, from + long_ * (i + 1) / count);
			Cut(start, (_filled++ % 6) switch
			{
				0 => Travel(start, end - start),
				2 => Over(start),
				4 => Facing,
				5 => Leading,
				_ => Beside,
			});
		}
	}

	private int _filled;

	/// <summary>Starts a shot, unless the one before it would be too short to take in.</summary>
	private void Cut(double from, Func<double, View> look)
	{
		if (from - _shots[^1].From > 2.4)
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

	/// <summary>The parade, one horse after the other, from the inside of the track with the people behind them.</summary>
	private View Passing(double time)
	{
		var s = _field.Parade.Focus(time);
		return Held(new View(Place(s - 3.6, Parade.Across - 5.9, 1.45), Place(s + 0.25, Parade.Across, 1.52), 41), time);
	}

	/// <summary>On the track before the gate, a little outside: all of it, and then closer to the heads behind the doors.</summary>
	private View Gate(double time)
	{
		var (first, last) = (_field.At(0, 0).Across, _field.At(0, _field.Now.Length - 1).Across);
		var near = Mathf.SmoothStep(-ToTheGate - 0.4, 0.4, time);
		var eye = Place(Mathf.Lerp(3.0, -8.2, near), last + Mathf.Lerp(8.4, 1.4, near), Mathf.Lerp(2.3, 1.75, near));
		var target = Place(-RacePath.RunUp - 0.6, Mathf.Lerp((first + last) / 2, last - 2.0, near), 1.62);
		return new View(eye, target, Mathf.Lerp(Wide(eye, target, (last - first) * 0.8 + 8.5), 36, (float)near));
	}

	/// <summary>Low in the dirt just outside of them, so near that they jump out of the gate at you and go by.</summary>
	private View Burst(double time)
	{
		var (first, last) = (_field.At(0, 0).Across, _field.At(0, _field.Now.Length - 1).Across);
		var lead = At(_leader, time);
		var eye = Place(-1.5, last + 2.7, 0.80);
		// The camera waits for the first jump, then turns with the leaders as they pass.
		var target = Place(Math.Max(-RacePath.RunUp, lead - 1.2), Mathf.Lerp((first + last) / 2 + 0.6, At(_out, time), 0.4), 1.45);
		return Held(new View(eye, target, Mathf.Lerp(Wide(eye, target, last - first + 5.5), 58f, Mathf.SmoothStep(9.5f, 3.5f, eye.DistanceTo(target)))), time);
	}

	/// <summary>Level with the middle of the action, a little above the riders. The horses run low in the picture, with the country over them.</summary>
	private View Beside(double time)
	{
		var (s, target) = (At(_middle, time), Middle(time, 2.7));
		var eye = Place(s + 1.5, _width + 11.5, 3.1);
		return new View(eye, target, Wide(eye, target, At(_span, time)));
	}

	/// <summary>Riding level with the first ones on the empty side of the track, close enough to hear them.</summary>
	private View Leading(double time) => Along(time, At(_leader, time) - 1.9);

	/// <summary>The same, but falling back from the leader to the player's horse. When that one leads, to those who chase it.</summary>
	private Func<double, View> Travel(double from, double seconds)
	{
		var middle = from + seconds / 2;
		var to = At(_leader, middle) - At(_follow, middle) < 5 ? Bunch(middle, true) : _mine;
		return time => Along(time, Mathf.Lerp(At(_leader, time) - 1.4, At(_runs[to], time) - 1.0, Mathf.SmoothStep(from + 0.8, from + seconds - 1.2, time)));
	}

	private View Along(double time, double s)
	{
		var wide = At(_widest, time);
		var out_ = Math.Min(_width - 0.7, wide + 4.3);
		var eye = Place(s + 2.4, out_, 1.60);
		var target = Place(s, Math.Max(wide - 3.2, 1.5), 1.62);
		return Held(new View(eye, target, 47), time);
	}

	/// <summary>Just over the riders at the back of the thickest bunch, the others ahead and the ground flying by.</summary>
	private Func<double, View> Over(double from)
	{
		var first = Bunch(from + 2.5, false);
		return time =>
		{
			var (s, out_) = (At(_runs[first], time), At(_out, time));
			return Held(new View(Place(s - 10.5, out_ + 0.9, 3.0), Place(s + 1.5, out_ + 0.1, 1.15), 48), time);
		};
	}

	/// <summary>Over the shoulders of the grooms who lean on the rail of the backstretch: they come up, thunder by and are gone.</summary>
	private View OverTheRail(double time)
	{
		var (s, eye) = _grooms.Value;
		var at = Math.Clamp(At(_middle, time) + 1, s - 40, s + 34);
		return new View(eye, Place(at, At(_out, time), 1.55), 21);
	}

	/// <summary>On the track right in front of the leaders, giving way before them: their faces, and what they come from.</summary>
	private View Facing(double time)
	{
		var lead = At(_leader, time);
		return Held(new View(Place(lead + 11, At(_widest, time) + 2.6, 1.7), Place(lead - 5, At(_out, time) + 0.5, 1.75), 33), time);
	}

	/// <summary>From over the inside rail, giving way before them: the leaders, the field and the people in the stand all at once.</summary>
	private View PastTheStand(double time)
	{
		var lead = At(_leader, time);
		return Held(new View(Place(lead + 8.5, -1.6, 2.15), Place(lead - 7, Math.Max(At(_out, time) + 5, 9), 3.0), 44), time);
	}

	/// <summary>The same from further off, with room for whoever comes to meet the winner.</summary>
	private View PullingUp(double time)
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

	/// <summary>On the finish line itself, close by: they come at the wire and through it, and the camera turns after the winner.</summary>
	private View AtTheWire(double time)
	{
		var eye = Place(_path.Distance + 0.6, Math.Min(_width - 0.6, At(_widest, When(_path.Distance)) + 6.4), 2.0);
		// Let them run into the picture, hold the wire while they come to it, then follow.
		var past = At(_leader, time) - _path.Distance;
		var s = _path.Distance - 0.3 + Math.Clamp(past, -26, 0) * 0.62 + Math.Max(0, past) * 0.86;
		var target = Place(s, At(_out, time) * 0.6 + 1.6, 1.8);
		// The lens opens as they come, so that they are always about as large.
		var far = eye.DistanceTo(target);
		return Held(new View(eye, target, Math.Min(46, Mathf.RadToDeg(2 * Mathf.Atan((3.0f + 0.05f * far) / far)))), time);
	}

	/// <summary>
	/// The finish once more, for slow motion: over the inside rail just past the wire. They come at it with the whole stand
	/// behind them and go by close enough to touch.
	/// </summary>
	public View Again(double time)
	{
		var lead = At(_leader, time) - _path.Distance;
		var eye = Place(_path.Distance + 8.6, -0.75, 1.62);
		var target = Place(_path.Distance + Math.Min(lead - 1.6, 5), At(_out, time) + 0.8, 1.75);
		var far = eye.DistanceTo(target);
		return new View(eye, target, Math.Min(47, Mathf.RadToDeg(2 * Mathf.Atan((2.3f + 0.050f * far) / far))));
	}

	/// <summary>Behind the player's horse and a little outside. While others run there it rises, to look over them.</summary>
	private View MyHorse(double time)
	{
		var (s, d, over) = (At(_follow, time), At(_followOut, time), At(_inTheWay, time));
		// Behind them stands the gate until they are well away from it.
		return s < 0 ? ShotAt(time).Look(time) : new View(Place(s - Behind, d + Outside, 3.1 + 2.4 * over), Place(s + 7 - 3.5 * over, d - 0.4, 1.5), 52);
	}

	private View Overhead(double time)
	{
		var target = Place(At(_middle, time), At(_out, time), 0);
		var eye = Place(At(_middle, time), _width + 11, 30);
		return new View(eye, target, Wide(eye, target, At(_span, time) * 1.35));
	}

	/// <summary>A camera on somebody's shoulder: it is never quite still, and shakes when a horse thunders by.</summary>
	private View Held(View view, double time)
	{
		if (Settings.CalmMotion)
			return view;
		var t = (float)time;
		var far = view.Eye.DistanceTo(view.Target);
		var (up, aside) = (0.0016f * Mathf.Sin(t * 9.7f) + 0.0011f * Mathf.Sin(t * 23.1f + 1), 0.0022f * Mathf.Sin(t * 5.3f + 2) + 0.0009f * Mathf.Sin(t * 19.3f));
		var right = (view.Target - view.Eye).Cross(Vector3.Up).Normalized();
		return view with { Target = view.Target + (Vector3.Up * up + right * aside) * far };
	}

	/// <summary>The angle that shows so many metres of track from side to side on a wide screen.</summary>
	private static float Wide(Vector3 eye, Vector3 target, double metres) =>
		Mathf.RadToDeg(2 * Mathf.Atan((float)metres / 2 * 9 / 16 / eye.DistanceTo(target)));
}
