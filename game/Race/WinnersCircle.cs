using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core;
using HorseGame.Figures;
using HorseGame.Race.Scenery;

namespace HorseGame.Race;

/// <summary>
/// What comes after a win: the horse is led into the circle, its people come together round it, and the photographer takes
/// the picture. Everything follows from the win and the time, so the same picture can be taken again on any later day.
/// Places are counted from the middle of the ring; the opening is on +Z, toward the track and the stand.
/// </summary>
public sealed partial class WinnersCircle : Node3D
{
	/// <summary>Seconds after they come in: when the horse stands, when everybody lines up, and when the picture is taken.</summary>
	public const double Stands = 4.2, LinesUp = 7.2, Flash = 9.4;

	/// <summary>The size of the picture.</summary>
	public static readonly Vector2I Print = new(1200, 800);

	/// <summary>The render layer of the photographers. They are not in their own picture.</summary>
	private const uint Behind = 1 << 4;

	private enum Kind
	{
		/// <summary>The old way: the horse from the side, everybody beside it.</summary>
		Line,
		/// <summary>The horse looks past the camera, its people at its shoulder.</summary>
		Quarter,
		/// <summary>Only the front half of the horse and those who are nearest to it.</summary>
		Close,
	}

	private WinScene _win;
	private Kind _kind;

	/// <summary>The picture is taken toward the stand, not toward the infield.</summary>
	private bool _stand;

	/// <summary>1 when the horse looks to the right in the picture, -1 to the left. Everybody stands the other way round then.</summary>
	private int _way;

	/// <summary>How far the horse is turned toward the camera, in radians.</summary>
	private float _angle;

	/// <summary>What the rider does in the picture.</summary>
	private float _salute, _pat;
	private (string Who, Job Job, float Across, float Near)[] _places;
	private Vector3 _eye, _target;
	private float _fov;

	private HorseFigure _horse;
	private Node3D _flowers;
	private Person _groom;
	private readonly Strap _shank = new();
	private Transform3D _place;
	private DirectionalLight3D _flash;
	private readonly List<Action<double>> _acts = [];

	public static WinnersCircle Create(WinScene win, Racetrack track)
	{
		var circle = new WinnersCircle { Name = "WinnersCircle", Position = track.WinnersCircle, _win = win };
		circle.Arrange();
		var (light, dark) = track.Soil(win.Day.Path.Course.Surface);
		circle.LeadIn(dark.Lerp(light, 0.22f));
		circle.Company();
		circle.Photographers();
		// The photographer's own light: it reaches faces under hats and caps.
		circle.AddChild(circle._flash = new DirectionalLight3D { LightColor = new Color("fff6e8"), LightSpecular = 0.3f, LightCullMask = RaceField.Layer, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly, Visible = false });
		circle.ShowAt(0);
		return circle;
	}

	private bool Rain => _win.Day.Rain;
	private bool Stakes => _win.Day.Occasion >= 2;
	private bool Cup => _win.Day.Occasion >= 3;

	private static float Ease(double from, double to, double at) => (float)Mathf.SmoothStep(from, to, at);

	// ---- The picture ----

	/// <summary>Decides what this picture looks like.</summary>
	private void Arrange()
	{
		var rng = Rng.Stream(_win.Seed, "picture");
		(_stand, _way) = (rng.Chance(0.45), rng.Chance(0.5) ? 1 : -1);
		_kind = Cup ? Kind.Quarter : Stakes ? rng.Pick([Kind.Line, Kind.Quarter]) : rng.Pick([Kind.Line, Kind.Line, Kind.Quarter, Kind.Quarter, Kind.Close]);
		if (Cup)
			_stand = true;
		switch (rng.Int(0, 3))
		{
			case 0: _salute = 1; break;
			case 1: _pat = 1; break;
		}
		if (Stakes)
			(_salute, _pat) = (1, 0);
		// Where they stand in the picture: how far toward the end of the horse's head, and how far toward the camera.
		_places = _kind switch
		{
			Kind.Line => [("owner", Job.Owner, 2.50f, -0.02f), ("trainer", Job.Trainer, -1.52f, 0.16f), ("partner", Job.Owner, 2.93f, -0.24f), ("friend", Job.Owner, -1.97f, -0.14f), ("cousin", Job.Owner, -2.42f, 0.08f)],
			Kind.Quarter => [("owner", Job.Owner, 2.13f, 0.42f), ("trainer", Job.Trainer, -1.10f, 0.34f), ("partner", Job.Owner, Stakes ? 2.56f : -1.56f, Stakes ? 0.18f : 0.06f), ("friend", Job.Owner, -1.55f, 0.04f), ("cousin", Job.Owner, -2.00f, 0.26f)],
			_ => [("owner", Job.Owner, 1.98f, -0.10f), ("trainer", Job.Trainer, -0.86f, 0.50f)],
		};
		if (!Stakes && _kind != Kind.Close && rng.Chance(0.5))
			_places = _places[..2];
		else if (!Stakes)
			_places = _places[..Math.Min(3, _places.Length)];
		// Everybody is in it, with a little air on either side.
		var (left, right) = (_places.Min(p => p.Across) - 0.56f, _places.Max(p => p.Across) + 0.56f);
		var (wide, far, high, middle) = _kind switch
		{
			Kind.Line => (right - left, 8.4f, 1.38f, (left + right) / 2),
			Kind.Quarter => (right - left, 7.4f, 1.40f, (left + right) / 2),
			_ => (3.4f, 6.0f, 1.62f, 0.62f),
		};
		_angle = Mathf.DegToRad((float)(_kind switch { Kind.Line => rng.Range(6, 15), Kind.Quarter => rng.Range(34, 46), _ => rng.Range(20, 32) }));
		// The sign over the hedge is in the way of a camera that stands further back.
		if (_stand)
			far = Math.Min(far, 5.9f);
		var from = (float)rng.Range(-0.5, 0.9) * _way;
		_place = Seen(new Transform3D(new Basis(Vector3.Up, _way * (Mathf.Pi / 2 - _angle)), new Vector3(-0.18f * _way, 0, _stand ? -1.0f : 0.2f)));
		var front = _stand ? -1.0f : 0.2f;
		_eye = Seen(new Vector3(middle * _way + from, (float)rng.Range(1.42, 1.62), front + far));
		_target = Seen(new Vector3(middle * _way, high, front));
		_fov = Mathf.RadToDeg(2 * Mathf.Atan(wide * Print.Y / Print.X / 2 / far));
	}

	/// <summary>From the space of the picture, in which the camera looks along -Z, into that of the ring.</summary>
	private Vector3 Seen(Vector3 at) => _stand ? new Vector3(-at.X, at.Y, -at.Z) : at;
	private Transform3D Seen(Transform3D at) => _stand ? new Transform3D(new Basis(Vector3.Up, Mathf.Pi) * at.Basis, Seen(at.Origin)) : at;

	/// <summary>A camera that sees what the photographer sees.</summary>
	public Camera3D Camera()
	{
		var camera = new Camera3D
		{
			Fov = _fov, Near = 0.15f, Far = 1800, CullMask = 0xFFFFF & ~Behind, Current = true,
			Attributes = new CameraAttributesPractical { DofBlurFarEnabled = true, DofBlurFarDistance = _eye.DistanceTo(_target) + 3.5f, DofBlurFarTransition = 22, DofBlurAmount = 0.05f },
		};
		camera.LookAtFromPosition(Position + _eye, Position + _target);
		return camera;
	}

	/// <summary>The photographer's light, on while the picture is taken. It is the only light then besides the sun and the sky.</summary>
	public bool Lit
	{
		set
		{
			_flash.Visible = value;
			_flash.Basis = Basis.LookingAt(_target - _eye + Vector3.Down * 1.1f, Vector3.Up);
			_flash.LightEnergy = (_stand ? 1.20f : 0.50f) + (Rain ? 0.35f : 0);
		}
	}

	/// <summary>Where a camera of our own is, to show how it all comes about.</summary>
	public View Look(double time)
	{
		View Of(Vector3 eye, Vector3 target, float fov) => new(Position + eye, Position + target, fov);
		if (time < Stands)
		{
			var t = (float)(time / Stands);
			var head = Coming(time).Origin.Z - 0.7f;
			// They come toward us, and behind them the people are on their feet.
			return Of(new Vector3(-2.9f + 0.4f * t, 1.35f, -2.7f - 0.8f * t), new Vector3(-0.15f, 1.62f, head), 30 + 9 * t);
		}
		var toward = (_eye - _target) with { Y = 0 };
		var side = toward.Normalized().Cross(Vector3.Up);
		if (time < LinesUp)
		{
			// Horse and rider, close.
			var t = (float)((time - Stands) / (LinesUp - Stands));
			var middle = _place * new Vector3(0, 1.98f, 0.62f);
			return Of(middle + toward.Normalized() * (3.9f - 0.35f * t) + side * (0.5f - 0.4f * t) + new Vector3(0, -0.22f, 0), middle, 29);
		}
		// Over the shoulders of the photographers.
		var u = Ease(LinesUp, Flash, time);
		var back = _stand ? 0.4f : 2.2f;
		return Of(_eye + toward.Normalized() * (back - 0.35f * u) + side * (0.22f - 0.1f * u) + new Vector3(0, 0.30f, 0), _target + new Vector3(0, 0.02f, 0), _fov + (_stand ? 15 : 6));
	}

	// ---- The horse ----

	/// <summary>Metres a second at which it is led in.</summary>
	private const float Pace = 1.42f;

	private static Transform3D Coming(double time) => new(new Basis(Vector3.Up, Mathf.Pi), new Vector3(0, 0, 8.7f - Pace * (float)time));

	private void LeadIn(Color earth)
	{
		var winner = _win.Winner;
		AddChild(_horse = HorseFigure.Create(winner.Look));
		_horse.Tack(winner.Number, Gear.Of(winner.Look, winner.Silks, winner.Blinkers));
		_horse.Ride(winner.Silks, winner.Jockey, Riding.Won);
		var wet = Racetrack.Wetness(_win.Day.Going);
		_horse.Earth(earth);
		_horse.Soak(Rain ? 0.9f : 0.35f * wet, wet > 0.4f ? 0.30f * wet : 0);
		if (Stakes)
		{
			var (one, other, heart) = Blossoms();
			_flowers = _horse.Garland(one, other, heart);
		}
		AddChild(_groom = Hire(Hand("groom", Job.Groom) with { Shirt = Colour(winner.Silks.Main), Weave = Weave.Plain, Vest = false, Hat = Hat.Cap, HatColour = Colour(winner.Silks.CapMain) }));
		AddChild(_shank);
		foreach (var mesh in FindChildren("*", nameof(MeshInstance3D), true, false))
			((MeshInstance3D)mesh).Layers |= RaceField.Layer;
	}

	/// <summary>Every great race has flowers of its own.</summary>
	private (Color One, Color Other, Color Heart) Blossoms()
	{
		if (Cup)
			return (new("8a1a26"), new("f3e9d2"), new("e2b04a"));
		(string, string, string)[] kinds = [("e2b63c", "f4ecd6", "6b4a1e"), ("d06a86", "f6e6e4", "e2b04a"), ("5c78b4", "eef0ee", "e8c65a"), ("d9793a", "f3dfb4", "5a3a1c"), ("f1ece0", "b9476a", "dfb24c"), ("7d4f94", "eee4ee", "e3b94e")];
		var (one, other, heart) = kinds[Rng.Stream(0, "flowers:" + _win.Day.Title).Int(0, kinds.Length)];
		return (new Color(one), new Color(other), new Color(heart));
	}

	public void ShowAt(double time)
	{
		if (time < Stands)
			WalkIn(time);
		else
			Stand(time);
		if (_flowers != null)
			_flowers.Visible = time >= Stands;
		foreach (var act in _acts)
			act(time);
	}

	private void WalkIn(double time)
	{
		var gone = Pace * time;
		_horse.Transform = Coming(time);
		_horse.Show(new Moment { Idle = time, Jump = HorseFigure.JumpLength, Strides = gone / HorseFigure.WalkStride / _horse.Height, Length = (float)HorseFigure.WalkStride, Walk = 1, Sit = 1, Salute = Ease(1.0, 1.9, time), Glance = 0.5f * Ease(0.6, 1.6, time) });
		// On its left, at the head.
		_groom.Transform = _horse.Transform * new Transform3D(Basis.Identity, new Vector3(0.62f, 0, 1.02f));
		_groom.Show("lead", gone / Person.WalkSpeed / _groom.Outfit.Height);
		Hold(1);
	}

	private void Stand(double time)
	{
		_horse.Transform = _place;
		// It looks about, and into the camera when it counts.
		var toCamera = -_way * (_kind == Kind.Quarter ? 0.12f : 0.42f);
		var about = Mathf.Lerp(0.30f * Mathf.Sin((float)time * 0.9f) * _way, toCamera, Ease(Flash - 1.6, Flash - 0.6, time));
		var (pat, salute) = (1 - Ease(5.6, 6.3, time), Ease(6.0, 6.8, time) * (1 - Ease(LinesUp + 0.3, LinesUp + 1.1, time)));
		var ready = Ease(LinesUp + 0.5, LinesUp + 1.4, time);
		var idle = time - Flash + 1.1;
		_horse.Show(new Moment
		{
			Idle = idle < 0 ? idle + 40 : idle, Sit = 1, Salute = Math.Max(salute * (1 - ready), _salute * ready), Pat = Math.Max(pat, _pat * ready),
			Turn = about, Glance = -_way * (Mathf.Pi / 2 - _angle) * 0.72f * Math.Max(ready, 0.6f * salute), Reach = -0.05f,
		});
		// Beyond the nose, facing the camera. The hand with the shank is the one toward the horse.
		var bit = _horse.Bit(_way < 0);
		var ground = new Vector3(bit.X, 0, bit.Z);
		var beyond = Seen(new Vector3(_way, 0, 0));
		var toward = Seen(new Vector3(0, 0, 1));
		var at = ground + beyond * 0.72f - toward * 0.24f;
		var facing = Facing(at, _eye) * new Basis(Vector3.Up, -0.12f * _way);
		_groom.Transform = new Transform3D(_way > 0 ? facing : facing * Basis.FromScale(new Vector3(-1, 1, 1)), at);
		_groom.Show("hold", time);
		Hold(_way > 0 ? -1 : 1);
	}

	/// <summary>The shank from the bit to the groom's hand.</summary>
	/// <param name="side">1 when the groom is on the left of the horse.</param>
	private void Hold(int side)
	{
		var hand = _groom.Transform * _groom.Limb("Hand.R").Origin;
		_shank.Span(_horse.Bit(side > 0), hand, 0.05f);
	}

	private static Basis Facing(Vector3 from, Vector3 to) => new(Vector3.Up, Mathf.Atan2(to.X - from.X, to.Z - from.Z));

	// ---- The people ----

	private static string Colour(string hex) => hex.StartsWith('#') ? hex : "#" + hex;

	/// <summary>Somebody of the barn. The same ones come to every win of a season.</summary>
	/// <param name="like">What they should be like. Many could be meant, and the first who fits is the one.</param>
	private Outfit Hand(string who, Job job, Func<Outfit, bool> like = null)
	{
		var rng = Rng.Stream(_win.Barn, who);
		while (true)
		{
			var outfit = Cast.For(job, rng, Colour(_win.Winner.Silks.Main), Stakes);
			if (like?.Invoke(outfit) != false)
				return outfit;
		}
	}

	private Person Hire(Outfit outfit)
	{
		var person = Person.Create(outfit);
		person.Soak(Rain ? 0.55f : 0);
		person.Beam(1);
		foreach (var mesh in person.FindChildren("*", nameof(MeshInstance3D), true, false))
			((MeshInstance3D)mesh).Layers |= RaceField.Layer;
		return person;
	}

	/// <summary>Those who belong to the horse, and on a great day their friends.</summary>
	private void Company()
	{
		var rng = Rng.Stream(_win.Seed, "company");
		var coats = new HashSet<string>();
		// The two who own the horse are a couple. How everybody stands is their own, too.
		var owner = Rng.Stream(_win.Barn, "owner").Chance(0.5);
		string[] poses = ["stand", "folded", "stand", "hips", "clap"];
		for (var i = 0; i < _places.Length; i++)
		{
			var (who, job, across, near) = _places[i];
			var woman = i switch { 0 => owner, 2 => !owner, _ => (bool?)null };
			var person = Hire(Hand(who, job, o => (woman == null || o.Woman == woman) && !coats.Contains(o.Coat) && !coats.Contains(o.Legs)));
			coats.UnionWith([person.Outfit.Coat, person.Outfit.Legs]);
			var pose = poses[i];
			AddChild(person);
			var front = _stand ? -1.0f : 0.2f;
			var at = Seen(new Vector3(across * _way, 0, front + near));
			// They stand a little toward the horse.
			var there = new Transform3D(Facing(at, _eye) * new Basis(Vector3.Up, -Math.Sign(across) * _way * (float)rng.Range(0.08, 0.36)), at);
			// While it is led in they wait on both sides of the way.
			var left = i % 2 == 0;
			var before = new Vector3(left ? -2.35f - 0.25f * (i / 2) : 1.95f + 0.2f * (i / 2), 0, 2.7f - 0.95f * (i / 2) - (left ? 0 : 0.4f) + (float)rng.Range(-0.1, 0.1));
			var waits = new Transform3D(Facing(before, new Vector3(0, 0, before.Z + 2.6f)), before);
			var offset = rng.Range(0, 4);
			var cup = Stakes && i == 0;
			var under = Rain && !cup && i % 2 == 1;
			var (glad, waves) = (i == 2 ? "wave" : "clap", i == 3);
			Node3D held = null;
			if (cup)
				AddChild(held = Trophy.Create(_win.Day.Title.Split(", ", 2)[^1], Cup ? 0.44f : 0.34f, Cup));
			else if (under)
				AddChild(held = Props.Umbrella(new Color(_win.Winner.Silks.Main), new Color(_win.Winner.Silks.Second)));
			_acts.Add(time =>
			{
				person.Transform = time < Stands ? waits : there;
				var ready = Ease(LinesUp + 0.2, LinesUp + 1.0, time);
				if (under)
					person.Show("shelter", time + offset);
				else if (time < Stands)
					person.Show(waves ? "cheer" : glad, time + offset);
				else
					person.Show(cup ? "cup" : glad, time + offset, cup ? "cup" : pose, 0.4 + offset % 0.5, cup ? 0 : ready);
				if (held == null)
					return;
				held.Visible = !cup || time >= Stands;
				var (l, r) = (person.Limb("Hand.L"), person.Limb("Hand.R"));
				held.Transform = person.Transform * (cup ? new Transform3D(Basis.Identity, (l.Origin + r.Origin) / 2 + new Vector3(0, Cup ? -0.24f : -0.17f, 0.04f)) : new Transform3D(Basis.Identity, r.Origin));
			});
		}
	}

	private void Photographers()
	{
		var rng = Rng.Stream(_win.Day.Track == "" ? 0 : Rng.Derive(1, _win.Day.Track), "press");
		var toward = ((_eye - _target) with { Y = 0 }).Normalized();
		var side = toward.Cross(Vector3.Up);
		for (var i = 0; i < 2; i++)
		{
			var person = Hire(Cast.For(Job.Photographer, rng) with { Coat = i == 0 ? "#7d6f52" : "#3c4a3c" });
			var camera = new HeldCamera(person, i == 1);
			foreach (var mesh in person.FindChildren("*", nameof(MeshInstance3D), true, false))
				((MeshInstance3D)mesh).Layers = Behind;
			AddChild(person);
			var at = (_eye - toward * (_stand ? 1.5f : 1.2f) + side * (i == 0 ? -1.12f : 1.02f)) with { Y = 0 };
			var there = new Transform3D(Facing(at, _target), at);
			var offset = rng.Range(0, 4);
			// On both sides of the way while it is led in.
			var (waits, late) = i == 0 ? (new Vector3(-3.25f, 0, 0.6f), 0.0) : (new Vector3(1.45f, 0, 0.3f), 0.4);
			_acts.Add(time =>
			{
				if (time < Stands)
				{
					person.Transform = new Transform3D(Facing(waits, Coming(time).Origin), waits);
					camera.Show(time + offset, 0.35f + 0.65f * Ease(0.5, 1.3, time - late));
					return;
				}
				person.Transform = there;
				camera.Show(time + offset, 0.75f + 0.25f * Ease(LinesUp + 0.6, LinesUp + 1.3, time));
			});
		}
	}
}
