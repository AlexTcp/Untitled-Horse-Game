using System.Collections.Generic;
using Godot;
using HorseGame.Core;

namespace HorseGame.Race.Scenery;

/// <summary>Gathers the people on the stand and along the rail, then puts them all down as copies of two figures: a plain one for the benches and a finer one for those close to the cameras.</summary>
public sealed class Crowd
{
	private readonly (List<Transform3D> Places, List<Color> Numbers) _seated = ([], []), _standing = ([], []);
	private readonly Rng _rng = Rng.Stream(0, "crowd");
	private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://game/Race/Scenery/crowd.gdshader") };

	/// <summary>Somebody with the feet here, looking this way.</summary>
	/// <param name="standing">On their feet from the start, on the lawn.</param>
	public void Add(Vector3 feet, float facing, bool standing)
	{
		var (places, numbers) = standing ? _standing : _seated;
		var turn = new Basis(Vector3.Up, facing + (float)_rng.Normal(0, 0.22, -0.6, 0.6));
		places.Add(new Transform3D(turn.Scaled(Vector3.One * (float)_rng.Normal(1, 0.05, 0.86, 1.12)), feet));
		// Some are up early, some only when it gets close.
		numbers.Add(new Color((float)_rng.Next(), standing ? 1 : 0, (float)_rng.Range(0.22, 0.82), 0));
	}

	public void Build(Node3D parent)
	{
		parent.Strew(Person(false), _seated.Places, _seated.Numbers, _material, square: 40, shadow: false);
		parent.Strew(Person(true), _standing.Places, _standing.Numbers, _material, square: 30);
	}

	/// <param name="mood">0 bored to 1 beside themselves.</param>
	public void ShowAt(double time, float mood)
	{
		_material.SetShaderParameter("clock", (float)time + 20);
		_material.SetShaderParameter("mood", mood);
	}

	/// <summary>A figure 1.75 m tall whose colours are numbers for the shader: which part of the body, and which arm.</summary>
	private static ArrayMesh Person(bool fine)
	{
		static Color Part(int part, float arm = 0) => new(part / 7f, arm, 0);
		var figure = new Shapes();
		if (fine)
			foreach (var side in new[] { -1, 1 })
				figure.Loft(Part(0), 7, new Vector3(side * 0.085f, 0, 0), (0.05f, 0.050f, 0.058f), (0.42f, 0.062f, 0.066f), (0.88f, 0.088f, 0.105f)).Ball(new Vector3(side * 0.095f, 0.045f, 0.05f), new Vector3(0.05f, 0.05f, 0.125f), Part(0), 6, 3);
		else
			figure.Loft(Part(0), 6, Vector3.Zero, (0, 0.13f, 0.08f), (0.86f, 0.165f, 0.11f));
		var sides = fine ? 10 : 7;
		figure
			.Loft(Part(1), sides, Vector3.Zero, (0.80f, 0.168f, 0.115f), (0.98f, 0.156f, 0.108f), (1.16f, 0.176f, 0.118f), (1.32f, 0.205f, 0.118f), (1.41f, 0.175f, 0.095f), (1.46f, 0.070f, 0.068f))
			.Loft(Part(6), sides, Vector3.Zero, (0.52f, 0.235f, 0.205f), (0.80f, 0.195f, 0.150f), (0.99f, 0.160f, 0.112f))
			.Loft(Part(2), 6, Vector3.Zero, (1.42f, 0.052f, 0.052f), (1.54f, 0.050f, 0.054f))
			.Ball(new Vector3(0, 1.605f, 0.012f), new Vector3(0.076f, 0.112f, 0.094f), Part(2), fine ? 9 : 7, fine ? 6 : 4)
			.Ball(new Vector3(0, 1.632f, -0.014f), new Vector3(0.088f, 0.102f, 0.100f), Part(3), fine ? 9 : 7, fine ? 4 : 3, -0.42f)
			.Loft(Part(4), fine ? 12 : 8, new Vector3(0, 0, -0.01f), (1.648f, 0.205f, 0.225f), (1.668f, 0.10f, 0.115f));
		foreach (var side in new[] { -1, 1 })
		{
			var (shoulder, elbow, hand) = (new Vector3(side * 0.2f, 1.36f, 0), new Vector3(side * 0.255f, 1.09f, -0.03f), new Vector3(side * 0.235f, 0.85f, 0.07f));
			var arm = Part(5, (side + 1) / 2f);
			if (fine)
				figure.Ball(shoulder, new Vector3(0.062f, 0.062f, 0.066f), arm, 7, 4).Drum(shoulder, elbow, 0.058f, 0.046f, arm, 7).Ball(elbow, Vector3.One * 0.046f, arm, 6, 3).Drum(elbow, hand, 0.046f, 0.032f, arm, 7);
			else
				figure.Drum(shoulder, hand, 0.058f, 0.036f, arm, 5);
			figure.Ball(hand, Vector3.One * 0.042f, Part(7, (side + 1) / 2f), fine ? 6 : 4, 3);
		}
		return figure.Build();
	}
}
