using System;
using System.Collections.Generic;
using System.Linq;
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

/// <summary>One step of one horse: where a hoof comes down, and when it does and leaves again.</summary>
/// <param name="Along">The middle of the hoof, along and across the track.</param>
public readonly record struct Footfall(int Runner, double Down, double Off, double Along, double Across, float Drift, float Speed, bool Fore);

/// <summary>
/// How the horses of a recorded race move: strides, leads, lean, necks and the work of the riders, worked out once for the
/// whole race. Any moment can then be shown at any time, at any speed and backwards, and always looks the same.
/// The recording says where each nose is. The feet follow from the ground covered, so they never slide.
/// </summary>
public sealed class RaceMotion
{
	private const double Step = RaceRecording.FrameTime;

	/// <summary>After the recording ends the horses ease to a walk and go on walking.</summary>
	private const int PullUpFrames = 220;
	private const double WalkingPace = 1.7, PullUp = 0.55;

	/// <summary>Before the end of its race a horse is brought to the exact spot where its nose, in the pose of that stride, is on the wire.</summary>
	private const double SettleTime = 12;

	/// <summary>One horse at one frame.</summary>
	private struct Beat
	{
		public double Along, Across, Ground, Strides, Jump;
		public float Speed, Drift, Lean, Length, Gallop, Walk, Reach, Drive, Ease;
		public bool RightLead;
	}

	private readonly RaceRecording _recording;
	private readonly Runner[] _runners;

	/// <summary>When the last frame is, with the horses at a walk.</summary>
	public double End { get; }

	/// <param name="figures">The horses, in the order of the recording. They are asked where their noses are.</param>
	public RaceMotion(RaceShow show, HorseFigure[] figures)
	{
		_recording = show.Recording;
		_runners = new Runner[_recording.Runners];
		var aside = OffTheHeels(_recording);
		for (var i = 0; i < _runners.Length; i++)
			_runners[i] = new Runner(_recording, i, aside[i], figures[i], Rng.Stream(0, "stride:" + show.Runners[i].Horse));
		End = (_runners[0].Beats.Length - 1) * Step;
	}

	/// <summary>
	/// The recording lets a horse tuck in right behind another. Its rider keeps it half a horse to the side then, off the
	/// heels in front. For every runner and frame: how far, in metres, toward the outside.
	/// </summary>
	private static float[][] OffTheHeels(RaceRecording recording)
	{
		const double aside = 0.55, near = 2.8, clear = 4.6, beside = 1.05;
		var aways = new float[recording.Runners][];
		for (var i = 0; i < aways.Length; i++)
		{
			var away = aways[i] = new float[recording.Frames.Count];
			var (followed, side) = (-1, 1);
			for (var frame = 0; frame < away.Length; frame++)
			{
				var field = recording.Frames[frame];
				var me = field[i];
				var (ahead, gap) = (-1, clear);
				for (var o = 0; o < field.Length; o++)
					if (o != i && field[o].S - me.S > 1.5 && field[o].S - me.S < gap && Math.Abs(field[o].D - me.D) < aside)
						(ahead, gap) = (o, field[o].S - me.S);
				if (ahead < 0)
				{
					followed = -1;
					continue;
				}
				// The room between the rail or a neighbour on the inside, and a neighbour on the outside.
				var (inside, outside) = (me.D - 0.75, recording.Path.Course.Width - 1 - me.D);
				for (var o = 0; o < field.Length; o++)
					if (o != i && o != ahead && Math.Abs(field[o].S - me.S) < 3.2)
						if (field[o].D > me.D)
							outside = Math.Min(outside, field[o].D - me.D - beside);
						else
							inside = Math.Min(inside, me.D - field[o].D - beside);
				var over = me.D - field[ahead].D;
				if (ahead != followed)
					(followed, side) = (ahead, Math.Abs(over) > 0.15 ? Math.Sign(over) : outside > inside ? 1 : -1);
				var room = Math.Max(0, side > 0 ? outside : inside);
				away[frame] = (float)(side * Math.Min(room, (aside - side * over) * (1 - Ease(near, clear, gap))));
			}
			Smooth(away, 9);
		}
		return aways;
	}

	/// <summary>Twice the mean over <paramref name="reach"/> frames to either side: no corners are left.</summary>
	private static void Smooth(float[] values, int reach)
	{
		for (var round = 0; round < 2; round++)
		{
			var old = (float[])values.Clone();
			for (var i = 0; i < values.Length; i++)
			{
				float sum = 0;
				for (var k = -reach; k <= reach; k++)
					sum += old[Math.Clamp(i + k, 0, old.Length - 1)];
				values[i] = sum / (2 * reach + 1);
			}
		}
	}

	public Stance At(double time, int runner)
	{
		var beats = _runners[runner].Beats;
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
		var strides = a.Strides + (b.Strides - a.Strides) * share;
		return new Stance
		{
			Along = along,
			Across = Curve(before.Across, a.Across, b.Across, after.Across, Math.Min(1, t)),
			Drift = Mix(a.Drift, b.Drift, f), Lean = Mix(a.Lean, b.Lean, f), Speed = Mix(a.Speed, b.Speed, f),
			Moment = new Moment
			{
				Strides = strides,
				Jump = a.Jump + (b.Jump - a.Jump) * share,
				Idle = time + runner * 1.37 + 60,
				Length = Mix(a.Length, b.Length, f), Gallop = Mix(a.Gallop, b.Gallop, f), Walk = Mix(a.Walk, b.Walk, f), RightLead = _runners[runner].RightLead(strides),
				Reach = Mix(a.Reach, b.Reach, f), Drive = Mix(a.Drive, b.Drive, f), Ease = Mix(a.Ease, b.Ease, f),
			},
		};
	}

	/// <summary>In a stride on the left lead: when each hoof lands, and which it is. Legs as <see cref="HorseFigure.Footing"/> has them.</summary>
	private static readonly (double Lands, int Leg)[] Falls = [(0, 3), (0.11, 2), (0.31, 1), (0.45, 0)];
	private const double OnTheGround = 0.20;

	/// <summary>The push out of the gate: this long after it opens, this far behind the middle of the horse.</summary>
	private const double Push = 0.30, PushFrom = -0.9;

	/// <summary>Every step one horse takes from the gate until it walks.</summary>
	public List<Footfall> Steps(int runner)
	{
		var (beats, figure) = (_runners[runner].Beats, _runners[runner].Figure);
		var steps = new List<Footfall>();
		var gate = At(0, runner);
		foreach (var side in new[] { -0.13, 0.13 })
			steps.Add(new Footfall(runner, 0, Push, gate.Along + PushFrom, gate.Across + side, 0, 18, false));
		foreach (var (lands, leg) in Falls)
		{
			var i = 0;
			double When(double strides)
			{
				while (i < beats.Length - 2 && beats[i + 1].Strides <= strides)
					i++;
				var (a, b) = (beats[i].Strides, beats[i + 1].Strides);
				return (i + (b > a ? Math.Clamp((strides - a) / (b - a), 0, 1) : 0)) * Step;
			}
			for (var stride = 0; stride + lands + OnTheGround < beats[^1].Strides; stride++)
			{
				var (down, middle, off) = (When(stride + lands), When(stride + lands + OnTheGround / 2), When(stride + lands + OnTheGround));
				var stance = At(middle, runner);
				// On the other lead the legs change sides.
				var outer = leg % 2 == 1 != stance.Moment.RightLead > 0.5f;
				steps.Add(new Footfall(runner, down, off, stance.Along + figure.Footing(leg), stance.Across + (outer ? 0.11 : -0.11), stance.Drift, stance.Speed, leg < 2));
			}
		}
		return steps;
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
		private readonly float[] _aside;
		private readonly HorseFigure _figure;
		private readonly double _rhythm, _carriage;
		private readonly double _noseStanding, _noseGalloping, _noseCantering, _noseWalking, _noseReach;

		private readonly List<bool> _leads = [];

		public Beat[] Beats { get; }

		public HorseFigure Figure => _figure;

		public Runner(RaceRecording recording, int index, float[] aside, HorseFigure figure, Rng rng)
		{
			(_recording, _path, _index, _aside, _figure) = (recording, recording.Path, index, aside, figure);
			// Every horse has its own length of stride and carries its neck its own way.
			_rhythm = rng.Normal(0.98, 0.014, 0.945, 1);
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
				moment.RightLead = RightLead(moment.Strides);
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
			Strides = beat.Strides, Jump = HorseFigure.JumpLength, Gallop = beat.Gallop, Walk = beat.Walk, Reach = beat.Reach,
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
			// After the recording they slow down together, and each soon goes at the pace of the others: nobody runs up on
			// the horse in front.
			var pack = frames[last].Average(r => (double)r.V);
			var own = frames[last][_index].V - pack;
			for (var i = 0; i < Beats.Length; i++)
			{
				var frame = frames[Math.Min(i, last)][_index];
				ref var beat = ref Beats[i];
				var done = frame.Flags.HasFlag(RunnerFlags.Finished);
				beat.RightLead = frame.Flags.HasFlag(RunnerFlags.RightLead) && !done;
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
					(pack, own) = (Math.Max(WalkingPace, pack - PullUp * Step), own * 0.92);
				beat.Speed = i > last ? (float)(pack + own) : frame.V;
			}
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
			var (x0, z0, _) = _path.Place(start, frames[0][_index].D + _aside[0]);
			for (var i = 0; i < Beats.Length; i++)
			{
				ref var beat = ref Beats[i];
				var frame = frames[Math.Min(i, last)][_index];
				var nose = i <= last ? frame.S : 0;
				var run = nose - frames[0][_index].S;
				beat.Across = frame.D + _aside[Math.Min(i, last)];
				var jumping = i <= last ? Math.Clamp(run / away, 0, 1) : 1;
				var previous = i > 0 ? Beats[i - 1] : default;

				// Strides come a little quicker with speed but mostly they grow longer, up to the full gallop. From there on
				// only their number rises. The first ones out of the gate are great bounds. A horse in a race gallops, however
				// tired: canter and walk come in as it pulls up.
				var home = frame.Flags.HasFlag(RunnerFlags.Finished);
				beat.Gallop = home ? (float)Ease(5.5, 9, beat.Speed) : 1;
				beat.Walk = home ? (float)(1 - Ease(2.0, 4.2, beat.Speed)) : 0;
				var often = 1.65 + 0.0375 * beat.Speed;
				often += (1 - often) * beat.Walk;
				beat.Length = (float)Math.Clamp(beat.Speed / (often * size), home ? HorseFigure.WalkStride : 4.2, HorseFigure.GallopStride * _rhythm);

				var settle = finish < double.MaxValue ? offset * Ease(finish - SettleTime, finish, i * Step) : 0;
				beat.Along = i <= last
					? nose - (_noseStanding + (Nose(beat) - _noseStanding) * jumping) - settle
					: previous.Along + beat.Speed * Step;

				var (x, z, _) = _path.Place(beat.Along, beat.Across);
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
					beat.Strides = previous.Strides + (beat.Ground - Math.Max(previous.Ground, leapt)) / (beat.Length * size);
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
			// The lead of every stride is settled while the horse is in the air before it. The first is always the left.
			_leads.Clear();
			_leads.Add(false);
			foreach (var beat in Beats)
				if (beat.Strides > _leads.Count - 1 + InTheAir)
					_leads.Add(beat.RightLead);
		}

		/// <summary>The part of a stride after which no foot touches the ground.</summary>
		private const double InTheAir = 0.66;

		/// <summary>0 on the left lead, 1 on the right. A horse changes in the air, between two strides, so no planted foot is moved.</summary>
		public float RightLead(double strides)
		{
			var stride = (int)strides;
			var (now, next) = (_leads[Math.Min(stride, _leads.Count - 1)] ? 1 : 0, _leads[Math.Min(stride + 1, _leads.Count - 1)] ? 1 : 0);
			return (float)(now + (next - now) * Ease(InTheAir, 0.98, strides - stride));
		}

		/// <summary>How far the track turns between two points. The heading starts again from 0 at the top of the stretch.</summary>
		private double Turn(double from, double to)
		{
			var turn = _path.Place(to, 0).Heading - _path.Place(from, 0).Heading;
			return turn < -Math.PI ? turn + 2 * Math.PI : turn;
		}

		private delegate ref float Part(ref Beat beat);

		private void Smooth(int reach, Part part)
		{
			var values = new float[Beats.Length];
			for (var i = 0; i < values.Length; i++)
				values[i] = part(ref Beats[i]);
			RaceMotion.Smooth(values, reach);
			for (var i = 0; i < values.Length; i++)
				part(ref Beats[i]) = values[i];
		}
	}
}
