using System;
using System.Collections.Generic;
using System.Linq;
using Turn = System.Numerics.Quaternion;
using Vector = System.Numerics.Vector3;

namespace HorseGame.Figures;

/// <summary>
/// Sets the feet of a horse where they belong. A clip holds the ground only at its own length of stride, and only while
/// no other clip is mixed in. For any other stride each hoof is led to its place, and the leg bends to follow: at hip and
/// stifle, or at shoulder and elbow. The hoof keeps the angle it had.
/// </summary>
public sealed class Legs
{
	private static readonly (string Upper, string Middle, string Hoof)[] Names =
	[
		("Humerus.L", "Radius.L", "HoofF.L"), ("Humerus.R", "Radius.R", "HoofF.R"), ("Femur.L", "Tibia.L", "HoofH.L"), ("Femur.R", "Tibia.R", "HoofH.R"),
	];

	/// <summary>The steps of one leg in one clip: how far forward and how high the hoof is, frame after frame, and where it is halfway through its time on the ground.</summary>
	private sealed record Steps((float Forward, float High)[] Path, float Middle);

	private readonly ClipSet _clips;
	private readonly int[][] _chains;                 // bones from the root down to each hoof
	private readonly int[] _upper;                    // where in its chain each leg begins to bend
	private readonly Dictionary<ClipSet.Clip, Steps[]> _steps = [];

	public static int Count => Names.Length;

	/// <param name="gaits">Clips the horse can run or walk in, and the metres a stride of each covers.</param>
	public Legs(FigureModel model, params (string Clip, double Stride)[] gaits)
	{
		_clips = model.Clips;
		_chains = [.. Names.Select(n => Chain(model, model.Bone(n.Hoof)))];
		_upper = [.. Names.Select((n, i) => Array.IndexOf(_chains[i], model.Bone(n.Upper)))];
		var pose = new Pose(_clips);
		foreach (var (name, stride) in gaits)
		{
			var clip = _clips[name];
			var steps = new Steps[Count];
			for (var leg = 0; leg < Count; leg++)
			{
				var path = new (float, float)[clip.Frames];
				for (var frame = 0; frame < path.Length; frame++)
				{
					pose.Mix(clip, clip.Length * frame / (clip.Frames - 1));
					path[frame] = Hoof(pose, leg);
				}
				steps[leg] = new Steps(path, MiddleOfStance(path, (float)stride));
			}
			_steps[clip] = steps;
		}
	}

	private static int[] Chain(FigureModel model, int bone)
	{
		var chain = new List<int>();
		for (; bone >= 0; bone = model.Parent(bone))
			chain.Insert(0, bone);
		return [.. chain];
	}

	/// <summary>A hoof is on the ground while it goes back as fast as the ground does.</summary>
	private static float MiddleOfStance((float Forward, float High)[] path, float stride)
	{
		var (first, last) = (float.MinValue, float.MaxValue);
		var ground = stride / (path.Length - 1);
		for (var i = 1; i < path.Length; i++)
		{
			var back = path[i - 1].Forward - path[i].Forward;
			if (Math.Abs(back - ground) > ground * 0.15f)
				continue;
			first = Math.Max(first, path[i - 1].Forward);
			last = Math.Min(last, path[i].Forward);
		}
		return (first + last) / 2;
	}

	/// <summary>How far in front of the middle of the horse a hoof is, halfway through its time on the ground.</summary>
	public float Middle(ClipSet.Clip clip, int leg) => _steps[clip][leg].Middle;

	/// <summary>Where a gait has a hoof at some phase, when a stride is <paramref name="share"/> of its full length.</summary>
	public (float Forward, float High) Step(ClipSet.Clip clip, int leg, double phase, float share)
	{
		var steps = _steps[clip][leg];
		var exact = (phase - Math.Floor(phase)) * (steps.Path.Length - 1);
		var i = Math.Min((int)exact, steps.Path.Length - 2);
		var t = (float)(exact - i);
		var (a, b) = (steps.Path[i], steps.Path[i + 1]);
		return (steps.Middle + (a.Forward + (b.Forward - a.Forward) * t - steps.Middle) * share, a.High + (b.High - a.High) * t);
	}

	/// <summary>Where a hoof is in a pose.</summary>
	public (float Forward, float High) Hoof(Pose pose, int leg)
	{
		var (turn, at) = (Turn.Identity, Vector.Zero);
		foreach (var bone in _chains[leg])
			Follow(pose, bone, ref turn, ref at);
		return (at.Z, at.Y);
	}

	private static void Follow(Pose pose, int bone, ref Turn turn, ref Vector at)
	{
		var move = pose.Moves[bone];
		at += Vector.Transform(new Vector(move.X, move.Y, move.Z), turn);
		turn *= pose.Turns[bone];
	}

	/// <summary>Leads a hoof to a place, seen from the side.</summary>
	public void Lead(Pose pose, int leg, float forward, float high)
	{
		var chain = _chains[leg];
		var upper = _upper[leg];
		Span<Turn> turns = stackalloc Turn[chain.Length];
		Span<Vector> places = stackalloc Vector[chain.Length];
		var (turn, at) = (Turn.Identity, Vector.Zero);
		for (var i = 0; i < chain.Length; i++)
		{
			Follow(pose, chain[i], ref turn, ref at);
			(turns[i], places[i]) = (turn, at);
		}

		// Two straight pieces, from hip to stifle and from there to the hoof. The bend between them gives the distance,
		// then the whole leg swings to the place.
		var (hip, knee, hoof) = (places[upper], places[upper + 1], places[^1]);
		var (thigh, shank) = (Length(knee - hip), Length(hoof - knee));
		var line = Angle(knee - hip);
		var bend = MathF.IEEERemainder(Angle(hoof - knee) - line, MathF.Tau);
		var (dz, dy) = (forward - hip.Z, high - hip.Y);
		var bent = MathF.Acos(Math.Clamp((dz * dz + dy * dy - thigh * thigh - shank * shank) / (2 * thigh * shank), -1, 0.9995f)) * MathF.Sign(bend);
		var swing = MathF.IEEERemainder(MathF.Atan2(dy, dz) - line - MathF.Atan2(shank * MathF.Sin(bent), thigh + shank * MathF.Cos(bent)), MathF.Tau);

		var (first, second) = (About(-swing), About(bend - bent));
		pose.Turns[chain[upper]] = Turn.Conjugate(turns[upper - 1]) * first * turns[upper];
		pose.Turns[chain[upper + 1]] = Turn.Conjugate(turns[upper]) * second * turns[upper + 1];
		pose.Turns[chain[^1]] = Turn.Conjugate(turns[^2]) * Turn.Conjugate(first * second) * turns[^1];
	}

	private static float Length(Vector v) => MathF.Sqrt(v.Y * v.Y + v.Z * v.Z);

	private static float Angle(Vector v) => MathF.Atan2(v.Y, v.Z);

	private static Turn About(float radians) => Turn.CreateFromAxisAngle(Vector.UnitX, radians);
}
