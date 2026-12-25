namespace HorseGame.Core.Racing;

/// <summary>
/// The riding numbers that decide how races take shape, as shares of the speed that would just last to the wire.
/// Set by experiment (docs/VALIDATION.md): change one only together with `lab pace`, `lab styles` and `lab orders`.
/// </summary>
public sealed class RaceTuning
{
	public static readonly RaceTuning Standard = new();

	/// <summary>How hard a front-runner and a deep closer leave the gate.</summary>
	public double RushFront { get; set; } = 0.080;
	public double RushBack { get; set; } = -0.012;

	/// <summary>Extra for a horse that wants the lead and does not have it yet.</summary>
	public double RushBeaten { get; set; } = 0.018;

	/// <summary>In front and left alone: an average rider, and what a perfect one takes off on top.</summary>
	public double LeadAlone { get; set; } = -0.009;
	public double LeadAloneSkill { get; set; } = 0.014;

	/// <summary>In front with a rival at the girth: for anyone, and on top for one that badly wants the lead.</summary>
	public double LeadPressed { get; set; } = 0.022;
	public double LeadPressedCommit { get; set; } = 0.045;

	/// <summary>Going after the leader for the lead.</summary>
	public double Contest { get; set; } = 0.020;
	public double ContestCommit { get; set; } = 0.045;

	/// <summary>The most and least a horse in behind will do to keep its place.</summary>
	public double ChaseMost { get; set; } = 0.018;
	public double ChaseMostPoorRider { get; set; } = 0.014;
	public double RestrainMost { get; set; } = 0.045;

	/// <summary>Room behind the leader for a horse at the very back of the plan, in metres.</summary>
	public double BackGap { get; set; } = 27;

	/// <summary>Speed of a horse with nothing left, as a share of its cruising speed.</summary>
	public double SpentFloor { get; set; } = 0.945;

	/// <summary>
	/// Oxygen debt: running with an empty reserve costs this much more than with a full one. It is why going too fast
	/// early hurts more than going the same speed late.
	/// </summary>
	public double Debt { get; set; } = 0.09;

	/// <summary>Energy saved right behind another horse.</summary>
	public double Cover { get; set; } = 0.018;
}
