using Godot;

namespace HorseGame.Race.Scenery;

/// <summary>Sky, sun and air of one race day.</summary>
public static class Weather
{
	/// <summary>How a time of day looks. The sun stands so that the shadow of the stand never reaches the track.</summary>
	private readonly record struct Light(
		float SunAround, float SunUp, string Sun, float SunEnergy, string Ambient, float AmbientEnergy,
		string Top, string Middle, string Horizon, string CloudLight, string CloudShade, float Cover, string Haze, float HazeDensity);

	private static Light Of(Sky sky) => sky switch
	{
		Sky.Morning => new(62, 34, "ffe6c0", 1.05f, "b9d2e2", 0.55f, "5f9fc8", "a4ccda", "f8e2bd", "fff6e4", "bcc6d2", 0.36f, "efe3cb", 0.0009f),
		Sky.Evening => new(74, 21, "ffcf94", 1.15f, "b7bcd6", 0.52f, "6b8fbd", "c2b9bd", "ffc98a", "ffe3bb", "a895a8", 0.42f, "f3cfa2", 0.0011f),
		Sky.Overcast => new(52, 48, "e9eceb", 0.42f, "bccad2", 0.92f, "8b9ba6", "a9b5bb", "c9cdc9", "d3d9da", "8f9aa4", 0.96f, "c3cac9", 0.0022f),
		_ => new(58, 44, "ffedcf", 1.10f, "b4cfe0", 0.56f, "5b9cc6", "9ccad9", "f6dfb8", "fffaee", "b9c5d3", 0.44f, "ecdcc0", 0.0008f),
	};

	/// <summary>Adds sky, sun and haze. Returns the direction toward the sun.</summary>
	public static Vector3 Build(Node3D parent, Sky sky)
	{
		var light = Of(sky);
		var (around, up) = (Mathf.DegToRad(light.SunAround), Mathf.DegToRad(light.SunUp));
		var toSun = new Vector3(Mathf.Cos(up) * Mathf.Sin(around), Mathf.Sin(up), Mathf.Cos(up) * Mathf.Cos(around));
		var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/sky.gdshader") };
		paint.SetShaderParameter("top", new Color(light.Top));
		paint.SetShaderParameter("middle", new Color(light.Middle));
		paint.SetShaderParameter("horizon", new Color(light.Horizon));
		paint.SetShaderParameter("cloud_light", new Color(light.CloudLight));
		paint.SetShaderParameter("cloud_shade", new Color(light.CloudShade));
		paint.SetShaderParameter("sun_glow", new Color(light.Sun));
		paint.SetShaderParameter("to_sun", toSun);
		paint.SetShaderParameter("cover", light.Cover);
		parent.AddChild(new WorldEnvironment
		{
			Environment = new Godot.Environment
			{
				BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Godot.Sky { SkyMaterial = paint, RadianceSize = Godot.Sky.RadianceSizeEnum.Size128 },
				AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(light.Ambient), AmbientLightEnergy = light.AmbientEnergy,
				ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
				TonemapMode = Godot.Environment.ToneMapper.Linear, TonemapExposure = 1.12f,          // linear keeps the palette as it is
				SsaoEnabled = true, SsaoRadius = 0.9f, SsaoIntensity = 1.4f,
				FogEnabled = true, FogLightColor = new Color(light.Haze), FogDensity = light.HazeDensity, FogSkyAffect = 0, FogSunScatter = 0.10f,
			},
		});
		parent.AddChild(new DirectionalLight3D
		{
			Name = "Sun", LightColor = new Color(light.Sun), LightEnergy = light.SunEnergy, LightAngularDistance = 0.5f, ShadowEnabled = true,
			DirectionalShadowMaxDistance = 130, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, ShadowBlur = 1.2f,
			Basis = Basis.LookingAt(-toSun, Vector3.Up),
		});
		return toSun;
	}
}
