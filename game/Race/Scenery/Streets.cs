using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core;
using HorseGame.Ui;

namespace HorseGame.Race.Scenery;

/// <summary>
/// The streets at both ends of Cinder Creek. Rows of small brick houses look toward the track with their steps and painted doors. Behind them lie yards with the washing out, at
/// the end of a row allotments, and on its last wall is an advertisement that somebody painted there long ago.
/// </summary>
internal static class Streets
{
	private const float Wide = 8.6f, Deep = 9, Eaves = 6, Ridge = 9.1f, Step = 10.4f;

	private static readonly Color Cream = new("e9dfc8"), Slate = new("4d5560"), Glass = new("46535b"), Lace = new("cfc8b6"), Stone = new("b3a78f"), Clay = new("a3563c"), Iron = new("2f3331"), Soil = new("5d4534");

	/// <summary>What the houses are built of, and what their doors are painted with.</summary>
	private static readonly (Color Wall, Color Door)[] Kinds = [(new("a8644c"), new("2f5140")), (new("c3ac85"), new("2c4a68")), (new("8d6a5b"), new("6e1f2b"))];

	private static readonly (string What, string More)[] Signs = [("OATS", "ROLLED, CRUSHED OR WHOLE"), ("TEA ROOMS", "HOT AND STRONG, ALL DAY"), ("BOOTS", "MENDED WHILE YOU WAIT")];

	/// <summary>What hangs on a line on Monday.</summary>
	private static readonly Color[] Wash = [new("f4efe2"), new("f4efe2"), new("e8e2d2"), new("9db7cc"), new("c9564a"), new("e6c469"), new("7d9a72")];

	/// <summary>How far from the middle of the track a row stands.</summary>
	private static float Row(Oval oval, int row) => oval.Half + oval.Radius + oval.Edge + 74 + row * 26;

	/// <summary>Metres from the streets, 0 in them. The ground there is level.</summary>
	public static float Off(Oval oval, float x, float z) => Math.Max(0, Math.Max(Math.Max(Row(oval, 0) - 14 - Math.Abs(x), Math.Abs(x) - Row(oval, 2) - 14), Math.Max(z - 146, -80 - z)));

	public static void Build(Racetrack track, Planting planting)
	{
		var rng = Rng.Stream(0, "streets");
		var houses = new List<Transform3D>[] { [], [], [] };
		List<Transform3D> yards = [], plots = [], dug = [], lamps = [], sheets = [];
		var cloth = new List<Color>();
		foreach (var side in new[] { -1, 1 })
			for (var row = 0; row < 3; row++)
			{
				var x = side * Row(track.Oval, row);
				var turn = new Basis(Vector3.Up, -side * Mathf.Pi / 2);
				var built = new List<(float Z, Transform3D Place, int Kind)>();
				for (var i = 0; i < 15; i++)
				{
					var z = 120 - i * Step - i / 5 * 9;
					if (!planting.Free(x, z, 6))
						continue;
					var place = new Transform3D(turn.Scaled(Vector3.One * (float)rng.Range(0.95, 1.07)), new Vector3(x, 0, z));
					var kind = rng.Int(0, 3);
					built.Add((z, place, kind));
					houses[kind].Add(place);
					yards.Add(place);
					if (i % 2 == 0)
						lamps.Add(place * new Transform3D(Basis.Identity, new Vector3(Wide / 2 + 0.6f, 0, Deep / 2 + 2.1f)));
					if (!rng.Chance(0.65))
						continue;
					for (var at = -4.1f + (float)rng.Range(0, 0.5); at < 0.6f; at += (float)rng.Range(1.0, 1.7))
					{
						var size = new Vector3((float)rng.Range(0.65, 1.15), (float)rng.Range(0.7, 1.45), 1);
						sheets.Add(place * new Transform3D(Basis.FromScale(size), new Vector3(at, 2.92f - size.Y / 2, -Deep / 2 - 4.2f)));
						cloth.Add(rng.Pick(Wash).SrgbToLinear());
					}
				}
				// The course may cut a row in two. Every part of it has two ends.
				var from = 0f;
				for (var i = 0; i < built.Count; i++)
					foreach (var end in new[] { 1, -1 })
					{
						var next = i - end;
						if (next >= 0 && next < built.Count && Math.Abs(built[next].Z - built[i].Z) < 24)
							continue;
						if (end > 0)
							from = built[i].Z;
						else
							track.AddChild(Paving(from - built[i].Z + Wide + 3).Stand(new Vector3(x - side * Deep / 2, 0, (from + built[i].Z) / 2)).Turned(-side * 90));
						var gable = built[i].Place * Wall(new Vector3(end * side * Wide / 2, 0, 0), end * side * Mathf.Pi / 2);
						track.AddChild(Sign(Signs[(row + (side > 0 ? 0 : 1)) % Signs.Length], Kinds[built[i].Kind].Wall, gable));
						var plot = new Vector3(x, 0, built[i].Z + end * 15);
						if (planting.Free(plot.X, plot.Z, 9))
							(rng.Chance(0.5) ? plots : dug).Add(new Transform3D(turn, plot));
					}
				if (built.Count > 0)
					planting.Keep(x, (built[0].Z + built[^1].Z) / 2, 13, (built[0].Z - built[^1].Z) / 2 + 22);
			}
		for (var kind = 0; kind < Kinds.Length; kind++)
			track.Strew(House(Kinds[kind].Wall, Kinds[kind].Door, kind), houses[kind], square: 150);
		track.Strew(Yard(), yards, square: 150, seen: 420);
		track.Strew(Lamp(), lamps, square: 150, seen: 420);
		track.Strew(Plot(false), plots, square: 150, seen: 420);
		track.Strew(Plot(true), dug, square: 150, seen: 420);
		track.Strew(new QuadMesh { SubdivideWidth = 3, SubdivideDepth = 5 }, sheets, cloth, new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/washing.gdshader") }, square: 150, seen: 420);
	}

	/// <summary>A wall seen from outside: X goes right along it, Z comes out of it.</summary>
	private static Transform3D Wall(Vector3 foot, float turn) => new(new Basis(Vector3.Up, turn), foot);

	/// <summary>A piece on a wall.</summary>
	private static Shapes On(this Shapes house, Transform3D wall, Vector3 middle, Vector3 size, Color color) => house.Box(wall * new Transform3D(Basis.FromScale(size), middle), color);

	/// <summary>A sloping board or roof from its lower edge to its upper one.</summary>
	private static Shapes Slab(this Shapes house, Vector3 low, Vector3 high, float wide, float thick, Color color)
	{
		var along = high - low;
		return house.Box(new Transform3D(Vector3.Right * wide, along.Normalized().Cross(Vector3.Right) * thick, along, (low + high) / 2), color);
	}

	/// <param name="front">Toward the street a window has bars and curtains.</param>
	private static void Window(Shapes house, Transform3D wall, float x, float y, float wide, float high, bool front = false)
	{
		house.On(wall, new Vector3(x, y, 0.02f), new Vector3(wide + 0.26f, high + 0.26f, 0.12f), Cream).On(wall, new Vector3(x, y, 0.05f), new Vector3(wide, high, 0.12f), Glass);
		if (front)
			house.On(wall, new Vector3(x - wide * 0.37f, y, 0.06f), new Vector3(wide * 0.26f, high, 0.12f), Lace).On(wall, new Vector3(x + wide * 0.37f, y, 0.06f), new Vector3(wide * 0.26f, high, 0.12f), Lace)
				.On(wall, new Vector3(x, y, 0.08f), new Vector3(0.07f, high, 0.12f), Cream);
		house.On(wall, new Vector3(x, y + 0.08f, 0.08f), new Vector3(wide, 0.08f, 0.12f), Cream)
			.On(wall, new Vector3(x, y - high / 2 - 0.19f, 0.10f), new Vector3(wide + 0.5f, 0.13f, 0.32f), Stone).On(wall, new Vector3(x, y + high / 2 + 0.26f, 0.02f), new Vector3(wide + 0.5f, 0.26f, 0.10f), Stone);
	}

	private static ArrayMesh House(Color wall, Color door, int kind)
	{
		var (trim, foot) = (wall.Lerp(Cream, 0.6f), wall.Darkened(0.35f));
		var house = new Shapes().Box(new Vector3(0, Eaves / 2, 0), new Vector3(Wide, Eaves, Deep), wall).Box(new Vector3(0, 0.3f, 0), new Vector3(Wide + 0.14f, 0.6f, Deep + 0.14f), foot)
			.Box(new Vector3(0, 3.2f, 0), new Vector3(Wide + 0.08f, 0.17f, Deep + 0.08f), trim).Box(new Vector3(0, Ridge + 0.08f, 0), new Vector3(Wide + 0.8f, 0.22f, 0.42f), Clay);
		foreach (var side in new[] { -1, 1 })
		{
			var (low, high) = (new Vector3(0, Eaves - 0.24f, side * (Deep / 2 + 0.5f)), new Vector3(0, Ridge, 0));
			house.Face(wall, new Vector3(side * Wide / 2, Eaves, side * Deep / 2), new Vector3(side * Wide / 2, Ridge - 0.1f, 0), new Vector3(side * Wide / 2, Eaves, -side * Deep / 2)).Slab(low, high, Wide + 0.7f, 0.18f, Slate)
				.Box(low + new Vector3(0, -0.10f, side * 0.04f), new Vector3(Wide + 0.6f, 0.15f, 0.18f), Iron);
			foreach (var end in new[] { -1, 1 })
				house.Beam(low + new Vector3(end * (Wide / 2 + 0.32f), -0.10f, 0), high + new Vector3(end * (Wide / 2 + 0.32f), -0.10f, 0), 0.22f, Cream);
			var gable = Wall(new Vector3(side * Wide / 2, 0, 0), side * Mathf.Pi / 2);
			Window(house, gable, 0, 6.9f, 0.75f, 0.95f);
			Window(house, gable, -3.1f, 4.1f, 0.8f, 1.3f);
		}
		// The chimney stands over one end, with a pot for every fire.
		var stack = new Vector3(Wide / 2 - 1, Ridge, 0);
		house.Box(stack + new Vector3(0, 0.6f, 0), new Vector3(0.9f, 2.6f, 1.8f), wall.Darkened(0.12f)).Box(stack + new Vector3(0, 1.95f, 0), new Vector3(1.12f, 0.2f, 2.02f), trim);
		for (var i = -1; i <= 1; i++)
			house.Drum(stack + new Vector3(0, 2.0f, i * 0.55f), stack + new Vector3(0, 2.65f, i * 0.55f), 0.18f, 0.14f, Clay, 7);

		var front = Wall(new Vector3(0, 0, Deep / 2), 0);
		foreach (var x in new[] { -2.7f, 0, 2.7f })
			Window(house, front, x, 4.65f, 1.1f, 1.45f, true);
		Window(house, front, 2.7f, 1.75f, 1.3f, 1.55f, true);
		if (kind == 1)
		{
			// A bay with its own little roof.
			house.On(front, new Vector3(-2.7f, 1.4f, 0.45f), new Vector3(2.3f, 2.8f, 0.9f), trim).Slab(new Vector3(-2.7f, 2.85f, Deep / 2 + 1.1f), new Vector3(-2.7f, 3.35f, Deep / 2), 2.7f, 0.14f, Slate);
			Window(house, Wall(new Vector3(0, 0, Deep / 2 + 0.9f), 0), -2.7f, 1.6f, 1.6f, 1.5f, true);
		}
		else
			Window(house, front, -2.7f, 1.75f, 1.3f, 1.55f, true);
		house.On(front, new Vector3(0, 1.45f, 0.02f), new Vector3(1.42f, 2.6f, 0.12f), Cream).On(front, new Vector3(0, 1.3f, 0.05f), new Vector3(1.06f, 2.15f, 0.12f), door).On(front, new Vector3(0, 2.53f, 0.05f), new Vector3(1.06f, 0.24f, 0.12f), Glass)
			.On(front, new Vector3(0, 0.11f, 0.55f), new Vector3(1.7f, 0.22f, 1.1f), Stone).On(front, new Vector3(0, 0.28f, 0.25f), new Vector3(1.5f, 0.2f, 0.5f), Stone).Beam(new Vector3(-Wide / 2 + 0.3f, 0, Deep / 2 + 0.12f), new Vector3(-Wide / 2 + 0.3f, Eaves - 0.3f, Deep / 2 + 0.12f), 0.12f, Iron);

		var back = Wall(new Vector3(0, 0, -Deep / 2), Mathf.Pi);
		Window(house, back, -2.4f, 4.6f, 1, 1.3f);
		Window(house, back, 1.7f, 4.6f, 1, 1.3f);
		Window(house, back, 2.4f, 1.8f, 1.1f, 1.3f);
		// The scullery, one step down into the yard.
		house.Box(new Vector3(2.7f, 1.2f, -Deep / 2 - 1.3f), new Vector3(2.9f, 2.4f, 2.6f), wall.Darkened(0.06f)).Slab(new Vector3(2.7f, 2.35f, -Deep / 2 - 2.8f), new Vector3(2.7f, 3.1f, -Deep / 2), 3.2f, 0.14f, Slate)
			.On(back, new Vector3(-0.4f, 1.1f, 0.03f), new Vector3(1, 2.1f, 0.12f), door.Darkened(0.2f));
		return house.Build();
	}

	/// <summary>What lies behind a house: a wall with a gate, a shed and the line.</summary>
	private static ArrayMesh Yard()
	{
		Color brick = new("8e5a47"), wood = new("6d5a45");
		const float far = -Deep / 2 - 7.2f;
		var yard = new Shapes().Box(new Vector3(0, 0.85f, far), new Vector3(Step, 1.7f, 0.24f), brick).Box(new Vector3(0, 1.75f, far), new Vector3(Step, 0.12f, 0.36f), Stone).Box(new Vector3(2.2f, 0.95f, far), new Vector3(1.1f, 1.9f, 0.32f), new Color("3e5a45"));
		foreach (var side in new[] { -1, 1 })
			yard.Box(new Vector3(side * Step / 2, 0.85f, far / 2 - Deep / 4), new Vector3(0.24f, 1.7f, 7.2f), brick).Box(new Vector3(side * Step / 2, 1.75f, far / 2 - Deep / 4), new Vector3(0.36f, 0.12f, 7.2f), Stone);
		yard.Box(new Vector3(-3.9f, 1.15f, far + 1.2f), new Vector3(1.8f, 2.3f, 1.7f), wood).Slab(new Vector3(-3.9f, 2.25f, far + 2.3f), new Vector3(-3.9f, 2.7f, far + 0.1f), 2.2f, 0.1f, Slate).Box(new Vector3(-3.9f, 1, far + 2.08f), new Vector3(0.8f, 1.8f, 0.08f), wood.Darkened(0.25f));
		foreach (var x in new[] { -4.7f, 1.0f })
			yard.Beam(new Vector3(x, 0, -Deep / 2 - 4.2f), new Vector3(x, 3.1f, -Deep / 2 - 4.2f), 0.10f, Cream);
		return yard.Box(new Vector3(-1.85f, 2.95f, -Deep / 2 - 4.2f), new Vector3(5.7f, 0.03f, 0.03f), Cream).Build();
	}

	/// <summary>The street before a row: setts, a gutter and a raised walk along the houses.</summary>
	private static Shapes Paving(float length) => new Shapes().Box(new Vector3(0, 0.05f, 0.75f), new Vector3(length, 0.14f, 1.9f), Stone).Box(new Vector3(0, 0.03f, 1.85f), new Vector3(length, 0.12f, 0.3f), new Color("6b655c")).Box(new Vector3(0, 0.01f, 4.7f), new Vector3(length, 0.1f, 5.4f), new Color("8f8574"));

	private static MeshInstance3D Turned(this MeshInstance3D piece, float degrees)
	{
		piece.RotationDegrees = new Vector3(0, degrees, 0);
		return piece;
	}

	private static ArrayMesh Lamp() => new Shapes().Drum(Vector3.Zero, new Vector3(0, 0.5f, 0), 0.16f, 0.11f, Iron, 8).Drum(new Vector3(0, 0.5f, 0), new Vector3(0, 3.5f, 0), 0.07f, 0.05f, Iron, 8)
		.Beam(new Vector3(-0.35f, 3.1f, 0), new Vector3(0.35f, 3.1f, 0), 0.05f, Iron).Drum(new Vector3(0, 3.5f, 0), new Vector3(0, 4.1f, 0), 0.16f, 0.26f, new Color("e9dcb4"), 6).Drum(new Vector3(0, 4.1f, 0), new Vector3(0, 4.4f, 0), 0.32f, 0.04f, Iron, 6).Build();

	/// <summary>A piece of garden 17 m by 13 with a paling round it: beans on poles, cabbages in rows, and either a shed or somebody to keep the crows off.</summary>
	private static ArrayMesh Plot(bool crows)
	{
		Color leaf = new("6f8a5a"), green = new("4f7340"), wood = new("8a7457");
		const float x = 8.5f, z = 6.5f;
		var plot = new Shapes();
		foreach (var side in new[] { -1, 1 })
		{
			foreach (var y in new[] { 0.35f, 0.95f })
				plot.Box(new Vector3(0, y, side * z), new Vector3(2 * x, 0.08f, 0.06f), Cream).Box(new Vector3(side * x, y, 0), new Vector3(0.06f, 0.08f, 2 * z), Cream);
			for (var at = -x; at < x; at += 0.62f)
				plot.Box(new Vector3(at, 0.6f, side * (z + 0.05f)), new Vector3(0.13f, 1.2f, 0.04f), Cream);
			for (var at = -z; at < z; at += 0.62f)
				plot.Box(new Vector3(side * (x + 0.05f), 0.6f, at), new Vector3(0.04f, 1.2f, 0.13f), Cream);
		}
		for (var bed = 0; bed < 5; bed++)
		{
			var middle = -6.4f + bed * 2.7f;
			plot.Box(new Vector3(middle, 0.08f, -0.6f), new Vector3(1.8f, 0.2f, 9.6f), Soil);
			for (var i = 0; i < 9; i++)
				foreach (var line in new[] { -0.45f, 0.45f })
				{
					var at = new Vector3(middle + line, 0.18f, -4.9f + i * 1.07f);
					if (bed is 0 or 3)
						plot.Ball(at + new Vector3(0, 0.16f, 0), new Vector3(0.34f, 0.27f, 0.34f), bed == 0 ? leaf : new Color("7f6a80"), 6, 3, -0.5f);
					else if (bed == 1)
						plot.Drum(at, at + new Vector3(0, 0.55f, 0), 0.13f, 0.02f, green, 4);
					else if (bed == 2 && line < 0)
						// Two poles leaning together, with beans up to the top of them.
						plot.Beam(at, at + new Vector3(0.45f, 2.3f, 0), 0.05f, wood).Beam(at + new Vector3(0.9f, 0, 0), at + new Vector3(0.45f, 2.3f, 0), 0.05f, wood).Loft(i % 2 == 0 ? green : leaf, 6, at + new Vector3(0.45f, 0, 0), (0, 0.55f, 0.42f), (0.9f, 0.46f, 0.46f), (1.8f, 0.22f, 0.36f), (2.25f, 0.02f, 0.02f));
				}
		}
		if (crows)
		{
			var foot = new Vector3(4.6f, 0, 1.2f);
			plot.Beam(foot, foot + new Vector3(0, 2.1f, 0), 0.08f, wood).Beam(foot + new Vector3(-0.85f, 1.55f, 0), foot + new Vector3(0.85f, 1.55f, 0), 0.07f, wood).Box(foot + new Vector3(0, 1.25f, 0), new Vector3(0.6f, 0.85f, 0.28f), new Color("6e1f2b"))
				.Box(foot + new Vector3(-0.52f, 1.52f, 0), new Vector3(0.5f, 0.26f, 0.22f), new Color("e6c469")).Box(foot + new Vector3(0.52f, 1.52f, 0), new Vector3(0.5f, 0.26f, 0.22f), new Color("e6c469")).Ball(foot + new Vector3(0, 1.95f, 0), new Vector3(0.2f, 0.24f, 0.2f), new Color("d8c298"), 8, 5)
				.Drum(foot + new Vector3(0, 2.05f, 0), foot + new Vector3(0, 2.09f, 0), 0.42f, 0.42f, Soil, 10).Drum(foot + new Vector3(0, 2.09f, 0), foot + new Vector3(0, 2.36f, 0), 0.22f, 0.18f, Soil, 10);
		}
		else
			plot.Box(new Vector3(6.2f, 1.1f, 4.4f), new Vector3(3, 2.2f, 2.4f), new Color("5d6f63")).Slab(new Vector3(6.2f, 2.15f, 5.9f), new Vector3(6.2f, 2.9f, 3.0f), 3.4f, 0.1f, Slate).Box(new Vector3(5.6f, 0.95f, 5.62f), new Vector3(0.9f, 1.9f, 0.08f), Cream)
				.Box(new Vector3(6.95f, 1.35f, 5.62f), new Vector3(0.8f, 0.7f, 0.08f), Glass).Drum(new Vector3(4.2f, 0, 4.9f), new Vector3(4.2f, 1.1f, 4.9f), 0.38f, 0.38f, new Color("4a5b66"), 10);
		return plot.Build();
	}

	/// <summary>Letters on brick, faded until the wall shows through.</summary>
	private static Node3D Sign((string What, string More) text, Color wall, Transform3D gable)
	{
		var sign = new Node3D { Transform = gable };
		var ground = new Color("24453a").Lerp(wall, 0.45f);
		var paint = Cream.Lerp(wall, 0.22f);
		// High enough to be read over the beans.
		var middle = new Vector3(0.75f, 3.95f, 0);
		var board = new Shapes().Box(middle + new Vector3(0, 0, 0.05f), new Vector3(5.7f, 3.1f, 0.02f), ground);
		foreach (var end in new[] { -1, 1 })
			board.Box(middle + new Vector3(0, end * 1.38f, 0.06f), new Vector3(5.4f, 0.09f, 0.02f), paint).Box(middle + new Vector3(end * 2.68f, 0, 0.06f), new Vector3(0.09f, 2.8f, 0.02f), paint);
		sign.AddChild(new MeshInstance3D { Mesh = board.Build(thin: false), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 420 });
		var (large, room) = (1.55f, 4.9f);
		var wide = Skin.TitleHeavy.GetStringSize(text.What, HorizontalAlignment.Left, -1, 96).X / 96;
		var what = Kit.Sign(text.What, Skin.TitleHeavy, Math.Min(large, room / wide), paint, middle + new Vector3(0, 0.30f, 0.085f));
		var more = Kit.Sign(text.More, Skin.DataBold, 0.47f, paint, middle + new Vector3(0, -0.88f, 0.085f));
		(what.VisibilityRangeEnd, more.VisibilityRangeEnd) = (420, 260);
		sign.AddChild(what);
		sign.AddChild(more);
		return sign;
	}
}
