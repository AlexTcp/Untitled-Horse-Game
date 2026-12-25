using System.Collections.Generic;
using Godot;
using HorseGame.Core;

namespace HorseGame.Race.Scenery;

/// <summary>Gathers the people on the stand and along the rail, then puts them all down as copies of one figure.</summary>
public sealed class Crowd
{
	private readonly List<Transform3D> _places = [];
	private readonly List<Color> _numbers = [];
	private readonly Rng _rng = Rng.Stream(0, "crowd");
	private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://game/Race/Scenery/crowd.gdshader") };

	/// <summary>Somebody with the feet here, looking this way.</summary>
	/// <param name="standing">On their feet from the start.</param>
	public void Add(Vector3 feet, float facing, bool standing)
	{
		var turn = new Basis(Vector3.Up, facing + (float)_rng.Normal(0, 0.22, -0.6, 0.6));
		_places.Add(new Transform3D(turn.Scaled(Vector3.One * (float)_rng.Normal(1, 0.05, 0.86, 1.12)), feet));
		// Some are up early, some only when it gets close.
		_numbers.Add(new Color((float)_rng.Next(), standing ? 1 : 0, (float)_rng.Range(0.22, 0.82), 0));
	}

	public void Build(Node3D parent) => parent.Strew(Person(), _places, _numbers, _material, square: 40, shadow: false);

	/// <param name="mood">0 bored to 1 beside themselves.</param>
	public void ShowAt(double time, float mood)
	{
		_material.SetShaderParameter("clock", (float)time + 20);
		_material.SetShaderParameter("mood", mood);
	}

	/// <summary>A figure 1.75 m tall whose colours are numbers for the shader: which part of the body, and which arm.</summary>
	private static ArrayMesh Person()
	{
		static Color Part(int part, float arm = 0) => new(part / 5f, arm, 0);
		var figure = new Shapes()
			.Drum(new Vector3(0, 0, 0), new Vector3(0, 0.84f, 0), 0.13f, 0.17f, Part(0), 6)
			.Drum(new Vector3(0, 0.80f, 0), new Vector3(0, 1.30f, 0), 0.165f, 0.205f, Part(1), 7)
			.Drum(new Vector3(0, 1.30f, 0), new Vector3(0, 1.46f, 0), 0.205f, 0.06f, Part(1), 7)
			.Ball(new Vector3(0, 1.60f, 0.01f), new Vector3(0.10f, 0.135f, 0.115f), Part(2), 7, 5)
			.Ball(new Vector3(0, 1.635f, -0.01f), new Vector3(0.115f, 0.13f, 0.13f), Part(3), 7, 2, 0.05f)
			.Drum(new Vector3(0, 1.64f, 0), new Vector3(0, 1.665f, 0), 0.23f, 0.21f, Part(4), 9);
		foreach (var side in new[] { -1, 1 })
			figure.Drum(new Vector3(side * 0.2f, 1.37f, 0), new Vector3(side * 0.25f, 0.80f, 0.02f), 0.058f, 0.042f, Part(5, (side + 1) / 2f), 5);
		return figure.Build();
	}
}
