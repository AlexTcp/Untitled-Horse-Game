using Godot;
using HorseGame.Lighting;

namespace HorseGame.Race.Scenery;

/// <summary>Sky, sun and air of one race day.</summary>
public static class Weather
{
	/// <summary>
	/// The light, and where the sun stands: low and to one side of the stand, so that it falls on the horses' near side in the
	/// stretch. The shadow of the stand ends on the lawn before the rail.
	/// </summary>
	private static (Daylight Light, float Around, float Up) Of(Sky sky) => sky switch
	{
		Sky.Morning => (Daylight.Morning, 50, 26),
		Sky.Evening => (Daylight.Evening, 62, 17),
		Sky.Overcast => (Daylight.Overcast, 52, 48),
		_ => (Daylight.Afternoon, 47, 38),
	};

	/// <summary>Adds sky, sun and haze. Returns the way to the sun and its light.</summary>
	/// <param name="wet">How soaked the ground is, 0 to 1. Standing water mirrors what is over it.</param>
	public static (Vector3 ToSun, Daylight Light) Build(Node3D parent, Sky sky, Setting setting, bool rain, float wet)
	{
		var (light, around, up) = Of(sky);
		if (rain)
			light = Daylight.Rain;
		else if (setting == Setting.Shore)
			light = light.Toward(Daylight.Overcast, 0.4f); // by the sea it is always a little grey
		var toSun = Daylight.Toward(around, up);
		var air = light.Sky(toSun, new Color("8a8458"), (int)setting, rain);
		if (wet > 0.6f)
			(air.SsrEnabled, air.SsrMaxSteps, air.SsrFadeIn, air.SsrFadeOut, air.SsrDepthTolerance) = (true, 72, 0.08f, 1.2f, 0.6f);
		parent.AddChild(new WorldEnvironment { Environment = air });
		parent.AddChild(light.Beam(toSun, 130));
		if (rain)
			foreach (var layer in new[] { Drops("rain", 7000), Drops("rings", 2600), Sheets() })
				parent.AddChild(layer);
		return (toSun, light);
	}

	/// <summary>Rain wherever the camera is, or what it does where it lands: small sheets whose places only the shader knows.</summary>
	private static MeshInstance3D Drops(string shader, int count)
	{
		var rng = Core.Rng.Stream(0, shader);
		var (points, uvs, seeds) = (new Vector3[count * 6], new Vector2[count * 6], new float[count * 24]);
		Vector2[] corners = [Vector2.Zero, new(1, 0), Vector2.One, Vector2.Zero, Vector2.One, new(0, 1)];
		for (var i = 0; i < count; i++)
		{
			var (x, y, z) = ((float)rng.Next(), (float)rng.Next(), (float)rng.Next());
			for (var k = 0; k < 6; k++)
			{
				uvs[i * 6 + k] = corners[k];
				(seeds[(i * 6 + k) * 4], seeds[(i * 6 + k) * 4 + 1], seeds[(i * 6 + k) * 4 + 2]) = (x, y, z);
			}
		}
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		(arrays[(int)Mesh.ArrayType.Vertex], arrays[(int)Mesh.ArrayType.TexUV], arrays[(int)Mesh.ArrayType.Custom0]) = (points, uvs, seeds);
		var mesh = new ArrayMesh { CustomAabb = Everywhere };
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, (Mesh.ArrayFormat)((int)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
		return Falling(mesh, shader);
	}

	/// <summary>Rain too far off for single drops: two veils round the camera.</summary>
	private static MeshInstance3D Sheets()
	{
		var veils = new SurfaceTool();
		foreach (var (radius, high) in new[] { (30f, 22f), (62f, 40f) })
			veils.AppendFrom(new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = high, CapTop = false, CapBottom = false, RadialSegments = 32, Rings = 0 }, 0, new Transform3D(Basis.Identity, new Vector3(0, high * 0.3f, 0)));
		var mesh = veils.Commit();
		mesh.CustomAabb = Everywhere;
		return Falling(mesh, "sheets");
	}

	private static readonly Aabb Everywhere = new(Vector3.One * -2000, Vector3.One * 4000);

	private static MeshInstance3D Falling(Mesh mesh, string shader) => new()
	{
		Name = shader, Mesh = mesh, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/Race/Scenery/{shader}.gdshader") }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
	};
}
