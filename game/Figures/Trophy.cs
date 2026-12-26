using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Race.Scenery;

namespace HorseGame.Figures;

/// <summary>
/// What the winner takes home. Every race has a cup of its own, turned from an outline that follows from the name of the
/// race. The great one has a lid, and a horse on it.
/// </summary>
public static class Trophy
{
	private static readonly Color Gold = new("f2bd58"), Silver = new("d9dcdf");

	// Half widths by height, from the foot to the rim, for a cup one high.
	private static readonly (float Up, float Out)[] Urn =
	[
		(0, 0.165f), (0.018f, 0.170f), (0.022f, 0.160f), (0.046f, 0.150f), (0.062f, 0.098f), (0.090f, 0.056f), (0.128f, 0.042f), (0.150f, 0.044f), (0.156f, 0.060f), (0.172f, 0.066f), (0.188f, 0.060f), (0.194f, 0.044f),
		(0.215f, 0.044f), (0.240f, 0.070f), (0.285f, 0.130f), (0.345f, 0.176f), (0.420f, 0.203f), (0.430f, 0.212f), (0.446f, 0.212f), (0.456f, 0.205f), (0.540f, 0.214f), (0.620f, 0.220f), (0.655f, 0.234f), (0.668f, 0.240f), (0.676f, 0.236f), (0.677f, 0.215f),
	];
	private static readonly (float Up, float Out)[] Lid =
	[
		(0.677f, 0.228f), (0.690f, 0.230f), (0.700f, 0.216f), (0.735f, 0.180f), (0.765f, 0.118f), (0.782f, 0.060f), (0.800f, 0.038f), (0.822f, 0.036f), (0.830f, 0.066f), (0.846f, 0.070f), (0.852f, 0.066f), (0.8521f, 0),
	];
	private static readonly (float Up, float Out)[] Bowl =
	[
		(0, 0.24f), (0.03f, 0.25f), (0.04f, 0.23f), (0.10f, 0.19f), (0.16f, 0.11f), (0.24f, 0.08f), (0.30f, 0.09f), (0.34f, 0.17f), (0.40f, 0.31f), (0.50f, 0.42f), (0.64f, 0.485f), (0.82f, 0.51f), (0.95f, 0.53f), (0.99f, 0.55f), (1, 0.54f), (0.985f, 0.50f), (0.80f, 0.47f), (0.60f, 0.40f), (0.50f, 0.25f), (0.48f, 0),
	];
	private static readonly (float Up, float Out)[] Goblet =
	[
		(0, 0.19f), (0.02f, 0.20f), (0.03f, 0.18f), (0.06f, 0.12f), (0.12f, 0.05f), (0.24f, 0.036f), (0.33f, 0.040f), (0.35f, 0.062f), (0.375f, 0.062f), (0.395f, 0.040f), (0.43f, 0.055f), (0.50f, 0.14f), (0.60f, 0.20f), (0.74f, 0.222f), (0.90f, 0.225f), (0.985f, 0.250f), (1, 0.248f), (0.99f, 0.228f), (0.80f, 0.205f), (0.62f, 0.17f), (0.56f, 0),
	];

	/// <param name="race">The name of the race. The same race always gives the same cup.</param>
	/// <param name="height">In metres, without the plinth.</param>
	public static Node3D Create(string race, float height, bool great)
	{
		var rng = Rng.Stream(0, "cup:" + race);
		var cup = new Node3D { Name = "Trophy" };
		var kind = great ? 0 : rng.Int(0, 3);
		var metal = great || rng.Chance(0.55) ? Gold : Silver;
		var shape = new Shapes();
		var foot = height * 0.16f;
		Turn(shape, kind switch { 1 => Bowl, 2 => Goblet, _ => Urn }, height, foot, metal);
		if (kind == 0)
			Turn(shape, Lid, height, foot, metal);
		if (kind != 2)
			Handles(shape, kind == 1 ? [(0.50f, 0.86f), (0.66f, 0.90f), (0.72f, 0.74f), (0.64f, 0.58f), (0.46f, 0.52f)] : [(0.214f, 0.60f), (0.262f, 0.668f), (0.335f, 0.690f), (0.378f, 0.635f), (0.366f, 0.545f), (0.300f, 0.450f), (0.245f, 0.385f), (0.180f, 0.350f)], height, foot, metal);
		cup.AddChild(new MeshInstance3D { Mesh = shape.Build(), MaterialOverride = Metal });

		// It stands on turned wood with a plate for the names.
		var (wood, wide) = (new Color("3a2216"), height * (kind == 1 ? 0.27f : 0.20f));
		cup.AddChild(new Shapes().Loft(wood, 40, Vector3.Zero, (0, wide * 1.12f, wide * 1.12f), (foot * 0.30f, wide * 1.12f, wide * 1.12f), (foot * 0.40f, wide * 1.02f, wide * 1.02f), (foot * 0.88f, wide, wide), (foot, wide * 0.93f, wide * 0.93f), (foot + 0.0005f, 0, 0)).Stand(Vector3.Zero));
		if (!great)
			return cup;
		// The horse on the lid.
		var horse = HorseFigure.Create(new HorseLook { Height = 1, Build = 0.5 });
		horse.Show(new Moment { Idle = 0.6 });
		foreach (var mesh in horse.FindChildren("*", nameof(MeshInstance3D), true, false))
			((MeshInstance3D)mesh).MaterialOverride = Cast;
		horse.Scale *= height * 0.082f;
		horse.Position = new Vector3(0, foot + height * 0.852f, -height * 0.004f);
		horse.RotationDegrees = new Vector3(0, 90, 0);
		cup.AddChild(horse);
		return cup;
	}

	private static readonly StandardMaterial3D Metal = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, AlbedoColor = new Color(1, 0.96f, 0.90f), Metallic = 1, Roughness = 0.20f, MetallicSpecular = 0.6f };

	/// <summary>For the horse, whose own colours mean something else.</summary>
	private static readonly StandardMaterial3D Cast = new() { AlbedoColor = Gold, Metallic = 1, Roughness = 0.24f, MetallicSpecular = 0.6f };

	private static void Turn(Shapes shape, (float Up, float Out)[] outline, float size, float foot, Color metal) =>
		shape.Loft(metal, 40, new Vector3(0, foot, 0), Array.ConvertAll(outline, p => (p.Up * size, p.Out * size, p.Out * size)));

	private static void Handles(Shapes shape, (float Out, float Up)[] way, float size, float foot, Color metal)
	{
		foreach (var side in new[] { -1, 1 })
		{
			var points = new List<Vector3>();
			for (var i = 0; i + 1 < way.Length; i++)
				for (var k = 0; k < 6; k++)
				{
					Vector2 P(int at) => new(way[Math.Clamp(at, 0, way.Length - 1)].Out, way[Math.Clamp(at, 0, way.Length - 1)].Up);
					var p = P(i).CubicInterpolate(P(i + 1), P(i - 1), P(i + 2), k / 6f) * size;
					points.Add(new Vector3(side * p.X, p.Y + foot, 0));
				}
			points.Add(new Vector3(side * way[^1].Out * size, way[^1].Up * size + foot, 0));
			for (var i = 0; i + 1 < points.Count; i++)
			{
				float Thick(int at) => size * (0.012f + 0.010f * Mathf.Sin(Mathf.Pi * at / (points.Count - 1)));
				shape.Drum(points[i], points[i + 1], Thick(i), Thick(i + 1), metal, 10);
			}
		}
	}
}
