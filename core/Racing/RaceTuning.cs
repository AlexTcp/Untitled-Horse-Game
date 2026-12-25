namespace HorseGame.Core.Racing;

/// <summary>
/// The riding numbers that decide how races take shape, as shares of the speed that would just last to the wire.
/// Set by experiment (docs/VALIDATION.md): change one only together with `lab pace`, `lab styles` and `lab orders`.
/// </summary>
public sealed class RaceTuning
{
	public static readonly RaceTuning Standard = new();

	/// <summary>
	/// Extra cost of running right on the rail. On an ordinary day it is about what saving the ground is worth, so the
	/// inside is fair and no gift. Some weeks it rides quick, some weeks it is deep.
	/// </summary>
	public const double FairRail = 0.024, QuickRail = 0.004, DeepRail = 0.046;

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

	/// <summary>How much every further rival adds to the pressure of the first.</summary>
	public double PressedByMore { get; set; } = 0.8;

	/// <summary>How quickly a rider stops fighting for a lead it does not get.</summary>
	public double GiveUp { get; set; } = 0.004;

	/// <summary>Energy a natural front-runner saves with daylight behind it.</summary>
	public double Loose { get; set; } = 0.005;

	/// <summary>Going after the leader for the lead.</summary>
	public double Contest { get; set; } = 0.020;
	public double ContestCommit { get; set; } = 0.045;

	/// <summary>The most and least a horse in behind will do to keep its place.</summary>
	public double ChaseMost { get; set; } = 0.018;
	public double ChaseMostPoorRider { get; set; } = 0.014;
	public double RestrainMost { get; set; } = 0.045;

	/// <summary>How quickly a horse that has lost its planned place settles for the one it has.</summary>
	public double Accept { get; set; } = 0.06;

	/// <summary>How quickly a good rider closes up when the pace is slow, in metres per decision.</summary>
	public double Creep { get; set; } = 0.08;

	/// <summary>How far above an even effort the run for home goes.</summary>
	public double MoveOver { get; set; } = 0.012;

	/// <summary>Room behind the leader for a horse at the very back of the plan, in metres.</summary>
	public double BackGap { get; set; } = 27;

	/// <summary>Drawn wide with a turn close: how much further back a rider without instructions drops, 0 to 1 of the field.</summary>
	public double WideTakeBack { get; set; } = 0.30;

	/// <summary>Extra cost of racing inside another horse, lapped on its outside.</summary>
	public double Hemmed { get; set; } = 0.015;

	/// <summary>
	/// Told to stay clear: what the ground on a turn weighs (left to the rider it is 0.50 to 0.62), how much more it weighs to
	/// be stuck behind horses, and what it is worth, in metres, not to be lapped on the outside.
	/// </summary>
	public double ClearCare { get; set; } = 0.42;
	public double ClearStuck { get; set; } = 1.8;
	public double ClearRoom { get; set; } = 1.2;

	/// <summary>Extra cost of dirt in the face, right behind another horse, for one that cannot stand it at all.</summary>
	public double KickbackCost { get; set; } = 0.030;

	/// <summary>
	/// Caught wide: how much more the ground on a turn weighs when a rider thinks of dropping in behind, how much slower
	/// than the horses inside it will go to do it, in m/s, and how far below its even pace at the most.
	/// </summary>
	public double TuckCare { get; set; } = 0.30;
	public double TuckEase { get; set; } = 1.1;
	public double TuckMost { get; set; } = 0.10;

	/// <summary>How far ahead a rider thinks about the turn when it is caught wide, in metres.</summary>
	public double TuckAhead { get; set; } = 260;

	/// <summary>Speed of a horse with nothing left, as a share of its cruising speed.</summary>
	public double SpentFloor { get; set; } = 0.945;

	/// <summary>
	/// Oxygen debt: running with an empty reserve costs this much more than with a full one. It is why going too fast
	/// early hurts more than going the same speed late.
	/// </summary>
	public double Debt { get; set; } = 0.10;

	/// <summary>Energy saved right behind another horse. On dirt the flying clods take part of it back.</summary>
	public double Cover { get; set; } = 0.018;
	public double CoverDirt { get; set; } = 0.012;
}
