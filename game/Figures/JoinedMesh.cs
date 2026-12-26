using System;
using System.Collections.Generic;
using Godot;

namespace HorseGame.Figures;

/// <summary>Several skinned surfaces written one behind the other into one. See <see cref="FigureModel"/>.</summary>
public sealed class JoinedMesh
{
	private readonly List<Vector3> _points = [], _normals = [];
	private readonly List<Color> _colors = [];
	private readonly List<Vector2> _uv = [], _uv2 = [];
	private readonly List<float> _rest = [], _weights = [];
	private readonly List<int> _bones = [], _indices = [];
	private readonly List<float> _tangents = [], _lie = [];

	public Vector3 Front { get; private set; }

	/// <param name="surface">Its arrays.</param>
	/// <param name="piece">The number the shader knows it by.</param>
	/// <param name="hair">
	/// The way hair lies on it, if it has any. It becomes the tangent, which turns with the bones, and in CUSTOM1 stand the
	/// height and the forward part of tangent and binormal at rest: with both the shader can lay a relief drawn from the side on the skin.
	/// </param>
	public void Add(Godot.Collections.Array surface, int piece, HairFlow hair = null)
	{
		var first = _points.Count;
		var points = (Vector3[])surface[(int)Mesh.ArrayType.Vertex];
		_points.AddRange(points);
		_normals.AddRange((Vector3[])surface[(int)Mesh.ArrayType.Normal]);
		var colors = surface[(int)Mesh.ArrayType.Color];
		_colors.AddRange(colors.VariantType == Variant.Type.Nil ? Filled(points.Length, Colors.White) : (Color[])colors);
		_uv.AddRange(Map(surface[(int)Mesh.ArrayType.TexUV], points.Length));
		_uv2.AddRange(Map(surface[(int)Mesh.ArrayType.TexUV2], points.Length));
		_bones.AddRange((int[])surface[(int)Mesh.ArrayType.Bones]);
		_weights.AddRange((float[])surface[(int)Mesh.ArrayType.Weights]);
		foreach (var p in points)
		{
			_rest.AddRange([p.X, p.Y, p.Z, piece]);
			if (p.Z > Front.Z)
				Front = p;
		}
		foreach (var i in (int[])surface[(int)Mesh.ArrayType.Index])
			_indices.Add(first + i);
		if (hair == null)
			return;
		for (var i = first; i < _points.Count; i++)
		{
			var normal = _normals[i].Normalized();
			var way = hair.Way(_points[i], piece);
			way = (way - normal * way.Dot(normal)).Normalized();
			if (way == Vector3.Zero)
				way = normal.Cross(Vector3.Right).Normalized();
			var across = normal.Cross(way);
			_tangents.AddRange([way.X, way.Y, way.Z, 1]);
			_lie.AddRange([way.Y, way.Z, across.Y, across.Z]);
		}
	}

	private static Vector2[] Map(Variant uv, int count) => uv.VariantType == Variant.Type.Nil ? new Vector2[count] : (Vector2[])uv;

	private static T[] Filled<T>(int count, T value)
	{
		var all = new T[count];
		Array.Fill(all, value);
		return all;
	}

	public ArrayMesh Build()
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
		arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
		arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
		arrays[(int)Mesh.ArrayType.TexUV] = _uv.ToArray();
		arrays[(int)Mesh.ArrayType.TexUV2] = _uv2.ToArray();
		arrays[(int)Mesh.ArrayType.Custom0] = _rest.ToArray();
		arrays[(int)Mesh.ArrayType.Bones] = _bones.ToArray();
		arrays[(int)Mesh.ArrayType.Weights] = _weights.ToArray();
		arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
		var flags = (ulong)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift;
		if (_tangents.Count > 0)
		{
			arrays[(int)Mesh.ArrayType.Tangent] = _tangents.ToArray();
			arrays[(int)Mesh.ArrayType.Custom1] = _lie.ToArray();
			flags |= (ulong)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom1Shift;
		}
		// The importer's own mesh knows how to make thinner versions for the distance.
		var mesh = new ImporterMesh();
		mesh.AddSurface(Mesh.PrimitiveType.Triangles, arrays, flags: flags);
		mesh.GenerateLods(60, 25, []);
		return mesh.GetMesh();
	}
}
