using Godot;
using HorseGame.Core.Horses;

namespace HorseGame.Ui;

/// <summary>A stable's racing silks, drawn flat: jacket and cap, as the program prints them.</summary>
public partial class Badge : ColorRect
{
	private static Shader _shader;

	public static Badge Of(Silks silks, float height)
	{
		_shader ??= GD.Load<Shader>("res://game/Ui/badge.gdshader");
		var badge = new Badge { Material = new ShaderMaterial { Shader = _shader }, CustomMinimumSize = new Vector2(height * 0.92f, height), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
		badge.Wear(silks);
		return badge;
	}

	public void Wear(Silks silks)
	{
		var material = (ShaderMaterial)Material;
		material.SetShaderParameter("body_pattern", (int)silks.Pattern);
		material.SetShaderParameter("sleeve_pattern", (int)silks.Sleeves);
		material.SetShaderParameter("cap_pattern", (int)silks.Cap);
		material.SetShaderParameter("body_main", Color.FromHtml(silks.Main));
		material.SetShaderParameter("body_second", Color.FromHtml(silks.Second));
		material.SetShaderParameter("sleeve_main", Color.FromHtml(silks.SleeveMain));
		material.SetShaderParameter("sleeve_second", Color.FromHtml(silks.SleeveSecond));
		material.SetShaderParameter("cap_main", Color.FromHtml(silks.CapMain));
		material.SetShaderParameter("cap_second", Color.FromHtml(silks.CapSecond));
	}
}
