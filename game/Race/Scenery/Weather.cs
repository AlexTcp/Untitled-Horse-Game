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
	public static (Vector3 ToSun, Daylight Light) Build(Node3D parent, Sky sky, Setting setting, bool rain)
	{
		var (light, around, up) = Of(sky);
		// By the sea the light is always a little grey.
		if (setting == Setting.Shore)
			light = light.Toward(Daylight.Overcast, 0.4f);
		var toSun = Daylight.Toward(around, up);
		parent.AddChild(new WorldEnvironment { Environment = light.Sky(toSun, new Color("8a8458"), (int)setting) });
		parent.AddChild(light.Beam(toSun, 130));
		if (rain)
			parent.AddChild(Rain());
		return (toSun, light);
	}

	/// <summary>Rain wherever the camera is: streaks whose places only the shader knows.</summary>
	private static MeshInstance3D Rain()
	{
		const int streaks = 2600;
		var rng = Core.Rng.Stream(0, "rain");
		var (points, uvs, seeds) = (new Vector3[streaks * 6], new Vector2[streaks * 6], new float[streaks * 24]);
		Vector2[] corners = [Vector2.Zero, new(1, 0), Vector2.One, Vector2.Zero, Vector2.One, new(0, 1)];
		for (var i = 0; i < streaks; i++)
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
		var mesh = new ArrayMesh { CustomAabb = new Aabb(Vector3.One * -2000, Vector3.One * 4000) };
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, null, null, (Mesh.ArrayFormat)((int)Mesh.ArrayCustomFormat.RgbaFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
		return new MeshInstance3D { Name = "Rain", Mesh = mesh, MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/rain.gdshader") }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
	}
}
