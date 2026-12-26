using System;
using HorseGame.Figures;

namespace HorseGame.Race;

/// <summary>
/// Before the great race the runners walk past the stand in the order of their numbers, behind an outrider, and the
/// camera looks at them one after the other. They go the other way than they will run, as is the custom.
/// </summary>
public sealed class Parade
{
	/// <summary>Metres a second, and from one horse to the next.</summary>
	private const double Pace = 1.5, Gap = 4.9;

	/// <summary>Seconds for each horse, and before the first and after the last.</summary>
	private const double Each = 1.45, First = 1.5, Last = 0.8;

	/// <summary>How far out from the inside rail they walk.</summary>
	public const double Across = 6.6;

	private readonly double _from, _middle;
	private readonly int _count;
	private readonly double[] _strides;

	/// <summary>Seconds it takes.</summary>
	public double Length => First + Each * _count + Last;

	/// <param name="figures">The horses in the order of their numbers.</param>
	public Parade(RaceShow show, HorseFigure[] figures)
	{
		_count = figures.Length;
		_strides = Array.ConvertAll(figures, f => HorseFigure.WalkStride * f.Height);
		_from = -Director.ToTheGate - Length;
		// The middle one is before the middle of the stand when its turn comes.
		_middle = show.Recording.Path.Distance - 13 + Pace * Length / 2 - Gap * (_count - 1) / 2;
	}

	/// <summary>Whether they are walking at this time of the race.</summary>
	public bool On(double time) => time >= _from && time < -Director.ToTheGate;

	/// <summary>Where a runner is. -1 is the pony in front of them.</summary>
	public Stance At(double time, int runner)
	{
		var gone = Pace * (time - _from);
		var stride = runner < 0 ? HorseFigure.WalkStride * 0.93 : _strides[runner];
		return new Stance
		{
			Along = _middle - gone + Gap * runner, Across = Across + 0.35 * Math.Sin(runner * 2.4), Drift = MathF.PI, Speed = (float)Pace,
			Moment = new Moment { Strides = gone / stride + runner * 0.37 + 9, Jump = HorseFigure.JumpLength, Idle = time + 90 + runner * 1.7, Length = (float)HorseFigure.WalkStride, Walk = 1, Sit = 1, Reach = -0.10f + 0.05f * MathF.Sin(runner * 1.9f) },
		};
	}

	/// <summary>Who is before the camera, counted in runners: 2.5 when it looks at the middle of the third.</summary>
	public double Seen(double time) => Math.Clamp((time - _from - First) / Each, -0.2, _count - 0.35);

	/// <summary>Where the camera looks, along the course.</summary>
	public double Focus(double time) => _middle - Pace * (time - _from) + Gap * (Seen(time) - 0.5);
}
