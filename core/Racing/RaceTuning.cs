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

	/// <summary>
	/// Metres from home where a rider left alone starts the run: for a front-runner, how much later for a deep closer, and
	/// how much of what suits the horse a perfect rider finds out alone.
	/// </summary>
	public double MoveAt { get; set; } = 370;
	public double MoveLater { get; set; } = 40;
	public double MoveFeel { get; set; } = 0.15;

	/// <summary>The same when told to move early, to ask on the turn for home, and to wait for the stretch.</summary>
	public double MoveEarly { get; set; } = 640;
	public double MoveOnTurn { get; set; } = 490;
	public double MoveWait { get; set; } = 250;

	/// <summary>How much faster even a tired horse can go while it is on its run, for each part of cost that the run saves.</summary>
	public double RunLift { get; set; } = 0.50;

	/// <summary>Extra cost once the run is over: the horse flattens out.</summary>
	public double Flat { get; set; } = 0.012;

	/// <summary>Energy a horse without sense wastes until it is asked to run, and one with sense saves.</summary>
	public double Restless { get; set; } = 0.025;

	/// <summary>Energy wasted by a horse that must lead and does not.</summary>
	public double Sulk { get; set; } = 0.014;

	/// <summary>
	/// Energy a rider of full skill saves a horse against one of none: by Tactics until it is asked, sitting still and never
	/// having to correct, and by Drive on the run for home. How much of a keen horse's pulling is left to a rider without
	/// Hands, and how much of it good hands take away.
	/// </summary>
	public double SeatTactics { get; set; } = 0.012;
	public double SeatDrive { get; set; } = 0.035;
	public double Pull { get; set; } = 1.80;
	public double PullHands { get; set; } = 1.45;

	/// <summary>How many metres a rider without skill misses the moment to ask by, and how much of that skill takes away.</summary>
	public double MissTheMove { get; set; } = 84;
	public double MissSkill { get; set; } = 70;

	/// <summary>How far above an even effort the run for home goes.</summary>
	public double MoveOver { get; set; } = 0.012;

	/// <summary>Room behind the leader for a horse at the very back of the plan, in metres.</summary>
	public double BackGap { get; set; } = 27;

	/// <summary>Drawn wide with a turn close: how much further back a rider without instructions drops, 0 to 1 of the field.</summary>
	public double WideTakeBack { get; set; } = 0.30;

	/// <summary>Extra cost of racing inside another horse, lapped on its outside.</summary>
	public double Hemmed { get; set; } = 0.015;

	/// <summary>What the ground on a turn weighs against everything else when the rider picks the path, and what skill adds.</summary>
	public double Care { get; set; } = 0.47;
	public double CareSkill { get; set; } = 0.25;

	/// <summary>
	/// Told to save ground: what the ground weighs, and how much of the usual weight is left for being stuck behind horses
	/// and for deep going along the rail. The rider stays down there and waits for a gap, which may not come.
	/// </summary>
	public double SaveCare { get; set; } = 1.0;
	public double SaveStuck { get; set; } = 0.8;
	public double SaveDeep { get; set; } = 0.3;

	/// <summary>
	/// Told to stay clear: what the ground weighs, and how much more it weighs to be stuck behind horses. Such a rider also
	/// counts what dirt in the face and company cost this horse, over so many metres ahead. Left alone, a rider hardly
	/// thinks of it: it is the trainer who knows the horse.
	/// </summary>
	public double ClearCare { get; set; } = 0.65;
	public double ClearStuck { get; set; } = 1.3;
	public double ClearAhead { get; set; } = 50;

	/// <summary>Extra cost of dirt in the face, right behind another horse, for one that cannot stand it at all.</summary>
	public double KickbackCost { get; set; } = 0.14;

	/// <summary>Extra cost of being shut in, with a horse on the outside and no way out, for one that is afraid of it.</summary>
	public double Crowd { get; set; } = 0.12;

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
