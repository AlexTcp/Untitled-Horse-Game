using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace HorseGame.Race.Scenery;

/// <summary>The country round a track, after what data/tracks.json says about it: the shore, the town under the viaduct, the lake, the old park.</summary>
public enum Setting { Shore, Town, Lake, Park }

/// <summary>The lie of the land: flat under the courses and around the stand, rolling beyond, hollow where there is water.</summary>
public sealed class Land
{
	/// <summary>All open water stands at this height.</summary>
	public const float WaterLevel = -0.45f;

	/// <summary>How far out from the last course the land stays flat, so that cameras can move freely.</summary>
	public const float Lane = 27;

	private const float Far = 1500;

	private readonly Oval _oval;
	private readonly float _wire;
	private readonly FastNoiseLite _noise = new() { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.01f, FractalOctaves = 2, Seed = 3 };

	public Setting Setting { get; }

	public Land(Oval oval, float wire, string track)
	{
		(_oval, _wire) = (oval, wire);
		Setting = Of(track);
	}

	/// <summary>The country a track lies in, by its name.</summary>
	public static Setting Of(string track) => track switch { "Saltmarsh Park" => Setting.Shore, "Cinder Creek" => Setting.Town, "Alder Point" => Setting.Lake, _ => Setting.Park };

	/// <summary>Noise from -1 to 1 whose hills are about <paramref name="size"/> metres apart.</summary>
	private float Hills(float x, float z, float size) => _noise.GetNoise2D(x * 100 / size, z * 100 / size);

	private static float Ease(float low, float high, float x)
	{
		var t = Mathf.Clamp((x - low) / (high - low), 0, 1);
		return t * t * (3 - 2 * t);
	}

	public float Height(float x, float z)
	{
		var out_ = _oval.Out(x, z);
		if (out_ < _oval.InnerEdge)
			return -1.4f * Ease(-1.5f, 4, Pond(x, z));
		var free = out_ - _oval.Edge - Lane;
		// The chute sticks out of the oval.
		var (cx, cz) = (x * _oval.ChuteSide, z * _oval.ChuteSide);
		if (_oval.Chute > 0 && cx > _oval.Half)
			free = Math.Min(free, new Vector2(Math.Max(0, cx - _oval.Half - _oval.Chute - Lane), Math.Max(0, Math.Abs(cz + _oval.Radius + _oval.Width / 2) - _oval.Width / 2 - Lane)).Length());
		if (z > 0 && Math.Abs(x - _wire) < 190)
			free = Math.Min(free, out_ - _oval.Edge - 90);
		if (free <= 0)
			return 0;
		// 1 behind the backstretch, 0 behind the stand.
		var back = Ease(-0.2f, 0.5f, -z / (_oval.Radius + _oval.Edge));
		switch (Setting)
		{
			case Setting.Shore:
				// Two lines of dunes and then the beach. On the land side a marsh cut up by creeks.
				var dunes = Ease(6, 34, free) * (2.4f + 3.4f * Math.Abs(Hills(x, z, 55)) + 1.6f * Hills(x, z, 23)) * (1 - Ease(95, 130, free));
				var beach = -4 * Ease(112, 220, free);
				var marsh = -1.5f * Ease(0.12f, 0.02f, Math.Abs(Hills(x, z, 210))) * Ease(10, 50, free) + 0.3f * Hills(x, z, 40);
				return Mathf.Lerp(marsh, dunes + beach, back);
			case Setting.Lake:
				var shore = free - 26 - 14 * Hills(x, 0, 260);
				var basin = -3 * Ease(0, 22, shore) * back;
				// Wooded hills on the far side.
				var hills = Ease(-720, -1000, z) * (34 + 30 * Hills(x, 7, 420));
				return basin + hills + Ease(0, 160, free) * (1 - back) * (4 + 5 * Hills(x, z, 190));
			case Setting.Town:
				return Ease(0, 60, free) * Ease(0, 30, Streets.Off(_oval, x, z)) * 0.7f * Hills(x, z, 90);
			default:
				return Ease(0, 220, free) * (5 + 9 * Hills(x, z, 330)) + Ease(0, 40, free) * 0.5f * Hills(x, z, 60);
		}
	}

	/// <summary>How far inside the water of the infield a place is, in metres. Below 0 on the bank.</summary>
	private float Pond(float x, float z)
	{
		var (px, pz) = (x - _wire, z - _oval.Radius - _oval.InnerEdge);          // from the wire, and back from the rail
		float Pool(float mx, float mz, float rx, float rz) => rz * (1 - new Vector2((px - mx) / rx, (pz - mz) / rz).Length()) + 1.6f * Hills(x, z, 30);
		return Setting switch
		{
			// The creek winds through the infield from one culvert to the other.
			Setting.Town => Math.Min(6.5f + 1.8f * Mathf.Sin(x / 19) - Math.Abs(pz + 56 - 12 * Mathf.Sin(x / 41) - 5 * Mathf.Sin(x / 17)), (_oval.Half + 34 - Math.Abs(x)) * 0.5f),
			Setting.Park => Pool(-128, -60, 84, 23),
			Setting.Lake => Pool(-122, -58, 52, 17),
			_ => Math.Max(Pool(-150, -56, 44, 13), Pool(-62, -84, 38, 12)),
		};
	}

	/// <summary>About the middle of the water in the infield that lies before the stand.</summary>
	public Vector3 PondAt
	{
		get
		{
			var z = _oval.Radius + _oval.InnerEdge;
			if (Setting != Setting.Town)
				return new Vector3(_wire + (Setting switch { Setting.Park => -128, Setting.Lake => -122, _ => -62 }), 0, z + (Setting switch { Setting.Park => -58, Setting.Lake => -56, _ => -84 }));
			var x = _wire - 96;
			return new Vector3(x, 0, z - 56 + 12 * Mathf.Sin(x / 41) + 5 * Mathf.Sin(x / 17));
		}
	}

	/// <summary>How far from the bank a place on the water of the infield is, in metres.</summary>
	public float Swims(float x, float z) => Pond(x, z) - 1.5f;

	public bool Dry(float x, float z) => Height(x, z) > WaterLevel + 0.35f;

	/// <summary>The whole ground as one mesh. Its lines lie close together only where the banks of the pond are.</summary>
	public ArrayMesh Mesh()
	{
		var xs = Lines(-_oval.Half - 50, _oval.Half + 50);
		var zs = Lines(_oval.Radius + _oval.InnerEdge - 104, _oval.Radius + _oval.InnerEdge - 24);
		var (points, normals) = (new Vector3[xs.Count * zs.Count], new Vector3[xs.Count * zs.Count]);
		// Most of the time it takes to open a race goes into these heights: all cores share them.
		Parallel.For(0, xs.Count, i =>
		{
			for (var k = 0; k < zs.Count; k++)
			{
				var (x, z) = (xs[i], zs[k]);
				points[i * zs.Count + k] = new Vector3(x, Height(x, z), z);
				normals[i * zs.Count + k] = new Vector3(Height(x - 1, z) - Height(x + 1, z), 2, Height(x, z - 1) - Height(x, z + 1)).Normalized();
			}
		});
		var indices = new List<int>();
		for (var i = 0; i + 1 < xs.Count; i++)
			for (var k = 0; k + 1 < zs.Count; k++)
			{
				var (a, b, c, d) = (i * zs.Count + k, (i + 1) * zs.Count + k, (i + 1) * zs.Count + k + 1, i * zs.Count + k + 1);
				indices.AddRange([a, b, c, a, c, d]);
			}
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Godot.Mesh.ArrayType.Max);
		arrays[(int)Godot.Mesh.ArrayType.Vertex] = points;
		arrays[(int)Godot.Mesh.ArrayType.Normal] = normals;
		arrays[(int)Godot.Mesh.ArrayType.Index] = indices.ToArray();
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
		return mesh;
	}

	/// <summary>Where the lines of the mesh run along one axis: every 3 m between two points, every 12 m around, and far apart in the distance.</summary>
	private static List<float> Lines(float fineFrom, float fineTo)
	{
		var lines = new List<float>();
		for (var at = -Far; at < Far; at += at >= fineFrom && at < fineTo ? 3 : Math.Abs(at) < 640 ? 12 : 40)
			lines.Add(at);
		lines.Add(Far);
		return lines;
	}
}
