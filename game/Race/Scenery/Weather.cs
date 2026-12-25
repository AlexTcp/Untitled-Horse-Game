using Godot;

namespace HorseGame.Race.Scenery;

/// <summary>Sky, sun and air of one race day.</summary>
public static class Weather
{
	/// <summary>How a time of day looks. The sun stands so that the shadow of the stand never reaches the track.</summary>
	private readonly record struct Light(float SunAround, float SunUp, Color Sun, float SunEnergy, Color Ambient, float AmbientEnergy, Color Top, Color Middle, Color Horizon, Color CloudLight, Color CloudShade, float Cover, Color Haze, float HazeDensity)
	{
		public Light Toward(Light o, float t) => new(
			Mathf.Lerp(SunAround, o.SunAround, t), Mathf.Lerp(SunUp, o.SunUp, t), Sun.Lerp(o.Sun, t), Mathf.Lerp(SunEnergy, o.SunEnergy, t), Ambient.Lerp(o.Ambient, t), Mathf.Lerp(AmbientEnergy, o.AmbientEnergy, t),
			Top.Lerp(o.Top, t), Middle.Lerp(o.Middle, t), Horizon.Lerp(o.Horizon, t), CloudLight.Lerp(o.CloudLight, t), CloudShade.Lerp(o.CloudShade, t), Mathf.Lerp(Cover, o.Cover, t), Haze.Lerp(o.Haze, t), Mathf.Lerp(HazeDensity, o.HazeDensity, t));
	}

	private static Light Of(Sky sky) => sky switch
	{
		Sky.Morning => new(62, 34, new("ffe6c0"), 1.05f, new("b9d2e2"), 0.55f, new("5f9fc8"), new("a4ccda"), new("f8e2bd"), new("fff6e4"), new("bcc6d2"), 0.40f, new("efe3cb"), 0.0009f),
		Sky.Evening => new(74, 21, new("ffcf94"), 1.15f, new("b7bcd6"), 0.52f, new("6b8fbd"), new("c2b9bd"), new("ffc98a"), new("ffe3bb"), new("a895a8"), 0.46f, new("f3cfa2"), 0.0011f),
		Sky.Overcast => new(52, 48, new("e9eceb"), 0.42f, new("bccad2"), 0.92f, new("8b9ba6"), new("a9b5bb"), new("c9cdc9"), new("d3d9da"), new("8f9aa4"), 0.96f, new("c3cac9"), 0.0022f),
		_ => new(58, 44, new("ffedcf"), 1.10f, new("b4cfe0"), 0.56f, new("5b9cc6"), new("9ccad9"), new("f6dfb8"), new("fffaee"), new("b9c5d3"), 0.48f, new("ecdcc0"), 0.0008f),
	};

	/// <summary>Adds sky, sun and haze. Returns the direction toward the sun.</summary>
	public static Vector3 Build(Node3D parent, Sky sky, Setting setting, bool rain)
	{
		// By the sea the light is always a little grey.
		var light = Of(sky).Toward(Of(Sky.Overcast), setting == Setting.Shore ? 0.4f : 0);
		var (around, up) = (Mathf.DegToRad(light.SunAround), Mathf.DegToRad(light.SunUp));
		var toSun = new Vector3(Mathf.Cos(up) * Mathf.Sin(around), Mathf.Sin(up), Mathf.Cos(up) * Mathf.Cos(around));
		var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/sky.gdshader") };
		paint.SetShaderParameter("top", light.Top);
		paint.SetShaderParameter("middle", light.Middle);
		paint.SetShaderParameter("horizon", light.Horizon);
		paint.SetShaderParameter("cloud_light", light.CloudLight);
		paint.SetShaderParameter("cloud_shade", light.CloudShade);
		paint.SetShaderParameter("sun_glow", light.Sun);
		paint.SetShaderParameter("to_sun", toSun);
		paint.SetShaderParameter("cover", light.Cover);
		paint.SetShaderParameter("haze", light.Haze);
		paint.SetShaderParameter("country", (int)setting);
		parent.AddChild(new WorldEnvironment
		{
			Environment = new Godot.Environment
			{
				BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Godot.Sky { SkyMaterial = paint, RadianceSize = Godot.Sky.RadianceSizeEnum.Size128 },
				AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = light.Ambient, AmbientLightEnergy = light.AmbientEnergy,
				ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
				TonemapMode = Godot.Environment.ToneMapper.Linear, TonemapExposure = 1.12f,          // linear keeps the palette as it is
				SsaoEnabled = true, SsaoRadius = 0.9f, SsaoIntensity = 1.4f,
				FogEnabled = true, FogLightColor = light.Haze, FogDensity = light.HazeDensity, FogSkyAffect = 0, FogSunScatter = 0.10f,
			},
		});
		parent.AddChild(new DirectionalLight3D
		{
			Name = "Sun", LightColor = light.Sun, LightEnergy = light.SunEnergy, LightAngularDistance = 0.5f, ShadowEnabled = true,
			DirectionalShadowMaxDistance = 130, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, ShadowBlur = 1.2f,
			Basis = Basis.LookingAt(-toSun, Vector3.Up),
		});
		if (rain)
			parent.AddChild(Rain());
		return toSun;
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
