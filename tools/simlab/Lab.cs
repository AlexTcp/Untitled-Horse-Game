using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HorseGame.Core;
using HorseGame.Core.Racing;

namespace HorseGame.Lab;

/// <summary>Command-line laboratory for the simulation. `SimLab help` lists the experiments.</summary>
public static class Lab
{
	private static readonly Dictionary<string, (string What, Action<Options> Run)> Commands = new()
	{
		["times"] = ("Solo times by ability and distance, against real benchmarks", RaceBasics.Times),
		["weights"] = ("What a point of each attribute is worth at each distance", RaceBasics.Weights),
		["worth"] = ("What ten points of each attribute bring in company, against what the figures count for them [--races n]", FigureLab.Worth),
		["variant"] = ("The average figure of ordinary fields by the state of the rail [--races n]", FigureLab.Variant),
		["chart"] = ("Run one race and print its chart [--seed n] [--distance f] [--field n]", RaceBasics.Chart),
		["trace"] = ("One race, everyone's place every two seconds [--seed n] [--distance f] [--until s] [--every s]", RaceBasics.Trace),
		["distance"] = ("Sprinter against stayer as the trip grows", RaceExperiments.Distance),
		["pace"] = ("The same front-runner alone, and with rivals for the lead; who gains", RaceExperiments.Pace),
		["ground"] = ("The same horse one path off the rail and further out", RaceExperiments.Ground),
		["leaders"] = ("Where the early leader finishes, by how many wanted the lead", RaceExperiments.Leaders),
		["trips"] = ("How the race goes for each post: place and energy at every call", RaceExperiments.Trips),
		["posts"] = ("Wins by post position", RaceExperiments.Posts),
		["strength"] = ("How often the better horse wins, by how much better it is", RaceExperiments.Strength),
		["condition"] = ("What fitness, freshness and edge are worth on race day", RaceExperiments.Condition),
		["styles"] = ("Where each running style is early, and how it does", RaceExperiments.Styles),
		["orders"] = ("What the trainer's instructions are worth, by horse and by pace", RaceExperiments.Orders),
		["season"] = ("One bot season, week by week [--plan careful] [--seed n] [--barn id] [--news n]", SeasonLab.Diary),
		["plans"] = ("Many bot seasons for every plan [--seeds n] [--plan a,b] [--class n] [--barn id]", SeasonLab.Plans),
		["title"] = ("Who scores the points of each meet, and with what [--seeds n] [--plan a,b] [--class n]", TitleLab.Title),
		["cards"] = ("Every training card as the player reads it [--refined 1] [--about 1]", CardLab.Cards),
		["chances"] = ("How many races the player's horses can find [--plan name] [--seeds n]", SeasonLab.Chances),
		["opening"] = ("How long the player waits for a new season to open [--seed n]", SeasonLab.Opening),
		["cost"] = ("Where a season's time goes [--seeds n]", SeasonLab.Cost),
		["world"] = ("The racing world in numbers: fields, class levels, favourites, claims [--seeds n] [--plan name]", WorldLab.World),
		["traffic"] = ("Look for overlaps, jumps and impossible speeds in many races [--races n]", RaceBasics.Traffic),
		["debt"] = ("Review: overdrawn mornings that begin with a letter nobody can answer [--seeds n]", ReviewLab.Debt),
		["replay"] = ("Review: race day run again from its morning with other orders [--seeds n] [--every weeks] [--plan name]", ReviewLab.Replay),
		["flip"] = ("Review: claiming horses that sell for more than their tag on Monday [--seeds n]", ReviewLab.Flip),
		["character"] = ("Do rivals run the way they are? Style, distance, surface and trainers over whole seasons [--seeds n]", CharacterLab.Character),
		["bargains"] = ("Which rivals' horses run for a tag far below what they would bring [--seeds n]", ReviewLab.Bargains),
		["loops"] = ("Review: hands of cards that never end [--seeds n] [--plan name]", ReviewLab.Loops),
		["leaks"] = ("Review: what a race written on request says about the horse's true rating [--seeds n]", ReviewLab.Leaks),
		["texts"] = ("Review: reasons after a race whose words do not fit it [--seeds n] [--plan a,b]", ReviewLab.Texts),
		["instructions"] = ("Review: what path and move orders do by rail and post [--races n]", ReviewLab.Instructions),
		["orderscan"] = ("What each order is worth to which horse, over many kinds of races [--setups n] [--races n] [--kind plain+kickback+crowd+rail+leader+hangs+footNN+runNNN+…] [--calls path+move+place] [--pace slow|fast] [--brief] [--tries A=1,B=2+A=2]", ReviewLab.OrderScan),
		["riders"] = ("What a rider's skill and a rider's weight are worth, in lengths [--races n]", ReviewLab.Riders),
		["estimates"] = ("What the condition book said a horse should run against what it then ran [--seeds n] [--plan a,b]", ReviewLab.Estimates),
		["crowd"] = ("Review: seasons with the fullest barns, to open in the game [--seeds n] [--barn name]", ReviewLab.Crowd),
		["fullbarn"] = ("Review: writes an overdrawn season with a full barn for the game to open [--horses n] [--letter event] --out folder", ReviewLab.FullBarn),
		["away"] = ("Review: weeks missed after a setback on race day, against what the vet said [--seeds n]", ReviewLab.Away),
		["savecost"] = ("Review: size of a save and the time it takes, by week", ReviewLab.SaveCost),
		["fingerprint"] = ("Review: a season by fixed rules, fingerprinted every Monday, to compare two machines [--seeds n]", ReviewLab.Fingerprint),
	};

	public static int Main(string[] args)
	{
		if (args.Length == 0 || args[0] is "help" or "--help" || !Commands.TryGetValue(args[0], out var command))
		{
			foreach (var (name, (what, _)) in Commands)
				Console.WriteLine($"{name,-12} {what}");
			return args.Length == 0 || args[0] is "help" or "--help" ? 0 : 2;
		}
		// Long runs step aside for whatever else the machine is doing.
		Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
		var clock = Stopwatch.StartNew();
		var options = new Options(args.Skip(1).ToArray());
		// --set Name=value,Name=value tries other riding numbers without a rebuild.
		Tune(options.Text("set") ?? "");
		command.Run(options);
		Console.WriteLine($"[{args[0]}: {clock.Elapsed.TotalSeconds:0.0} s]");
		return Environment.ExitCode;
	}

	/// <summary>Sets riding numbers for this run: "Name=value,Name=value".</summary>
	public static void Tune(string numbers)
	{
		foreach (var part in numbers.Split(',', StringSplitOptions.RemoveEmptyEntries))
		{
			var pair = part.Split('=');
			var property = typeof(RaceTuning).GetProperty(pair[0]) ?? throw new ArgumentException($"no such tuning: {pair[0]}");
			property.SetValue(RaceTuning.Standard, double.Parse(pair[1]));
		}
	}

	/// <summary>Runs a trial for many seeds on part of the machine and returns the results in seed order.</summary>
	public static T[] Many<T>(int count, Func<ulong, T> trial, ulong first = 1)
	{
		var results = new T[count];
		// LAB_THREADS sets it by hand; otherwise a quarter of the machine, because other work runs here too.
		var threads = int.TryParse(Environment.GetEnvironmentVariable("LAB_THREADS"), out var given) ? given : Math.Max(2, Environment.ProcessorCount / 4);
		var options = new ParallelOptions { MaxDegreeOfParallelism = threads };
		Parallel.For(0, count, options, i => results[i] = trial(first + (ulong)i));
		return results;
	}

	/// <summary>A share with its 95% interval, as "34.0% ±2.1".</summary>
	public static string Share(int hits, int of)
	{
		var p = (double)hits / of;
		return $"{p:0.0%} ±{196 * Math.Sqrt(p * (1 - p) / of):0.0}";
	}

	/// <summary>A mean with its 95% interval.</summary>
	public static string Mean(IReadOnlyCollection<double> values, string format = "0.00")
	{
		var mean = values.Average();
		var deviation = Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / Math.Max(1, values.Count - 1));
		return $"{mean.ToString(format)} ±{(1.96 * deviation / Math.Sqrt(values.Count)).ToString(format)}";
	}
}

/// <summary>Reads `--name value` options.</summary>
public sealed class Options(string[] args)
{
	public string Text(string name, string otherwise = null)
	{
		var i = Array.IndexOf(args, "--" + name);
		return i >= 0 && i + 1 < args.Length ? args[i + 1] : otherwise;
	}

	public double Number(string name, double otherwise) => Text(name) is { } text ? double.Parse(text) : otherwise;
	public int Whole(string name, int otherwise) => (int)Number(name, otherwise);
	public bool Has(string name) => args.Contains("--" + name);
}
