using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core;
using HorseGame.Core.Racing;

namespace HorseGame.Tests;

/// <summary>The race simulation as a machine: repeatable, solid, and within what a horse can do.</summary>
public static class RaceTests
{
	[Test]
	public static void SameSeedSameRace()
	{
		for (ulong seed = 1; seed <= 20; seed++)
		{
			var a = RaceSim.Run(Shared.Field(8, seed));
			var (b, _) = RaceSim.RunRecorded(Shared.Field(8, seed));
			Check.Equal(string.Join(",", a.Runners.Select(r => r.Index)), string.Join(",", b.Runners.Select(r => r.Index)), "order of finish");
			for (var i = 0; i < a.Runners.Count; i++)
				Check.Equal(a.Runners[i].Time, b.Runners[i].Time, "finishing time");
		}
		var first = RaceSim.Run(Shared.Field(8, 1));
		Check.That(Enumerable.Range(2, 10).Any(seed => RaceSim.Run(Shared.Field(8, (ulong)seed)).Runners[0].Index != first.Runners[0].Index), "other seeds give other winners");
	}

	/// <summary>The same numbers on every machine: Windows on x64 and macOS on arm64 must both give this.</summary>
	[Test]
	public static void SameRaceOnEveryMachine()
	{
		var hash = 14695981039346656037UL;
		for (ulong seed = 1; seed <= 12; seed++)
		{
			var result = RaceSim.Run(Shared.Field(5 + seed % 6, seed, 6 + (int)(seed % 6)));
			foreach (var r in result.Runners)
				foreach (var value in new[] { r.Time, r.Behind, r.ExtraGround, r.ReserveLeft })
					hash = (hash ^ (ulong)BitConverter.DoubleToInt64Bits(value)) * 1099511628211UL;
		}
		Check.Equal("6cfd3b81e6879160", hash.ToString("x16"), "hash of twelve races (change it only with the simulation itself)");
	}

	[Test]
	public static void HorsesAreSolid()
	{
		var worst = 0.0;
		for (ulong seed = 1; seed <= 60; seed++)
		{
			var (_, recording) = RaceSim.RunRecorded(Shared.Field(6 + seed % 5, seed, 8 + (int)(seed % 5)));
			foreach (var frame in recording.Frames)
				for (var i = 0; i < frame.Length; i++)
					for (var j = i + 1; j < frame.Length; j++)
					{
						if (Math.Abs(frame[i].S - frame[j].S) >= RaceSim.Body || frame[i].Flags.HasFlag(RunnerFlags.InGate))
							continue;
						var overlap = Math.Min(RaceSim.Berth * 0.94 - Math.Abs(frame[i].D - frame[j].D), RaceSim.Body - Math.Abs(frame[i].S - frame[j].S));
						worst = Math.Max(worst, overlap);
					}
		}
		Check.That(worst < 0.25, $"two horses never share more than a shoulder's width: worst overlap {worst:0.00} m");
	}

	[Test]
	public static void NothingAHorseCouldNotDo()
	{
		for (ulong seed = 1; seed <= 60; seed++)
		{
			var setup = Shared.Field(5 + seed % 7, seed, 5 + (int)(seed % 8));
			var (_, recording) = RaceSim.RunRecorded(setup);
			for (var f = 1; f < recording.Frames.Count; f++)
				for (var i = 0; i < setup.Entrants.Count; i++)
				{
					var (a, b) = (recording.Frames[f - 1][i], recording.Frames[f][i]);
					var gain = (b.V - a.V) / RaceSim.Step;
					Check.That(gain < 9.5, $"seed {seed}: speeding up at {gain:0.0} m/s² ");
					Check.That(gain > -6.6, $"seed {seed}: braking at {gain:0.0} m/s²");
					Check.That(b.V < 20.5, $"seed {seed}: running at {b.V:0.0} m/s");
					Check.That(b.S >= a.S - 0.15f, $"seed {seed}: never backwards");
					Check.That(b.S - a.S < 2.2f, $"seed {seed}: no jumps, moved {b.S - a.S:0.00} m in a step");
					Check.That(Math.Abs(b.D - a.D) <= 0.18f, $"seed {seed}: no sideways jumps, moved {b.D - a.D:0.00} m in a step");
					Check.That(b.D >= RaceSim.RailGap - 0.01 && b.D <= setup.Path.Course.Width, $"seed {seed}: stays on the track");
				}
		}
	}

	[Test]
	public static void EveryoneFinishesInBelievableTime()
	{
		foreach (var (furlongs, low, high) in new[] { (5.0, 56.5, 61.5), (6.0, 68.5, 74.0), (8.0, 94.5, 102.0), (9.0, 107.0, 116.0), (10.0, 120.0, 130.0), (12.0, 146.0, 158.0) })
			for (ulong seed = 1; seed <= 8; seed++)
			{
				var result = RaceSim.Run(Shared.Field(furlongs, seed));
				Check.Between(low, high, result.FinalTime, $"{furlongs} furlongs");
				Check.Equal(8, result.Runners.Count, "runners in the result");
				Check.That(result.Runners[^1].Behind < 45, $"the last horse is on the same page: {result.Runners[^1].Behind:0} lengths back");
				Check.That(result.Runners.Zip(result.Runners.Skip(1)).All(p => p.First.Time <= p.Second.Time), "in order of finish");
				Check.That(result.Fractions.Zip(result.Fractions.Skip(1)).All(p => p.First < p.Second), "fractions rise");
			}
	}

	/// <summary>Playback at any frame rate reads the same race: between frames it only glides.</summary>
	[Test]
	public static void PlaybackIsSmoothAndExact()
	{
		var (_, recording) = RaceSim.RunRecorded(Shared.Field(6, 3));
		for (var f = 0; f < recording.Frames.Count; f += 37)
			for (var i = 0; i < recording.Runners; i++)
				Check.Near(recording.Frames[f][i].S, recording.At(f * RaceRecording.FrameTime, i).S, 0.01, "on a frame the playback is the frame");
		for (var t = 5.0; t < 60; t += 0.013)
		{
			var (a, b) = (recording.At(t, 2), recording.At(t + 0.013, 2));
			Check.That(b.S - a.S is > 0 and < 0.30f, $"steady between frames at {t:0.00}: moved {b.S - a.S:0.000}");
		}
	}

	[Test]
	public static void ThePathIsTheRightLength()
	{
		foreach (var track in Shared.Content.Tracks)
			foreach (var course in track.Courses)
				foreach (var furlongs in course.Distances)
				{
					var path = new RacePath(course.Build(), furlongs);
					var before = path.Place(0, RacePath.MeasuredOff);
					double run = 0;
					for (var s = 1.0; s <= path.Distance; s++)
					{
						var here = path.Place(s, RacePath.MeasuredOff);
						var step = Math.Sqrt((here.X - before.X) * (here.X - before.X) + (here.Z - before.Z) * (here.Z - before.Z));
						Check.Near(1, step, 0.02, $"{track.Name} {course.Surface} {furlongs}f at {s:0} m: no corner or gap");
						run += step;
						before = here;
					}
					Check.Near(Units.Metres(furlongs), run, 1.5, $"{track.Name} {course.Surface} {furlongs}f: length on the measured line");
					var wire = path.Place(path.Distance, 0);
					Check.Near(course.TurnRadius, wire.Z, 0.01, "the wire is on the home stretch");
				}
	}
}
