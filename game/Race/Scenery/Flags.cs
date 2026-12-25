using Godot;

namespace HorseGame.Race.Scenery;

/// <summary>Flags on poles, all in the same wind.</summary>
public static class Flags
{
	private static readonly Shader Wind = GD.Load<Shader>("res://game/Race/Scenery/flag.gdshader");

	/// <param name="pattern">0 plain, 1 halved, 2 with a band.</param>
	/// <param name="reach">Metres from the pole to the end.</param>
	public static ShaderMaterial Cloth(Color main, Color second, int pattern, float reach)
	{
		var cloth = new ShaderMaterial { Shader = Wind };
		cloth.SetShaderParameter("cloth", main);
		cloth.SetShaderParameter("second", second);
		cloth.SetShaderParameter("pattern", pattern);
		cloth.SetShaderParameter("reach", reach);
		return cloth;
	}

	/// <summary>A white pole with a brass ball and a flag of three by two.</summary>
	public static void Raise(Node3D parent, Vector3 foot, float height, float wide, ShaderMaterial cloth)
	{
		var pole = new Shapes()
			.Drum(Vector3.Zero, new Vector3(0, height, 0), 0.07f, 0.045f, new Color("e9e4d6"), 8)
			.Ball(new Vector3(0, height + 0.08f, 0), Vector3.One * 0.12f, new Color("b8893b"), 8, 4).Stand(foot);
		pole.AddChild(new MeshInstance3D
		{
			Mesh = new PlaneMesh { Orientation = PlaneMesh.OrientationEnum.Z, Size = new Vector2(wide, wide * 0.64f), SubdivideWidth = 10, SubdivideDepth = 2, CenterOffset = new Vector3(wide / 2, 0, 0) },
			Position = new Vector3(0.05f, height - wide * 0.36f, 0), MaterialOverride = cloth, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		});
		parent.AddChild(pole);
	}
}
