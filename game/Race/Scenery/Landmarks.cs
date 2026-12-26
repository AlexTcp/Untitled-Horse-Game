using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core;

namespace HorseGame.Race.Scenery;

/// <summary>What each track is known by: the viaduct and the mills, the lake with its sails, the dunes and the light, the flags of the old park.</summary>
public static class Landmarks
{
	private static readonly Color Cream = new("efe6d2"), Slate = new("4d5560");

	/// <summary>Returns the train, for the one track that has a railway.</summary>
	public static Train Build(Racetrack track, Planting planting)
	{
		var rng = Rng.Stream(0, "landmarks");
		track.AddChild(new MeshInstance3D
		{
			Name = "Water", Mesh = new PlaneMesh { Size = new Vector2(3000, 3000) }, Position = new Vector3(0, Land.WaterLevel, 0), MaterialOverride = Water(track.Land.Setting), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		});
		var back = -track.Oval.Radius - track.Oval.Edge - Land.Lane;
		switch (track.Land.Setting)
		{
			case Setting.Town: return Town(track, planting, back, rng);
			case Setting.Lake: Lake(track, back, rng); break;
			case Setting.Shore: Shore(track, back, rng); break;
			default: Park(track); break;
		}
		return null;
	}

	private static ShaderMaterial Water(Setting setting)
	{
		var water = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/water.gdshader") };
		var (deep, chop, swell) = setting switch { Setting.Shore => ("5b7078", 1.0f, 0.75f), Setting.Lake => ("3f6470", 0.8f, 0f), Setting.Town => ("4d5a4c", 0.35f, 0f), _ => ("43605a", 0.35f, 0f) };
		water.SetShaderParameter("deep", new Color(deep));
		water.SetShaderParameter("chop", chop);
		water.SetShaderParameter("swell", swell);
		return water;
	}

	// ---- Cinder Creek ----

	private static Train Town(Racetrack track, Planting planting, float back, Rng rng)
	{
		const float span = 24, deck = 13;
		var z = back - 46;
		planting.Keep(0, z, 900, 7);
		var places = new List<Transform3D>();
		for (var x = -30; x <= 30; x++)
			places.Add(new Transform3D(Basis.Identity, new Vector3(x * span, 0, z)));
		track.Strew(Viaduct(span, deck), places, square: 200);
		var train = Train.Make(new Vector3(0, deck + 0.35f, z));
		track.AddChild(train);

		// The mills on the other side, with their stacks.
		foreach (var (x, far, wide, floors, stacks) in new[] { (-250f, 60f, 74f, 4, 2), (-120f, 95f, 58f, 3, 1), (40f, 70f, 90f, 5, 2), (190f, 88f, 64f, 4, 1), (320f, 64f, 70f, 3, 1), (-380f, 90f, 60f, 4, 1), (450f, 100f, 66f, 4, 1) })
			Mill(track, new Vector3(x, 0, z - far), wide, floors, stacks, rng);
		// Rows of small houses at both ends of the town.
		var houses = new List<Transform3D>();
		foreach (var side in new[] { -1, 1 })
			for (var street = 0; street < 3; street++)
				for (var i = 0; i < 15; i++)
				{
					var at = new Vector3(side * (track.Oval.Half + track.Oval.Radius + track.Oval.Edge + 74 + street * 26), 0, 120 - i * 10.4f - i / 5 * 9);
					if (planting.Free(at.X, at.Z, 6))
						houses.Add(new Transform3D(new Basis(Vector3.Up, -side * Mathf.Pi / 2).Scaled(Vector3.One * (float)rng.Range(0.94, 1.08)), at));
				}
		foreach (var (house, i) in Houses())
			track.Strew(house, houses.FindAll(p => (int)Math.Abs(p.Origin.X + p.Origin.Z * 3) % 3 == i), square: 150);
		return train;
	}

	/// <summary>One span of the old railway bridge: a trestle of iron on stone feet, and the lattice girder it carries.</summary>
	private static ArrayMesh Viaduct(float span, float deck)
	{
		Color iron = new("59402f"), dark = new("43322a"), stone = new("9c9080");
		var bridge = new Shapes();
		foreach (var side in new[] { -1, 1 })
		{
			var foot = new Vector3(0, 1.1f, side * 3.4f);
			var head = new Vector3(0, deck - 1.9f, side * 1.9f);
			bridge.Box(new Vector3(0, 0.3f, side * 3.4f), new Vector3(2.4f, 1.8f, 1.8f), stone);
			foreach (var leg in new[] { -0.8f, 0.8f })
				bridge.Beam(foot + new Vector3(leg, 0, 0), head + new Vector3(leg * 0.7f, 0, 0), 0.30f, iron);
			// The girder: two flanges, posts and crossed bars between them.
			var face = side * 2.1f;
			bridge.Box(new Vector3(span / 2, deck - 0.15f, face), new Vector3(span, 0.3f, 0.55f), iron).Box(new Vector3(span / 2, deck - 1.85f, face), new Vector3(span, 0.28f, 0.5f), iron);
			const int bays = 8;
			for (var i = 0; i < bays; i++)
			{
				var (a, b) = (i * span / bays, (i + 1) * span / bays);
				bridge.Beam(new Vector3(a, deck - 1.8f, face), new Vector3(b, deck - 0.2f, face), 0.14f, dark).Beam(new Vector3(a, deck - 0.2f, face), new Vector3(b, deck - 1.8f, face), 0.14f, dark).Beam(new Vector3(a, deck - 1.8f, face), new Vector3(a, deck - 0.2f, face), 0.2f, iron);
			}
			for (var x = 0f; x < span; x += 3)
				bridge.Beam(new Vector3(x, deck, side * 2.5f), new Vector3(x, deck + 1.1f, side * 2.5f), 0.07f, dark);
			bridge.Box(new Vector3(span / 2, deck + 1.1f, side * 2.5f), new Vector3(span, 0.07f, 0.07f), dark);
		}
		for (var level = 0; level < 3; level++)
		{
			var (low, high) = (1.1f + level * (deck - 3) / 3, 1.1f + (level + 1) * (deck - 3) / 3);
			float Wide(float y) => Mathf.Lerp(3.4f, 1.9f, (y - 1.1f) / (deck - 3));
			bridge.Beam(new Vector3(0, high, -Wide(high)), new Vector3(0, high, Wide(high)), 0.22f, iron);
			bridge.Beam(new Vector3(0, low, -Wide(low)), new Vector3(0, high, Wide(high)), 0.13f, dark).Beam(new Vector3(0, low, Wide(low)), new Vector3(0, high, -Wide(high)), 0.13f, dark);
		}
		bridge.Box(new Vector3(span / 2, deck + 0.05f, 0), new Vector3(span, 0.2f, 5.2f), new Color("6b5a49"));
		return bridge.Build();
	}

	/// <summary>A brick mill: rows of tall windows, a pitched roof and its stacks.</summary>
	private static void Mill(Racetrack track, Vector3 at, float wide, int floors, int stacks, Rng rng)
	{
		var brick = new[] { new Color("8f4f3c"), new Color("a05c44"), new Color("7f4a3b") }[rng.Int(0, 3)];
		Color glass = new("56646b"), band = brick.Lerp(new Color("d9c6a4"), 0.45f), roof = new("51483f");
		const float deep = 18, storey = 4.4f;
		var tall = floors * storey + 1;
		var mill = new Shapes().Box(new Vector3(0, tall / 2, 0), new Vector3(wide, tall, deep), brick).Box(new Vector3(0, tall, 0), new Vector3(wide + 0.8f, 0.6f, deep + 0.8f), band);
		foreach (var side in new[] { -1, 1 })
			mill.Face(roof, new Vector3(-side * wide / 2, tall + 0.3f, side * deep / 2), new Vector3(-side * wide / 2, tall + 4.2f, 0), new Vector3(side * wide / 2, tall + 4.2f, 0), new Vector3(side * wide / 2, tall + 0.3f, side * deep / 2))
				.Face(brick, new Vector3(side * wide / 2, tall + 0.3f, side * deep / 2), new Vector3(side * wide / 2, tall + 4.2f, 0), new Vector3(side * wide / 2, tall + 0.3f, -side * deep / 2));
		var bays = (int)(wide / 3.6f);
		for (var floor = 0; floor < floors; floor++)
			for (var bay = 0; bay < bays; bay++)
			{
				var (x, y) = ((bay + 0.5f) * wide / bays - wide / 2, 1.2f + floor * storey);
				mill.Face(rng.Chance(0.12) ? new Color("e8c98a") : glass, new Vector3(x - 0.95f, y, deep / 2 + 0.04f), new Vector3(x - 0.95f, y + 2.7f, deep / 2 + 0.04f), new Vector3(x + 0.95f, y + 2.7f, deep / 2 + 0.04f), new Vector3(x + 0.95f, y, deep / 2 + 0.04f));
			}
		for (var i = 0; i < stacks; i++)
		{
			var foot = new Vector3((i - 0.5f * (stacks - 1)) * wide * 0.5f + wide * 0.12f, 0, -deep / 2 - 5);
			var height = (float)rng.Range(34, 46);
			mill.Drum(foot, foot + new Vector3(0, height, 0), 2.1f, 1.25f, brick.Darkened(0.08f), 14).Drum(foot + new Vector3(0, height - 3.4f, 0), foot + new Vector3(0, height - 2.2f, 0), 1.6f, 1.6f, band, 14).Drum(foot + new Vector3(0, height - 0.9f, 0), foot + new Vector3(0, height + 0.3f, 0), 1.62f, 1.62f, band, 14);
		}
		track.AddChild(mill.Stand(at));
	}

	private static IEnumerable<(ArrayMesh, int)> Houses()
	{
		var walls = new[] { new Color("a8644c"), new Color("c9b48f"), new Color("8d6a5b") };
		for (var kind = 0; kind < walls.Length; kind++)
		{
			var house = new Shapes().Box(new Vector3(0, 3, 0), new Vector3(8.6f, 6, 9), walls[kind]);
			foreach (var side in new[] { -1, 1 })
				house.Face(Slate, new Vector3(-side * 4.7f, 5.8f, side * 5), new Vector3(-side * 4.7f, 9, 0), new Vector3(side * 4.7f, 9, 0), new Vector3(side * 4.7f, 5.8f, side * 5))
					.Face(walls[kind], new Vector3(side * 4.3f, 6, side * 4.5f), new Vector3(side * 4.3f, 8.7f, 0), new Vector3(side * 4.3f, 6, -side * 4.5f));
			foreach (var (x, y) in new[] { (-2.5f, 1.1f), (2.5f, 1.1f), (-2.5f, 3.9f), (0f, 3.9f), (2.5f, 3.9f) })
				house.Box(new Vector3(x, y + 0.7f, 4.5f), new Vector3(1.3f, 1.6f, 0.12f), Cream).Box(new Vector3(x, y + 0.7f, 4.55f), new Vector3(1, 1.3f, 0.12f), new Color("4b565c"));
			house.Box(new Vector3(0, 1.1f, 4.5f), new Vector3(1.2f, 2.2f, 0.16f), new Color("3e5a45")).Box(new Vector3(3, 8.8f, -1), new Vector3(0.9f, 2, 0.9f), walls[kind].Darkened(0.2f));
			yield return (house.Build(), kind);
		}
	}

	// ---- Alder Point ----

	private static void Lake(Racetrack track, float back, Rng rng)
	{
		// Small sails out on the water.
		for (var i = 0; i < 7; i++)
		{
			var boat = Boat(i).Stand(new Vector3((float)rng.Range(-330, 330), Land.WaterLevel, back - (float)rng.Range(110, 330)));
			boat.RotationDegrees = new Vector3(0, (float)rng.Range(-35, 35), (float)rng.Range(-9, -4));
			track.AddChild(boat);
		}
		// The boathouse and its pier.
		var house = new Shapes().Box(new Vector3(0, 2.2f, 0), new Vector3(9, 4.4f, 12), new Color("8f3f35"));
		foreach (var side in new[] { -1, 1 })
			house.Face(Slate, new Vector3(side * 5, 4.2f, side * 6.6f), new Vector3(side * 5, 4.2f, -side * 6.6f), new Vector3(0, 7.8f, -side * 6.6f), new Vector3(0, 7.8f, side * 6.6f))
				.Face(Cream, new Vector3(-side * 4.5f, 4.4f, side * 6), new Vector3(0, 7.6f, side * 6), new Vector3(side * 4.5f, 4.4f, side * 6));
		house.Box(new Vector3(0, 1.6f, 6), new Vector3(3.4f, 3.2f, 0.2f), Cream).Box(new Vector3(12, 0.5f, -16), new Vector3(3, 0.3f, 44), new Color("8a7458"));
		for (var z = 0; z < 7; z++)
			foreach (var side in new[] { -1.3f, 1.3f })
				house.Beam(new Vector3(12 + side, -2, 4 - z * 6.5f), new Vector3(12 + side, 1.4f, 4 - z * 6.5f), 0.25f, new Color("6b573f"));
		track.AddChild(house.Stand(new Vector3(track.Oval.Half * 0.55f, 0, back - 24)));
	}

	/// <summary>A small sailing boat on its water line, bow to +X.</summary>
	internal static Shapes Boat(int kind) => new Shapes()
		.Face(Cream, new Vector3(0.1f, 1.2f, 0), new Vector3(0.1f, 8.2f, 0), new Vector3(3.2f, 1.2f, 0)).Face(Cream, new Vector3(0.1f, 1.2f, 0), new Vector3(3.2f, 1.2f, 0), new Vector3(0.1f, 8.2f, 0))
		.Face(Cream, new Vector3(-0.1f, 1.2f, 0), new Vector3(-2.2f, 1.2f, 0), new Vector3(-0.1f, 6.8f, 0)).Face(Cream, new Vector3(-0.1f, 1.2f, 0), new Vector3(-0.1f, 6.8f, 0), new Vector3(-2.2f, 1.2f, 0))
		.Beam(new Vector3(0, 0.4f, 0), new Vector3(0, 8.4f, 0), 0.1f, new Color("7a5233")).Ball(new Vector3(0.2f, 0.45f, 0), new Vector3(3, 0.7f, 0.8f), new[] { new Color("6e1f2b"), new Color("24375a"), Cream }[kind % 3], 10, 3, -1, 0.1f);

	// ---- Saltmarsh Park ----

	private static void Shore(Racetrack track, float back, Rng rng)
	{
		// Tufts of marram grass on the dunes.
		var tuft = new Shapes();
		for (var i = 0; i < 9; i++)
		{
			var turn = i * 2.4f;
			var out_ = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn));
			var side = out_.Cross(Vector3.Up) * 0.045f;
			var tip = out_ * (0.35f + 0.1f * (i % 3)) + Vector3.Up * (0.75f + 0.12f * (i % 4));
			tuft.Face(new Color(i % 2 == 0 ? "8f9660" : "a5a572"), out_ * 0.1f - side, tip, out_ * 0.1f + side).Face(new Color("7d8556"), out_ * 0.1f + side, tip, out_ * 0.1f - side);
		}
		var places = new List<Transform3D>();
		for (var i = 0; i < 2600; i++)
		{
			var d = track.Oval.Edge + Land.Lane + (float)rng.Range(8, 105);
			var at = track.Oval.At(2 * track.Oval.Half + (float)rng.Range(0.25, 1) * (track.Oval.Lap(d) - 2 * track.Oval.Half), d).Origin;
			if (at.Z < 20 && !track.Oval.InChute(at, 30))
				places.Add(new Transform3D(new Basis(Vector3.Up, (float)rng.Range(0, 6)).Scaled(Vector3.One * (float)rng.Range(0.9, 2)), new Vector3(at.X, track.Land.Height(at.X, at.Z) - 0.05f, at.Z)));
		}
		track.Strew(tuft.Build(), places, square: 80, seen: 420, shadow: false);

		// The light on the point.
		var x = track.Oval.Half + 60;
		var foot = new Vector3(x, track.Land.Height(x, back - 86) - 1, back - 86);
		var light = new Shapes();
		for (var i = 0; i < 5; i++)
			light.Drum(new Vector3(0, i * 4.6f, 0), new Vector3(0, (i + 1) * 4.6f, 0), 3.1f - i * 0.28f, 2.82f - i * 0.28f, i % 2 == 0 ? Cream : new Color("a8342f"), 18);
		light.Drum(new Vector3(0, 23, 0), new Vector3(0, 23.4f, 0), 2.6f, 2.6f, Slate, 18).Drum(new Vector3(0, 23.4f, 0), new Vector3(0, 26, 0), 1.35f, 1.35f, new Color("d8d2b4"), 12).Ball(new Vector3(0, 26, 0), new Vector3(1.7f, 1.5f, 1.7f), new Color("a8342f"), 12, 3, 0);
		light.Box(new Vector3(8, 2.6f, 1), new Vector3(9, 5.2f, 7), Cream);
		foreach (var side in new[] { -1, 1 })
			light.Face(new Color("8d4038"), new Vector3(8 - side * 5, 5, 1 + side * 4), new Vector3(8 - side * 5, 8, 1), new Vector3(8 + side * 5, 8, 1), new Vector3(8 + side * 5, 5, 1 + side * 4));
		track.AddChild(light.Stand(foot));
	}

	// ---- Old Meridian ----

	/// <summary>Flags the length of the infield, and a fountain in the pond.</summary>
	private static void Park(Racetrack track)
	{
		var cloths = new[] { Flags.Cloth(Skin.Burgundy, Skin.Paper, 2, 2.6f), Flags.Cloth(Skin.Green, Skin.BrassLight, 1, 2.6f), Flags.Cloth(Skin.Navy, Skin.Paper, 0, 2.6f), Flags.Cloth(Skin.Paper, Skin.Burgundy, 2, 2.6f) };
		for (var i = 0; i < 15; i++)
			Flags.Raise(track, new Vector3(track.ToteAt.X - 84 + i * 12, 0, track.ToteAt.Z - 8), 10, 2.6f, cloths[i % cloths.Length]);
	}
}
