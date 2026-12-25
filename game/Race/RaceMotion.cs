using System;
using HorseGame.Core;
using HorseGame.Core.Racing;
using HorseGame.Figures;

namespace HorseGame.Race;

/// <summary>Where one horse is at one moment of the race, and what it is doing.</summary>
public struct Stance
{
	/// <summary>The middle of the horse, along and across the track as <see cref="RacePath.Place"/> takes them.</summary>
	public double Along, Across;

	/// <summary>Radians: how far it points toward the outside, and how far it leans into the turn.</summary>
	public float Drift, Lean;
	public float Speed;
	public Moment Moment;
}

/// <summary>
/// How the horses of a recorded race move: strides, leads, lean, necks and the work of the riders, worked out once for the
/// whole race. Any moment can then be shown at any time, at any speed and backwards, and always looks the same.
/// The recording says where each nose is. The feet follow from the ground covered, so they never slide.
/// </summary>
public sealed class RaceMotion
{
	private const double Step = RaceRecording.FrameTime;

	/// <summary>After the recording ends the horses ease to a walk and go on walking.</summary>
	private const int PullUpFrames = 170;
	private const double WalkingPace = 1.7;

	/// <summary>Before the end of its race a horse is brought to the exact spot where its nose, in the pose of that stride, is on the wire.</summary>
	private const double SettleTime = 12;

	/// <summary>One horse at one frame.</summary>
	private struct Beat
	{
		public double Along, Across, Ground, Strides, Jump;
		public float Speed, Drift, Lean, Gallop, Walk, RightLead, Reach, Drive, Ease;
	}

	private readonly RaceRecording _recording;
	private readonly Beat[][] _beats;

	/// <summary>When the last frame is, with the horses at a walk.</summary>
	public double End { get; }

	/// <param name="figures">The horses, in the order of the recording. They are asked where their noses are.</param>
	public RaceMotion(RaceShow show, HorseFigure[] figures)
	{
		_recording = show.Recording;
		_beats = new Beat[_recording.Runners][];
		for (var i = 0; i < _beats.Length; i++)
			_beats[i] = new Runner(_recording, i, figures[i], Rng.Stream(0, "stride:" + show.Runners[i].Horse)).Beats;
		End = (_beats[0].Length - 1) * Step;
	}

	public Stance At(double time, int runner)
	{
		var beats = _beats[runner];
		var exact = Math.Max(0, time / Step);
		var i = Math.Min((int)exact, beats.Length - 2);
		var t = exact - i; // above 1 after the last frame: the walk goes on
		ref readonly var a = ref beats[i];
		ref readonly var b = ref beats[i + 1];
		var before = beats[Math.Max(0, i - 1)];
		var after = beats[Math.Min(beats.Length - 1, i + 2)];
		var f = (float)Math.Min(1, t);
		var along = t <= 1 ? Curve(before.Along, a.Along, b.Along, after.Along, t) : b.Along + (b.Along - a.Along) * (t - 1);
		// Strides keep pace with the ground covered inside the frame too.
		var share = b.Along - a.Along > 0.02 ? (along - a.Along) / (b.Along - a.Along) : t;
		return new Stance
		{
			Along = along,
			Across = Curve(before.Across, a.Across, b.Across, after.Across, Math.Min(1, t)),
			Drift = Mix(a.Drift, b.Drift, f), Lean = Mix(a.Lean, b.Lean, f), Speed = Mix(a.Speed, b.Speed, f),
			Moment = new Moment
			{
				Strides = a.Strides + (b.Strides - a.Strides) * share,
				Jump = a.Jump + (b.Jump - a.Jump) * share,
				Idle = time + runner * 1.37 + 60,
				Gallop = Mix(a.Gallop, b.Gallop, f), Walk = Mix(a.Walk, b.Walk, f), RightLead = Mix(a.RightLead, b.RightLead, f),
				Reach = Mix(a.Reach, b.Reach, f), Drive = Mix(a.Drive, b.Drive, f), Ease = Mix(a.Ease, b.Ease, f),
			},
		};
	}

	private static float Mix(float a, float b, float t) => a + (b - a) * t;

	private static double Curve(double p0, double p1, double p2, double p3, double t)
	{
		var (m1, m2) = ((p2 - p0) * 0.5, (p3 - p1) * 0.5);
		var (t2, t3) = (t * t, t * t * t);
		return (2 * t3 - 3 * t2 + 1) * p1 + (t3 - 2 * t2 + t) * m1 + (3 * t2 - 2 * t3) * p2 + (t3 - t2) * m2;
	}

	private static double Ease(double low, double high, double x)
	{
		var t = Math.Clamp((x - low) / (high - low), 0, 1);
		return t * t * (3 - 2 * t);
	}

	/// <summary>Works out the beats of one horse.</summary>
	private sealed class Runner
	{
		private readonly RaceRecording _recording;
		private readonly RacePath _path;
		private readonly int _index;
		private readonly HorseFigure _figure;
		private readonly double _rhythm, _carriage;
		private readonly double _noseStanding, _noseGalloping, _noseCantering, _noseWalking, _noseReach;

		public Beat[] Beats { get; }

		public Runner(RaceRecording recording, int index, HorseFigure figure, Rng rng)
		{
			(_recording, _path, _index, _figure) = (recording, recording.Path, index, figure);
			// Every horse has its own length of stride and carries its neck its own way.
			_rhythm = rng.Normal(1, 0.022, 0.95, 1.05);
			_carriage = rng.Normal(0, 0.055, -0.12, 0.12);
			_noseStanding = figure.NoseIn(new Moment { Idle = 0 });
			_noseGalloping = MeanNose(new Moment { Gallop = 1 });
			_noseCantering = MeanNose(new Moment());
			_noseWalking = MeanNose(new Moment { Walk = 1 });
			_noseReach = (MeanNose(new Moment { Gallop = 1, Reach = 0.1f }) - _noseGalloping) / 0.1;

			Beats = new Beat[recording.Frames.Count + PullUpFrames];
			Work();
			Travel(0);
			// Where in its stride will the horse be on the wire, and how far does that put its nose from the mean?
			// Moving it there changes the stride a little, so ask twice.
			// The event itself is written at the end of its step: the moment on the line is in its value.
			var home = _recording.Events.Find(e => e.Kind == RaceEventKind.Finish && e.Runner == index);
			var finish = home.Value + _recording.ClockStart;
			for (var round = 0; home.Time > 0 && round < 2; round++)
			{
				var i = Math.Min((int)(finish / Step), Beats.Length - 2);
				var t = finish / Step - i;
				var moment = Moment(Beats[i]);
				moment.Strides += (Beats[i + 1].Strides - Beats[i].Strides) * t;
				Travel(figure.NoseIn(moment) - Nose(Beats[i]), finish);
			}
		}

		private double MeanNose(Moment moment)
		{
			const int samples = 12;
			double sum = 0;
			for (var i = 0; i < samples; i++)
				sum += _figure.NoseIn(moment with { Jump = HorseFigure.JumpLength, Strides = (double)i / samples });
			return sum / samples;
		}

		private static Moment Moment(in Beat beat) => new()
		{
			Strides = beat.Strides, Jump = HorseFigure.JumpLength, Gallop = beat.Gallop, Walk = beat.Walk, RightLead = beat.RightLead, Reach = beat.Reach,
		};

		/// <summary>Where the nose is in front of the middle of the horse, taken over a whole stride.</summary>
		private double Nose(in Beat beat)
		{
			var running = _noseCantering + (_noseGalloping - _noseCantering) * beat.Gallop;
			return running + (_noseWalking - running) * beat.Walk + _noseReach * beat.Reach;
		}

		/// <summary>What rider and horse are doing, from the flags of the recording. None of it changes at once.</summary>
		private void Work()
		{
			var frames = _recording.Frames;
			var last = frames.Count - 1;
			var speed = (double)frames[last][_index].V;
			for (var i = 0; i < Beats.Length; i++)
			{
				var frame = frames[Math.Min(i, last)][_index];
				ref var beat = ref Beats[i];
				var done = frame.Flags.HasFlag(RunnerFlags.Finished);
				beat.RightLead = frame.Flags.HasFlag(RunnerFlags.RightLead) ? 1 : 0;
				beat.Drive = frame.Flags.HasFlag(RunnerFlags.Asked) && !done ? 1 : 0;
				// The rider sits still over the wire and stands up some strides after it.
				beat.Ease = i >= 9 && frames[Math.Min(i - 9, last)][_index].Flags.HasFlag(RunnerFlags.Finished) ? 1 : 0;
				var reach = _carriage;
				if (done)
					reach -= 0.12;
				else if (frame.Flags.HasFlag(RunnerFlags.Pulling))
					reach -= 0.20;
				else if (frame.Flags.HasFlag(RunnerFlags.Tiring))
					reach -= 0.10;
				else if (frame.Flags.HasFlag(RunnerFlags.Asked))
					reach += 0.09;
				beat.Reach = (float)reach;
				if (i > last)
					speed = Math.Max(WalkingPace, speed - 0.42 * Step);
				beat.Speed = i > last ? (float)speed : frame.V;
			}
			Smooth(3, (ref Beat b) => ref b.RightLead);
			Smooth(4, (ref Beat b) => ref b.Drive);
			Smooth(7, (ref Beat b) => ref b.Ease);
			Smooth(8, (ref Beat b) => ref b.Reach);
		}

		/// <summary>Where the horse is, and the strides that take it there.</summary>
		/// <param name="offset">How much further forward than on average the nose is on the wire.</param>
		/// <param name="finish">When this horse finishes.</param>
		private void Travel(double offset, double finish = double.MaxValue)
		{
			var frames = _recording.Frames;
			var last = frames.Count - 1;
			var size = _figure.Height;
			var start = frames[0][_index].S - _noseStanding;
			var fast = Beats[0];
			fast.Gallop = 1;
			var away = HorseFigure.JumpMetres * size + Nose(fast) - _noseStanding;     // the nose comes this far in the jump
			var (x0, z0, _) = _path.Place(start, frames[0][_index].D);
			for (var i = 0; i < Beats.Length; i++)
			{
				ref var beat = ref Beats[i];
				var frame = frames[Math.Min(i, last)][_index];
				var nose = i <= last ? frame.S : 0;
				var run = nose - frames[0][_index].S;
				beat.Across = frame.D;
				var jumping = i <= last ? Math.Clamp(run / away, 0, 1) : 1;
				var previous = i > 0 ? Beats[i - 1] : default;

				// A full gallop covers 7.1 m a stride, a canter 3.4. What the speed asks for lies between: a horse strides
				// out as it gathers speed and shortens as it tires.
				var stride = beat.Speed / (1.90 + 0.03 * beat.Speed) * _rhythm / size;
				var gallop = Math.Clamp((stride - HorseFigure.CanterStride) / (HorseFigure.GallopStride - HorseFigure.CanterStride), 0, 1);
				if (!frame.Flags.HasFlag(RunnerFlags.Finished))
				{
					// The jump ends in a full stretched stride, and the next strides are still great bounds.
					var bound = previous.Strides < 0.5 ? 1 - previous.Strides : 0.5 * (1 - Ease(1, 4, previous.Strides));
					gallop = Math.Max(gallop, bound);
				}
				beat.Gallop = (float)gallop;
				beat.Walk = (float)(1 - Ease(2.0, 4.2, beat.Speed));
				if (i <= last && nose < _path.Distance * 0.5)
					beat.Walk = 0;

				var settle = finish < double.MaxValue ? offset * Ease(finish - SettleTime, finish, i * Step) : 0;
				beat.Along = i <= last
					? nose - (_noseStanding + (Nose(beat) - _noseStanding) * jumping) - settle
					: previous.Along + beat.Speed * Step;

				var (x, z, heading) = _path.Place(beat.Along, beat.Across);
				var step = Math.Sqrt((x - x0) * (x - x0) + (z - z0) * (z - z0));
				(x0, z0) = (x, z);
				beat.Ground = previous.Ground + step;

				var leapt = HorseFigure.JumpMetres * size;
				if (beat.Ground < leapt)
				{
					// The jump covers 4 t² metres.
					beat.Jump = Math.Sqrt(beat.Ground / (4 * size));
					beat.Strides = 0;
				}
				else
				{
					beat.Jump = HorseFigure.JumpLength;
					var metres = HorseFigure.CanterStride + (HorseFigure.GallopStride - HorseFigure.CanterStride) * gallop;
					metres = (metres + (HorseFigure.WalkStride - metres) * beat.Walk) * size;
					beat.Strides = previous.Strides + (beat.Ground - Math.Max(previous.Ground, leapt)) / metres;
				}

				// How the track bends here, taken over a few lengths so that the horse goes into the turn smoothly.
				var bend = Turn(beat.Along - 14, beat.Along + 14) / 28;
				beat.Lean = (float)(0.62 * Math.Atan(beat.Speed * beat.Speed * bend / 9.81));
			}
			for (var i = 0; i < Beats.Length; i++)
			{
				var (a, b) = (Beats[Math.Max(0, i - 3)], Beats[Math.Min(Beats.Length - 1, i + 3)]);
				Beats[i].Drift = b.Along - a.Along > 1 ? (float)Math.Atan((b.Across - a.Across) / (b.Along - a.Along)) : 0;
			}
			Smooth(2, (ref Beat b) => ref b.Drift);
		}

		/// <summary>How far the track turns between two points. The heading starts again from 0 at the top of the stretch.</summary>
		private double Turn(double from, double to)
		{
			var turn = _path.Place(to, 0).Heading - _path.Place(from, 0).Heading;
			return turn < -Math.PI ? turn + 2 * Math.PI : turn;
		}

		private delegate ref float Part(ref Beat beat);

		/// <summary>Twice the mean over <paramref name="reach"/> frames to either side: no corners are left.</summary>
		private void Smooth(int reach, Part part)
		{
			var values = new float[Beats.Length];
			for (var round = 0; round < 2; round++)
			{
				for (var i = 0; i < values.Length; i++)
					values[i] = part(ref Beats[i]);
				for (var i = 0; i < values.Length; i++)
				{
					float sum = 0;
					for (var k = -reach; k <= reach; k++)
						sum += values[Math.Clamp(i + k, 0, values.Length - 1)];
					part(ref Beats[i]) = sum / (2 * reach + 1);
				}
			}
		}
	}
}
