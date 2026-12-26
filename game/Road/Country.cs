using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using HorseGame.Core.Content;

namespace HorseGame.Road;

/// <summary>A place on the map with whatever else there is to say about it: how it is turned, or its size.</summary>
public readonly record struct Spot(float X, float Z, float Turn, float Size);

/// <summary>A track on the map, and where its name is written.</summary>
public sealed record TrackSpot(string Id, float[] At, float[] Sign, float Turn, float Long, float Wide)
{
	public Vector2 Middle => new(At[0], At[1]);
	public Vector2 Written => new(Sign[0], Sign[1]);
}

/// <summary>A line over the map, to be driven along by its length.</summary>
public sealed class Route
{
	private readonly Vector2[] _points;
	private readonly float[] _far;

	public Route(IEnumerable<Vector2> points)
	{
		_points = [.. points];
		_far = new float[_points.Length];
		for (var i = 1; i < _points.Length; i++)
			_far[i] = _far[i - 1] + _points[i].DistanceTo(_points[i - 1]);
	}

	public float Length => _far[^1];
	public IReadOnlyList<Vector2> Points => _points;

	/// <summary>The place so many metres along. Beyond the ends the line goes straight on.</summary>
	public Vector2 At(float far)
	{
		var i = Array.BinarySearch(_far, far);
		i = Mathf.Clamp(i >= 0 ? i : ~i - 1, 0, _points.Length - 2);
		return _points[i] + (_points[i + 1] - _points[i]) * ((far - _far[i]) / Mathf.Max(_far[i + 1] - _far[i], 1e-4f));
	}
}

/// <summary>
/// The country on the map: how high it lies, when its season turns, and what stands where. All of it was worked out by
/// tools/prints/country_map.py, which has also painted the map, so that everything fits.
/// </summary>
public sealed class Country
{
	private const float Step = 0.125f;

	private sealed record Paper(float[] Size, List<TrackSpot> Tracks, Dictionary<int, float[]> Trees, Dictionary<int, float[]> Houses, Dictionary<int, float[]> Beasts, float[] Bridges, float[][] Legs, float[] Railway, float[] Lake, float[] Sea);

	private static Country _known;
	private readonly Paper _paper;
	private readonly float[] _numbers;
	private readonly int _across, _down;

	private Country()
	{
		_paper = JsonSerializer.Deserialize<Paper>(FileAccess.GetFileAsString("res://assets/models/country.json"), GameContent.Json);
		(_across, _down) = ((int)(_paper.Size[0] / Step) + 1, (int)(_paper.Size[1] / Step) + 1);
		using var lie = GD.Load<Texture2D>("res://assets/prints/map/lie.webp").GetImage();
		lie.Convert(Image.Format.Rgb8);
		var bytes = lie.GetData();
		_numbers = new float[_across * _down * 3];
		for (var i = 0; i < _numbers.Length; i++)
			_numbers[i] = ((bytes[i * 3] << 8) + bytes[i * 3 + 1]) / 65535f * 4;
		Legs = [.. _paper.Legs.Select(leg => new Route(Pairs(leg)))];
		Railway = new Route(Pairs(_paper.Railway));
	}

	public static Country Get() => _known ??= new Country();

	public Vector2 Size => new(_paper.Size[0], _paper.Size[1]);
	public IReadOnlyList<TrackSpot> Tracks => _paper.Tracks;
	/// <summary>The road from each meet to the next.</summary>
	public IReadOnlyList<Route> Legs { get; }
	public Route Railway { get; }
	public IEnumerable<Spot> Trees(int kind) => _paper.Trees.GetValueOrDefault(kind, []).Chunk(3).Select(t => new Spot(t[0], t[1], 0, t[2]));
	public IEnumerable<Spot> Houses(int kind) => _paper.Houses.GetValueOrDefault(kind, []).Chunk(4).Select(t => new Spot(t[0], t[1], t[2], t[3]));
	public IEnumerable<Spot> Beasts(int kind) => _paper.Beasts.GetValueOrDefault(kind, []).Chunk(3).Select(t => new Spot(t[0], t[1], t[2], 1));
	/// <summary>Where a road crosses water: its middle, direction, length and width.</summary>
	public IEnumerable<(Vector2 At, float Turn, float Long, float Wide)> Bridges => _paper.Bridges.Chunk(5).Select(b => (new Vector2(b[0], b[1]), b[2], b[3], b[4]));

	public float Height(Vector2 at) => Read(at, 0);

	/// <summary>When the vans on the road to the next meet have turned the season of a place: 0 as they leave, 1 as they arrive.</summary>
	/// <param name="leg">1 on the way to the second meet, 2 to the third.</param>
	public float Turns(Vector2 at, int leg) => Read(at, leg) - 1;

	/// <summary>A place on the ground, or so high over it.</summary>
	public Vector3 On(Vector2 at, float up = 0) => new(at.X, Height(at) + up, at.Y);

	private float Read(Vector2 at, int page)
	{
		var (x, z) = (Mathf.Clamp((at.X + Size.X / 2) / Step, 0, _across - 1.001f), Mathf.Clamp((at.Y + Size.Y / 2) / Step, 0, _down - 1.001f));
		var (i, j) = ((int)x, (int)z);
		var first = page * _across * _down + j * _across + i;
		return Mathf.Lerp(Mathf.Lerp(_numbers[first], _numbers[first + 1], x - i), Mathf.Lerp(_numbers[first + _across], _numbers[first + _across + 1], x - i), z - j);
	}

	/// <summary>The relief the map is glued to. UV2 tells the shader when the season of a place turns.</summary>
	public ArrayMesh Ground(int leg)
	{
		var count = _across * _down;
		var (points, normals, turns, corners) = (new Vector3[count], new Vector3[count], new Vector2[count], new int[(_across - 1) * (_down - 1) * 6]);
		for (var j = 0; j < _down; j++)
			for (var i = 0; i < _across; i++)
			{
				var at = j * _across + i;
				points[at] = new Vector3(i * Step - Size.X / 2, _numbers[at], j * Step - Size.Y / 2);
				var (dx, dz) = (_numbers[at + (i + 1 < _across ? 1 : 0)] - _numbers[at - (i > 0 ? 1 : 0)], _numbers[at + (j + 1 < _down ? _across : 0)] - _numbers[at - (j > 0 ? _across : 0)]);
				normals[at] = new Vector3(-dx, 2 * Step, -dz).Normalized();
				turns[at] = new Vector2(_numbers[leg * count + at] - 1, 0);
			}
		var next = 0;
		for (var j = 0; j + 1 < _down; j++)
			for (var i = 0; i + 1 < _across; i++)
			{
				var at = j * _across + i;
				foreach (var corner in new[] { at, at + 1, at + _across, at + 1, at + _across + 1, at + _across })
					corners[next++] = corner;
			}
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = points;
		arrays[(int)Mesh.ArrayType.Normal] = normals;
		arrays[(int)Mesh.ArrayType.TexUV2] = turns;
		arrays[(int)Mesh.ArrayType.Index] = corners;
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		return mesh;
	}

	private static IEnumerable<Vector2> Pairs(float[] numbers) => numbers.Chunk(2).Select(p => new Vector2(p[0], p[1]));
}
