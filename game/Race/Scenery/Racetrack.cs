using Godot;
using HorseGame.Core.Racing;

namespace HorseGame.Race.Scenery;

/// <summary>Everything around the horses: the courses with their rails, and the place they lie in.</summary>
public sealed partial class Racetrack : Node3D
{
	/// <summary>Grass and paving between the outermost rail and the front of the stand.</summary>
	private const float Apron = 15;

	public Oval Oval { get; private set; }

	/// <summary>World Z of the front of the stand.</summary>
	public float StandFront => Oval.Radius + Oval.Edge + Apron;

	/// <summary>World X of the wire.</summary>
	public float Wire { get; private set; }

	public static Racetrack Create(RaceShow show)
	{
		var path = show.Recording.Path;
		var track = new Racetrack { Name = "Track", Oval = new Oval(path, show.Courses), Wire = (float)path.Place(path.Distance, 0).X };
		Weather.Build(track, show.Sky);
		track.AddChild(track.Ground(show));
		Rails.Build(track, track.Oval, path);
		return track;
	}

	private MeshInstance3D Ground(RaceShow show)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/ground.gdshader") };
		material.SetShaderParameter("half_straight", Oval.Half);
		material.SetShaderParameter("radius", Oval.Radius);
		var bands = new Vector4[3];
		for (var i = 0; i < Oval.Bands.Count; i++)
		{
			var band = Oval.Bands[i];
			bands[i] = new Vector4(band.From, band.To, band.Surface switch { Surface.Dirt => 1, Surface.Turf => 2, _ => 3 }, 0);
		}
		material.SetShaderParameter("bands", bands);
		material.SetShaderParameter("chute", Oval.Chute);
		material.SetShaderParameter("outside", new Vector2(Oval.Edge, Oval.Edge + Apron));
		material.SetShaderParameter("paved", new Vector2(Wire - 80, Wire + 70));
		material.SetShaderParameter("wet", Wetness(show.Going));
		return new MeshInstance3D { Name = "Ground", Mesh = new PlaneMesh { Size = new Vector2(3000, 3000) }, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
	}

	public static float Wetness(Going going) => going switch
	{
		Going.Good => 0.25f,
		Going.Yielding => 0.5f,
		Going.Muddy => 0.72f,
		Going.Soft or Going.Sloppy => 1,
		_ => 0,
	};
}
