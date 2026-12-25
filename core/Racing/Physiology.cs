using System;

namespace HorseGame.Core.Racing;

/// <summary>
/// How a horse spends energy. It can hold its cruising speed on breath alone. Anything faster draws on a reserve, and
/// the price rises with the cube of speed, so an uneven effort costs more than an even one. When less than a third of
/// the reserve is left, top speed falls away: that is what tiring is. Cruising speed itself slips with the square of the
/// distance run, slowly for a stayer and quickly for a sprinter, which is why the same horses finish in a different
/// order over a different trip.
/// Calibrated so a horse with all attributes at 60 runs six furlongs in about 1:11.6 and a mile and a quarter in about 2:06.
/// </summary>
public static class Physiology
{
	/// <summary>The attribute level everything is measured from. A horse of 60 runs a figure of 60.</summary>
	public const double Middle = 60;

	/// <summary>Below this share of the reserve, a horse can no longer reach top speed.</summary>
	public const double TiringAt = 0.33;

	/// <summary>Energy taken by speeding up, per (m/s)² gained.</summary>
	public const double SurgeCost = 0.016;

	public static double Cruise(double speed, double stamina) =>
		15.62 * (1 + 0.00002 * (speed - Middle) + 0.00012 * (stamina - Middle));

	public static double Reserve(double speed) => 34.0 * (1 + 0.0088 * (speed - Middle));

	public static double Top(double speed) => 18.9 * (1 + 0.0010 * (speed - Middle));

	/// <summary>How fast cruising speed slips: the share lost after s metres is this times s squared.</summary>
	public static double Fade(double stamina) => Math.Max(1.5e-9, 1.95e-8 - 5.2e-10 * (stamina - Middle));

	/// <summary>Push out of the gate and through a gap, in m/s² from a standstill.</summary>
	public static double Quickness(double turnOfFoot) => 7.0 + 0.030 * (turnOfFoot - Middle);

	/// <summary>How quick a horse is for its class: its turn of foot against what usually goes with its speed and stamina. 0 is ordinary.</summary>
	public static double Sharpness(double turnOfFoot, double speed, double stamina) =>
		Math.Clamp(1.6 * (turnOfFoot - 27 - 0.55 * (speed + stamina) / 2), -24, 30);

	/// <summary>
	/// A horse has one run in it, for so many metres after it is asked. A sharp horse's run is short and quick, a grinder's
	/// is long and even.
	/// </summary>
	public static double RunLength(double sharpness) => 360 - 11 * sharpness + 0.15 * sharpness * sharpness;

	/// <summary>
	/// What the whole run saves, in metres of even effort. The shorter the run, the more of it in every stride. A long one
	/// is worth a little more, to those who ask for it in time.
	/// </summary>
	public static double RunWorth(double sharpness) => 18 - 0.05 * sharpness;

	/// <summary>Reserve used per second at a speed, where cost is 1 for perfect conditions.</summary>
	public static double Drain(double speed, double cruise, double cost)
	{
		var x = speed / cruise;
		return cost * x * x * x - 1;
	}

	/// <summary>
	/// The effort that would use up <paramref name="reserve"/> exactly over the metres left, as speed over cruising speed.
	/// Holding this effort is the quickest way home. Solves cost·x² - 1/x = reserve·cruise / left.
	/// </summary>
	public static double EvenEffort(double reserve, double cruise, double cost, double left)
	{
		if (left < 1)
			left = 1;
		var q = Math.Max(0, reserve) * cruise / left;
		var x = 1.1;
		for (var i = 0; i < 6; i++)
		{
			var f = cost * x * x - 1 / x - q;
			x -= f / (2 * cost * x + 1 / (x * x));
			if (x < 0.5)
				x = 0.5;
		}
		return x;
	}

	/// <summary>The fastest a horse can go with this share of its reserve left.</summary>
	public static double SpeedLimit(double share, double top, double cruise, double floor)
	{
		if (share >= TiringAt)
			return top;
		var spent = cruise * floor;
		return spent + (top - spent) * Num.Smooth(share, 0, TiringAt);
	}
}
