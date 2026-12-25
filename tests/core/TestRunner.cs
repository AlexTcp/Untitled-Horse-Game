using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace HorseGame.Tests;

/// <summary>Marks a test method (static, no arguments). Tests run in parallel, so they share nothing.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class TestAttribute : Attribute;

public sealed class TestFailure(string message) : Exception(message);

/// <summary>Assertions that say what was expected.</summary>
public static class Check
{
	public static void That(bool condition, string what)
	{
		if (!condition)
			throw new TestFailure(what);
	}

	public static void Equal<T>(T expected, T actual, string what)
	{
		if (!EqualityComparer<T>.Default.Equals(expected, actual))
			throw new TestFailure($"{what}: expected {expected}, got {actual}");
	}

	public static void Near(double expected, double actual, double within, string what)
	{
		if (!(Math.Abs(expected - actual) <= within))
			throw new TestFailure($"{what}: expected {expected:0.####} ± {within:0.####}, got {actual:0.####}");
	}

	public static void Between(double low, double high, double actual, string what)
	{
		if (!(actual >= low && actual <= high))
			throw new TestFailure($"{what}: expected {low:0.####} to {high:0.####}, got {actual:0.####}");
	}
}

/// <summary>
/// Runs every [Test] in the assembly on all cores and prints failures only.
/// Usage: CoreTests [name part] [--shard i/n] [--list]. Exit 0 when everything passed.
/// </summary>
public static class TestRunner
{
	public static int Main(string[] args)
	{
		string filter = null;
		int shard = 0, shards = 1;
		var list = false;
		for (var i = 0; i < args.Length; i++)
		{
			if (args[i] == "--shard" && i + 1 < args.Length)
			{
				var parts = args[++i].Split('/');
				shard = int.Parse(parts[0]) - 1;
				shards = int.Parse(parts[1]);
			}
			else if (args[i] == "--list")
				list = true;
			else
				filter = args[i];
		}

		var tests = Assembly.GetExecutingAssembly().GetTypes()
			.SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
			.Where(m => m.GetCustomAttribute<TestAttribute>() != null)
			.Select(m => (Name: $"{m.DeclaringType!.Name}.{m.Name}", Run: (Action)Delegate.CreateDelegate(typeof(Action), m)))
			.OrderBy(t => t.Name, StringComparer.Ordinal)
			.Where((t, i) => i % shards == shard)
			.Where(t => filter == null || t.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))
			.ToList();
		if (list)
		{
			tests.ForEach(t => Console.WriteLine(t.Name));
			return 0;
		}
		if (tests.Count == 0)
		{
			Console.WriteLine("No test matches.");
			return 1;
		}

		var failures = new List<string>();
		var slow = new List<(string Name, double Seconds)>();
		var clock = Stopwatch.StartNew();
		// Leave some of the machine to others.
		var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount * 3 / 4) };
		Parallel.ForEach(tests, options, test =>
		{
			var one = Stopwatch.StartNew();
			string failure = null;
			try
			{
				test.Run();
			}
			catch (TestFailure e)
			{
				failure = $"FAIL {test.Name}: {e.Message}";
			}
			catch (Exception e)
			{
				failure = $"FAIL {test.Name}: {e.GetType().Name}: {e.Message}\n{e.StackTrace}";
			}
			lock (failures)
			{
				if (failure != null)
					failures.Add(failure);
				slow.Add((test.Name, one.Elapsed.TotalSeconds));
			}
		});
		foreach (var failure in failures.Order(StringComparer.Ordinal))
			Console.WriteLine(failure);
		foreach (var (name, seconds) in slow.OrderByDescending(s => s.Seconds).Take(3).Where(s => s.Seconds > 5))
			Console.WriteLine($"slow {seconds:0.0} s  {name}");
		Console.WriteLine($"{(failures.Count == 0 ? "PASS" : "FAIL")} {tests.Count - failures.Count}/{tests.Count} core tests in {clock.Elapsed.TotalSeconds:0.0} s");
		return failures.Count == 0 ? 0 : 1;
	}
}
