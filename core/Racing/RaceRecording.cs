using System;
using System.Collections.Generic;

namespace HorseGame.Core.Racing;

public enum RaceEventKind
{
	/// <summary>The gate opens.</summary>
	Off,
	SlowStart,
	/// <summary>A horse takes the lead.</summary>
	Lead,
	Bumped,
	/// <summary>Stuck behind horses with nowhere to go for a while.</summary>
	Blocked,
	/// <summary>A way through opens after being stuck.</summary>
	Clear,
	/// <summary>The rider asks for the run.</summary>
	Asked,
	/// <summary>Fighting the rider early.</summary>
	Pulling,
	/// <summary>The reserve is nearly gone.</summary>
	Tiring,
	/// <summary>The leader reaches a point of call. Value is the time.</summary>
	Call,
	Finish,
}

public readonly record struct RaceEvent(double Time, RaceEventKind Kind, int Runner, double Value = 0);

/// <summary>What was happening to a horse in one frame.</summary>
[Flags]
public enum RunnerFlags : byte
{
	None = 0,
	Blocked = 1,
	Asked = 2,
	Tiring = 4,
	Covered = 8,
	Pulling = 16,
	/// <summary>Leading with the right legs, as on the straights. Otherwise the left lead of the turns.</summary>
	RightLead = 32,
	Finished = 64,
	InGate = 128,
}

/// <summary>One horse at one moment.</summary>
public struct RunnerFrame
{
	/// <summary>Metres run along the measured line.</summary>
	public float S;
	/// <summary>Metres out from the inside rail.</summary>
	public float D;
	/// <summary>Speed over the ground, m/s.</summary>
	public float V;
	/// <summary>Share of the reserve left, 0 to 1.</summary>
	public float Reserve;
	/// <summary>How hard the horse is trying: speed against its limit, 0 to 1.</summary>
	public float Effort;
	public RunnerFlags Flags;
}

/// <summary>A race as it was run, frame by frame. The race view, the map, the caller and the chart all read this.</summary>
public sealed class RaceRecording(RacePath path, int runners)
{
	public const double FrameTime = RaceSim.Step;

	public RacePath Path { get; } = path;
	public int Runners { get; } = runners;
	public List<RunnerFrame[]> Frames { get; } = [];
	public List<RaceEvent> Events { get; } = [];

	/// <summary>When the first horse passed the run-up and the official clock started.</summary>
	public double ClockStart { get; set; }

	/// <summary>Time of the last frame. Frame 0 is the moment the gate opens.</summary>
	public double Duration => (Frames.Count - 1) * FrameTime;

	/// <summary>A horse at any moment, smooth between frames.</summary>
	public RunnerFrame At(double time, int runner)
	{
		var exact = Math.Clamp(time / FrameTime, 0, Frames.Count - 1);
		var i = Math.Min((int)exact, Frames.Count - 2);
		if (i < 0)
			return Frames[0][runner];
		var t = (float)(exact - i);
		var a = Frames[i][runner];
		var b = Frames[i + 1][runner];
		var before = Frames[Math.Max(0, i - 1)][runner];
		var after = Frames[Math.Min(Frames.Count - 1, i + 2)][runner];
		var frame = t < 0.5f ? a : b;
		frame.S = Curve(before.S, a.S, b.S, after.S, t);
		frame.D = Curve(before.D, a.D, b.D, after.D, t);
		frame.V = a.V + (b.V - a.V) * t;
		frame.Reserve = a.Reserve + (b.Reserve - a.Reserve) * t;
		frame.Effort = a.Effort + (b.Effort - a.Effort) * t;
		return frame;
	}

	/// <summary>Catmull-Rom, so that motion has no corners at the frames.</summary>
	private static float Curve(float p0, float p1, float p2, float p3, float t)
	{
		var m1 = (p2 - p0) * 0.5f;
		var m2 = (p3 - p1) * 0.5f;
		var t2 = t * t;
		var t3 = t2 * t;
		return (2 * t3 - 3 * t2 + 1) * p1 + (t3 - 2 * t2 + t) * m1 + (-2 * t3 + 3 * t2) * p2 + (t3 - t2) * m2;
	}
}
