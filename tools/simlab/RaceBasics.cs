using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core;
using HorseGame.Core.Racing;

namespace HorseGame.Lab;

/// <summary>The race model on its own, without a season around it.</summary>
public static class RaceBasics
{
	/// <summary>A one-mile dirt oval like most of the game's.</summary>
	public static readonly Course Mile = new() { Surface = Surface.Dirt, Furlongs = 8, TurnRadius = 127, Stretch = 320, Width = 24 };

	public static RaceSetup Setup(double furlongs, ulong seed, params Entrant[] entrants) =>
		new() { Path = new RacePath(Mile, furlongs), Seed = seed, Entrants = [.. entrants] };

	/// <summary>A field of ordinary horses with mixed styles, all from one seed.</summary>
	public static RaceSetup Field(ulong seed, double furlongs, int size, double level = 60, double spread = 5)
	{
		var rng = Rng.Stream(seed, "field");
		var setup = new RaceSetup { Path = new RacePath(Mile, furlongs), Seed = seed };
		for (var i = 0; i < size; i++)
		{
			var style = rng.Int(0, 4);
			var profile = RunnerProfile.FromAttributes(
				rng.Normal(level, spread), rng.Normal(level, 9), rng.Normal(level, spread), rng.Normal(level, 10), rng.Normal(level, 10),
				new[] { 0.03, 0.3, 0.6, 1.0 }[style]);
			profile.Cost = rng.Normal(1, 0.010, 0.97, 1.04);
			profile.Keen = rng.Range(0, 0.6);
			profile.Bold = rng.Range(-0.6, 0.8);
			profile.Kickback = rng.Range(0, 0.6);
			profile.Fight = rng.Range(-0.5, 0.8);
			setup.Entrants.Add(new Entrant
			{
				HorseId = i, Name = $"{"FSMC"[style]}{i + 1}", Profile = profile,
				Jockey = new JockeySkill(rng.Range(0.2, 0.9), rng.Range(0.2, 0.9), rng.Range(0.2, 0.9)),
			});
		}
		return setup;
	}

	/// <summary>Where everyone is every couple of seconds: metres behind the leader and paths off the rail.</summary>
	public static void Trace(Options options)
	{
		var f = options.Number("distance", 8);
		var setup = Field((ulong)options.Whole("seed", 1), f, options.Whole("field", 10), 60, 0.1);
		var (result, recording) = RaceSim.RunRecorded(setup);
		Console.WriteLine($"{"",-7}" + string.Concat(setup.Entrants.Select((e, i) => $"{i + 1 + " " + e.Name[0],9}")) + "    front-runner, stalker, mid-pack, closer. Metres behind the leader / paths off the rail");
		for (var t = 0.0; t < options.Number("until", 40); t += options.Number("every", 2))
		{
			var lead = Enumerable.Range(0, recording.Runners).Max(i => recording.At(t, i).S);
			var bend = recording.Path.Segments[recording.Path.SegmentAt(lead)].Bend > 0 ? "turn" : "";
			Console.WriteLine($"{t,4:0} s " + string.Concat(Enumerable.Range(0, recording.Runners).Select(i => recording.At(t, i)).Select(r => $"{lead - r.S,5:0.0}/{(r.D - RaceSim.RailGap) / RaceSim.StallWidth,3:0.0}")) + $"  {lead,5:0} m {bend}");
		}
		Console.WriteLine("home   " + string.Concat(Enumerable.Range(0, recording.Runners).Select(i => $"{result.Runners.First(r => r.Index == i).Position,9}")));
	}

	public static void Times(Options options)
	{
		Console.WriteLine("Average time running alone (20 seeds). Real dirt races, cheap claimer to Grade 1: 6f 1:13-1:08.5, 1m 1:40-1:34, 1 1/4m 2:08-2:01");
		Console.WriteLine($"{"distance",-10}{"45/45",9}{"60/60",9}{"75/75",9}{"90/90",9}   sprinter 75/45  stayer 45/75");
		foreach (var f in new[] { 5.0, 6, 7, 8, 8.5, 9, 10, 12 })
		{
			var row = $"{Units.ShortDistance(f),-10}";
			foreach (var a in new[] { 45, 60, 75, 90 })
				row += $"{Units.Time(Solo(f, a, a)),9}";
			Console.WriteLine($"{row}   {Units.Time(Solo(f, 75, 45)),11}  {Units.Time(Solo(f, 45, 75)),11}");
		}
		var (result, recording) = RaceSim.RunRecorded(Setup(6, 1, new Entrant { Profile = RunnerProfile.FromAttributes(60, 60, 60, early: 0.03) }));
		Console.WriteLine($"Alone, 6f, by furlong: {Splits(recording, result)}");
		(result, recording) = RaceSim.RunRecorded(Setup(10, 1, new Entrant { Profile = RunnerProfile.FromAttributes(60, 60, 60, early: 0.03) }));
		Console.WriteLine($"Alone, 1 1/4m, by furlong: {Splits(recording, result)}");
	}

	private static string Splits(RaceRecording recording, RaceResult result)
	{
		var times = new List<double>();
		for (double f = 1; f <= recording.Path.Furlongs; f++)
		{
			var s = Units.Metres(f);
			for (var i = 1; i < recording.Frames.Count; i++)
			{
				var (a, b) = (recording.Frames[i - 1][0].S, recording.Frames[i][0].S);
				if (b >= s)
				{
					times.Add((i - 1 + (s - a) / (b - a)) * RaceRecording.FrameTime - recording.ClockStart);
					break;
				}
			}
		}
		return string.Join(" ", times.Select((t, i) => (i == 0 ? t : t - times[i - 1]).ToString("0.0"))) + $" = {Units.Time(result.FinalTime)}";
	}

	private static double Solo(double furlongs, double speed, double stamina, double foot = 60, double gate = 60, double sense = 60) =>
		Enumerable.Range(1, 20).Average(seed => RaceSim.Run(Setup(furlongs, (ulong)seed,
			new Entrant { Profile = RunnerProfile.FromAttributes(speed, foot, stamina, gate, sense, 0.3) })).FinalTime);

	public static void Weights(Options options)
	{
		Console.WriteLine("Lengths gained by 10 more points of one attribute, alone on the track; share of Speed against Stamina");
		Console.WriteLine($"{"distance",-10}{"Speed",8}{"Stamina",9}{"Foot",8}{"Gate",8}{"Sense",8}   speed share   10 on both");
		foreach (var f in new[] { 5.0, 6, 7, 8, 9, 10, 12 })
		{
			var middle = Solo(f, 60, 60);
			double Gain(double time) => (middle - time) * 16.5 / Units.Length;
			var speed = Gain(Solo(f, 70, 60));
			var stamina = Gain(Solo(f, 60, 70));
			var both = Gain(Solo(f, 70, 70));
			Console.WriteLine($"{Units.ShortDistance(f),-10}{speed,8:0.0}{stamina,9:0.0}{Gain(Solo(f, 60, 60, foot: 70)),8:0.0}{Gain(Solo(f, 60, 60, gate: 70)),8:0.0}{Gain(Solo(f, 60, 60, sense: 70)),8:0.0}   {speed / (speed + stamina),8:0%}   {both,10:0.0}");
		}
	}

	public static void Chart(Options options)
	{
		var setup = Field((ulong)options.Whole("seed", 1), options.Number("distance", 8), options.Whole("field", 9));
		var (result, recording) = RaceSim.RunRecorded(setup);
		Console.WriteLine($"{Units.DistanceName(setup.Path.Furlongs)}. Fractions {string.Join(" ", result.Fractions.Select(Units.Time))}");
		Console.WriteLine($"{"",-5}{"spd",4}{"sta",4} calls (position, lengths back){"",34}time     wide  extra  held  gate  half str  left");
		foreach (var r in result.Runners)
		{
			var p = r.Entrant.Profile;
			var speed = 60 + (p.Reserve / 34 - 1) / 0.0088;
			var stamina = 60 + (1.95e-8 - p.Fade) / 5.2e-10;
			var calls = string.Join(" ", r.Calls.Select(c => $"{c.Position,2}({c.Behind,4:0.0})"));
			Console.WriteLine($"{r.Entrant.Name,-5}{speed,4:0}{stamina,4:0} {calls,-62} {Units.Time(r.Time)} {r.PathsWide,4:0.0} {r.ExtraGround,6:0.0} {r.HeldUp,5:0.0} {r.GateLoss,5:0.0} {r.ReserveAtHalf,5:0%}{r.ReserveAtStretch,5:0%}{r.ReserveLeft,5:0%}");
		}
		if (options.Has("events"))
			foreach (var e in recording.Events)
				Console.WriteLine($"{e.Time,6:0.0} {e.Kind,-10} {(e.Runner >= 0 ? setup.Entrants[e.Runner].Name : "")} {e.Value:0.##}");
	}

	public static void Traffic(Options options)
	{
		var races = options.Whole("races", 400);
		var reports = Lab.Many(races, seed =>
		{
			var rng = Rng.Stream(seed, "traffic");
			var setup = Field(seed, rng.Pick([5.0, 6, 7, 8, 8.5, 9, 10]), rng.Int(5, 13));
			var (_, recording) = RaceSim.RunRecorded(setup);
			double overlap = 0, jump = 0, sideways = 0, gain = 0, brake = 0, top = 0;
			int bumps = recording.Events.Count(e => e.Kind == RaceEventKind.Bumped), blocked = recording.Events.Count(e => e.Kind == RaceEventKind.Blocked);
			for (var f = 1; f < recording.Frames.Count; f++)
			{
				var (now, before) = (recording.Frames[f], recording.Frames[f - 1]);
				for (var i = 0; i < now.Length; i++)
				{
					if (now[i].Flags.HasFlag(RunnerFlags.Finished))
						continue; // pulling up is checked by eye
					gain = Math.Max(gain, (now[i].V - before[i].V) / RaceSim.Step);
					brake = Math.Max(brake, (before[i].V - now[i].V) / RaceSim.Step);
					top = Math.Max(top, now[i].V);
					sideways = Math.Max(sideways, Math.Abs(now[i].D - before[i].D) / RaceSim.Step);
					jump = Math.Max(jump, now[i].S - before[i].S - Math.Max(now[i].V, before[i].V) * RaceSim.Step * 1.01);
					jump = Math.Max(jump, before[i].S - now[i].S);
					for (var j = i + 1; j < now.Length; j++)
					{
						var along = RaceSim.Body - Math.Abs(now[i].S - now[j].S);
						var across = RaceSim.Berth - Math.Abs(now[i].D - now[j].D);
						if (along > 0 && across > 0)
							overlap = Math.Max(overlap, Math.Min(along, across));
					}
				}
			}
			return (overlap, jump, sideways, gain, brake, top, bumps, blocked);
		});
		Console.WriteLine($"{races} races, worst case in any frame:");
		Console.WriteLine($"  overlap {reports.Max(r => r.overlap):0.000} m (99% of races below {reports.Select(r => r.overlap).Order().ElementAt(races * 99 / 100):0.000})");
		Console.WriteLine($"  jump {reports.Max(r => r.jump):0.000} m, sideways {reports.Max(r => r.sideways):0.00} m/s, speeding up {reports.Max(r => r.gain):0.0} m/s², braking {reports.Max(r => r.brake):0.0} m/s², top speed {reports.Max(r => r.top):0.0} m/s");
		Console.WriteLine($"  per race: bumps {reports.Average(r => r.bumps):0.0}, horses blocked late {reports.Average(r => r.blocked):0.0}");
	}
}
