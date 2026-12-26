using System;
using Godot;
using Environment = Godot.Environment;

namespace HorseGame.Race.Scenery;

/// <summary>What lies on the grass after a clear night until the sun has been at it for a while. The light falls through it.</summary>
public static class Mist
{
	/// <summary>Makes the air of a place one in which mist can be seen.</summary>
	public static void In(Environment air, DirectionalLight3D sun)
	{
		(air.VolumetricFogEnabled, air.VolumetricFogDensity, air.VolumetricFogLength, air.VolumetricFogAnisotropy) = (true, 0, 170, 0.20f);
		(air.VolumetricFogAmbientInject, air.VolumetricFogSkyAffect, air.VolumetricFogDetailSpread) = (1.0f, 0, 1.6f);
		sun.LightVolumetricFogEnergy = 4;
	}

	/// <param name="plan">Tells it where the courses lie. Without it there is mist everywhere.</param>
	public static FogVolume Over(Action<ShaderMaterial> plan = null, float thick = 0.05f)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/mist.gdshader") };
		plan?.Invoke(material);
		var mist = new FogVolume { Name = "Mist", Shape = RenderingServer.FogVolumeShape.World, Material = material };
		mist.SetMeta("thick", thick);
		mist.Thin(1);
		return mist;
	}

	/// <summary>Leaves only a share of it.</summary>
	public static void Thin(this FogVolume mist, float share) => ((ShaderMaterial)mist.Material).SetShaderParameter("thick", share * (float)mist.GetMeta("thick"));
}
