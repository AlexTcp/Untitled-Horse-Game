using System.Collections.Generic;
using Godot;

namespace HorseGame.Race.Scenery;

/// <summary>Puts a mesh together from boxes, beams and drums, each in a colour of its own, for what the kit does not have.</summary>
public sealed class Shapes
{
	private readonly List<Vector3> _points = [], _normals = [];
	private readonly List<Color> _colors = [];
	private readonly List<Vector2> _uvs = [];

	/// <summary>What everything built here is painted with: matt, in the colours of its parts.</summary>
	public static readonly StandardMaterial3D Paint = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.85f };

	/// <summary>A flat piece. Its corners go clockwise as seen from the front.</summary>
	public Shapes Face(Color color, params Vector3[] corners)
	{
		var normal = (corners[2] - corners[0]).Cross(corners[1] - corners[0]).Normalized();
		for (var i = 2; i < corners.Length; i++)
		{
			Add(corners[0], normal, color);
			Add(corners[i - 1], normal, color);
			Add(corners[i], normal, color);
		}
		return this;
	}

	public Shapes Box(Vector3 middle, Vector3 size, Color color) => Box(new Transform3D(Basis.FromScale(size), middle), color);

	/// <summary>A straight piece of timber or iron from one point to another.</summary>
	public Shapes Beam(Vector3 from, Vector3 to, float thick, Color color)
	{
		var along = to - from;
		var side = along.Normalized().Cross(Mathf.Abs(along.Normalized().Y) > 0.95f ? Vector3.Right : Vector3.Up).Normalized();
		return Box(new Transform3D(side * thick, along, side.Cross(along.Normalized()) * thick, (from + to) / 2), color);
	}

	/// <summary>A box that is turned: <paramref name="place"/> holds its size, too.</summary>
	public Shapes Box(Transform3D place, Color color)
	{
		for (var axis = 0; axis < 3; axis++)
			foreach (var end in new[] { -0.5f, 0.5f })
			{
				var (out_, a, b) = (Vector3.Zero, Vector3.Zero, Vector3.Zero);
				(out_[axis], a[(axis + 1) % 3], b[(axis + 2) % 3]) = (end, end, 0.5f);
				Face(color, place * (out_ - a - b), place * (out_ - a + b), place * (out_ + a + b), place * (out_ + a - b));
			}
		return this;
	}

	/// <summary>A round piece from one point to another, with a radius at each end.</summary>
	public Shapes Drum(Vector3 from, Vector3 to, float radius, float end, Color color, int sides = 12)
	{
		var up = (to - from).Normalized();
		var side = up.Cross(Mathf.Abs(up.Y) > 0.95f ? Vector3.Right : Vector3.Up).Normalized();
		var front = side.Cross(up);
		var slope = (radius - end) / from.DistanceTo(to);
		Vector3 Round(int i) => side * Mathf.Cos(i * Mathf.Tau / sides) + front * Mathf.Sin(i * Mathf.Tau / sides);
		for (var i = 0; i < sides; i++)
		{
			var (a, b) = (Round(i), Round(i + 1));
			var (na, nb) = ((a + up * slope).Normalized(), (b + up * slope).Normalized());
			var (a0, b0, a1, b1) = (from + a * radius, from + b * radius, to + a * end, to + b * end);
			Add(a0, na, color); Add(b1, nb, color); Add(a1, na, color);
			Add(a0, na, color); Add(b0, nb, color); Add(b1, nb, color);
			if (end > 0)
			{
				Add(to, up, color); Add(a1, up, color); Add(b1, up, color);
			}
			if (radius > 0)
			{
				Add(from, -up, color); Add(b0, -up, color); Add(a0, -up, color);
			}
		}
		return this;
	}

	/// <summary>A round body whose girth changes on the way up: at each height a half width and a half depth.</summary>
	public Shapes Loft(Color color, int sides, Vector3 foot, params (float Up, float Wide, float Deep)[] rings)
	{
		Vector3 On(int side, int ring)
		{
			var turn = side * Mathf.Tau / sides;
			return foot + new Vector3(Mathf.Cos(turn) * rings[ring].Wide, rings[ring].Up, Mathf.Sin(turn) * rings[ring].Deep);
		}
		Vector3 Normal(int side, int ring)
		{
			var (low, high) = (Mathf.Max(ring - 1, 0), Mathf.Min(ring + 1, rings.Length - 1));
			var around = On(side + 1, ring) - On(side - 1, ring);
			return (On(side, high) - On(side, low)).Cross(around).Normalized();
		}
		for (var ring = 0; ring + 1 < rings.Length; ring++)
			for (var i = 0; i < sides; i++)
				foreach (var (side, level) in new[] { (i, ring), (i + 1, ring + 1), (i, ring + 1), (i, ring), (i + 1, ring), (i + 1, ring + 1) })
					Add(On(side, level), Normal(side, level), color);
		return this;
	}

	/// <summary>A ball, or part of one from <paramref name="low"/> to <paramref name="high"/> (-1 to 1 of its height).</summary>
	public Shapes Ball(Vector3 middle, Vector3 radius, Color color, int sides = 8, int rings = 5, float low = -1, float high = 1)
	{
		Vector3 On(int side, int ring)
		{
			var up = Mathf.Lerp(Mathf.Asin(low), Mathf.Asin(high), (float)ring / rings);
			var around = side * Mathf.Tau / sides;
			return new Vector3(Mathf.Cos(up) * Mathf.Cos(around), Mathf.Sin(up), Mathf.Cos(up) * Mathf.Sin(around));
		}
		for (var ring = 0; ring < rings; ring++)
			for (var i = 0; i < sides; i++)
				foreach (var (side, level) in new[] { (i, ring), (i + 1, ring + 1), (i, ring + 1), (i, ring), (i + 1, ring), (i + 1, ring + 1) })
				{
					var at = On(side, level);
					Add(middle + at * radius, (at / radius).Normalized(), color);
				}
		return this;
	}

	/// <summary>A square whose corners only the shader knows: it finds them by UV, from 0 to 1.</summary>
	public Shapes Quad(Color color)
	{
		foreach (var corner in new[] { Vector2.Zero, new Vector2(1, 0), Vector2.One, Vector2.Zero, Vector2.One, new Vector2(0, 1) })
			Add(Vector3.Zero, Vector3.Up, color, corner);
		return this;
	}

	private void Add(Vector3 point, Vector3 normal, Color color, Vector2 uv = default)
	{
		_points.Add(point);
		_normals.Add(normal);
		_colors.Add(color);
		_uvs.Add(uv);
	}

	/// <param name="thin">Makes thinner versions for the distance. Not for pieces whose form only the shader knows.</param>
	public ArrayMesh Build(Material material = null, bool thin = true)
	{
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
		arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
		arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
		arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
		var mesh = new ImporterMesh();
		if (thin)
		{
			// Triangles can only be saved where they share their corners.
			var tool = new SurfaceTool();
			tool.CreateFromArrays(arrays);
			tool.Index();
			arrays = tool.CommitToArrays();
		}
		mesh.AddSurface(Mesh.PrimitiveType.Triangles, arrays, null, null, material ?? Paint);
		if (thin)
			mesh.GenerateLods(60, 25, []);
		return mesh.GetMesh();
	}

	/// <summary>The same as one object on its own.</summary>
	public MeshInstance3D Stand(Vector3 at, Material material = null) => new() { Mesh = Build(material), Position = at };
}
