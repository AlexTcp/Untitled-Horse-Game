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

	/// <summary>A whole piece as a single mesh with one surface for each of its materials, and thinner versions of it for the distance.</summary>
	public static ArrayMesh Mesh(string name)
	{
		if (Meshes.TryGetValue(name, out var made))
			return made;
		var piece = Piece(name);
		var tools = new List<(Material Material, SurfaceTool Tool)>();
		Collect(piece, Transform3D.Identity, tools);
		piece.Free();
		var mesh = new ImporterMesh();
		foreach (var (material, tool) in tools)
			mesh.AddSurface(Godot.Mesh.PrimitiveType.Triangles, tool.CommitToArrays(), null, null, material);
		mesh.GenerateLods(60, 25, []);
		return Meshes[name] = mesh.GetMesh();
	}

	/// <summary>The same piece with some of its materials in other colours, by their names.</summary>
	public static ArrayMesh Mesh(string name, Dictionary<string, Color> paints)
	{
		if (paints.Count == 0)
			return Mesh(name);
		var key = name + ":" + string.Join(",", paints.Values);
		if (Meshes.TryGetValue(key, out var made))
			return made;
		Meshes[key] = made = (ArrayMesh)Mesh(name).Duplicate();
		for (var i = 0; i < made.GetSurfaceCount(); i++)
			if (made.SurfaceGetMaterial(i) is BaseMaterial3D old && paints.TryGetValue(old.ResourceName, out var color))
			{
				var painted = (BaseMaterial3D)old.Duplicate();
				painted.AlbedoColor = color;
				made.SurfaceSetMaterial(i, painted);
			}
		return made;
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
	/// <param name="tints">Four numbers of its own for each copy, handed to the shader as INSTANCE_CUSTOM.</param>
	/// <param name="seen">Metres from which a square is no longer drawn, 0 for always.</param>
	/// <param name="layers">The lights that fall on them.</param>
	public static void Strew(this Node3D parent, Mesh mesh, List<Transform3D> places, List<Color> tints = null, Material material = null, float square = 90, float seen = 0, bool shadow = true, uint layers = 1)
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
				Multimesh = many, Position = middle, MaterialOverride = material, VisibilityRangeEnd = seen > 0 ? seen + square : 0,
				Layers = layers, CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
			});
		}
	}

	/// <summary>The soft light from the camera falls on this piece, too.</summary>
	public static Node3D Lit(this Node3D piece)
	{
		foreach (var mesh in piece.FindChildren("*", "MeshInstance3D", true, false))
			((MeshInstance3D)mesh).Layers |= RaceField.Layer;
		return piece;
	}

	/// <summary>A figure in the picture: lit like the horses, and left out from so many metres on.</summary>
	public static Node3D InSight(this Node3D figure, float seen)
	{
		foreach (var mesh in figure.Lit().FindChildren("*", "MeshInstance3D", true, false))
			((MeshInstance3D)mesh).VisibilityRangeEnd = seen;
		return figure;
	}

	/// <summary>Gives every surface of one material a colour of its own on this piece only.</summary>
	public static void Paint(this Node node, string material, Color color)
	{
		if (node is MeshInstance3D { Mesh: { } mesh } instance)
			for (var i = 0; i < mesh.GetSurfaceCount(); i++)
				if (mesh.SurfaceGetMaterial(i) is BaseMaterial3D old && old.ResourceName == material)
				{
					var painted = (BaseMaterial3D)old.Duplicate();
					painted.AlbedoColor = color;
					instance.SetSurfaceOverrideMaterial(i, painted);
				}
		foreach (var child in node.GetChildren())
			child.Paint(material, color);
	}

	/// <summary>Gives a piece the colours of a track, by the names of its materials.</summary>
	public static Node3D In(this Node3D piece, Dictionary<string, Color> paints)
	{
		foreach (var (material, color) in paints)
			piece.Paint(material, color);
		return piece;
	}

	/// <summary>Letters standing on a board, seen from its front.</summary>
	public static Label3D Sign(string text, Font font, float height, Color color, Vector3 at, int size = 96) => new()
	{
		Text = text, Font = font, FontSize = size, PixelSize = height / size, Modulate = color, Position = at, OutlineSize = 0, Shaded = true, DoubleSided = false,
		AlphaCut = Label3D.AlphaCutMode.Disabled, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
	};
}
