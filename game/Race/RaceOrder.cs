using System;
using HorseGame.Core.Racing;

namespace HorseGame.Race;

/// <summary>Who lies where at one moment of the race. The strip of names, the tote board and the caller all read it here.</summary>
public sealed class RaceOrder
{
	/// <summary>Metres run from which there are places to speak of.</summary>
	private const double Underway = 4;

	private readonly RaceShow _show;
	private readonly (int Runner, double Run)[] _noses;
	private readonly double _wire, _pace;       // when the winner got there, and how fast

	/// <summary>The runners from first to last.</summary>
	public int[] Runners { get; }

	/// <summary>By runner: its place, 0 for the first, and how many lengths it is behind the leader.</summary>
	public int[] Place { get; }
	public double[] Behind { get; }

	/// <summary>Metres the leader has run along the course, no more than its length.</summary>
	public double Leader { get; private set; }

	/// <summary>False while the field stands in the gate.</summary>
	public bool Started { get; private set; }

	public RaceOrder(RaceShow show)
	{
		_show = show;
		var count = show.Runners.Count;
		(_noses, Runners, Place, Behind) = (new (int, double)[count], new int[count], new int[count], new double[count]);
		var winner = show.Result.Runners[0];
		_wire = winner.Time + show.Recording.ClockStart;
		_pace = show.Recording.At(_wire, winner.Index).V;
	}

	public void Update(double time)
	{
		var recording = _show.Recording;
		for (var i = 0; i < _noses.Length; i++)
			_noses[i] = (i, recording.At(Math.Max(0, time), i).S);
		// Once over the wire a horse keeps the place it finished in.
		var results = _show.Result.Runners;
		foreach (var result in results)
			if (time >= result.Time + recording.ClockStart)
				_noses[result.Index].Run = 1e6 - result.Position;
		Array.Sort(_noses, static (a, b) => b.Run != a.Run ? b.Run.CompareTo(a.Run) : a.Runner.CompareTo(b.Runner));
		// The rest are measured against a winner who runs on at the same pace, whatever it does after the wire.
		var front = time >= _wire ? recording.Path.Distance + (time - _wire) * _pace : _noses[0].Run;
		Leader = Math.Min(front, recording.Path.Distance);
		Started = _noses[0].Run > recording.Frames[0][0].S + Underway;
		for (var place = 0; place < _noses.Length; place++)
		{
			var (runner, run) = _noses[place];
			(Runners[place], Place[runner]) = (runner, place);
			// While they run, level is a nose: a dead heat is for the judges to call.
			Behind[runner] = run > 1e5 ? results[place].Behind : place == 0 ? 0 : Math.Max(0.02, (front - run) / Units.Length);
		}
	}
}
