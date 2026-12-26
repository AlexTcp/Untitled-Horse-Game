using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Figures;

namespace HorseGame.Race.Scenery;

/// <summary>
/// Who else is at work around the track while a race is run: the starter on the stand and the crew in the gate, the
/// outriders on their ponies, photographers on the wire, grooms along the backstretch. And the geese on the water.
/// Everything follows from the time of the race alone.
/// </summary>
public sealed partial class Life : Node3D
{
	/// <summary>From further away nobody sees them move, and they keep still. The second is how far they are drawn at all.</summary>
	private const float Close = 130, Seen = 420;

	private readonly List<(Node3D Body, Action<double> Act)> _people = [];
	private RaceShow _show;
	private RaceField _field;
	private Racetrack _track;
	private RacePath _path;
	private Rng _rng;
	private string _accent;
	private double _wire;
	private Geese _geese;
	private Escort _escort;

	public static Life Create(RaceShow show, RaceField field, Racetrack track)
	{
		var life = new Life
		{
			Name = "Life", _show = show, _field = field, _track = track, _path = show.Recording.Path, _rng = Rng.Stream(0, "life:" + show.Track),
			_accent = Architecture.Of(track.Land.Setting).Board.Frame.Darkened(0.05f).ToHtml(false), _wire = show.Result.FinalTime + show.Recording.ClockStart,
		};
		life.AtTheGate();
		life.OnTheWire();
		life.Backstretch();
		life.AddChild(life._geese = Geese.Create(track, life.WhenAt));
		return life;
	}

	public void ShowAt(double time, Vector3 eye)
	{
		foreach (var (body, act) in _people)
			if (body.IsVisibleInTree() && body.GlobalPosition.DistanceSquaredTo(eye) < Close * Close)
				act(time);
		_escort.ShowAt(time);
		_geese.ShowAt(time);
	}

	// ---- Putting them in their places ----

	private Person Put(Job job, Transform3D at, Action<Person, double> act, Node3D parent = null)
	{
		var person = Person.Create(Cast.For(job, _rng, "#" + _accent, _show.Occasion >= 3));
		person.Transform = at;
		person.Soak(_show.Rain ? 0.8f : 0);
		(parent ?? this).AddChild(person.InSight(Seen));
		act(person, -10);
		_people.Add((person, time => act(person, time)));
		return person;
	}

	/// <summary>A place on the course, turned: 0 looks the way the horses run, 90 toward the inside rail, 180 back at them.</summary>
	private Transform3D Spot(double along, double across, float degrees)
	{
		var ground = _field.Ground(along, across);
		return new Transform3D(ground.Basis * new Basis(Vector3.Up, Mathf.DegToRad(degrees)), ground.Origin);
	}

	/// <summary>When the leader is closest to a place. In a long race the last time.</summary>
	private double WhenAt(Vector3 place)
	{
		var (best, when) = (double.MaxValue, 0.0);
		var frames = _show.Recording.Frames;
		for (var i = 0; i < frames.Count; i += 2)
		{
			var lead = frames[i].MaxBy(r => r.S);
			var (x, z, _) = _path.Place(lead.S, lead.D);
			var far = new Vector2((float)x - place.X, (float)z - place.Z).LengthSquared();
			if (far < best + 1)
				(best, when) = (Math.Min(best, far), i * RaceRecording.FrameTime);
		}
		return when;
	}

	private static float Ease(double from, double to, double at) => (float)Mathf.SmoothStep(from, to, at);

	/// <summary>Turns somebody on the spot while they take a few steps.</summary>
	private static void Face(Person person, Transform3D before, Transform3D after, float share) =>
		person.Transform = new Transform3D(new Basis(before.Basis.GetRotationQuaternion().Slerp(after.Basis.GetRotationQuaternion(), share)), before.Origin.Lerp(after.Origin, share));

	// ---- The start ----

	private void AtTheGate()
	{
		var start = _show.Recording.Frames[0];
		var front = start[0].S + 0.25;
		var gate = _track.StartingGate;
		// In every other stall somebody stands by the horse's head until it is gone.
		var middle = (start[0].D + start[^1].D) / 2;
		for (var i = _rng.Int(0, 2); i < start.Length; i += 2)
		{
			var beside = (float)(middle - start[i].D + RaceSim.StallWidth / 2 - 0.17);
			var offset = _rng.Range(0, 4);
			Put(Job.GateCrew, new Transform3D(new Basis(Vector3.Up, 0.12f), new Vector3(beside, 0.54f, -0.72f)), (p, time) => p.Show("hold", time + offset, "stand", time * 0.8 + offset, Ease(0.1, 0.7, time)), gate);
		}
		// Two more on the ground outside: they helped to load, and look on.
		var outer = (float)((start[0].D - start[^1].D) / 2 - RaceSim.StallWidth);
		Put(Job.GateCrew, new Transform3D(new Basis(Vector3.Up, 0.55f), new Vector3(outer - 1.9f, 0, 0.9f)), (p, time) => p.Show("hips", time + 1, "point", time, Ease(0.4, 1.0, time) * (1 - Ease(5, 6, time))), gate);
		Put(Job.GateCrew, new Transform3D(new Basis(Vector3.Up, 0.2f), new Vector3(outer - 3.0f, 0, 0.1f)), (p, time) => p.Show("folded", time + 2.6), gate);

		// The starter on the stand inside the rail, a step before the line.
		var stand = Spot(front + 0.9, -2.7, 0);
		AddChild(new MeshInstance3D { Name = "StartersStand", Mesh = StartersStand().Build(), Transform = stand });
		Transform3D Up(float degrees) => new(stand.Basis * new Basis(Vector3.Up, Mathf.DegToRad(degrees)), stand.Origin + Vector3.Up * 1.30f);
		Put(Job.Starter, Up(212), (p, time) =>
		{
			p.Show("point", 0.8, "hips", time + 1.5, Ease(0.5, 1.2, time));
			Face(p, Up(212), Up(330), Ease(0.8, 3.0, time));
		});

		// An outrider waits a little way off, in case one gets loose.
		var pony = Pony(_rng);
		pony.Transform = Spot(front - 6.6 + 0.3 * start.Length, -6.2, -52);
		AddChild(pony.InSight(Seen));
		_people.Add((pony, time => pony.Show(new Moment { Idle = time + 31 })));
		pony.Show(new Moment { Idle = 31 });
	}

	/// <summary>A white platform with a rail round it and steps at the back.</summary>
	private Shapes StartersStand()
	{
		var (white, wood, cloth) = (new Color("dcd8cc"), new Color("8d7354"), new Color(_accent));
		var stand = new Shapes().Box(new Vector3(0, 1.25f, 0), new Vector3(1.5f, 0.08f, 1.5f), wood);
		foreach (var (x, z) in new[] { (-0.68f, -0.68f), (0.68f, -0.68f), (0.68f, 0.68f), (-0.68f, 0.68f) })
			stand.Beam(new Vector3(x, 0, z), new Vector3(x, 2.25f, z), 0.075f, white);
		foreach (var y in new[] { 1.78f, 2.22f })
			stand.Beam(new Vector3(-0.68f, y, -0.68f), new Vector3(-0.68f, y, 0.68f), 0.05f, white).Beam(new Vector3(-0.68f, y, 0.68f), new Vector3(0.68f, y, 0.68f), 0.05f, white).Beam(new Vector3(-0.68f, y, -0.68f), new Vector3(0.68f, y, -0.68f), 0.05f, white);
		// The skirt of cloth all round, and crossed braces under it.
		foreach (var (a, b) in new[] { (new Vector3(-0.77f, 0, 0.77f), new Vector3(0.77f, 0, 0.77f)), (new Vector3(0.77f, 0, -0.77f), new Vector3(-0.77f, 0, -0.77f)), (new Vector3(-0.77f, 0, -0.77f), new Vector3(-0.77f, 0, 0.77f)), (new Vector3(0.77f, 0, 0.77f), new Vector3(0.77f, 0, -0.77f)) })
		{
			stand.Face(cloth, a + Vector3.Up * 0.98f, a + Vector3.Up * 1.27f, b + Vector3.Up * 1.27f, b + Vector3.Up * 0.98f);
			stand.Beam(a * 0.88f + Vector3.Up * 0.10f, b * 0.88f + Vector3.Up * 0.96f, 0.04f, white);
		}
		for (var step = 0; step < 4; step++)
			stand.Box(new Vector3(1.0f + (3 - step) * 0.24f, 0.28f + step * 0.27f, 0), new Vector3(0.24f, 0.05f, 0.8f), wood);
		return stand.Beam(new Vector3(1.85f, 0.05f, 0.4f), new Vector3(0.85f, 1.2f, 0.4f), 0.05f, white).Beam(new Vector3(1.85f, 0.05f, -0.4f), new Vector3(0.85f, 1.2f, -0.4f), 0.05f, white);
	}

	// ---- The finish ----

	private void OnTheWire()
	{
		// Photographers crouch under the inside rail, past the wire, and turn with the winner.
		for (var i = 0; i < 3; i++)
		{
			var (at, offset) = (_path.Distance + 3.4 + i * 1.75 + _rng.Range(-0.2, 0.2), _rng.Range(0, 4));
			var (before, after) = (Spot(at, -1.35 - 0.35 * (i % 2), 205 + i * 6), Spot(at, -1.35 - 0.35 * (i % 2), 318));
			var camera = Camera(i == 1);
			Transform3D? grip = null;
			var one = Put(Job.Photographer, before, (p, time) =>
			{
				if (grip == null)
				{
					p.Show("photo", 0);
					grip = p.Limb("Hand.R").AffineInverse() * p.Limb("Head") * new Transform3D(Basis.Identity, new Vector3(0, 0.088f, 0.195f));
				}
				var up = Ease(_wire - 11, _wire - 9.8, time) * (1 - Ease(_wire + 9, _wire + 10, time));
				p.Show("stand", time + offset, "photo", time + offset, up);
				Face(p, before, after, Ease(_wire + 0.15 + i * 0.12, _wire + 1.7 + i * 0.2, time));
				camera.Transform = p.Limb("Hand.R") * grip.Value;
			});
			one.AddChild(camera);
		}
		_escort = new Escort(this);
		if (_show.Occasion < 2)
			return;
		// Somebody in a dark suit on either side of the cup, where the post does not hide them. They clap for the winner.
		foreach (var side in new[] { -3.3, 1.8 })
		{
			var (at, offset) = (_path.Distance + CupDay.CupAt + side, _rng.Range(0, 4));
			Put(Job.Official, Spot(at, CupDay.CupOff + 0.25, side < 0 ? -62 : -100), (p, time) => p.Show("stand", time + offset, "clap", time + offset, Ease(_wire + 0.3, _wire + 1.0, time) * (1 - Ease(_wire + 7, _wire + 8, time))));
		}
	}

	private static MeshInstance3D Camera(bool large)
	{
		var (body, ring) = (new Color("1b1b1e"), new Color("3a3a3e"));
		var length = large ? 0.24f : 0.13f;
		return new Shapes().Box(Vector3.Zero, new Vector3(0.145f, 0.10f, 0.072f), body).Box(new Vector3(0, 0.062f, 0), new Vector3(0.055f, 0.035f, 0.06f), body)
			.Drum(new Vector3(0, -0.005f, 0.03f), new Vector3(0, -0.005f, 0.03f + length), 0.034f, large ? 0.048f : 0.038f, body).Drum(new Vector3(0, -0.005f, 0.03f + length), new Vector3(0, -0.005f, 0.035f + length), 0.030f, 0.030f, ring).Stand(Vector3.Zero);
	}

	// ---- The backstretch ----

	/// <summary>A place behind two people at the rail of the backstretch from which a camera sees the horses go by. None where the race is run further in.</summary>
	public Vector3? Between { get; private set; }

	private void Backstretch()
	{
		// They come out of the barns when a race is on, and lean on the outer rail where the horses go by.
		var oval = _track.Oval;
		var edge = oval.Edge;
		string[] watching = ["lean", "lean", "hips", "lean", "folded", "lean", "talk", "lean"];
		var x = -oval.Half + 118f;
		for (var i = 0; i < watching.Length; i++)
		{
			x += i % 3 == 2 ? (float)_rng.Range(11, 19) : (float)_rng.Range(0.95, 1.35);
			var leaning = watching[i] == "lean";
			// On the far side the outside of the oval is -Z.
			var at = new Vector3(x, 0, -oval.Radius - edge - (leaning ? 0.40f : (float)_rng.Range(0.8, 1.3)));
			if (oval.InChute(at, 1))
				continue;
			var (clip, offset, passes) = (watching[i], _rng.Range(0, 4), WhenAt(at));
			var turn = (float)_rng.Range(-0.16, 0.16);
			// As the field comes up, most of them come alive.
			var excited = _rng.Chance(0.5) ? "clap" : "point";
			// Two who stand together at the rail, with room to look between them.
			if (i == 4 && edge == oval.Width)
				Between = at + new Vector3(-0.70f, 1.46f, -5.6f);
			Put(Job.Groom, new Transform3D(new Basis(Vector3.Up, turn), at), (p, time) =>
				p.Show(clip, time + offset, excited, time + offset, leaning ? 0 : Ease(passes - 5, passes - 4, time) * (1 - Ease(passes + 2.5, passes + 3.5, time))));
		}
	}

	// ---- Ponies ----

	/// <summary>A steady horse with a deep saddle, and somebody on it who has done this for years.</summary>
	private HorseFigure Pony(Rng rng)
	{
		var pony = HorseFigure.Create(new HorseLook
		{
			Coat = rng.Pick([Coat.Chestnut, Coat.Grey, Coat.Roan, Coat.Bay]), Shade = rng.Range(0.1, 0.5), Height = 0.93, Build = 0.9, Dapple = 0.5, Face = rng.Pick([FaceMark.Blaze, FaceMark.Star, FaceMark.Strip]), FaceSize = 0.8, Socks = [0.4, 0.4, 0.5, 0.5],
		});
		pony.Saddle(new Color(_accent), new Color("e9e0cc"));
		var rider = Person.Create(Cast.For(Job.Outrider, rng, _show.Occasion >= 2 ? "#a3242c" : "#" + _accent, _show.Occasion >= 2));
		rider.Show("mount", 0);
		pony.Carry(rider);
		pony.Soak(_show.Rain ? 0.9f : 0, 0);
		return pony;
	}

	/// <summary>
	/// The outrider past the wire: canters along as they come home, picks up the winner and stays at its side. Worked out
	/// once for the whole race, like the field.
	/// </summary>
	private sealed class Escort
	{
		private const double Step = 0.1;

		private readonly record struct Beat(double Along, double Across, double Strides, float Speed);

		private readonly Life _life;
		private readonly HorseFigure _pony;
		private readonly List<Beat> _beats = [];
		private readonly double _from;

		public Escort(Life life)
		{
			_life = life;
			life.AddChild(_pony = life.Pony(life._rng));
			var winner = life._show.Result.Runners[0].Index;
			var field = life._field;
			var size = _pony.Height;
			_from = life._wire - 2;
			var (along, speed, strides) = (life._path.Distance + 37, 0.0, 0.0);
			double Widest(double time)
			{
				var wide = 0.0;
				for (var i = 0; i < field.Now.Length; i++)
					wide = Math.Max(wide, field.At(time, i).Across);
				return Math.Min(life._path.Course.Width - 1.6, wide + 5.4);
			}
			var across = Widest(life._wire + 2.5);
			for (var time = _from; time < field.End; time += Step)
			{
				var lead = field.At(time, winner);
				_beats.Add(new Beat(along, across, strides, (float)speed));
				// They go by, it goes after them, and comes up on the outside to the winner's flank.
				var behind = lead.Along - 7 - along;
				var want = speed < 0.1 && behind < -27 ? 0 : Math.Clamp(lead.Speed + Math.Clamp(behind * 0.5, -4, 2), 0, 14);
				speed += Math.Clamp(want - speed, -2.2 * Step, 3.0 * Step);
				across += Math.Clamp(Widest(time) - across, -1.1 * Step, 1.1 * Step) * Math.Min(1, speed / 4);
				along += speed * Step;
				strides += speed * Step / (Length(speed) * size);
			}
		}

		/// <summary>Metres a stride covers at a speed, for a horse of ordinary height.</summary>
		private static double Length(double speed)
		{
			var walk = 1 - Mathf.SmoothStep(2.0, 4.2, speed);
			var often = 1.65 + 0.0375 * speed;
			return Math.Clamp(speed / (often + (1 - often) * walk), HorseFigure.WalkStride, HorseFigure.GallopStride * 0.93);
		}

		public void ShowAt(double time)
		{
			if (_life._field.Parade is { } parade && parade.On(time))
			{
				var first = parade.At(time, -1);
				(_pony.Transform, var moment) = (_life.Spot(first.Along, first.Across, 180), first.Moment);
				_pony.Show(moment);
				return;
			}
			var exact = Math.Clamp((time - _from) / Step, 0, _beats.Count - 1.001);
			var (a, b, t) = (_beats[(int)exact], _beats[(int)exact + 1], exact - (int)exact);
			double Mix(double one, double two) => one + (two - one) * t;
			var speed = (float)Mix(a.Speed, b.Speed);
			var stand = _life.Spot(Mix(a.Along, b.Along), Mix(a.Across, b.Across), Mathf.Lerp(28, 0, Mathf.SmoothStep(0, 2.5f, speed)));
			_pony.Transform = stand;
			_pony.Show(new Moment
			{
				Idle = time + 12, Jump = speed > 0.05f ? HorseFigure.JumpLength : 0, Strides = Mix(a.Strides, b.Strides), Length = speed > 0.05f ? (float)Length(speed) : 0,
				Gallop = Mathf.SmoothStep(8, 11.5f, speed), Walk = 1 - Mathf.SmoothStep(2.0f, 4.2f, speed), Reach = -0.22f,
			});
		}
	}
}
