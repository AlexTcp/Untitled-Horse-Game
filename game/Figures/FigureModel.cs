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
	public ClipSet Clips { get; }

	private readonly Mesh _mesh;
	private readonly Skin _skin;
	private readonly string[] _bones;
	private readonly int[] _parents;
	private readonly Transform3D[] _rests;

	/// <summary>The point of the model that is furthest forward: the nose of a horse.</summary>
	public Vector3 Front { get; }

	/// <param name="path">The model.</param>
	/// <param name="pieces">Material names in the order of the numbers the shader knows them by. Pieces not named are left out.</param>
	public FigureModel(string path, params string[] pieces)
	{
		var scene = GD.Load<PackedScene>(path).Instantiate();
		var skeleton = Find<Skeleton3D>(scene);
		var count = skeleton.GetBoneCount();
		(_bones, _parents, _rests) = (new string[count], new int[count], new Transform3D[count]);
		for (var i = 0; i < count; i++)
			(_bones[i], _parents[i], _rests[i]) = (skeleton.GetBoneName(i), skeleton.GetBoneParent(i), skeleton.GetBoneRest(i));
		if (Find<AnimationPlayer>(scene) is { } player)
			Clips = new ClipSet(skeleton, player);
		var joined = new JoinedMesh();
		foreach (var node in skeleton.GetChildren())
		{
			if (node is not MeshInstance3D { Mesh: ArrayMesh mesh } instance)
				continue;
			_skin ??= Bound(instance.Skin);
			for (var i = 0; i < mesh.GetSurfaceCount(); i++)
				if (Array.IndexOf(pieces, mesh.SurfaceGetMaterial(i).ResourceName) is >= 0 and var piece)
					joined.Add(mesh.SurfaceGetArrays(i), piece);
		}
		_mesh = joined.Build();
		Front = joined.Front;
		scene.Free();
	}

	/// <summary>
	/// The skin with its bones by number. The importer gives a bone another name when a mesh is called the same, but the
	/// tack has the bones of the horse in the same order.
	/// </summary>
	private Skin Bound(Skin skin)
	{
		var bound = new Skin();
		bound.SetBindCount(skin.GetBindCount());
		for (var i = 0; i < skin.GetBindCount(); i++)
		{
			var name = skin.GetBindName(i).ToString();
			bound.SetBindBone(i, name == "" ? skin.GetBindBone(i) : Bone(name));
			bound.SetBindPose(i, skin.GetBindPose(i));
		}
		return bound;
	}

	public int Bone(string name) => Array.IndexOf(_bones, name);

	public int Parent(int bone) => _parents[bone];

	/// <summary>Where a bone sits on its parent at rest.</summary>
	public Transform3D Rest(int bone) => _rests[bone];

	/// <summary>Where a bone is on the resting model.</summary>
	public Transform3D RestInModel(int bone) => _parents[bone] < 0 ? _rests[bone] : RestInModel(_parents[bone]) * _rests[bone];

	/// <summary>A skeleton of its own for one figure, wearing the mesh.</summary>
	public Skeleton3D Make(Material material)
	{
		var skeleton = new Skeleton3D();
		for (var i = 0; i < _bones.Length; i++)
			skeleton.AddBone(_bones[i]);
		for (var i = 0; i < _bones.Length; i++)
		{
			skeleton.SetBoneParent(i, _parents[i]);
			skeleton.SetBoneRest(i, _rests[i]);
			skeleton.SetBonePose(i, _rests[i]);
		}
		Dress(skeleton, material);
		return skeleton;
	}

	/// <summary>Hangs the mesh on a skeleton that has the same bones, as the tack goes on the horse.</summary>
	public MeshInstance3D Dress(Skeleton3D skeleton, Material material)
	{
		var body = new MeshInstance3D { Mesh = _mesh, Skin = _skin, MaterialOverride = material };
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
