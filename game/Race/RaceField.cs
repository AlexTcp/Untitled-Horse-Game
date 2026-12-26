using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Figures;
using HorseGame.Race.Scenery;

namespace HorseGame.Race;

/// <summary>The horses and riders of one race.</summary>
public sealed partial class RaceField : Node3D
{
	/// <summary>The render layer of horses and riders, for a light of their own.</summary>
	public const uint Layer = 2;

	private RacePath _path;
	private RaceMotion _motion;
	private HorseFigure[] _horses;

	// On a wet track: how muddy every runner is after each frame of the race, and what it shows now.
	private float[][] _mud;
	private float[] _worn;
	private float _wet;

	/// <summary>How they walk past the stand before the great race. Null on other days.</summary>
	public Parade Parade { get; private set; }

	/// <summary>Where every horse is now, in post order.</summary>
	public Stance[] Now { get; private set; }

	/// <summary>When the last of them has come down to a walk.</summary>
	public double End => _motion.End;

	public static RaceField Create(RaceShow show)
	{
		var field = new RaceField { Name = "Field", _path = show.Recording.Path, _horses = new HorseFigure[show.Runners.Count], Now = new Stance[show.Runners.Count] };
		for (var i = 0; i < field._horses.Length; i++)
		{
			var runner = show.Runners[i];
			var horse = field._horses[i] = HorseFigure.Create(runner.Look);
			horse.Tack(runner.Number, Gear.Of(runner.Look, runner.Silks, runner.Blinkers));
			horse.Ride(runner.Silks, runner.Jockey, runner.Number == 0 ? Riding.Work : Riding.Race);
			foreach (var mesh in horse.FindChildren("*", nameof(MeshInstance3D), true, false))
				((MeshInstance3D)mesh).Layers |= Layer;
			field.AddChild(horse);
		}
		field._motion = new RaceMotion(show, field._horses);
		if (show.Occasion >= 3)
			field.Parade = new Parade(show, field._horses);
		var wetness = Racetrack.Wetness(show.Going);
		field._wet = show.Rain ? 0.9f : 0.35f * wetness;
		if (wetness > 0.4f)
			field.Splash(show.Recording, wetness);
		foreach (var horse in field._horses)
			horse.Soak(field._wet, 0);
		return field;
	}

	/// <summary>Those who run behind others come home covered in mud; the leader's silks stay clean.</summary>
	private void Splash(RaceRecording race, float wetness)
	{
		(_mud, _worn) = (new float[race.Frames.Count][], new float[_horses.Length]);
		for (var frame = 0; frame < _mud.Length; frame++)
		{
			var mud = _mud[frame] = new float[_horses.Length];
			for (var i = 0; i < mud.Length; i++)
			{
				var me = race.Frames[frame][i];
				var hit = me.V > 6 ? 0.05 : 0;
				for (var other = 0; other < mud.Length; other++)
				{
					var before = race.Frames[frame][other];
					var gap = before.S - me.S - Units.Length;
					if (gap is > 0 and < 9 && Math.Abs(before.D - me.D) < 1.4)
						hit += 0.5 * (1 - gap / 9);
				}
				var worn = frame > 0 ? _mud[frame - 1][i] : 0;
				// Clean cloth takes it quickly, muddy cloth hardly more.
				mud[i] = worn + (float)(Math.Min(hit, 0.7) * 0.1 / 14) * wetness * (1 - worn);
			}
		}
	}

	/// <summary>Gives a horse another number.</summary>
	public void Wear(int runner, int number) => _horses[runner].Number(number);

	/// <summary>The mud of this track.</summary>
	public void Earth(Color mud)
	{
		foreach (var horse in _horses)
			horse.Earth(mud);
	}

	/// <summary>Where one horse is at any time of the race, without showing it.</summary>
	public Stance At(double time, int runner) => _motion.At(time, runner);

	/// <summary>A point just over a rider's cap.</summary>
	public Vector3 Rider(int runner) => _horses[runner].Transform * new Vector3(0, 2.45f, 0.35f);

	public void ShowAt(double time)
	{
		for (var i = 0; i < _horses.Length; i++)
		{
			var stance = Now[i] = Parade?.On(time) == true ? Parade.At(time, i) : _motion.At(time, i);
			_horses[i].Transform = Place(stance);
			_horses[i].Show(stance.Moment);
			_horses[i].Blow(stance.Speed / 17, (float)time + i * 3.1f);
			if (_mud == null)
				continue;
			var mud = _mud[Math.Clamp((int)(time / RaceRecording.FrameTime), 0, _mud.Length - 1)][i];
			if (Math.Abs(mud - _worn[i]) > 0.01f)
				_horses[i].Soak(_wet, _worn[i] = mud);
		}
	}

	/// <summary>Every step one horse takes in this race.</summary>
	public List<Footfall> Steps(int runner) => _motion.Steps(runner);

	/// <summary>The place in the world where a horse stands.</summary>
	public Vector3 Spot(in Stance stance) => Ground(stance.Along, stance.Across).Origin;

	/// <summary>A place on the course, its Z the way the horses run.</summary>
	public Transform3D Ground(double along, double across)
	{
		var (x, z, heading) = _path.Place(along, across);
		return new Transform3D(new Basis(Vector3.Up, (float)heading + Mathf.Pi / 2), new Vector3((float)x, 0, (float)z));
	}

	/// <summary>Stands a horse on the track: facing the way it runs, turned a little when it drifts, leaning into the turns.</summary>
	private Transform3D Place(in Stance stance)
	{
		var ground = Ground(stance.Along, stance.Across);
		return new Transform3D(ground.Basis * new Basis(Vector3.Up, -stance.Drift) * new Basis(Vector3.Back, -stance.Lean), ground.Origin);
	}
}
