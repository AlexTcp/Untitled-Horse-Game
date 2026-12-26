using System;
using System.Collections.Generic;
using Godot;

namespace HorseGame.Figures;

using Skin = Godot.Skin;

/// <summary>
/// A skinned model made ready for a crowd of figures: all its pieces joined into one mesh, so that a horse, a rider and
/// the tack are one draw each. The shaders tell the pieces apart, and find a place on the skin whatever the pose, by
/// CUSTOM0: where the point lies on the model at rest, and in w the number of its piece.
/// </summary>
public sealed class FigureModel
{
	public ClipSet Clips => _source.Clips;

	/// <summary>What the file of a model holds. The points have to be fetched back from the graphics card, which is slow: once for each file is enough.</summary>
	private sealed class Source
	{
		public string[] Bones;
		public int[] Parents;
		public Transform3D[] Rests;
		public Skin Skin;
		public ClipSet Clips;
		public readonly List<(string Piece, Godot.Collections.Array Surface)> Surfaces = [];
	}

	private static readonly Dictionary<string, Source> Sources = [];

	private readonly Source _source;
	private readonly Mesh _mesh;

	/// <summary>The point of the model that is furthest forward: the nose of a horse.</summary>
	public Vector3 Front { get; }

	/// <param name="path">The model.</param>
	/// <param name="pieces">Material names in the order of the numbers the shader knows them by. Pieces not named are left out.</param>
	public FigureModel(string path, params string[] pieces) : this(path, null, pieces)
	{
	}

	/// <param name="path">The model.</param>
	/// <param name="hair">The way its hair lies, if it has a coat.</param>
	/// <param name="pieces">As above.</param>
	public FigureModel(string path, HairFlow hair, params string[] pieces)
	{
		if (!Sources.TryGetValue(path, out _source))
			Sources[path] = _source = Read(path);
		var joined = new JoinedMesh();
		foreach (var (name, surface) in _source.Surfaces)
			if (Array.IndexOf(pieces, name) is >= 0 and var piece)
				joined.Add(surface, piece, hair);
		_mesh = joined.Build();
		Front = joined.Front;
	}

	private static Source Read(string path)
	{
		var scene = GD.Load<PackedScene>(path).Instantiate();
		var skeleton = Find<Skeleton3D>(scene);
		var count = skeleton.GetBoneCount();
		var source = new Source { Bones = new string[count], Parents = new int[count], Rests = new Transform3D[count] };
		for (var i = 0; i < count; i++)
			(source.Bones[i], source.Parents[i], source.Rests[i]) = (skeleton.GetBoneName(i), skeleton.GetBoneParent(i), skeleton.GetBoneRest(i));
		if (Find<AnimationPlayer>(scene) is { } player)
			source.Clips = new ClipSet(skeleton, player);
		foreach (var node in skeleton.GetChildren())
		{
			if (node is not MeshInstance3D { Mesh: ArrayMesh mesh } instance)
				continue;
			source.Skin ??= Bound(instance.Skin, source.Bones);
			for (var i = 0; i < mesh.GetSurfaceCount(); i++)
				source.Surfaces.Add((mesh.SurfaceGetMaterial(i).ResourceName, mesh.SurfaceGetArrays(i)));
		}
		scene.Free();
		return source;
	}

	/// <summary>
	/// The skin with its bones by number. The importer gives a bone another name when a mesh is called the same, but the
	/// tack has the bones of the horse in the same order.
	/// </summary>
	private static Skin Bound(Skin skin, string[] bones)
	{
		var bound = new Skin();
		bound.SetBindCount(skin.GetBindCount());
		for (var i = 0; i < skin.GetBindCount(); i++)
		{
			var name = skin.GetBindName(i).ToString();
			bound.SetBindBone(i, name == "" ? skin.GetBindBone(i) : Array.IndexOf(bones, name));
			bound.SetBindPose(i, skin.GetBindPose(i));
		}
		return bound;
	}

	public int Bone(string name) => Array.IndexOf(_source.Bones, name);

	public int Parent(int bone) => _source.Parents[bone];

	/// <summary>Where a bone sits on its parent at rest.</summary>
	public Transform3D Rest(int bone) => _source.Rests[bone];

	/// <summary>Where a bone is on the resting model.</summary>
	public Transform3D RestInModel(int bone) => _source.Parents[bone] < 0 ? _source.Rests[bone] : RestInModel(_source.Parents[bone]) * _source.Rests[bone];

	/// <summary>Where a bone is in a pose.</summary>
	public Transform3D Place(Pose pose, int bone)
	{
		var turn = pose.Turns[bone];
		var own = new Transform3D(new Basis(new Quaternion(turn.X, turn.Y, turn.Z, turn.W)), pose.Moves[bone]);
		return _source.Parents[bone] < 0 ? own : Place(pose, _source.Parents[bone]) * own;
	}

	/// <summary>Turns a bone, and all that hangs on it, about an axis of the whole model.</summary>
	public void Turn(Pose pose, int bone, Vector3 axis, float radians)
	{
		var parent = _source.Parents[bone] < 0 ? Basis.Identity : Place(pose, _source.Parents[bone]).Basis;
		var own = (parent.Inverse() * axis).Normalized();
		pose.Turns[bone] = System.Numerics.Quaternion.CreateFromAxisAngle(new(own.X, own.Y, own.Z), radians) * pose.Turns[bone];
	}

	/// <summary>A skeleton of its own for one figure, wearing the mesh.</summary>
	public Skeleton3D Make(Material material)
	{
		var skeleton = new Skeleton3D();
		for (var i = 0; i < _source.Bones.Length; i++)
			skeleton.AddBone(_source.Bones[i]);
		for (var i = 0; i < _source.Bones.Length; i++)
		{
			skeleton.SetBoneParent(i, _source.Parents[i]);
			skeleton.SetBoneRest(i, _source.Rests[i]);
			skeleton.SetBonePose(i, _source.Rests[i]);
		}
		Dress(skeleton, material);
		return skeleton;
	}

	/// <summary>Hangs the mesh on a skeleton that has the same bones, as the tack goes on the horse.</summary>
	public MeshInstance3D Dress(Skeleton3D skeleton, Material material)
	{
		var body = new MeshInstance3D { Mesh = _mesh, Skin = _source.Skin, MaterialOverride = material };
		skeleton.AddChild(body);
		body.Skeleton = "..";
		return body;
	}

	private static T Find<T>(Node node) where T : Node
	{
		if (node is T found)
			return found;
		foreach (var child in node.GetChildren())
			if (Find<T>(child) is { } deeper)
				return deeper;
		return null;
	}
}
