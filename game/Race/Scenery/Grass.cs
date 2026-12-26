using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core;
using HorseGame.Core.Racing;
using HorseGame.Nature;

namespace HorseGame.Race.Scenery;

/// <summary>
/// Blades of grass wherever the camera is close enough to see them: on turf courses, on the lawns and tall along the
/// rails. Square beds of it lie on a fixed grid, and those near the camera are put out as it goes, so no blade ever moves.
/// </summary>
public sealed partial class Grass : Node3D
{
	/// <summary>Side of a bed, and how far from the camera there is grass, in metres.</summary>
	private const float Bed = 6, Reach = 40;

	/// <summary>Tufts in a bed close by, further off and far away. The fewer there are, the wider the shader makes them.</summary>
	private static readonly (float Within, int Tufts)[] Thick = [(13, 1300), (24, 620), (Reach, 270)];

	private Oval _oval;
	private Vector2 _paved;
	private ShaderMaterial _blades, _fallen;
	private MultiMesh _litter;
	private readonly MultiMesh[] _beds = new MultiMesh[Thick.Length];
	private readonly Dictionary<Vector2I, MultiMeshInstance3D> _out = [];
	private readonly Stack<MultiMeshInstance3D> _spare = [];
	private readonly List<Vector2I> _gone = [];

	public static Grass Create(Racetrack track, Going going)
	{
		var (half, middle) = Stand.Extent(track);
		return Create(track.Oval, track.Plan, new Vector2(middle - half - 12, Math.Max(middle + half + 12, track.Wire + 50)), going);
	}

	/// <param name="plan">Tells the shaders of the grass where everything lies.</param>
	/// <param name="paved">From where to where along X there is paving on the side toward +Z.</param>
	public static Grass Create(Oval oval, Action<ShaderMaterial> plan, Vector2 paved, Going going)
	{
		var grass = new Grass { Name = "Grass", _oval = oval, _paved = paved };
		grass._blades = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/grass.gdshader") };
		plan(grass._blades);
		grass._blades.SetShaderParameter("wet", Racetrack.Wetness(going));
		grass._blades.SetShaderParameter("reach", Reach);
		var tuft = Tuft();
		var rng = Rng.Stream(0, "grass");
		for (var i = 0; i < Thick.Length; i++)
		{
			var bed = grass._beds[i] = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = tuft, InstanceCount = Thick[i].Tufts, CustomAabb = new Aabb(new Vector3(-Bed / 2, 0, -Bed / 2), new Vector3(Bed, 0.4f, Bed)) };
			var thin = Mathf.Sqrt((float)Thick[0].Tufts / Thick[i].Tufts);
			for (var k = 0; k < bed.InstanceCount; k++)
			{
				var at = new Vector3((float)rng.Range(-Bed / 2, Bed / 2), 0, (float)rng.Range(-Bed / 2, Bed / 2));
				bed.SetInstanceTransform(k, new Transform3D(new Basis(Vector3.Up, (float)rng.Range(0, Math.Tau)), at));
				bed.SetInstanceCustomData(k, new Color((float)rng.Next(), (float)rng.Next(), (float)rng.Next(), thin));
			}
		}
		grass._fallen = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Nature/fallen.gdshader") };
		plan(grass._fallen);
		grass._fallen.SetShaderParameter("reach", Reach);
		grass._litter = Litter(rng);
		return grass;
	}

	/// <summary>What lies on the blades of one bed at this time of year: single petals or leaves, each turned and tipped its own way.</summary>
	private static MultiMesh Litter(Rng rng)
	{
		var piece = new QuadMesh { Size = new Vector2(0.6f, 1), Orientation = PlaneMesh.OrientationEnum.Y };
		var litter = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = piece, InstanceCount = 300, CustomAabb = new Aabb(new Vector3(-Bed / 2, 0, -Bed / 2), new Vector3(Bed, 0.4f, Bed)) };
		for (var i = 0; i < litter.InstanceCount; i++)
		{
			var at = new Vector3((float)rng.Range(-Bed / 2, Bed / 2), 0, (float)rng.Range(-Bed / 2, Bed / 2));
			litter.SetInstanceTransform(i, new Transform3D(Basis.FromEuler(new Vector3((float)rng.Range(-0.5, 0.5), (float)rng.Range(0, Math.Tau), (float)rng.Range(-0.5, 0.5))), at));
			litter.SetInstanceCustomData(i, new Color((float)rng.Next(), (float)rng.Next(), (float)rng.Next(), (float)rng.Next()));
		}
		return litter;
	}

	/// <summary>Seven blades, each a slim triangle bent at the middle. UV is the foot of the blade in the tuft, COLOR how far up it a point is, which side, and a number of its own.</summary>
	private static ArrayMesh Tuft()
	{
		var rng = Rng.Stream(0, "tuft");
		var (points, colors, feet) = (new List<Vector3>(), new List<Color>(), new List<Vector2>());
		for (var i = 0; i < 7; i++)
		{
			var foot = new Vector2((float)rng.Range(-0.055, 0.055), (float)rng.Range(-0.055, 0.055));
			var own = (float)rng.Next();
			foreach (var (up, side) in new[] { (0f, 0f), (0f, 1f), (0.55f, 1f), (0f, 0f), (0.55f, 1f), (0.55f, 0f), (0.55f, 0f), (0.55f, 1f), (1f, 0.5f) })
			{
				points.Add(new Vector3(foot.X, up * 0.1f, foot.Y));
				colors.Add(new Color(up, side, own));
				feet.Add(foot);
			}
		}
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
		arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
		arrays[(int)Mesh.ArrayType.TexUV] = feet.ToArray();
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		return mesh;
	}

	/// <summary>Whether anything grows within a bed.</summary>
	private bool Grows(Vector2I bed)
	{
		var (x, z) = ((bed.X + 0.5f) * Bed, (bed.Y + 0.5f) * Bed);
		const float room = Bed * 0.71f;
		var d = _oval.Out(x, z);
		if (d < _oval.InnerEdge - 34 || d > _oval.Edge + Land.Lane)
			return false;
		if (z > 0 && d > _oval.Edge + 5 + room && x > _paved.X + room && x < _paved.Y - room)
			return false;
		foreach (var band in _oval.Bands)
			if (band.Surface != Surface.Turf && d > band.From + room && d < band.To - room)
				return false;
		return true;
	}

	public void ShowAt(Vector3 eye, Vector3 ahead, double time)
	{
		_blades.SetShaderParameter("now", (float)time);
		var (at, way) = (new Vector2(eye.X, eye.Z), new Vector2(ahead.X, ahead.Z).Normalized());
		// From high up single blades cannot be seen.
		var reach = eye.Y > 16 ? 0 : Reach;
		bool Near(Vector2I bed, out float far)
		{
			var to = new Vector2((bed.X + 0.5f) * Bed, (bed.Y + 0.5f) * Bed) - at;
			far = to.Length();
			return far < reach && to.Dot(way) > -Bed;
		}
		_gone.Clear();
		foreach (var (bed, node) in _out)
			if (!Near(bed, out _))
			{
				node.Visible = false;
				_spare.Push(node);
				_gone.Add(bed);
			}
		foreach (var bed in _gone)
			_out.Remove(bed);
		var (cx, cz, wide) = (Mathf.FloorToInt(at.X / Bed), Mathf.FloorToInt(at.Y / Bed), Mathf.CeilToInt(reach / Bed));
		for (var x = cx - wide; x <= cx + wide; x++)
			for (var z = cz - wide; z <= cz + wide; z++)
			{
				var bed = new Vector2I(x, z);
				if (!Near(bed, out var far))
					continue;
				if (!_out.TryGetValue(bed, out var node))
				{
					if (!Grows(bed))
						continue;
					if (!_spare.TryPop(out node))
					{
						AddChild(node = new MultiMeshInstance3D { MaterialOverride = _blades, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
						node.AddChild(new MultiMeshInstance3D { Multimesh = _litter, MaterialOverride = _fallen, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
					}
					// The same bed turned four ways does not repeat itself to the eye.
					node.Transform = new Transform3D(new Basis(Vector3.Up, ((x * 3 + z * 7) & 3) * Mathf.Pi / 2), new Vector3((x + 0.5f) * Bed, 0, (z + 0.5f) * Bed));
					node.Visible = true;
					_out[bed] = node;
				}
				var thick = Array.FindIndex(Thick, t => far < t.Within);
				if (node.Multimesh != _beds[thick])
					node.Multimesh = _beds[thick];
			}
	}
}
