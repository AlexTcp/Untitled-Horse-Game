using Godot;
using HorseGame.Core.Racing;
using HorseGame.Figures;

namespace HorseGame.Race;

/// <summary>The horses and riders of one race.</summary>
public sealed partial class RaceField : Node3D
{
	private RacePath _path;
	private RaceMotion _motion;
	private HorseFigure[] _horses;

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
			horse.Tack(runner.Number, runner.Blinkers);
			horse.Ride(runner.Silks);
			field.AddChild(horse);
		}
		field._motion = new RaceMotion(show, field._horses);
		return field;
	}

	/// <summary>Where one horse is at any time of the race, without showing it.</summary>
	public Stance At(double time, int runner) => _motion.At(time, runner);

	/// <summary>A point just over a rider's cap.</summary>
	public Vector3 Rider(int runner) => _horses[runner].Transform * new Vector3(0, 2.45f, 0.35f);

	public void ShowAt(double time)
	{
		for (var i = 0; i < _horses.Length; i++)
		{
			var stance = Now[i] = _motion.At(time, i);
			_horses[i].Transform = Place(stance);
			_horses[i].Show(stance.Moment);
			_horses[i].Blow(stance.Speed / 17, (float)time + i * 3.1f);
		}
	}

	/// <summary>Stands a horse on the track: facing the way it runs, turned a little when it drifts, leaning into the turns.</summary>
	private Transform3D Place(in Stance stance)
	{
		var (x, z, heading) = _path.Place(stance.Along, stance.Across);
		var facing = new Basis(Vector3.Up, (float)heading + Mathf.Pi / 2 - stance.Drift);
		return new Transform3D(facing * new Basis(Vector3.Back, -stance.Lean), new Vector3((float)x, 0, (float)z));
	}
}
