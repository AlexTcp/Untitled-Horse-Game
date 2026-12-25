using System;
using System.Linq;
using HorseGame.Core.Racing;

namespace HorseGame.Race;

/// <summary>
/// How worked up the crowd is, from 0 to 1: a stir when the gate opens, some cheers as the field comes past the first
/// time, then a roar that grows from the turn for home to the wire and dies down after it.
/// </summary>
public sealed class Mood
{
	private const double Step = 0.25;
	private const int Before = 40;            // steps that lie before the start

	private readonly float[] _levels;

	public Mood(RaceShow show)
	{
		var recording = show.Recording;
		var path = recording.Path;
		var wire = show.Result.FinalTime + recording.ClockStart;
		// A close finish keeps them on their feet to the last yard.
		var close = 1 - Math.Clamp(show.Result.Runners.Count > 1 ? show.Result.Runners[1].Behind / 6 : 1, 0, 1);
		var firstPass = path.Distance - Units.Metres(path.Course.Furlongs);
		_levels = new float[Before + (int)((wire + 40) / Step)];
		for (var i = 0; i < _levels.Length; i++)
		{
			var time = (i - Before) * Step;
			var run = time < 0 ? -100 : recording.Frames[Math.Min((int)(time / RaceRecording.FrameTime), recording.Frames.Count - 1)].Max(r => (double)r.S);
			var level = 0.12;
			if (time >= 0)
				level = 0.16 + 0.24 * Math.Exp(-time / 3) + 0.30 * Math.Exp(-Math.Pow((run - firstPass) / 90, 2));
			if (time >= wire)
				level = 0.30 + (0.70 - 0.12 * (1 - close)) * Math.Exp(-(time - wire) / 5);
			else if (run > path.StretchStart - 260)
				level = Math.Max(level, 0.22 + (0.78 - 0.12 * (1 - close)) * Math.Pow(Math.Clamp((run - path.StretchStart + 260) / (path.Distance - path.StretchStart + 200), 0, 1), 1.3));
			_levels[i] = (float)level;
		}
	}

	public float At(double time)
	{
		var exact = Math.Clamp(time / Step + Before, 0, _levels.Length - 1.001);
		var i = (int)exact;
		return _levels[i] + (_levels[i + 1] - _levels[i]) * (float)(exact - i);
	}
}
