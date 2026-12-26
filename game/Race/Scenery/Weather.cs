using Godot;
using HorseGame.Lighting;
using HorseGame.Nature;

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
		// It comes up on the far side of the track, behind the last of the backstretch.
		Sky.Dawn => (Daylight.Dawn, -118, 11),
		Sky.Morning => (Daylight.Morning, 50, 26),
		Sky.Evening => (Daylight.Evening, 62, 17),
		Sky.Overcast => (Daylight.Overcast, 52, 48),
		_ => (Daylight.Afternoon, 47, 38),
	};

	/// <summary>Adds sky, sun, haze and what is in the air. Returns the way to the sun and its light.</summary>
	/// <param name="wet">How soaked the ground is, 0 to 1. Standing water mirrors what is over it.</param>
	/// <param name="close">For a view of people a few steps away: finer shadows with an even edge, which end sooner.</param>
	public static (Vector3 ToSun, Daylight Light) Build(Node3D parent, Sky sky, Setting setting, TimeOfYear year, bool rain, float wet, bool close = false)
	{
		var (light, around, up) = Of(sky);
		if (rain)
			light = Daylight.Rain;
		else if (setting == Setting.Shore)
			light = light.Toward(Daylight.Overcast, 0.4f); // by the sea it is always a little grey
		else if (year == TimeOfYear.Fall && sky is Sky.Morning or Sky.Afternoon)
			(light, up) = (light.Toward(Daylight.Evening, 0.24f), up * 0.80f); // the sun does not climb so high any more
		var toSun = Daylight.Toward(around, up);
		var air = light.Sky(toSun, new Color("8a8458"), (int)setting, rain);
		Foliage.Hills(air, year);
		if (wet > 0.6f)
			(air.SsrEnabled, air.SsrMaxSteps, air.SsrFadeIn, air.SsrFadeOut, air.SsrDepthTolerance) = (true, 72, 0.08f, 1.2f, 0.6f);
		parent.AddChild(new WorldEnvironment { Environment = air });
		var sun = light.Beam(toSun, close ? 60 : 130);
		if (sky == Sky.Dawn)
			Mist.In(air, sun);
		if (close)
			sun.LightAngularDistance = 0;
		parent.AddChild(sun);
		if (!rain)
			parent.AddChild(Foliage.Drift(year));
		else
			foreach (var layer in new[] { Falling.Specks(Shader("rain"), 7000), Falling.Specks(Shader("rings"), 2600), Falling.Put(Veils(), Shader("sheets")) })
				parent.AddChild(layer);
		return (toSun, light);
	}

	private static string Shader(string name) => $"res://game/Race/Scenery/{name}.gdshader";

	/// <summary>Rain too far off for single drops: two veils round the camera.</summary>
	private static ArrayMesh Veils()
	{
		var veils = new SurfaceTool();
		foreach (var (radius, high) in new[] { (30f, 22f), (62f, 40f) })
			veils.AppendFrom(new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = high, CapTop = false, CapBottom = false, RadialSegments = 32, Rings = 0 }, 0, new Transform3D(Basis.Identity, new Vector3(0, high * 0.3f, 0)));
		return veils.Commit();
	}
}
