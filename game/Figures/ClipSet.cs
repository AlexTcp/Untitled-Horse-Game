using System;
using System.Collections.Generic;
using Godot;
using Turn = System.Numerics.Quaternion;

namespace HorseGame.Figures;

/// <summary>
/// The clips of one model as plain arrays. A figure picks any moment of any clip and mixes them itself: a full field costs
/// next to nothing, and the same moment of a race always gives the same pose, whether it is played, paused or sought.
/// </summary>
public sealed class ClipSet
{
	private const double Fps = 30;

	public sealed class Clip
	{
		public double Length;
		public bool Loops;
		public int Frames;

		/// <summary>Frame after frame, all bones in the skeleton's order.</summary>
		public Turn[] Turns;
		public Vector3[] Moves;
	}

	private readonly Dictionary<string, Clip> _clips = [];

	public int Bones { get; }

	/// <summary>Bones that also slide. The others only turn.</summary>
	public IReadOnlyList<int> Sliding { get; }

	/// <summary>Where each bone sits on its parent at rest.</summary>
	public Vector3[] Seats { get; }

	public Clip this[string name] => _clips[name];

	public ClipSet(Skeleton3D skeleton, AnimationPlayer player)
	{
		Bones = skeleton.GetBoneCount();
		Seats = new Vector3[Bones];
		for (var bone = 0; bone < Bones; bone++)
			Seats[bone] = skeleton.GetBoneRest(bone).Origin;
		var sliding = new SortedSet<int>();
		foreach (var name in player.GetAnimationList())
			_clips[name] = Read(skeleton, player.GetAnimation(name), sliding);
		Sliding = [.. sliding];
	}

	private Clip Read(Skeleton3D skeleton, Animation animation, SortedSet<int> sliding)
	{
		var frames = (int)Math.Round(animation.Length * Fps) + 1;
		var clip = new Clip
		{
			Length = animation.Length, Loops = animation.LoopMode != Animation.LoopModeEnum.None, Frames = frames,
			Turns = new Turn[frames * Bones], Moves = new Vector3[frames * Bones],
		};
		for (var bone = 0; bone < Bones; bone++)
		{
			var rest = skeleton.GetBoneRest(bone);
			var turn = Of(rest.Basis.GetRotationQuaternion());
			for (var i = bone; i < clip.Turns.Length; i += Bones)
				(clip.Turns[i], clip.Moves[i]) = (turn, rest.Origin);
		}
		for (var track = 0; track < animation.GetTrackCount(); track++)
		{
			var bone = skeleton.FindBone(animation.TrackGetPath(track).GetConcatenatedSubNames());
			var slides = animation.TrackGetType(track) == Animation.TrackType.Position3D;
			for (var frame = 0; frame < frames; frame++)
			{
				var at = Math.Min(frame / Fps, animation.Length);
				if (slides)
					clip.Moves[frame * Bones + bone] = animation.PositionTrackInterpolate(track, at);
				else
					clip.Turns[frame * Bones + bone] = Of(animation.RotationTrackInterpolate(track, at));
			}
			if (slides)
				sliding.Add(bone);
		}
		return clip;
	}

	private static Turn Of(Quaternion q) => new(q.X, q.Y, q.Z, q.W);
}

/// <summary>Where a skeleton's bones are: clips are mixed into it, and the result is handed to the skeleton in one go.</summary>
public sealed class Pose(ClipSet clips)
{
	public readonly Turn[] Turns = new Turn[clips.Bones];
	public readonly Vector3[] Moves = (Vector3[])clips.Seats.Clone();

	/// <summary>Moves the pose toward a moment of a clip, in seconds: 1 takes the clip as it is, 0 leaves the pose alone.</summary>
	public void Mix(ClipSet.Clip clip, double seconds, float weight = 1)
	{
		if (weight <= 0)
			return;
		var at = clip.Loops ? seconds - Math.Floor(seconds / clip.Length) * clip.Length : Math.Clamp(seconds, 0, clip.Length);
		var exact = at / clip.Length * (clip.Frames - 1);
		var frame = Math.Min((int)exact, clip.Frames - 2);
		var t = (float)(exact - frame);
		int a = frame * clips.Bones, b = a + clips.Bones;
		for (var i = 0; i < Turns.Length; i++)
		{
			var turn = Turn.Lerp(clip.Turns[a + i], clip.Turns[b + i], t);
			Turns[i] = weight >= 1 ? turn : Turn.Lerp(Turns[i], turn, weight);
		}
		foreach (var i in clips.Sliding)
		{
			var move = clip.Moves[a + i].Lerp(clip.Moves[b + i], t);
			Moves[i] = weight >= 1 ? move : Moves[i].Lerp(move, weight);
		}
	}

	/// <summary>Turns one bone further, about its own sideways axis: above 0 as a neck that goes down.</summary>
	public void Nod(int bone, float radians) => Turns[bone] = Turns[bone] * Turn.CreateFromAxisAngle(System.Numerics.Vector3.UnitX, radians);

	public void CopyFrom(Pose other)
	{
		other.Turns.CopyTo(Turns, 0);
		other.Moves.CopyTo(Moves, 0);
	}

	/// <summary>Moves the pose toward another one.</summary>
	public void Mix(Pose other, float weight)
	{
		for (var i = 0; i < Turns.Length; i++)
			Turns[i] = Turn.Lerp(Turns[i], other.Turns[i], weight);
		foreach (var i in clips.Sliding)
			Moves[i] = Moves[i].Lerp(other.Moves[i], weight);
	}

	public void Write(Skeleton3D skeleton)
	{
		for (var i = 0; i < Turns.Length; i++)
		{
			var q = Turns[i];
			skeleton.SetBonePoseRotation(i, new Quaternion(q.X, q.Y, q.Z, q.W));
		}
		foreach (var i in clips.Sliding)
			skeleton.SetBonePosePosition(i, Moves[i]);
	}
}
