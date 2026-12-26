using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Race.Scenery;

namespace HorseGame.Road;

/// <summary>
/// The little things that stand on the map, each made once. All sizes are metres on the table. A colour without opacity is
/// foliage: `leaves.gdshader` gives it the colour of the season.
/// </summary>
public static class Miniatures
{
	private static readonly Color Leaf = new(1, 1, 1, 0), Bark = new("6a4f3a"), Pane = new("4d5a63"), Dark = new("3a2c24"), Cream = new("f4ead2"), Stone = new("d9c9a6"), Brick = new("a9593f"), Slate = new("5d6470"), Tile = new("a5452f"), Iron = new("2c2f33");
	private static readonly Dictionary<string, ArrayMesh> Made = [];

	private static ArrayMesh Once(string name, Func<Shapes, Shapes> build) => Made.TryGetValue(name, out var mesh) ? mesh : Made[name] = build(new Shapes()).Build();

	// ---- What grows ----

	public static ArrayMesh Tree(int kind) => Once($"tree{kind}", s => kind switch
	{
		// A round one, a poplar, a fir, one of an orchard, a bush.
		0 => s.Drum(Vector3.Zero, new Vector3(0, 0.12f, 0), 0.016f, 0.012f, Bark, 5).Ball(new Vector3(0.005f, 0.195f, 0), new Vector3(0.108f, 0.098f, 0.104f), Leaf, 8, 5).Ball(new Vector3(-0.045f, 0.265f, 0.012f), new Vector3(0.070f, 0.064f, 0.070f), Leaf, 7, 4).Ball(new Vector3(0.062f, 0.235f, -0.02f), new Vector3(0.062f, 0.058f, 0.062f), Leaf, 7, 4),
		1 => s.Drum(Vector3.Zero, new Vector3(0, 0.08f, 0), 0.013f, 0.010f, Bark, 5).Loft(Leaf, 8, new Vector3(0, 0.05f, 0), (0, 0.012f, 0.012f), (0.06f, 0.048f, 0.048f), (0.17f, 0.062f, 0.062f), (0.30f, 0.050f, 0.050f), (0.40f, 0.026f, 0.026f), (0.455f, 0, 0)),
		2 => s.Drum(Vector3.Zero, new Vector3(0, 0.07f, 0), 0.014f, 0.012f, Bark, 5).Drum(new Vector3(0, 0.05f, 0), new Vector3(0, 0.21f, 0), 0.098f, 0.030f, Leaf, 8).Drum(new Vector3(0, 0.155f, 0), new Vector3(0, 0.30f, 0), 0.074f, 0.018f, Leaf, 8).Drum(new Vector3(0, 0.25f, 0), new Vector3(0, 0.385f, 0), 0.050f, 0, Leaf, 8),
		3 => s.Drum(Vector3.Zero, new Vector3(0, 0.07f, 0), 0.011f, 0.009f, Bark, 5).Ball(new Vector3(0, 0.125f, 0), new Vector3(0.078f, 0.066f, 0.078f), Leaf, 8, 5),
		_ => s.Ball(new Vector3(0, 0.035f, 0), new Vector3(0.062f, 0.048f, 0.055f), Leaf, 7, 4),
	});

	/// <summary>A sheep, a cow, a horse.</summary>
	public static ArrayMesh Beast(int kind) => Once($"beast{kind}", s =>
	{
		var (coat, head, size) = kind switch { -1 => (new Color("f3ecdc"), new Color("4a4038"), 1f), 0 => (new Color("8d5a3c"), new Color("f0e6d2"), 1.35f), _ => (new Color("6e3f25"), new Color("4d2a18"), 1.4f) };
		foreach (var (x, z) in new[] { (-0.018f, 0.009f), (0.018f, 0.009f), (-0.018f, -0.009f), (0.018f, -0.009f) })
			s.Box(new Vector3(x, 0.012f, z) * size, new Vector3(0.006f, 0.026f, 0.006f) * size, head);
		s.Ball(new Vector3(0, 0.034f, 0) * size, new Vector3(0.030f, kind < 0 ? 0.018f : 0.014f, 0.016f) * size, coat, 7, 4);
		if (kind > 0)
			s.Beam(new Vector3(0.024f, 0.038f, 0) * size, new Vector3(0.040f, 0.062f, 0) * size, 0.010f * size, coat);
		return s.Ball((kind > 0 ? new Vector3(0.048f, 0.062f, 0) : new Vector3(0.034f, 0.040f, 0)) * size, new Vector3(0.012f, 0.008f, 0.007f) * size, head, 6, 3);
	});

	// ---- What is built ----

	/// <summary>How many different houses there are of a kind.</summary>
	public const int Paints = 3;

	/// <summary>A house, a long one, a barn, a church, a mill, a town house, the hotel by the lake, the tower of the town hall.</summary>
	public static ArrayMesh House(int kind, int paint) => Once($"house{kind}/{paint}", s => kind switch
	{
		0 => Gabled(s, 0.21f, 0.16f, 0.085f, 0.075f, Wall(paint), Roof(paint), true),
		1 => Gabled(s, 0.34f, 0.15f, 0.080f, 0.065f, Wall(paint + 1), Roof(paint), true),
		2 => Barn(s, paint),
		3 => Church(s),
		4 => Mill(s),
		5 => Block(s, paint),
		6 => Hotel(s),
		_ => Tower(s),
	});

	private static Color Wall(int paint) => (paint % 3) switch { 0 => new Color("f1e6cc"), 1 => new Color("c98f6a"), _ => new Color("e3c98c") };
	private static Color Roof(int paint) => (paint % 3) switch { 0 => Tile, 1 => Slate, _ => new Color("7d5138") };

	/// <summary>Four walls and a roof with its ridge from left to right.</summary>
	private static Shapes Gabled(Shapes s, float wide, float deep, float wall, float roof, Color walls, Color tiles, bool chimney, Vector3 at = default)
	{
		var (x, z, over) = (wide / 2, deep / 2, 0.014f);
		Vector3 P(float px, float py, float pz) => at + new Vector3(px, py, pz);
		s.Box(P(0, wall / 2, 0), new Vector3(wide, wall, deep), walls);
		s.Face(walls, P(x, wall, z), P(x, wall + roof, 0), P(x, wall, -z)).Face(walls, P(-x, wall, -z), P(-x, wall + roof, 0), P(-x, wall, z));
		var (low, slope) = (wall - over * roof / z, z + over);
		s.Face(tiles, P(-x - over, wall + roof, 0), P(x + over, wall + roof, 0), P(x + over, low, slope), P(-x - over, low, slope));
		s.Face(tiles, P(x + over, wall + roof, 0), P(-x - over, wall + roof, 0), P(-x - over, low, -slope), P(x + over, low, -slope));
		s.Face(tiles.Darkened(0.35f), P(-x - over, low, slope), P(x + over, low, slope), P(x + over, wall + roof - 0.012f, 0), P(-x - over, wall + roof - 0.012f, 0));
		s.Face(tiles.Darkened(0.35f), P(x + over, low, -slope), P(-x - over, low, -slope), P(-x - over, wall + roof - 0.012f, 0), P(x + over, wall + roof - 0.012f, 0));
		var panes = Mathf.Max(2, Mathf.RoundToInt(wide / 0.075f));
		for (var i = 0; i < panes; i++)
			foreach (var side in new[] { 1, -1 })
			{
				var (px, door) = ((i + 0.5f) / panes * wide - x, i == panes / 2 && side > 0);
				s.Box(P(px, door ? 0.028f : wall * 0.55f, side * z), new Vector3(door ? 0.026f : 0.022f, door ? 0.056f : 0.030f, 0.004f), door ? Dark : Pane);
			}
		if (chimney)
			s.Box(P(x * 0.55f, wall + roof, 0.012f), new Vector3(0.024f, 0.055f, 0.024f), walls.Darkened(0.35f));
		return s;
	}

	private static Shapes Barn(Shapes s, int paint)
	{
		var walls = (paint % 3) switch { 0 => new Color("9e3a2c"), 1 => new Color("8a4a30"), _ => new Color("b8a487") };
		const float x = 0.14f, z = 0.095f, wall = 0.075f;
		var roof = new Color("55504c");
		s.Box(new Vector3(0, wall / 2, 0), new Vector3(2 * x, wall, 2 * z), walls);
		// A roof with a bend in it, and the hay door in its gable.
		var line = new[] { new Vector2(z + 0.012f, wall - 0.012f), new Vector2(z * 0.68f, wall + 0.058f), new Vector2(0, wall + 0.092f), new Vector2(-z * 0.68f, wall + 0.058f), new Vector2(-z - 0.012f, wall - 0.012f) };
		foreach (var side in new[] { 1, -1 })
		{
			var gable = new List<Vector3>();
			foreach (var p in line)
				gable.Add(new Vector3(side * x, p.Y, p.X * 0.96f));
			if (side < 0)
				gable.Reverse();
			s.Face(walls, [.. gable]);
			s.Box(new Vector3(side * x, 0.034f, 0), new Vector3(0.004f, 0.062f, 0.070f), Cream).Box(new Vector3(side * x, 0.032f, 0), new Vector3(0.007f, 0.052f, 0.056f), walls.Darkened(0.3f)).Box(new Vector3(side * x, 0.108f, 0), new Vector3(0.006f, 0.026f, 0.026f), Dark);
		}
		for (var i = 0; i < 4; i++)
			s.Face(i is 1 or 2 ? roof : roof.Darkened(0.12f), new Vector3(-x - 0.012f, line[i + 1].Y, line[i + 1].X), new Vector3(x + 0.012f, line[i + 1].Y, line[i + 1].X), new Vector3(x + 0.012f, line[i].Y, line[i].X), new Vector3(-x - 0.012f, line[i].Y, line[i].X));
		return s;
	}

	private static Shapes Church(Shapes s)
	{
		Gabled(s, 0.26f, 0.14f, 0.11f, 0.09f, Cream, Slate, false, new Vector3(0.06f, 0, 0));
		s.Box(new Vector3(-0.10f, 0.14f, 0), new Vector3(0.10f, 0.28f, 0.10f), Cream).Box(new Vector3(-0.10f, 0.285f, 0), new Vector3(0.116f, 0.012f, 0.116f), Stone).Box(new Vector3(-0.10f, 0.225f, 0.05f), new Vector3(0.026f, 0.05f, 0.004f), Pane).Box(new Vector3(-0.15f, 0.225f, 0), new Vector3(0.004f, 0.05f, 0.026f), Pane);
		return s.Drum(new Vector3(-0.10f, 0.29f, 0), new Vector3(-0.10f, 0.56f, 0), 0.066f, 0, Slate, 4).Beam(new Vector3(-0.10f, 0.55f, 0), new Vector3(-0.10f, 0.60f, 0), 0.006f, Iron);
	}

	private static Shapes Mill(Shapes s)
	{
		s.Box(new Vector3(0, 0.12f, 0), new Vector3(0.50f, 0.24f, 0.20f), Brick).Box(new Vector3(0, 0.245f, 0), new Vector3(0.52f, 0.014f, 0.22f), Brick.Darkened(0.25f));
		for (var row = 0; row < 3; row++)
			for (var i = 0; i < 8; i++)
				foreach (var side in new[] { 1, -1 })
					s.Box(new Vector3((i + 0.5f) / 8 * 0.48f - 0.24f, 0.05f + row * 0.068f, side * 0.10f), new Vector3(0.030f, 0.040f, 0.004f), Pane);
		// Its roof is a row of saw teeth, with the light from the north.
		for (var i = 0; i < 4; i++)
		{
			var x = -0.19f + i * 0.125f;
			s.Face(Slate, new Vector3(x - 0.06f, 0.252f, -0.10f), new Vector3(x + 0.045f, 0.31f, -0.10f), new Vector3(x + 0.045f, 0.31f, 0.10f), new Vector3(x - 0.06f, 0.252f, 0.10f));
			s.Face(Pane, new Vector3(x + 0.045f, 0.31f, -0.10f), new Vector3(x + 0.062f, 0.252f, -0.10f), new Vector3(x + 0.062f, 0.252f, 0.10f), new Vector3(x + 0.045f, 0.31f, 0.10f));
			s.Face(Brick, new Vector3(x - 0.06f, 0.252f, 0.10f), new Vector3(x + 0.045f, 0.31f, 0.10f), new Vector3(x + 0.062f, 0.252f, 0.10f));
		}
		return s.Box(new Vector3(0.30f, 0.05f, 0.02f), new Vector3(0.075f, 0.10f, 0.075f), Brick.Darkened(0.12f)).Drum(new Vector3(0.30f, 0.10f, 0.02f), new Vector3(0.30f, 0.66f, 0.02f), 0.030f, 0.020f, Brick, 10).Drum(new Vector3(0.30f, 0.635f, 0.02f), new Vector3(0.30f, 0.665f, 0.02f), 0.026f, 0.026f, Brick.Darkened(0.3f), 10);
	}

	/// <summary>Where the smoke of a mill comes out.</summary>
	public static readonly Vector3 Chimney = new(0.30f, 0.67f, 0.02f);

	private static Shapes Block(Shapes s, int paint)
	{
		var (high, wall) = (paint % 3) switch { 0 => (0.30f, new Color("b5674a")), 1 => (0.23f, new Color("e2d2ac")), _ => (0.36f, new Color("c9a27a")) };
		const float x = 0.095f, z = 0.075f;
		s.Box(new Vector3(0, high / 2, 0), new Vector3(2 * x, high, 2 * z), wall).Box(new Vector3(0, high + 0.004f, 0), new Vector3(2 * x + 0.022f, 0.016f, 2 * z + 0.022f), wall.Darkened(0.28f)).Box(new Vector3(0.03f, high + 0.028f, -0.02f), new Vector3(0.05f, 0.036f, 0.05f), wall.Darkened(0.18f)).Box(new Vector3(0, 0.026f, 0), new Vector3(2 * x + 0.006f, 0.052f, 2 * z + 0.006f), wall.Darkened(0.35f));
		for (var up = 0.082f; up + 0.03f < high; up += 0.058f)
			for (var i = 0; i < 4; i++)
			{
				var px = (i + 0.5f) / 4 * 2 * x - x;
				foreach (var side in new[] { 1, -1 })
					s.Box(new Vector3(px, up, side * z), new Vector3(0.024f, 0.034f, 0.004f), Pane);
				if (i < 3)
					foreach (var side in new[] { 1, -1 })
						s.Box(new Vector3(side * x, up, (i + 0.5f) / 3 * 2 * z - z), new Vector3(0.004f, 0.034f, 0.024f), Pane);
			}
		return s;
	}

	private static Shapes Hotel(Shapes s)
	{
		var (white, blue) = (new Color("f6f0e0"), new Color("6e8793"));
		Gabled(s, 0.62f, 0.17f, 0.17f, 0.085f, white, blue, false);
		for (var i = 0; i < 9; i++)
			s.Box(new Vector3((i + 0.5f) / 9 * 0.60f - 0.30f, 0.045f, 0.085f), new Vector3(0.022f, 0.036f, 0.005f), Pane);
		// A porch along the front, and a turret at each end.
		s.Box(new Vector3(0, 0.074f, 0.115f), new Vector3(0.60f, 0.008f, 0.062f), blue);
		for (var i = 0; i < 9; i++)
			s.Beam(new Vector3(i / 8f * 0.58f - 0.29f, 0, 0.14f), new Vector3(i / 8f * 0.58f - 0.29f, 0.072f, 0.14f), 0.007f, white);
		foreach (var side in new[] { -1, 1 })
			s.Drum(new Vector3(side * 0.30f, 0, 0.04f), new Vector3(side * 0.30f, 0.24f, 0.04f), 0.058f, 0.058f, white, 8).Drum(new Vector3(side * 0.30f, 0.24f, 0.04f), new Vector3(side * 0.30f, 0.36f, 0.04f), 0.072f, 0, blue, 8);
		return Pennant(s, new Vector3(0, 0.25f, 0), 0.14f, new Color("8c2f3a"));
	}

	private static Shapes Tower(Shapes s)
	{
		var copper = new Color("7fae9b");
		s.Box(new Vector3(0, 0.085f, 0), new Vector3(0.36f, 0.17f, 0.20f), Stone).Box(new Vector3(0, 0.178f, 0), new Vector3(0.38f, 0.016f, 0.22f), Stone.Darkened(0.2f));
		for (var i = 0; i < 7; i++)
			s.Beam(new Vector3((i / 6f - 0.5f) * 0.32f, 0.01f, 0.108f), new Vector3((i / 6f - 0.5f) * 0.32f, 0.165f, 0.108f), 0.012f, Cream);
		s.Box(new Vector3(0, 0.32f, 0), new Vector3(0.115f, 0.30f, 0.115f), Stone).Box(new Vector3(0, 0.475f, 0), new Vector3(0.135f, 0.014f, 0.135f), Stone.Darkened(0.25f));
		// The clock, and the dome over it.
		s.Drum(new Vector3(0, 0.41f, 0.056f), new Vector3(0, 0.41f, 0.062f), 0.036f, 0.036f, Cream, 14).Beam(new Vector3(0, 0.41f, 0.064f), new Vector3(0, 0.435f, 0.064f), 0.004f, Iron).Beam(new Vector3(0, 0.41f, 0.064f), new Vector3(0.017f, 0.402f, 0.064f), 0.004f, Iron);
		return s.Drum(new Vector3(0, 0.48f, 0), new Vector3(0, 0.55f, 0), 0.046f, 0.046f, Cream, 8).Ball(new Vector3(0, 0.55f, 0), new Vector3(0.058f, 0.066f, 0.058f), copper, 10, 5, 0).Beam(new Vector3(0, 0.61f, 0), new Vector3(0, 0.68f, 0), 0.006f, new Color("b8893b"));
	}

	private static Shapes Pennant(Shapes s, Vector3 at, float high, Color color)
	{
		var top = at + new Vector3(0, high, 0);
		s.Beam(at, top, 0.006f, Iron);
		return s.Face(color, top, top + new Vector3(0.085f, -0.022f, 0.010f), top + new Vector3(0, -0.046f, 0)).Face(color, top, top + new Vector3(0, -0.046f, 0), top + new Vector3(0.085f, -0.022f, 0.010f));
	}

	/// <summary>The stand of a track, seen from its front: rows of people under a roof.</summary>
	/// <param name="look">Walls and roof of the track.</param>
	public static ArrayMesh Stand(string track, Color walls, Color roof) => Once("stand" + track, s =>
	{
		const float x = 0.52f, step = 0.030f;
		var rng = new Core.Rng(Core.Rng.Derive(7, track));
		for (var row = 0; row < 5; row++)
		{
			var (y, z) = (0.03f + row * 0.026f, 0.10f - row * step);
			s.Box(new Vector3(0, y / 2, z), new Vector3(2 * x, y, step), row % 2 == 0 ? Stone : Stone.Darkened(0.08f));
			for (var px = -x + 0.02f; px < x - 0.01f; px += 0.030f)
				if (rng.Chance(0.72))
					s.Box(new Vector3(px + (float)rng.Range(-0.005, 0.005), y + 0.014f, z), new Vector3(0.015f, 0.026f, 0.012f), new Color(rng.Pick(new[] { "b8483e", "2f4f7a", "efe3c4", "d9a441", "4d6b46", "7a4a6a", "8fb0c0", "3a3230" })));
		}
		s.Box(new Vector3(0, 0.12f, -0.085f), new Vector3(2 * x, 0.24f, 0.05f), walls);
		for (var i = 0; i < 9; i++)
			s.Beam(new Vector3((i / 8f - 0.5f) * 1.96f * x, 0, 0.115f), new Vector3((i / 8f - 0.5f) * 1.96f * x, 0.225f, 0.115f), 0.010f, Cream);
		s.Face(roof, new Vector3(-x - 0.02f, 0.285f, -0.04f), new Vector3(x + 0.02f, 0.285f, -0.04f), new Vector3(x + 0.02f, 0.225f, 0.145f), new Vector3(-x - 0.02f, 0.225f, 0.145f));
		s.Face(roof, new Vector3(x + 0.02f, 0.285f, -0.04f), new Vector3(-x - 0.02f, 0.285f, -0.04f), new Vector3(-x - 0.02f, 0.235f, -0.125f), new Vector3(x + 0.02f, 0.235f, -0.125f));
		s.Face(roof.Darkened(0.4f), new Vector3(-x - 0.02f, 0.221f, 0.145f), new Vector3(x + 0.02f, 0.221f, 0.145f), new Vector3(x + 0.02f, 0.279f, -0.04f), new Vector3(-x - 0.02f, 0.279f, -0.04f));
		foreach (var px in new[] { -x, 0, x })
			Pennant(s, new Vector3(px, 0.27f, -0.03f), 0.12f, px == 0 ? new Color("c9a24a") : new Color("8c2f3a"));
		return s;
	});

	/// <summary>A row of boxes in the colours of a barn.</summary>
	public static Shapes Boxes(Color door, Color trim)
	{
		var s = Gabled(new Shapes(), 0.62f, 0.12f, 0.075f, 0.055f, trim.Lerp(Cream, 0.5f), door, false);
		for (var i = 0; i < 7; i++)
			s.Box(new Vector3((i + 0.5f) / 7 * 0.60f - 0.30f, 0.032f, 0.062f), new Vector3(0.036f, 0.056f, 0.004f), door.Darkened(0.2f));
		return s;
	}

	/// <summary>The finish post of a track, in red and white.</summary>
	public static ArrayMesh Post => Once("post", s =>
	{
		for (var i = 0; i < 5; i++)
			s.Drum(new Vector3(0, i * 0.042f, 0), new Vector3(0, (i + 1) * 0.042f, 0), 0.010f, 0.010f, i % 2 == 0 ? Cream : new Color("b23a34"), 6);
		return s.Ball(new Vector3(0, 0.22f, 0), Vector3.One * 0.018f, new Color("c9a24a"), 8, 5);
	});

	public static ArrayMesh Lighthouse => Once("light", s =>
	{
		for (var i = 0; i < 5; i++)
			s.Drum(new Vector3(0, i * 0.10f, 0), new Vector3(0, (i + 1) * 0.10f, 0), 0.080f - i * 0.0075f, 0.0725f - i * 0.0075f, i % 2 == 0 ? Cream : new Color("b23a34"), 12);
		s.Drum(new Vector3(0, 0.50f, 0), new Vector3(0, 0.515f, 0), 0.062f, 0.062f, Iron, 12).Drum(new Vector3(0, 0.515f, 0), new Vector3(0, 0.565f, 0), 0.030f, 0.030f, new Color("ffd98a"), 8).Drum(new Vector3(0, 0.565f, 0), new Vector3(0, 0.62f, 0), 0.044f, 0, new Color("b23a34"), 10);
		return Gabled(s, 0.15f, 0.11f, 0.06f, 0.05f, Cream, Tile, true, new Vector3(0.16f, 0, 0.03f));
	});

	/// <summary>A sailing boat with its bow to +x.</summary>
	public static ArrayMesh Boat(int kind) => Once($"boat{kind}", s =>
	{
		var sail = kind == 0 ? new Color("faf4e4") : new Color("b3593c");
		s.Loft(kind == 0 ? new Color("f0e4c8") : new Color("4a3a30"), 8, new Vector3(0, -0.012f, 0), (0, 0.060f, 0.012f), (0.030f, 0.090f, 0.026f), (0.040f, 0.094f, 0.028f), (0.041f, 0, 0));
		s.Beam(new Vector3(0.012f, 0.02f, 0), new Vector3(0.012f, 0.255f, 0), 0.006f, Bark);
		foreach (var (a, b, c) in new[] { (new Vector3(0.006f, 0.245f, 0), new Vector3(0.006f, 0.045f, 0), new Vector3(-0.092f, 0.050f, 0.018f)), (new Vector3(0.018f, 0.235f, 0), new Vector3(0.085f, 0.045f, 0.008f), new Vector3(0.018f, 0.052f, 0.012f)) })
			s.Face(sail, a, b, c).Face(sail, a, c, b);
		return s;
	});

	// ---- The railway ----

	/// <summary>The viaduct along a line: `high` says how far over the ground its deck is.</summary>
	public static ArrayMesh Viaduct(Route line, float from, float to, Func<float, float> high, Func<Vector2, float> ground)
	{
		var s = new Shapes();
		const float bay = 0.34f, half = 0.050f, pier = 0.045f;
		var stone = new Color("c4a184");
		var bays = Mathf.RoundToInt((to - from) / bay);
		for (var i = 0; i < bays; i++)
		{
			var (a, b) = (from + (to - from) * i / bays, from + (to - from) * (i + 1) / bays);
			const int parts = 8;
			Vector3 On(float t, float up, float side)
			{
				var far = Mathf.Lerp(a, b, t);
				var way = (line.At(far + 0.02f) - line.At(far - 0.02f)).Normalized();
				var at = line.At(far) + new Vector2(-way.Y, way.X) * side;
				return new Vector3(at.X, up, at.Y);
			}
			float Deck(float t) => ground(line.At(Mathf.Lerp(a, b, t))) + high(Mathf.Lerp(a, b, t));
			var edge = pier / bay / 2;
			var spring = Mathf.Max(0, Deck(0.5f) - 0.035f - (0.5f - edge) * (b - a));
			float Under(float t)
			{
				var across = (t - 0.5f) / (0.5f - edge);
				return Mathf.Abs(across) >= 1 ? -0.02f : Mathf.Max(-0.02f, spring + (Deck(0.5f) - 0.035f - spring) * Mathf.Sqrt(1 - across * across));
			}
			var cuts = new List<float> { 0, edge };
			for (var n = 1; n < parts; n++)
				cuts.Add(edge + (1 - 2 * edge) * (0.5f - 0.5f * Mathf.Cos(Mathf.Pi * n / parts)));
			cuts.AddRange([1 - edge, 1]);
			for (var n = 0; n + 1 < cuts.Count; n++)
			{
				var (t0, t1) = (cuts[n], cuts[n + 1]);
				var (low0, low1) = (n == 0 ? -0.02f : n == cuts.Count - 2 ? -0.02f : Under(t0 + 1e-4f), n == 0 ? -0.02f : n == cuts.Count - 2 ? -0.02f : Under(t1 - 1e-4f));
				var (top0, top1) = (Deck(t0) + 0.012f, Deck(t1) + 0.012f);
				s.Face(stone, On(t0, top0, half), On(t1, top1, half), On(t1, low1, half), On(t0, low0, half));
				s.Face(stone, On(t1, top1, -half), On(t0, top0, -half), On(t0, low0, -half), On(t1, low1, -half));
				if (n > 0 && n < cuts.Count - 2)
					s.Face(stone.Darkened(0.25f), On(t0, low0, half), On(t1, low1, half), On(t1, low1, -half), On(t0, low0, -half));
				s.Face(stone.Darkened(0.12f), On(t0, top0, -half), On(t1, top1, -half), On(t1, top1, half), On(t0, top0, half));
			}
			foreach (var (t, out_) in new[] { (edge, 1), (1 - edge, -1) })
			{
				var (low, up) = (-0.02f, Mathf.Max(spring, 0));
				var corners = new[] { On(t, low, half), On(t, up, half), On(t, up, -half), On(t, low, -half) };
				if (out_ < 0)
					Array.Reverse(corners);
				s.Face(stone.Darkened(0.2f), corners);
			}
		}
		return s.Build(thin: false);
	}

	public static ArrayMesh Engine => Once("engine", s =>
	{
		var green = new Color("2f4a3a");
		s.Box(new Vector3(0, 0.030f, 0), new Vector3(0.19f, 0.014f, 0.052f), Iron).Drum(new Vector3(-0.02f, 0.062f, 0), new Vector3(0.092f, 0.062f, 0), 0.025f, 0.025f, green, 10).Box(new Vector3(-0.056f, 0.068f, 0), new Vector3(0.066f, 0.070f, 0.056f), green).Box(new Vector3(-0.058f, 0.108f, 0), new Vector3(0.082f, 0.009f, 0.066f), Iron);
		s.Drum(new Vector3(0.072f, 0.085f, 0), new Vector3(0.072f, 0.118f, 0), 0.010f, 0.014f, Iron, 8).Ball(new Vector3(0.024f, 0.088f, 0), Vector3.One * 0.013f, new Color("b8893b"), 8, 4);
		return Wheels(s, 3, 0.052f);
	});

	public static ArrayMesh Coach => Once("coach", s =>
	{
		var red = new Color("7a2a2c");
		s.Box(new Vector3(0, 0.055f, 0), new Vector3(0.215f, 0.060f, 0.054f), red).Box(new Vector3(0, 0.090f, 0), new Vector3(0.225f, 0.012f, 0.062f), new Color("d8c8a4"));
		for (var i = 0; i < 6; i++)
			foreach (var side in new[] { 1, -1 })
				s.Box(new Vector3((i - 2.5f) * 0.033f, 0.065f, side * 0.027f), new Vector3(0.021f, 0.022f, 0.003f), new Color("f0dca8"));
		return Wheels(s, 2, 0.072f);
	});

	private static Shapes Wheels(Shapes s, int count, float apart)
	{
		for (var i = 0; i < count; i++)
			foreach (var side in new[] { 1, -1 })
			{
				var x = (i - (count - 1) / 2f) * apart;
				s.Drum(new Vector3(x, 0.014f, side * 0.022f), new Vector3(x, 0.014f, side * 0.028f), 0.016f, 0.016f, Iron, 8);
			}
		return s;
	}

	/// <summary>The walls of a bridge, along x: a metre long, to be stretched.</summary>
	public static Shapes Bridge(float length, float half)
	{
		var (s, stone) = (new Shapes(), new Color("c9b591"));
		foreach (var side in new[] { 1, -1 })
		{
			s.Box(new Vector3(0, 0.018f, side * (half + 0.012f)), new Vector3(length + 0.10f, 0.052f, 0.020f), stone);
			foreach (var end in new[] { 1, -1 })
				s.Box(new Vector3(end * (length / 2 + 0.05f), 0.030f, side * (half + 0.012f)), new Vector3(0.034f, 0.074f, 0.034f), stone.Lightened(0.15f));
		}
		return s;
	}
}
