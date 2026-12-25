using System;
using System.Collections.Generic;

namespace HorseGame.Core;

/// <summary>
/// A seeded random stream (xoshiro256**). Every use has a stream of its own, derived from the season's seed and a
/// name such as "week:7:race:3", so a roll added in one place never changes the results of another.
/// Only integer steps and exact floating-point operations, so a stream gives the same numbers on every machine.
/// </summary>
public sealed class Rng
{
	private ulong _a, _b, _c, _d;

	public Rng(ulong seed)
	{
		// Splitmix64 spreads a small seed over the whole state.
		_a = Mix(ref seed);
		_b = Mix(ref seed);
		_c = Mix(ref seed);
		_d = Mix(ref seed);
	}

	/// <summary>The stream called <paramref name="name"/> of a season.</summary>
	public static Rng Stream(ulong seed, string name) => new(Derive(seed, name));

	/// <summary>A seed for a named part of something that has a seed itself.</summary>
	public static ulong Derive(ulong seed, string name)
	{
		// FNV-1a over the name, then mixed with the seed.
		var hash = 14695981039346656037UL;
		foreach (var c in name)
		{
			hash ^= c;
			hash *= 1099511628211UL;
		}
		var state = seed ^ hash;
		var first = Mix(ref state);
		return first ^ Mix(ref state);
	}

	private static ulong Mix(ref ulong state)
	{
		state += 0x9E3779B97F4A7C15UL;
		var z = state;
		z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
		z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
		return z ^ (z >> 31);
	}

	public ulong NextULong()
	{
		var result = Rotate(_b * 5, 7) * 9;
		var t = _b << 17;
		_c ^= _a;
		_d ^= _b;
		_b ^= _c;
		_a ^= _d;
		_c ^= t;
		_d = Rotate(_d, 45);
		return result;
	}

	private static ulong Rotate(ulong x, int k) => (x << k) | (x >> (64 - k));

	/// <summary>0 up to, but not including, 1.</summary>
	public double Next() => (NextULong() >> 11) * (1.0 / 9007199254740992.0);

	public double Range(double low, double high) => low + (high - low) * Next();

	/// <summary>A whole number from <paramref name="low"/> up to, but not including, <paramref name="high"/>.</summary>
	public int Int(int low, int high)
	{
		if (high <= low)
			return low;
		return low + (int)(Next() * (high - low));
	}

	public bool Chance(double probability) => Next() < probability;

	/// <summary>Bell curve from twelve uniform draws: no logarithm, never further than six deviations out.</summary>
	public double Normal(double mean = 0, double deviation = 1)
	{
		double sum = -6;
		for (var i = 0; i < 12; i++)
			sum += Next();
		return mean + deviation * sum;
	}

	/// <summary>A bell curve kept inside limits.</summary>
	public double Normal(double mean, double deviation, double low, double high) =>
		Math.Clamp(Normal(mean, deviation), low, high);

	public T Pick<T>(IReadOnlyList<T> items) => items[Int(0, items.Count)];

	/// <summary>One item, each as likely as its weight. Items with no weight are never picked.</summary>
	public T Pick<T>(IReadOnlyList<T> items, Func<T, double> weight)
	{
		double total = 0;
		foreach (var item in items)
			total += Math.Max(0, weight(item));
		if (total <= 0)
			return Pick(items);
		var at = Next() * total;
		foreach (var item in items)
		{
			at -= Math.Max(0, weight(item));
			if (at < 0)
				return item;
		}
		return items[^1];
	}

	public void Shuffle<T>(IList<T> items)
	{
		for (var i = items.Count - 1; i > 0; i--)
		{
			var j = Int(0, i + 1);
			(items[i], items[j]) = (items[j], items[i]);
		}
	}
}
