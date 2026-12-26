using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core;
using HorseGame.Core.Racing;
using HorseGame.Figures;
using HorseGame.Race.Scenery;

namespace HorseGame.Race;

/// <summary>
/// The paddock before a race: the runners are led round the ring, their people stand together on the lawn inside it, and
/// your rider stands before you and waits for a word. Everything follows from the race and the time. The horses go round as
/// they do on the track. We stand beyond the end on +X, so they come toward us on the left, pass, and go away on the right.
/// </summary>
public sealed partial class Paddock : Node3D
{
	/// <summary>Metres a second at which they are led.</summary>
	private const float Pace = 1.40f;

	/// <summary>Where on the ring your own horse is when we come in: metres on from the far end of the left side.</summary>
	private const float Enters = 7.5f;

	/// <summary>How far before us the rider stands.</summary>
	private const float Talking = 3.05f;

	/// <summary>Places on the lawn for the people of the others. The first ones leave the middle free to be seen.</summary>
	private static readonly Vector2[] Spots = [new(6.4f, -2.4f), new(-3.4f, 2.3f), new(2.9f, -2.7f), new(-5.9f, -1.6f), new(-6.7f, 1.9f), new(-2.6f, -2.6f), new(5.9f, 3.0f), new(8.2f, -1.0f), new(3.2f, 3.1f), new(0.5f, -3.2f), new(-0.6f, 3.2f), new(8.1f, 1.9f)];

	/// <summary>One runner and who leads it.</summary>
	private sealed class Walker
	{
		public ShowRunner Runner;
		public HorseFigure Horse;
		public Person Groom;
		public Strap Shank;

		/// <summary>Metres round the ring at time 0.</summary>
		public float Start;

		/// <summary>Seconds on a clock of its own.</summary>
		public double Clock;

		/// <summary>From -1 flat to 1 full of itself.</summary>
		public float Spirits;
	}

	private RaceShow _show;
	private Grounds _grounds;
	private Camera3D _camera;
	private DirectionalLight3D _fill;
	private readonly List<Walker> _walkers = [];
	private readonly List<Action<double>> _acts = [];
	private readonly Dictionary<int, Person> _riders = [];
	private double _time, _nod = -10;

	private View _view = new(new Vector3(23, 1.62f, 6), new Vector3(2, 1.05f, 0), 32);

	// In halves of the height of the screen, to the right of its middle: the middle of what no paper covers, and the rider.
	private float _aside, _besides = 1.42f;
	private int _talks = -1;

	/// <param name="people">The number from which the people of the season's barn come.</param>
	/// <param name="spirits">How a horse of yours feels, from -1 flat to 1 full of itself. About the others nothing is given away.</param>
	public static Paddock Create(RaceShow show, ulong people = 0, Func<int, float> spirits = null)
	{
		var paddock = new Paddock { Name = "Paddock", _show = show };
		paddock.AddChild(paddock._grounds = Grounds.Create(show));
		paddock.Parade(people, spirits);
		paddock.Company();
		paddock.AddChild(paddock._camera = new Camera3D { Name = "Camera", Near = 0.15f, Far = 1800, Current = true });
		// Where they are seen against the light, a soft light from the camera keeps coats and silks alive.
		paddock.AddChild(paddock._fill = new DirectionalLight3D { Name = "Fill", LightColor = new Color("fff4e2"), LightSpecular = 0.25f, LightCullMask = RaceField.Layer, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly });
		paddock.ShowAt(0);
		return paddock;
	}

	public override void _Process(double delta) => ShowAt(_time + delta);

	public void ShowAt(double time)
	{
		_time = time;
		foreach (var walker in _walkers)
			Walk(walker, time);
		foreach (var act in _acts)
			act(time);
		Aim(time);
		if (_riders.TryGetValue(_talks, out var rider))
			Listen(rider, time);
		_grounds.ShowAt(_camera.Position, -_camera.Basis.Z, time);
	}

	// ---- The camera ----

	/// <summary>Another place to look from, for pictures.</summary>
	public void Look(Vector3 eye, Vector3 target, float fov) => _view = new View(eye, target, fov);

	/// <summary>
	/// The picture is composed for the part of the screen that no paper covers. Both numbers are in halves of the height of the
	/// screen, to the right of its middle: the middle of that part, and where the rider stands.
	/// </summary>
	public void Room(float aside, float rider) => (_aside, _besides) = (aside, rider);

	private void Aim(double time)
	{
		// Nobody stands quite still.
		var sway = Settings.CalmMotion ? 0 : 1;
		var t = (float)time;
		var eye = _view.Eye + new Vector3(0.05f * Mathf.Sin(t * 0.31f), 0.012f * Mathf.Sin(t * 0.83f), 0.07f * Mathf.Sin(t * 0.23f)) * sway;
		_camera.Fov = _view.Fov;
		_camera.Transform = From(eye);
		_fill.Position = eye;
		_fill.Basis = _camera.Basis * new Basis(Vector3.Right, -0.35f);
		_fill.LightEnergy = Mathf.Lerp(_show.Rain ? 0.65f : 0.40f, 0.08f, Mathf.Clamp(_camera.Basis.Z.Dot(_grounds.ToSun) * 1.6f, 0, 1));
	}

	private float Wide => Mathf.Tan(Mathf.DegToRad(_view.Fov) / 2);

	private Transform3D From(Vector3 eye) => new Transform3D(Basis.Identity, eye).LookingAt(_view.Target).RotatedLocal(Vector3.Up, Mathf.Atan(_aside * Wide));

	// ---- The runners ----

	private void Parade(ulong people, Func<int, float> spirits)
	{
		var step = Grounds.Ring.Lap(Grounds.Ring.Width / 2) / _show.Runners.Count;
		var wetness = Racetrack.Wetness(_show.Going);
		var (light, dark) = Racetrack.Soil(Surface.Dirt, Land.Of(_show.Track));
		var first = Math.Max(0, _show.Runners.FindIndex(r => r.Mine));
		for (var i = 0; i < _show.Runners.Count; i++)
		{
			var runner = _show.Runners[i];
			var rng = Rng.Stream(0, "paddock:" + runner.Horse);
			var horse = HorseFigure.Create(runner.Look);
			horse.Tack(runner.Number, Gear.Of(runner.Look, runner.Silks, runner.Blinkers));
			horse.Earth(dark.Lerp(light, 0.22f));
			horse.Soak(_show.Rain ? 0.85f : 0.2f * wetness, 0);
			var who = runner.Mine ? Rng.Stream(people, "groom") : rng;
			var groom = Hire(Cast.For(Job.Groom, who) with { Shirt = Hex(runner.Silks.Main), Weave = Weave.Plain, Vest = false, Hat = Hat.Cap, HatColour = Hex(runner.Silks.CapMain) });
			var walker = new Walker { Runner = runner, Horse = horse, Groom = groom, Shank = new Strap(), Clock = rng.Range(0, 40), Start = Enters + (first - i) * step, Spirits = runner.Mine ? spirits?.Invoke(runner.Id) ?? 0 : 0 };
			AddChild(horse.Lit());
			AddChild(walker.Shank.Lit());
			_walkers.Add(walker);
			if (runner.Mine)
				_riders[runner.Id] = Waiting(runner);
		}
	}

	private void Walk(Walker w, double time)
	{
		var gone = w.Start + Pace * time;
		var at = Grounds.Ring.At((float)Mathf.PosMod(gone, Grounds.Ring.Lap(Grounds.Ring.Width / 2)), Grounds.Ring.Width / 2);
		var clock = time + w.Clock;
		w.Horse.Transform = new Transform3D(at.Basis * new Basis(Vector3.Up, Mathf.Pi / 2), at.Origin);
		// A horse that feels well carries its head high and looks at everything. A flat one plods along.
		var about = 0.16f * (1 + 0.9f * w.Spirits);
		w.Horse.Show(new Moment
		{
			Idle = clock, Jump = HorseFigure.JumpLength, Strides = gone / HorseFigure.WalkStride / w.Horse.Height, Length = (float)HorseFigure.WalkStride, Walk = 1, Reach = -0.16f * w.Spirits,
			Turn = 0.08f + about * Mathf.Sin((float)clock * 0.47f) * Mathf.Sin((float)clock * 0.19f + 1),
		});
		// On its left, at the head: that is toward the middle of the ring.
		w.Groom.Transform = w.Horse.Transform * new Transform3D(Basis.Identity, new Vector3(0.62f, 0, 1.02f));
		w.Groom.Show("lead", gone / Person.WalkSpeed / w.Groom.Outfit.Height);
		w.Shank.Span(w.Horse.Bit(true), w.Groom.Transform * w.Groom.Limb("Hand.R").Origin, 0.05f);
	}

	// ---- The people ----

	private static string Hex(string colour) => colour.StartsWith('#') ? colour : "#" + colour;

	private Person Hire(Outfit outfit)
	{
		var person = Person.Create(outfit);
		person.Soak(_show.Rain ? 0.6f : 0);
		AddChild(person.Lit());
		return person;
	}

	/// <summary>A rider on their feet, in the colours of the stable.</summary>
	private static Outfit Dressed(ShowRunner runner)
	{
		var face = Faces.Of(runner.Jockey);
		return face with { Height = 0.92f, Silks = runner.Silks, Hat = Hat.Jockey, Cut = face.Woman ? HairCut.Bun : HairCut.Short, Legs = "#ece6da", Boots = true, Shoes = "#1b1310" };
	}

	/// <summary>Riders with the trainers of the others and some of the owners, in small groups on the lawn.</summary>
	private void Company()
	{
		var rng = Rng.Stream(0, "lawn:" + _show.Title);
		var place = 0;
		foreach (var runner in _show.Runners.Where(r => !r.Mine))
		{
			var spot = Spots[place++ % Spots.Length] + new Vector2((float)rng.Range(-0.25, 0.25), (float)rng.Range(-0.25, 0.25));
			var turn = (float)rng.Range(0, Mathf.Tau);
			var people = new List<Outfit> { Dressed(runner), Faces.Trainer(runner.Trainer) };
			if (rng.Chance(_show.Occasion switch { 1 => 0.45, 2 => 0.8, _ => 1 }))
				people.Add(Cast.For(Job.Owner, rng, Hex(runner.Silks.Main), _show.Occasion >= 2));
			for (var i = 0; i < people.Count; i++)
			{
				var side = turn + i * Mathf.Tau / people.Count;
				var person = Hire(people[i]);
				// They face each other, each a little past the next.
				person.Transform = new Transform3D(new Basis(Vector3.Up, side + Mathf.Pi + (float)rng.Range(-0.3, 0.3)), new Vector3(spot.X + Mathf.Sin(side) * 0.60f, 0, spot.Y + Mathf.Cos(side) * 0.60f));
				var (clip, clock) = (i == 1 ? "talk" : rng.Pick(["stand", "hips", "folded"]), rng.Range(0, 20));
				_acts.Add(time => person.Show(clip, time + clock));
			}
		}
	}

	private Person Waiting(ShowRunner runner)
	{
		var rider = Hire(Dressed(runner));
		rider.Visible = false;
		return rider;
	}

	/// <summary>Whose rider stands with us: the horse's number in the season, or -1 for nobody's.</summary>
	public void Meet(int horse)
	{
		_talks = horse;
		foreach (var (id, rider) in _riders)
			rider.Visible = id == horse;
	}

	/// <summary>The rider has understood.</summary>
	public void Nod() => _nod = _time;

	/// <summary>They look at us while we talk, and now and then after the horse.</summary>
	private void Listen(Person rider, double time)
	{
		var still = From(_view.Eye);
		var ray = still.Basis * new Vector3(_besides * Wide, 0, -1);
		var at = _view.Eye + ray * Talking;
		at.Y = 0;
		var us = _view.Eye - at;
		// Turned a little toward the ring.
		var facing = Mathf.Atan2(us.X, us.Z) - 0.42f;
		rider.Transform = new Transform3D(new Basis(Vector3.Up, facing), at);
		rider.Show("hips", time);
		var horse = _walkers.Find(w => w.Runner.Id == _talks).Horse.Position - at;
		var after = Mathf.Clamp(Mathf.Wrap(Mathf.Atan2(horse.X, horse.Z) - facing, -Mathf.Pi, Mathf.Pi), -1.05f, 1.05f);
		// Every quarter of a minute, for some seconds, but not while there is an answer to give.
		var turn = (float)(time % 15);
		var away = Mathf.SmoothStep(8.5f, 9.4f, turn) * (1 - Mathf.SmoothStep(12.2f, 13.2f, turn)) * Mathf.SmoothStep(1.6f, 2.6f, (float)(time - _nod));
		var since = (float)(time - _nod);
		var nod = since < 1.1f ? 0.24f * Mathf.Sin(since / 1.1f * Mathf.Tau * 1.5f - 0.3f) * (1 - since / 1.1f) + 0.05f : 0;
		rider.TurnHead(Mathf.Lerp(0.42f, after, away) + 0.03f * Mathf.Sin((float)time * 0.7f), Mathf.Lerp(-0.06f, 0.05f, away) + nod);
		rider.Beam(0.25f + 0.35f * (1 - Mathf.SmoothStep(1.0f, 3.0f, since)));
	}

	// ---- What the page asks ----

	/// <summary>Over the withers of a runner, for a tag; null when it is not in the picture.</summary>
	public Vector2? Tag(int horse)
	{
		var walker = _walkers.Find(w => w.Runner.Id == horse);
		if (walker == null)
			return null;
		var over = walker.Horse.Transform * new Vector3(0, 2.02f * walker.Horse.Height, 0.55f);
		return _camera.IsPositionBehind(over) ? null : _camera.UnprojectPosition(over);
	}

	/// <summary>The head of the rider who stands with us.</summary>
	public Vector2? Rider() => _riders.TryGetValue(_talks, out var rider) ? _camera.UnprojectPosition(rider.Transform * new Vector3(0, 1.62f * rider.Outfit.Height, 0)) : null;

	/// <summary>The number of the horse at this place on the screen, the nearest one if there are several, or -1.</summary>
	public int At(Vector2 place)
	{
		var (found, nearest) = (-1, float.MaxValue);
		foreach (var walker in _walkers)
		{
			var middle = walker.Horse.Transform * new Vector3(0, 1.0f, 0);
			var away = middle.DistanceTo(_camera.Position);
			if (_camera.IsPositionBehind(middle) || away > nearest)
				continue;
			var box = new Rect2(_camera.UnprojectPosition(middle), Vector2.Zero);
			foreach (var corner in new[] { new Vector3(0, 0, 1.0f), new Vector3(0, 0, -1.0f), new Vector3(0, 1.75f, 1.2f), new Vector3(0, 1.6f, -0.9f) })
				box = box.Expand(_camera.UnprojectPosition(walker.Horse.Transform * corner));
			if (box.HasPoint(place))
				(found, nearest) = (walker.Runner.Id, away);
		}
		return found;
	}
}
