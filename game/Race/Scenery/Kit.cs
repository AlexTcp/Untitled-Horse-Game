using System.Collections.Generic;
using Godot;

namespace HorseGame.Race.Scenery;

/// <summary>The pieces of the environment kit, and ways to put many of them down cheaply.</summary>
public static class Kit
{
	private static readonly Dictionary<string, PackedScene> Scenes = [];
	private static readonly Dictionary<string, ArrayMesh> Meshes = [];

	/// <summary>One piece with its nodes, for what moves or carries a sign.</summary>
	public static Node3D Piece(string name) => Scene(name).Instantiate<Node3D>();

	/// <summary>A whole piece as a single mesh with one surface for each of its materials.</summary>
	public static ArrayMesh Mesh(string name)
	{
		if (Meshes.TryGetValue(name, out var made))
			return made;
		var piece = Piece(name);
		var tools = new List<(Material Material, SurfaceTool Tool)>();
		Collect(piece, Transform3D.Identity, tools);
		piece.Free();
		var mesh = new ArrayMesh();
		foreach (var (material, tool) in tools)
		{
			tool.Commit(mesh);
			mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
		}
		return Meshes[name] = mesh;
	}

	private static void Collect(Node node, Transform3D place, List<(Material Material, SurfaceTool Tool)> tools)
	{
		if (node is Node3D spatial)
			place *= spatial.Transform;
		if (node is MeshInstance3D { Mesh: { } mesh })
			for (var i = 0; i < mesh.GetSurfaceCount(); i++)
			{
				var material = mesh.SurfaceGetMaterial(i);
				var at = tools.FindIndex(t => t.Material.ResourceName == material.ResourceName);
				if (at < 0)
				{
					var tool = new SurfaceTool();
					tool.Begin(Godot.Mesh.PrimitiveType.Triangles);
					tools.Add((material, tool));
					at = tools.Count - 1;
				}
				tools[at].Tool.AppendFrom(mesh, i, place);
			}
		foreach (var child in node.GetChildren())
			Collect(child, place, tools);
	}

	private static PackedScene Scene(string name)
	{
		if (!Scenes.TryGetValue(name, out var scene))
			Scenes[name] = scene = GD.Load<PackedScene>($"res://assets/models/env/{name}.glb");
		return scene;
	}

	/// <summary>
	/// Puts down many copies of one mesh, cut into squares of the map so that whatever is out of view costs nothing.
	/// </summary>
	/// <param name="tints">A colour of its own for each copy, handed to the shader as INSTANCE_CUSTOM.</param>
	/// <param name="seen">Metres from which a square is no longer drawn, 0 for always.</param>
	public static void Strew(this Node3D parent, Mesh mesh, List<Transform3D> places, List<Color> tints = null, float square = 90, float seen = 0, bool shadow = true)
	{
		var squares = new Dictionary<Vector2I, List<int>>();
		for (var i = 0; i < places.Count; i++)
		{
			var key = new Vector2I(Mathf.FloorToInt(places[i].Origin.X / square), Mathf.FloorToInt(places[i].Origin.Z / square));
			if (!squares.TryGetValue(key, out var list))
				squares[key] = list = [];
			list.Add(i);
		}
		foreach (var (key, list) in squares)
		{
			// Positions count from the middle of the square, so that its distance to the camera is right.
			var middle = new Vector3((key.X + 0.5f) * square, 0, (key.Y + 0.5f) * square);
			var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = tints != null, Mesh = mesh, InstanceCount = list.Count };
			for (var i = 0; i < list.Count; i++)
			{
				var place = places[list[i]];
				many.SetInstanceTransform(i, new Transform3D(place.Basis, place.Origin - middle));
				if (tints != null)
					many.SetInstanceCustomData(i, tints[list[i]]);
			}
			parent.AddChild(new MultiMeshInstance3D
			{
				Multimesh = many, Position = middle, VisibilityRangeEnd = seen > 0 ? seen + square : 0,
				CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
			});
		}
	}
}
