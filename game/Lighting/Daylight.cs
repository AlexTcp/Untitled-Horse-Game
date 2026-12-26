using Godot;

namespace HorseGame.Lighting;

/// <summary>
/// The light of one time of day: how the sun shines, what the sky is painted with and what distance does to the land. The
/// track and the barn share it.
/// </summary>
/// <param name="Shade">How much light the open sky gives to what lies in the shade.</param>
/// <param name="Cover">Clouds, from 0 for none to 1 for a closed sky.</param>
/// <param name="Air">The colour far things fade to, and how quickly (share per metre).</param>
public readonly record struct Daylight(Color Sun, float Strength, float Shade, Color Top, Color Middle, Color Horizon, Color CloudLight, Color CloudShade, float Cover, Color Air, float Thick)
{
	public static readonly Daylight Dawn = new(new("ffbd86"), 1.70f, 0.54f, new("4a6ea6"), new("a9a6bd"), new("ffcb98"), new("ffd6ae"), new("8b86a6"), 0.30f, new("c9b8b0"), 0.0014f);
	public static readonly Daylight Morning = new(new("ffd7a2"), 1.42f, 0.62f, new("2f74b0"), new("86bcd8"), new("f6dcb2"), new("fff1d6"), new("93a9c4"), 0.42f, new("a5c0d0"), 0.0007f);
	public static readonly Daylight Afternoon = new(new("ffefd0"), 1.32f, 0.66f, new("246aae"), new("70aed8"), new("dbe6e0"), new("fffaf0"), new("9db2cb"), 0.50f, new("9dbdd2"), 0.0006f);
	public static readonly Daylight Evening = new(new("ffb469"), 1.62f, 0.52f, new("34558f"), new("a294b4"), new("ffb573"), new("ffc48c"), new("75698e"), 0.48f, new("b8959c"), 0.0009f);
	public static readonly Daylight Overcast = new(new("dfe7ea"), 0.34f, 1.02f, new("66778a"), new("8c9aa5"), new("c3c9c6"), new("c4ccd0"), new("76838f"), 0.97f, new("a4b0b5"), 0.0021f);
	public static readonly Daylight Rain = new(new("cdd8de"), 0.20f, 0.84f, new("46535f"), new("64737d"), new("bcc5c4"), new("8b97a0"), new("404c57"), 1.0f, new("8d9aa3"), 0.0026f);

	/// <summary>The minutes before the sun comes over the hills: they are dark, and the sky behind them burns already.</summary>
	public static readonly Daylight First = new(new("ff8f55"), 0.55f, 0.40f, new("263a70"), new("7d74a4"), new("f4a06c"), new("e8a08a"), new("555a88"), 0.30f, new("8c8aac"), 0.0018f);

	/// <summary>Long before the sun: whatever light there is comes from the sky.</summary>
	public static readonly Daylight Night = new(new("8ea8e6"), 0.24f, 0.30f, new("0e1c40"), new("20345f"), new("4a5f92"), new("47598a"), new("1a2749"), 0.38f, new("26365c"), 0.0030f);

	public Daylight Toward(Daylight o, float t) => new(
		Sun.Lerp(o.Sun, t), Mathf.Lerp(Strength, o.Strength, t), Mathf.Lerp(Shade, o.Shade, t), Top.Lerp(o.Top, t), Middle.Lerp(o.Middle, t), Horizon.Lerp(o.Horizon, t),
		CloudLight.Lerp(o.CloudLight, t), CloudShade.Lerp(o.CloudShade, t), Mathf.Lerp(Cover, o.Cover, t), Air.Lerp(o.Air, t), Mathf.Lerp(Thick, o.Thick, t));

	/// <summary>The way to the sun, from how far round it stands (0 on +Z, 90 on +X) and how high, both in degrees.</summary>
	public static Vector3 Toward(float around, float up)
	{
		(around, up) = (Mathf.DegToRad(around), Mathf.DegToRad(up));
		return new Vector3(Mathf.Cos(up) * Mathf.Sin(around), Mathf.Sin(up), Mathf.Cos(up) * Mathf.Cos(around));
	}

	/// <summary>Sky, air and shade.</summary>
	/// <param name="ground">What the ground is like here: in the sun it throws its colour back up.</param>
	/// <param name="country">The hills on the horizon: 0 the shore, 1 the town, 2 the lake, 3 the park.</param>
	/// <param name="rain">Rain hangs from the clouds in curtains.</param>
	public Environment Sky(Vector3 toSun, Color ground, int country, bool rain = false)
	{
		var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Lighting/sky.gdshader") };
		paint.SetShaderParameter("cover", Cover);
		paint.SetShaderParameter("ground", ground);
		paint.SetShaderParameter("country", country);
		paint.SetShaderParameter("rain", rain ? 1 : 0);
		var air = new Environment
		{
			BackgroundMode = Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = paint, RadianceSize = Godot.Sky.RadianceSizeEnum.Size128 },
			// Half of the shade's light has the colour of the sky above and the ground below, the other half none: white paint stays white.
			AmbientLightSource = Environment.AmbientSource.Sky, AmbientLightSkyContribution = 0.55f, AmbientLightColor = new Color("e6dccb"),
			ReflectedLightSource = Environment.ReflectionSource.Sky,
			SsaoEnabled = true, SsaoRadius = 1.0f, SsaoIntensity = 1.8f,
			FogEnabled = true, FogSkyAffect = 0, FogSunScatter = 0.16f,
		}.Finish();
		Paint(air, toSun);
		return air;
	}

	/// <summary>Paints a sky and its air in this light. While the sun moves that is done again and again.</summary>
	public void Paint(Environment air, Vector3 toSun)
	{
		var paint = (ShaderMaterial)air.Sky.SkyMaterial;
		paint.SetShaderParameter("top", Top);
		paint.SetShaderParameter("middle", Middle);
		paint.SetShaderParameter("horizon", Horizon);
		paint.SetShaderParameter("cloud_light", CloudLight);
		paint.SetShaderParameter("cloud_shade", CloudShade);
		paint.SetShaderParameter("sun_glow", Sun);
		paint.SetShaderParameter("to_sun", toSun);
		paint.SetShaderParameter("air", Air);
		(air.AmbientLightEnergy, air.FogLightColor, air.FogDensity) = (Shade, Air, Thick);
	}

	/// <param name="reach">Metres from the camera to which there are shadows.</param>
	public DirectionalLight3D Beam(Vector3 toSun, float reach) => new()
	{
		Name = "Sun", LightColor = Sun, LightEnergy = Strength, LightAngularDistance = 0.5f, ShadowEnabled = true, ShadowBlur = 0.9f,
		DirectionalShadowMaxDistance = reach, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, Basis = Basis.LookingAt(-toSun, Vector3.Up),
	};
}
