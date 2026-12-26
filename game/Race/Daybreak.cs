using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Lighting;
using HorseGame.Mornings;
using HorseGame.Nature;
using HorseGame.Race.Scenery;
using Environment = Godot.Environment;

namespace HorseGame.Race;

/// <summary>
/// The racetrack at daybreak, behind the title: the sun comes up over the far turn, and a horse gallops out of the mist. The
/// camera waits for it by the rail and then goes along, round and round the track, in one take. Everything follows from the
/// time alone.
/// </summary>
public sealed partial class Daybreak : Node3D
{
	/// <summary>The moment that says most: the sun has cleared the hills, and the horse is out of the mist.</summary>
	public const double Best = 6.7;

	/// <summary>Metres a second: a strong gallop, not a race.</summary>
	private const double Pace = 15.4;

	/// <summary>How far from the camera the horse is when the picture opens, and for how long it has been running by then.</summary>
	private const double Away = 128, Before = 6;

	private const int Laps = 5;

	/// <summary>Where the camera waits, past the top of the stretch, and how far from the rail it stands and the horse runs.</summary>
	private const double Post = 55, Stand = 1.6, Lane = 7.2;

	/// <summary>Where on the horizon the sun comes up: just where the rider is seen when it has cleared the hills.</summary>
	private const float Around = -79.5f;

	private TrackDef _where;
	private TimeOfYear _year;
	private ShowRunner _runner;
	private Racetrack _track;
	private RaceField _field;
	private Kickback _kickback;
	private Vapour _vapour;
	private Geese _geese;
	private Camera3D _camera;
	private DirectionalLight3D _sun, _fill;
	private Environment _air;
	private ShaderMaterial _mist;
	private double _post;
	private float _ridge, _painted = -90;

	/// <summary>How long the take is, in seconds.</summary>
	public double Lasts { get; private set; }

	/// <summary>Where the horse is to be seen: to the right of the middle of the picture, in halves of its height.</summary>
	public float Aside { get; set; }

	/// <summary>How far the morning is: 0 before the sun, 1 in full light.</summary>
	public float Risen { get; private set; }

	/// <summary>How loud the hooves are, 0 to 1. They come and go by. On the way round one hears no more of them.</summary>
	public float Hooves { get; private set; }

	/// <param name="year">The leaves on the trees.</param>
	/// <param name="rider">Every rider has a face.</param>
	public static Daybreak Of(TrackDef track, TimeOfYear year, HorseLook look, Silks silks, string rider, bool blinkers = false) => new()
	{
		Name = "Daybreak", _where = track, _year = year,
		_runner = new ShowRunner { Id = 1, Horse = "", Jockey = rider, Stable = "", Look = look, Silks = silks, Number = 1, Mine = true, Blinkers = blinkers },
	};

	/// <summary>Builds it in several goes: whoever waits for it can draw a picture between them.</summary>
	public IEnumerable<Node> Build()
	{
		var dirt = _where.Courses.First(c => c.Surface == Surface.Dirt);
		var morning = RaceShow.Morning(_where, _year, dirt.Distances.First(d => new RacePath(dirt.Build(), d) is { Chute: > 60 } path && path.Place(0, 0).Z < 0));
		AddChild(_track = Racetrack.Create(morning));
		yield return _track;

		_track.ShowAt(0, null, 0);
		_sun = _track.GetNode<DirectionalLight3D>("Sun");
		_air = _track.GetChildren().OfType<WorldEnvironment>().Single().Environment;
		// Mist shines most where one looks into the sun, and the clouds leave a gap for it.
		_air.VolumetricFogAnisotropy = 0.55f;
		((ShaderMaterial)_air.Sky.SkyMaterial).SetShaderParameter("turned", Mathf.DegToRad(26.5f));
		// How high the hills are there, as the sky draws them.
		_ridge = _track.Land.Setting == Setting.Lake ? 4.1f : 2.4f;

		// Several times round: hardly anybody looks on for longer.
		var path = new RacePath(dirt.Build(), dirt.Furlongs * Laps);
		var lap = 2 * (path.Course.Straight + Math.PI * (path.Course.TurnRadius + RacePath.MeasuredOff));
		_post = path.StretchStart - (Laps - 1) * lap + Post;
		var from = _post - Away - Pace * Before;
		Lasts = (path.Distance - from) / Pace - Before - 2;
		var recording = new RaceRecording(path, 1);
		for (var time = -Before; time < Lasts + 1; time += RaceRecording.FrameTime)
			recording.Frames.Add([new RunnerFrame { S = (float)(from + Pace * (time + Before)), D = (float)Lane + 1.7f * Ease(10, 26, time), V = (float)Pace, Reserve = 1, Effort = 0.6f }]);
		var run = new RaceShow { Recording = recording, Track = morning.Track, Courses = morning.Courses, Going = morning.Going, Sky = morning.Sky, Occasion = 0, Year = _year, Runners = [_runner] };
		AddChild(_field = RaceField.Create(run));
		yield return _field;

		AddChild(_kickback = Kickback.Create(run, _field, _track));
		AddChild(_vapour = Vapour.Create(Daylight.Toward(Around, 6)));
		_vapour.Breath(time =>
		{
			var stance = _field.At(time, 0);
			return _field.Ground(stance.Along, stance.Across) * new Transform3D(new Basis(Vector3.Right, 0.5f), new Vector3(0, 1.52f, 1.86f));
		}, 0.49, 0.34f, 0, lasts: 0.55);
		// A bank of mist lies across the end of the stretch. What comes through it is seen from there on.
		_mist = (ShaderMaterial)_track.Haze.Material;
		_mist.SetShaderParameter("bank_from", At(_post - 62, 0, 0).X);
		AddChild(_geese = Flight());
		AddChild(_camera = new Camera3D { Name = "Camera", Near = 0.1f, Far = 1800, Current = true });
		AddChild(_fill = new DirectionalLight3D { Name = "Fill", LightColor = new Color("fff0dc"), LightSpecular = 0.25f, LightVolumetricFogEnergy = 0, LightCullMask = RaceField.Layer, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly });
		yield return _camera;
	}

	/// <summary>The number on its cloth.</summary>
	public int Number
	{
		set
		{
			_runner.Number = value;
			_field?.Wear(0, value);
		}
	}

	/// <summary>A flock of geese goes across the sun when it has just come up.</summary>
	private Geese Flight()
	{
		const double when = 5.4;
		var toSun = Daylight.Toward(Around, Height(when));
		var crosses = At(_post, Stand, 1.8) + toSun * 125;
		var level = new Vector3(toSun.X, 0, toSun.Z).Normalized();
		var way = level.Cross(Vector3.Up) * 9.5f + Vector3.Up * 0.8f - level * 2.5f;
		var facing = Basis.LookingAt(way, Vector3.Up, true);
		return Geese.Past(time => new Transform3D(facing, crosses + way * (float)(time - when)), 13);
	}

	/// <summary>From 0 to 1 between two moments or places, softly.</summary>
	public static float Ease(double low, double high, double x)
	{
		var t = (float)Math.Clamp((x - low) / (high - low), 0, 1);
		return t * t * (3 - 2 * t);
	}

	private Vector3 At(double along, double across, double up) => _field.Ground(along, across).Origin + Vector3.Up * (float)up;

	/// <summary>How far the sun has climbed since the picture opened, in degrees: quickly at first, so that nobody has to wait for it.</summary>
	private static float Climb(double time) => 9.8f * (1 - Mathf.Exp(-(float)time / 20));

	/// <summary>How high the sun is.</summary>
	private float Height(double time) => _ridge - 2.5f + Climb(time);

	public void ShowAt(double time)
	{
		var run = time + Before;
		_field.ShowAt(run);
		_kickback.ShowAt(run);
		_vapour.ShowAt(run);
		_geese.Visible = time < 24;
		if (_geese.Visible)
			_geese.ShowAt(time);
		Rise(time);
		Follow(time, _field.Now[0]);
		_track.SeenFrom(_camera, time);
	}

	private void Rise(double time)
	{
		var up = Height(time);
		_track.Haze.Thin(Mathf.Lerp(0.9f, 0.45f, Ease(1, 26, time)));
		_mist.SetShaderParameter("bank", 0.060f * (1 - Ease(5, 40, time)));
		// A new sky costs something, so it is painted again only when one can see that the sun has moved.
		if (Math.Abs(up - _painted) < 0.012f)
			return;
		_painted = up;
		Risen = Ease(0.4, 5.8, Climb(time));
		var (light, toSun) = (Daylight.First.Toward(Daylight.Dawn, Risen), Daylight.Toward(Around, up));
		light.Paint(_air, toSun);
		(_sun.LightColor, _sun.LightEnergy, _sun.Basis) = (light.Sun, light.Strength * 1.25f, Basis.LookingAt(-toSun, Vector3.Up));
		// The mist does not get brighter with the sun, or it would burn out where one looks into it.
		_sun.LightVolumetricFogEnergy = 0.80f / _sun.LightEnergy;
	}

	private void Follow(double time, in Stance horse)
	{
		// The camera waits at its post until the horse is almost there, and then goes with it. From then on it drifts: a little
		// ahead of the horse, beside it, now low, now high, and never the same for long.
		var with = Ease(10, 24, time);
		var gap = _post - horse.Along;
		var ahead = 3.4 + with * (-1.2 + 2.4 * Math.Sin((time - 22) / 13.1));
		var lead = 0.5 * (gap + ahead + Math.Sqrt((gap - ahead) * (gap - ahead) + 12 * 12));
		var near = Ease(30, 4, gap);
		var eye = At(horse.Along + lead, Stand - 0.5 * with, 1.32 + with * (0.20 + 0.50 * Math.Sin(time / 9.7 + 2)));
		_camera.Fov = Mathf.Lerp(15, 34, near) + 3 * with * Mathf.Sin((float)time / 21.7f);
		_camera.LookAtFromPosition(eye, At(horse.Along + 0.3 * near, horse.Across, Mathf.Lerp(2.2f, 1.45f, near)));
		// The horse beside the words, and more sky than ground.
		var half = Mathf.Tan(Mathf.DegToRad(_camera.Fov) / 2);
		_camera.RotateObjectLocal(Vector3.Up, Mathf.Atan(Aside * half));
		_camera.RotateObjectLocal(Vector3.Right, Mathf.Atan(Mathf.Lerp(0.15f, 0.11f, with) * half));
		_fill.Basis = _camera.Basis * new Basis(Vector3.Right, -0.35f);
		_fill.LightEnergy = Mathf.Lerp(0.06f, 0.34f, near);

		var far = eye.DistanceTo(_field.Spot(horse)) / 14;
		Hooves = 0.75f / (1 + far * far) * (1 - Ease(9, 19, time));
	}
}
