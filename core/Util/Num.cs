using System;

namespace HorseGame.Core;

/// <summary>Small numeric helpers built from exact operations only, safe inside the race loop.</summary>
public static class Num
{
	public static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;

	public static double Lerp(double a, double b, double t) => a + (b - a) * t;

	/// <summary>How far <paramref name="x"/> is from <paramref name="a"/> to <paramref name="b"/>, kept in 0 to 1.</summary>
	public static double Share(double x, double a, double b) => Clamp01((x - a) / (b - a));

	/// <summary>Maps x from one span to another, kept inside the second.</summary>
	public static double Remap(double x, double a, double b, double from, double to) => Lerp(from, to, Share(x, a, b));

	/// <summary>An S-curve from 0 at <paramref name="a"/> to 1 at <paramref name="b"/>.</summary>
	public static double Smooth(double x, double a, double b)
	{
		var t = Share(x, a, b);
		return t * t * (3 - 2 * t);
	}

	/// <summary>Moves a value toward a target by at most <paramref name="step"/>.</summary>
	public static double Toward(double value, double target, double step) =>
		Math.Abs(target - value) <= step ? target : value + (target > value ? step : -step);
}
