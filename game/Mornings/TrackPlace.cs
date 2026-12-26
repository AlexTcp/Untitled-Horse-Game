using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Content;
using HorseGame.Core.Racing;
using HorseGame.Figures;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Race.Scenery;

namespace HorseGame.Mornings;

/// <summary>One horse of a scene on the track.</summary>
/// <param name="Horse">Its place in the party.</param>
/// <param name="Along">Where it is when the scene begins, in metres along the course, and how far out from the inside rail.</param>
/// <param name="Pace">Metres a second at every moment of the scene.</param>
/// <param name="Doing">What horse and rider are about.</param>
public sealed record Mount(int Horse, double Along, Func<double, double> Across, Func<double, double> Pace, Func<double, RunnerFlags> Doing)
{
	/// <summary>The rider stands easy in the irons, as at a gallop.</summary>
	public const RunnerFlags Easy = RunnerFlags.Finished;

	/// <summary>The same from beginning to end.</summary>
	public Mount(int horse, double along, double across, double pace, RunnerFlags doing = Easy) : this(horse, along, _ => across, _ => pace, _ => doing) { }

	public bool Blinkers { get; init; }

	/// <summary>Which of the barn's riders is up. Below 0 for each horse another.</summary>
	public int Rider { get; init; } = -1;
}

/// <summary>
/// The racetrack of the meet soon after sunrise: mist on the infield, the stand empty, long light. Horses gallop and work on
/// the same course, with the same feet and dust, as in a race.
/// </summary>
public sealed partial class TrackPlace : Place
{
	/// <summary>Seconds a gallop has been going on when its scene begins: until then the dust behind it has risen.</summary>
	private const double Before = 5;

	private Racetrack _track;
	private RaceShow _show;

	/// <summary>The way round, from the gate in its chute.</summary>
	private RacePath Path => _show.Path;

	protected override Vector3 ToSun => _track.ToSun;
	protected override FogVolume Haze => _track.Haze;

	public static TrackPlace Of(TrackDef track, TimeOfYear year)
	{
		var place = new TrackPlace { Name = "Track" };
		// A distance that starts in the chute of the backstretch.
		var dirt = track.Courses.First(c => c.Surface == Surface.Dirt);
		place._show = RaceShow.Morning(track, year, dirt.Distances.First(d => new RacePath(dirt.Build(), d) is { Chute: > 60 } path && path.Place(0, 0).Z < 0));
		place.AddChild(place._track = Racetrack.Create(place._show));
		place._track.ShowAt(0, null, 0);
		place.SetUp();
		return place;
	}

	protected override void Seen(Camera3D camera, double time) => _track.SeenFrom(camera, time);

	// ---- Where things are ----

	/// <summary>Along the course: where the straights begin and how long they are, and the finish.</summary>
	private double Back => Path.Chute;
	private double Home => Path.StretchStart;
	private double Straight => Path.Course.Straight;
	private double Wire => Path.Distance;
	private double Width => Path.Course.Width;

	/// <summary>The middle of the course of one kind, in metres out from the inside rail of the dirt.</summary>
	private double Middle(Surface surface) => _track.Oval.Bands.Where(b => b.Surface == surface).Select(b => (b.From + b.To) / 2.0).FirstOrDefault(Width / 2);

	/// <summary>A place on the course: metres along it and out from the inside rail. Its Z is the way the horses run.</summary>
	private Transform3D Ground(double along, double across)
	{
		var (x, z, heading) = Path.Place(along, across);
		return new Transform3D(new Basis(Vector3.Up, (float)heading + Mathf.Pi / 2), new Vector3((float)x, 0, (float)z));
	}

	/// <summary>The same with a height.</summary>
	private Vector3 At(double along, double across, double up) => Ground(along, across).Origin + Vector3.Up * (float)up;

	/// <summary>Somebody on the course or beside it. 0 faces the way the horses run, 90 the inside rail, -90 the stand.</summary>
	private Transform3D Beside(double along, double across, float facing) => Ground(along, across) * new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(facing)), Vector3.Zero);

	// ---- The camera ----

	/// <summary>Goes along with a horse, as from a car on the course.</summary>
	/// <param name="ahead">How far ahead of it the camera is, in metres along the course.</param>
	/// <param name="across">How far out from the inside rail, and how high.</param>
	/// <param name="lead">How far ahead of its middle the camera looks, and how high.</param>
	private View Along(RaceField field, double time, double ahead, double across, double up, float fov, double lead = 0, double aim = 1.35, int runner = 0)
	{
		var stance = field.At(time + Before, runner);
		return new View(At(stance.Along + ahead, across, up), At(stance.Along + lead, stance.Across, aim), fov);
	}

	/// <summary>Stands still and turns with a horse.</summary>
	private View From(Vector3 eye, RaceField field, double time, float fov, double lead = 0, double aim = 1.35, int runner = 0)
	{
		var stance = field.At(time + Before, runner);
		return new View(eye, At(stance.Along + lead, stance.Across, aim), fov);
	}

	/// <summary>A place from which something is seen right against the sun, or so many degrees beside it.</summary>
	private Vector3 Against(Vector3 seen, float far, float up, float beside = 0)
	{
		var away = new Vector3(-ToSun.X, 0, -ToSun.Z).Normalized().Rotated(Vector3.Up, Mathf.DegToRad(beside));
		return new Vector3(seen.X, up, seen.Z) + away * far;
	}

	// ---- Horses ----

	/// <summary>A horse of the party with its morning rider up, at a walk or a trot along the course.</summary>
	/// <param name="wrongWay">Against the way they race, as horses jog in the mornings.</param>
	private HorseFigure Jogs(Scene scene, Party party, int horse, double from, double across, double pace, bool trot, bool wrongWay, int rider = 0)
	{
		var turn = new Transform3D(new Basis(Vector3.Up, wrongWay ? Mathf.Pi : 0), Vector3.Zero);
		var figure = Goes(scene, party.Saddled(horse, rider), gone => Ground(from + (wrongWay ? -gone : gone), across) * turn, pace, trot, start: horse * 0.7);
		Breathes(figure, trot ? 0.76 : 1.9, pace, start: horse * 0.3);
		return figure;
	}

	/// <summary>Sends horses round. The scene gets their movements; what comes back tells where each is.</summary>
	/// <param name="surface">The kind of course under them.</param>
	private RaceField Gallop(Scene scene, Party party, Surface surface, params Mount[] mounts)
	{
		var recording = new RaceRecording(On(surface), mounts.Length);
		var frames = (int)Math.Round((Before + scene.Seconds + 1) / RaceRecording.FrameTime);
		var places = mounts.Select(m => m.Along - Run(m, -Before, 0)).ToArray();
		for (var i = 0; i <= frames; i++)
		{
			var time = i * RaceRecording.FrameTime - Before;
			recording.Frames.Add([.. mounts.Select((m, k) => new RunnerFrame { S = (float)places[k], D = (float)m.Across(time), V = (float)m.Pace(time), Reserve = 1, Effort = 0.6f, Flags = m.Doing(time) })]);
			for (var k = 0; k < mounts.Length; k++)
				places[k] += Run(mounts[k], time, time + RaceRecording.FrameTime);
		}
		return Runs(scene, recording, [.. mounts.Select((m, k) => party.Out(m.Horse, m.Rider < 0 ? k : m.Rider, m.Blinkers))], Before);
	}

	/// <summary>A gate on the course, some of its stalls taken. It opens at a moment of the scene.</summary>
	/// <param name="late">Seconds they stand before the open doors.</param>
	private RaceField Breaks(Scene scene, Party party, double along, double across, double opens, double late, int stalls, params int[] taken)
	{
		var recording = new RaceRecording(On(Surface.Dirt), taken.Length);
		double Pace(double t) => t < 0.8 ? 8 * t : 16.2 - 9.8 * Math.Exp(-(t - 0.8) / 2.1);
		double D(int stall) => across + stall * RaceSim.StallWidth;
		var place = along;
		for (var time = 0.0; time < scene.Seconds + 1; time += RaceRecording.FrameTime)
		{
			recording.Frames.Add([.. taken.Select(stall => new RunnerFrame { S = (float)place, D = (float)D(stall), V = (float)Pace(time), Reserve = 1, Effort = 0.8f, Flags = time < 0.05 ? RunnerFlags.InGate : RunnerFlags.Asked })]);
			place += Pace(time + RaceRecording.FrameTime / 2) * RaceRecording.FrameTime;
		}
		// The gate has more stalls than there are horses this morning.
		var frame = new RaceRecording(recording.Path, stalls);
		frame.Frames.Add([.. Enumerable.Range(0, stalls).Select(i => new RunnerFrame { S = (float)along, D = (float)D(i) })]);
		var gate = Put(Gate.Create(new RaceShow { Recording = frame, Runners = [.. Enumerable.Range(1, stalls).Select(i => new ShowRunner { Number = i })] }));
		scene.Acts.Add(time => gate.ShowAt(time - opens));
		return Runs(scene, recording, [.. taken.Select((_, k) => party.Out(k, k))], -opens - late);
	}

	/// <summary>The course as it is, but with the ground they run on: a turf course lies some way in from the dirt.</summary>
	private RacePath On(Surface surface)
	{
		var course = Path.Course;
		return new RacePath(new Course { Surface = surface, Furlongs = course.Furlongs, TurnRadius = course.TurnRadius, Stretch = course.Stretch, Width = course.Width }, Path.Furlongs);
	}

	private RaceField Runs(Scene scene, RaceRecording recording, List<ShowRunner> runners, double before)
	{
		if (runners.Count == 0)
			return null;
		var show = new RaceShow { Recording = recording, Track = _show.Track, Courses = _show.Courses, Going = _show.Going, Sky = _show.Sky, Occasion = 0, Year = _show.Year, Runners = runners };
		var field = Put(RaceField.Create(show));
		var kickback = Put(Kickback.Create(show, field, _track));
		scene.Acts.Add(time =>
		{
			field.ShowAt(time + before);
			kickback.ShowAt(time + before);
		});
		for (var i = 0; i < runners.Count; i++)
		{
			var runner = i;
			Vapour.Breath(time =>
			{
				var stance = field.At(time + before, runner);
				return field.Ground(stance.Along, stance.Across) * new Transform3D(new Basis(Vector3.Right, 0.5f), new Vector3(0, 1.52f, 1.86f));
			}, 0.49, 0.34f, i * 0.21, lasts: 0.55);
		}
		return field;
	}

	/// <summary>How far a horse comes between two moments.</summary>
	private static double Run(Mount mount, double from, double to)
	{
		const int steps = 8;
		double run = 0;
		for (var i = 0; i < steps; i++)
			run += mount.Pace(from + (to - from) * (i + 0.5) / steps);
		return run * (to - from) / steps;
	}
}
