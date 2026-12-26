using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core.Horses;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Mornings;

/// <summary>What only the pictures on the letters show.</summary>
public static partial class Stuff
{
	/// <summary>A goat with an opinion. It stands along +Z.</summary>
	public static Node3D Goat()
	{
		var (coat, dark, horn) = (new Color("efe9dc"), new Color("6b4a34"), new Color("a8997f"));
		var goat = new Shapes().Ball(new Vector3(0, 0.56f, -0.02f), new Vector3(0.165f, 0.185f, 0.37f), coat, 18, 10).Ball(new Vector3(0, 0.575f, -0.20f), new Vector3(0.169f, 0.186f, 0.20f), dark, 18, 10);
		goat.Drum(new Vector3(0, 0.60f, 0.24f), new Vector3(0, 0.88f, 0.43f), 0.125f, 0.072f, coat, 14).Ball(new Vector3(0, 0.905f, 0.455f), new Vector3(0.076f, 0.082f, 0.090f), coat, 14, 8);
		goat.Drum(new Vector3(0, 0.900f, 0.49f), new Vector3(0, 0.835f, 0.645f), 0.064f, 0.040f, coat, 12).Ball(new Vector3(0, 0.832f, 0.648f), new Vector3(0.041f, 0.036f, 0.034f), new Color("c9a49a"), 10, 6).Drum(new Vector3(0, 0.815f, 0.60f), new Vector3(0, 0.690f, 0.60f), 0.030f, 0.004f, coat.Darkened(0.12f), 8);
		foreach (var side in new[] { -1, 1 })
		{
			goat.Drum(new Vector3(side * 0.055f, 0.935f, 0.43f), new Vector3(side * 0.195f, 0.905f, 0.42f), 0.034f, 0.010f, dark, 8).Ball(new Vector3(side * 0.057f, 0.915f, 0.525f), new Vector3(0.012f, 0.014f, 0.015f), Black, 8, 5);
			var at = new Vector3(side * 0.032f, 0.965f, 0.455f);
			foreach (var step in new[] { new Vector3(side * 0.012f, 0.095f, -0.020f), new Vector3(side * 0.022f, 0.070f, -0.070f), new Vector3(side * 0.028f, 0.020f, -0.085f) })
			{
				goat.Drum(at, at + step, 0.021f - 0.05f * (at.Y - 0.965f), 0.017f - 0.05f * (at.Y - 0.965f), horn, 8);
				at += step;
			}
			foreach (var z in new[] { 0.20f, -0.27f })
				goat.Drum(new Vector3(side * 0.085f, 0.55f, z), new Vector3(side * 0.090f, 0.28f, z - 0.01f), 0.056f, 0.029f, z > 0 ? coat : dark, 10).Drum(new Vector3(side * 0.090f, 0.29f, z - 0.01f), new Vector3(side * 0.090f, 0.05f, z + 0.005f), 0.028f, 0.024f, z > 0 ? coat : dark, 10).Drum(new Vector3(side * 0.090f, 0, z + 0.010f), new Vector3(side * 0.090f, 0.055f, z + 0.005f), 0.034f, 0.026f, Black, 8);
		}
		return goat.Drum(new Vector3(0, 0.66f, -0.36f), new Vector3(0, 0.80f, -0.42f), 0.032f, 0.010f, dark, 8).Stand(Vector3.Zero);
	}

	/// <summary>A tractor. It stands along +Z.</summary>
	public static Node3D Tractor()
	{
		var (paint, cream) = (new Color("3f7148"), new Color("e8dcb4"));
		var it = new Shapes().Box(new Vector3(0, 1.02f, 0.85f), new Vector3(0.62f, 0.56f, 1.55f), paint).Box(new Vector3(0, 0.98f, 1.64f), new Vector3(0.54f, 0.50f, 0.06f), Dark).Box(new Vector3(0, 0.72f, 0.45f), new Vector3(0.42f, 0.30f, 2.3f), Dark).Box(new Vector3(0, 0.95f, -0.55f), new Vector3(0.66f, 0.42f, 0.95f), paint);
		it.Box(new Vector3(0, 1.24f, -0.62f), new Vector3(0.48f, 0.10f, 0.44f), Black).Box(new Vector3(0, 1.48f, -0.84f), new Vector3(0.48f, 0.42f, 0.08f), Black).Beam(new Vector3(0, 1.25f, 0.05f), new Vector3(0, 1.50f, -0.18f), 0.045f, Dark).Drum(new Vector3(0, 1.485f, -0.165f), new Vector3(0, 1.505f, -0.185f), 0.205f, 0.205f, Black, 20);
		it.Drum(new Vector3(0.22f, 1.28f, 1.15f), new Vector3(0.22f, 1.95f, 1.15f), 0.035f, 0.035f, Dark, 10);
		foreach (var side in new[] { -1, 1 })
		{
			Wheel(new Vector3(side * 0.82f, 0.78f, -0.55f), 0.78f, 0.42f);
			Wheel(new Vector3(side * 0.56f, 0.42f, 1.30f), 0.42f, 0.24f);
			// A guard over the great wheel.
			for (var i = 0; i < 7; i++)
			{
				Vector3 On(float turn) => new(side * 0.82f, 0.78f + 0.86f * Mathf.Sin(turn), -0.55f + 0.86f * Mathf.Cos(turn));
				var (a, b) = (On(0.35f + i * 0.33f), On(0.35f + (i + 1) * 0.33f));
				it.Box((a + b) / 2, new Vector3(0.46f, Mathf.Abs(a.Y - b.Y) + 0.03f, Mathf.Abs(a.Z - b.Z) + 0.03f), paint);
			}
			it.Drum(new Vector3(side * 0.20f, 1.02f, 1.66f), new Vector3(side * 0.20f, 1.02f, 1.70f), 0.075f, 0.075f, cream, 12);
		}
		return it.Stand(Vector3.Zero);

		void Wheel(Vector3 middle, float radius, float wide)
		{
			var half = new Vector3(wide / 2, 0, 0);
			it.Drum(middle - half, middle + half, radius, radius, Black, 26).Drum(middle - half * 1.05f, middle + half * 1.05f, radius * 0.58f, radius * 0.58f, cream, 22).Drum(middle - half * 1.15f, middle + half * 1.15f, radius * 0.16f, radius * 0.16f, Dark, 12);
			for (var i = 0; i < 18; i++)
			{
				var turn = i * Mathf.Tau / 18;
				var on = middle + new Vector3(0, Mathf.Sin(turn), Mathf.Cos(turn)) * radius;
				it.Beam(on - half, on + half + new Vector3(0, Mathf.Cos(turn), -Mathf.Sin(turn)) * radius * 0.10f, radius * 0.075f, Black);
			}
		}
	}

	/// <summary>The big harrow behind it: a drawbar, a frame three metres wide, rows of tines, a bar that smooths.</summary>
	public static Node3D Harrow()
	{
		var (iron, paint) = (new Color("5a5450"), new Color("b5562f"));
		var it = new Shapes().Beam(new Vector3(0, 0.55f, 0.2f), new Vector3(-0.9f, 0.42f, -1.1f), 0.07f, paint).Beam(new Vector3(0, 0.55f, 0.2f), new Vector3(0.9f, 0.42f, -1.1f), 0.07f, paint);
		foreach (var z in new[] { -1.1f, -1.75f, -2.4f })
		{
			it.Beam(new Vector3(-1.6f, 0.42f, z), new Vector3(1.6f, 0.42f, z), 0.08f, paint);
			for (var i = 0; i < 13; i++)
				it.Beam(new Vector3(-1.5f + i * 0.25f, 0.42f, z), new Vector3(-1.5f + i * 0.25f, 0.02f, z - 0.10f), 0.030f, iron);
		}
		foreach (var x in new[] { -1.55f, 0, 1.55f })
			it.Beam(new Vector3(x, 0.42f, -1.1f), new Vector3(x, 0.42f, -2.9f), 0.07f, paint);
		return it.Beam(new Vector3(-1.7f, 0.10f, -2.95f), new Vector3(1.7f, 0.10f, -2.95f), 0.16f, iron).Beam(new Vector3(-1.55f, 0.42f, -2.9f), new Vector3(-1.55f, 0.12f, -2.95f), 0.05f, paint).Beam(new Vector3(1.55f, 0.42f, -2.9f), new Vector3(1.55f, 0.12f, -2.95f), 0.05f, paint).Stand(Vector3.Zero);
	}

	/// <summary>The vet's van, its back doors open. It stands along +Z.</summary>
	public static Node3D Van(Color paint, Color stripe)
	{
		var glass = new Color("8fa9b5");
		var it = new Shapes().Box(new Vector3(0, 1.22f, -0.55f), new Vector3(1.86f, 1.56f, 3.1f), paint).Box(new Vector3(0, 2.02f, -0.55f), new Vector3(1.76f, 0.06f, 3.0f), paint.Lightened(0.2f)).Box(new Vector3(0, 0.80f, 1.55f), new Vector3(1.82f, 0.72f, 1.25f), paint).Box(new Vector3(0, 0.80f, -0.10f), new Vector3(1.88f, 0.17f, 4.18f), stripe);
		// The windscreen leans, with the bonnet before it.
		Vector3 P(float x, float y, float z) => new(x, y, z);
		it.Face(glass, P(-0.84f, 1.16f, 1.72f), P(-0.78f, 1.94f, 1.02f), P(0.78f, 1.94f, 1.02f), P(0.84f, 1.16f, 1.72f));
		foreach (var side in new[] { -1, 1 })
		{
			Vector3[] pane = [P(side * 0.93f, 1.16f, 1.72f), P(side * 0.90f, 1.98f, 0.98f), P(side * 0.93f, 1.98f, 0.60f), P(side * 0.935f, 1.16f, 0.60f)];
			if (side < 0)
				Array.Reverse(pane);
			it.Face(glass.Darkened(0.12f), pane);
			foreach (var z in new[] { 1.38f, -1.40f })
				it.Drum(P(side * 0.78f, 0.34f, z), P(side * 0.96f, 0.34f, z), 0.34f, 0.34f, Black, 22).Drum(P(side * 0.94f, 0.34f, z), P(side * 0.975f, 0.34f, z), 0.17f, 0.17f, Steel, 16);
			it.Drum(P(side * 0.68f, 0.86f, 2.17f), P(side * 0.68f, 0.86f, 2.20f), 0.10f, 0.10f, new Color("f6eec8"), 14);
			// The back doors stand open: inside, drawers and bottles.
			it.Box(P(side * 1.32f, 1.24f, -2.22f), new Vector3(0.82f, 1.42f, 0.05f), paint.Darkened(0.05f)).Box(P(side * 1.32f, 1.62f, -2.25f), new Vector3(0.52f, 0.42f, 0.02f), glass);
		}
		it.Box(P(0, 1.22f, -2.105f), new Vector3(1.68f, 1.40f, 0.02f), new Color("4a453f"));
		for (var row = 0; row < 3; row++)
			for (var i = 0; i < 4; i++)
			{
				it.Box(P(-0.60f + i * 0.40f, 0.72f + row * 0.24f, -2.13f), new Vector3(0.36f, 0.20f, 0.03f), new Color("d9d3c4")).Box(P(-0.60f + i * 0.40f, 0.72f + row * 0.24f, -2.15f), new Vector3(0.10f, 0.03f, 0.02f), Steel);
				it.Drum(P(-0.62f + i * 0.40f + row * 0.07f, 1.40f, -2.16f), P(-0.62f + i * 0.40f + row * 0.07f, 1.58f + row * 0.03f, -2.16f), 0.038f, 0.034f, row == 0 ? new Color("5b7fa6") : row == 1 ? new Color("a8562f") : White, 10);
			}
		return it.Box(P(0, 0.42f, 2.20f), new Vector3(1.80f, 0.16f, 0.10f), Dark).Stand(Vector3.Zero);
	}

	/// <summary>A lamp on three legs, for television. It shines along +Z.</summary>
	public static Node3D Lamp()
	{
		var it = new Shapes().Drum(new Vector3(0, 0.7f, 0), new Vector3(0, 2.05f, 0), 0.022f, 0.016f, Dark, 10);
		for (var i = 0; i < 3; i++)
			it.Beam(new Vector3(0, 0.95f, 0), new Vector3(Mathf.Sin(i * Mathf.Tau / 3), 0, Mathf.Cos(i * Mathf.Tau / 3)) * 0.52f, 0.024f, Dark);
		it.Box(new Vector3(0, 2.18f, 0), new Vector3(0.46f, 0.34f, 0.20f), Black).Box(new Vector3(0, 2.18f, 0.105f), new Vector3(0.40f, 0.28f, 0.02f), new Color("fff6d2"));
		it.Face(Black, new Vector3(-0.23f, 2.35f, 0.11f), new Vector3(-0.30f, 2.52f, 0.28f), new Vector3(0.30f, 2.52f, 0.28f), new Vector3(0.23f, 2.35f, 0.11f)).Face(Black, new Vector3(0.23f, 2.01f, 0.11f), new Vector3(0.30f, 1.84f, 0.28f), new Vector3(-0.30f, 1.84f, 0.28f), new Vector3(-0.23f, 2.01f, 0.11f));
		return it.Face(Black, new Vector3(-0.23f, 2.01f, 0.11f), new Vector3(-0.42f, 1.96f, 0.26f), new Vector3(-0.42f, 2.40f, 0.26f), new Vector3(-0.23f, 2.35f, 0.11f)).Face(Black, new Vector3(0.23f, 2.35f, 0.11f), new Vector3(0.42f, 2.40f, 0.26f), new Vector3(0.42f, 1.96f, 0.26f), new Vector3(0.23f, 2.01f, 0.11f)).Stand(Vector3.Zero);
	}

	/// <summary>Three legs with a camera on them that measures. It looks along +Z.</summary>
	public static Node3D Measure()
	{
		var it = new Shapes().Box(new Vector3(0, 1.42f, 0.02f), new Vector3(0.20f, 0.17f, 0.30f), new Color("e4d9b8")).Drum(new Vector3(0, 1.42f, 0.17f), new Vector3(0, 1.42f, 0.29f), 0.062f, 0.070f, Black, 16).Box(new Vector3(0, 1.31f, 0), new Vector3(0.12f, 0.05f, 0.12f), Dark);
		for (var i = 0; i < 3; i++)
			it.Beam(new Vector3(0, 1.30f, 0), new Vector3(Mathf.Sin(i * Mathf.Tau / 3 + 0.5f), 0, Mathf.Cos(i * Mathf.Tau / 3 + 0.5f)) * 0.55f, 0.034f, new Color("b5803f"));
		return it.Stand(Vector3.Zero);
	}

	/// <summary>A pole in red and white, to read a length from.</summary>
	public static Node3D Rod()
	{
		var it = new Shapes();
		for (var i = 0; i < 6; i++)
			it.Drum(new Vector3(0, i * 0.33f, 0), new Vector3(0, i * 0.33f + 0.33f, 0), 0.030f, 0.030f, i % 2 == 0 ? Red : White, 10);
		return it.Ball(new Vector3(0, 2.02f, 0), new Vector3(0.055f, 0.055f, 0.055f), Red, 12, 8).Stand(Vector3.Zero);
	}

	/// <summary>To speak into.</summary>
	public static Node3D Microphone() => new Shapes().Drum(new Vector3(0, -0.09f, 0), new Vector3(0, 0.10f, 0), 0.016f, 0.021f, Black, 10).Ball(new Vector3(0, 0.135f, 0), new Vector3(0.040f, 0.044f, 0.040f), Red, 12, 8).Stand(Vector3.Zero);

	/// <summary>An open box of pastries.</summary>
	public static Node3D Pastries()
	{
		var box = new Shapes().Box(new Vector3(0, 0, 0), new Vector3(0.40f, 0.015f, 0.28f), White).Box(new Vector3(0, 0.035f, 0.14f), new Vector3(0.40f, 0.075f, 0.010f), White).Box(new Vector3(0, 0.035f, -0.14f), new Vector3(0.40f, 0.075f, 0.010f), White).Box(new Vector3(0.20f, 0.035f, 0), new Vector3(0.010f, 0.075f, 0.28f), White).Box(new Vector3(-0.20f, 0.035f, 0), new Vector3(0.010f, 0.075f, 0.28f), White);
		box.Box(new Vector3(0, 0.20f, -0.17f), new Vector3(0.40f, 0.27f, 0.010f), new Color("e7a9b0"));
		for (var i = 0; i < 6; i++)
		{
			var at = new Vector3(-0.125f + i % 3 * 0.125f, 0.040f, -0.062f + i / 3 * 0.125f);
			box.Ball(at, new Vector3(0.052f, 0.034f, 0.050f), new Color("c98a45"), 12, 6).Ball(at + Vector3.Up * 0.014f, new Vector3(0.044f, 0.026f, 0.042f), i % 3 == 0 ? new Color("6b3b26") : i % 3 == 1 ? new Color("f0dccb") : new Color("d98a94"), 12, 6);
		}
		return box.Stand(Vector3.Zero);
	}

	/// <summary>A satchel for a small back.</summary>
	public static Node3D Satchel(Color color) => new Shapes().Box(new Vector3(0, 0, 0), new Vector3(0.26f, 0.30f, 0.12f), color).Box(new Vector3(0, -0.05f, -0.07f), new Vector3(0.20f, 0.15f, 0.04f), color.Lightened(0.18f)).Stand(Vector3.Zero);

	/// <summary>A ring that keeps a sailor afloat, against something. It faces +Z.</summary>
	public static Node3D Lifebelt()
	{
		var ring = new Shapes();
		for (var i = 0; i < 24; i++)
		{
			Vector3 On(int k) => new(Mathf.Cos(k * Mathf.Tau / 24) * 0.27f, Mathf.Sin(k * Mathf.Tau / 24) * 0.27f, 0);
			ring.Drum(On(i), On(i + 1), 0.066f, 0.066f, i % 6 < 2 ? Red : White, 10);
		}
		return ring.Stand(Vector3.Zero);
	}

	/// <summary>A blanket over a horse, a name on both its sides. It lies on a horse that stands along +Z.</summary>
	public static Node3D Blanket(Color cloth, Color trim, string name)
	{
		const int around = 14, along = 12;
		const float from = -0.98f, to = 0.52f;
		var it = new Shapes();
		Vector3 On(int i, int k)
		{
			var z = Mathf.Lerp(from, to, k / (float)along);
			var turn = Mathf.Lerp(-1, 1, i / (float)around);
			// Over the ribs and straight down from there, a little fuller over the quarters.
			var full = 0.335f + 0.030f * Mathf.Cos((z + 0.62f) * 3.4f);
			var back = 1.615f - 0.035f * Mathf.Cos((z + 0.12f) * 3.6f);
			var bend = Mathf.Min(1, Mathf.Abs(turn) / 0.58f) * Mathf.Pi / 2;
			var drop = Mathf.Max(0, Mathf.Abs(turn) - 0.58f) / 0.42f;
			return new Vector3(Mathf.Sign(turn) * (full * Mathf.Sin(bend) + 0.012f * Mathf.Sin(z * 21) * drop), back - 0.40f * (1 - Mathf.Cos(bend)) - 0.36f * drop, z);
		}
		for (var k = 0; k < along; k++)
			for (var i = 0; i < around; i++)
			{
				var color = i is 0 or around - 1 || k is 0 or along - 1 ? trim : cloth;
				it.Face(color, On(i, k), On(i, k + 1), On(i + 1, k + 1), On(i + 1, k)).Face(color.Darkened(0.3f), On(i + 1, k), On(i + 1, k + 1), On(i, k + 1), On(i, k));
			}
		var blanket = it.Stand(Vector3.Zero);
		foreach (var side in new[] { -1, 1 })
		{
			var letters = Kit.Sign(name, Skin.TitleHeavy, 0.21f, trim, new Vector3(side * 0.378f, 1.075f, -0.24f));
			letters.Rotation = new Vector3(0, side * Mathf.Pi / 2, 0);
			blanket.AddChild(letters);
		}
		return blanket;
	}

	/// <summary>The jacket of a stable on its hook, flat, toward +Z.</summary>
	public static Node3D Jacket(Silks silks)
	{
		var (main, second, sleeve) = (new Color(silks.Main), new Color(silks.Second), new Color(silks.SleeveMain));
		var it = new Shapes();
		const float half = 0.25f, high = 0.62f;
		for (var row = 0; row < 7; row++)
			for (var i = 0; i < 6; i++)
			{
				var (x0, x1, y0, y1) = (-half + i * half / 3, -half + (i + 1) * half / 3, -high + row * high / 7, -high + (row + 1) * high / 7);
				var other = silks.Pattern switch
				{
					SilksPattern.Hoops => row % 2 == 1, SilksPattern.Stripes => i % 2 == 1, SilksPattern.Yoke => row >= 5, SilksPattern.Sash => Math.Abs(i - row * 5 / 6) <= 1, SilksPattern.Chevron => row - Math.Abs(i * 2 - 5) / 2 is 2 or 3,
					SilksPattern.Star => row is 3 or 4 && i is 2 or 3, SilksPattern.Quarters => row > 3 == i > 2, SilksPattern.Halves => i > 2, _ => false,
				};
				it.Box(new Vector3((x0 + x1) / 2, (y0 + y1) / 2, 0.02f * Mathf.Cos((x0 + x1) * 3)), new Vector3(x1 - x0 + 0.001f, y1 - y0 + 0.001f, 0.05f), other ? second : main);
			}
		foreach (var side in new[] { -1, 1 })
			it.Drum(new Vector3(side * 0.23f, -0.03f, 0), new Vector3(side * 0.37f, -0.50f, 0.01f), 0.075f, 0.050f, sleeve, 10).Drum(new Vector3(side * 0.37f, -0.50f, 0.01f), new Vector3(side * 0.378f, -0.54f, 0.01f), 0.052f, 0.050f, White, 10);
		return it.Drum(new Vector3(0, -0.01f, 0.01f), new Vector3(0, 0.035f, 0.01f), 0.075f, 0.060f, second, 12).Drum(new Vector3(0, 0.02f, -0.06f), new Vector3(0, 0.06f, 0.05f), 0.012f, 0.012f, Brass, 8).Stand(Vector3.Zero);
	}

	/// <summary>A corner of the room where the riders wait between races: boards, a bench, a rail with their colours. Open to +Z.</summary>
	public static Node3D JocksRoom(IReadOnlyList<Silks> silks)
	{
		var (wall, panel, floor) = (new Color("d9c9a2"), new Color("35583f"), new Color("9a7049"));
		var room = new Shapes().Box(new Vector3(0, 1.6f, -0.05f), new Vector3(9.4f, 3.2f, 0.10f), wall).Box(new Vector3(0, 1.02f, 0.02f), new Vector3(9.4f, 0.09f, 0.06f), panel.Darkened(0.2f)).Box(new Vector3(0, 0.10f, 0.02f), new Vector3(9.4f, 0.2f, 0.05f), panel.Darkened(0.2f));
		for (var i = 0; i < 27; i++)
			room.Box(new Vector3(-4.55f + i * 0.35f, 0.56f, 0.015f), new Vector3(0.325f, 0.88f, 0.05f), panel);
		for (var i = 0; i < 16; i++)
			room.Box(new Vector3(0, -0.005f, 0.15f + i * 0.30f), new Vector3(9.4f, 0.02f, 0.285f), floor.Lightened(i % 3 * 0.03f));
		// A rail with hooks, and a window with a race on the other side of it.
		room.Box(new Vector3(-1.0f, 2.36f, 0.04f), new Vector3(6.6f, 0.10f, 0.05f), new Color("7a5531"));
		room.Box(new Vector3(3.45f, 1.88f, 0.02f), new Vector3(1.5f, 1.1f, 0.06f), White).Box(new Vector3(3.45f, 1.88f, 0.045f), new Vector3(1.34f, 0.94f, 0.03f), new Color("a9c6d8")).Box(new Vector3(3.45f, 1.58f, 0.05f), new Vector3(1.34f, 0.34f, 0.03f), new Color("7f9a5a")).Beam(new Vector3(3.45f, 1.42f, 0.08f), new Vector3(3.45f, 2.34f, 0.08f), 0.04f, White).Beam(new Vector3(2.79f, 1.88f, 0.08f), new Vector3(4.11f, 1.88f, 0.08f), 0.04f, White);
		var all = room.Stand(Vector3.Zero);
		for (var i = 0; i < 7; i++)
		{
			var jacket = Jacket(silks[i % silks.Count]);
			jacket.Position = new Vector3(-3.9f + i * 0.96f, 2.24f, 0.14f);
			all.AddChild(jacket);
		}
		return all;
	}

	/// <summary>A long table of bare boards with bowls of soup and the pot. It stands along X, 2.6 m long.</summary>
	public static Node3D Soup()
	{
		const float high = 0.75f;
		var table = new Shapes();
		for (var i = 0; i < 4; i++)
			table.Box(new Vector3(0, high - 0.02f, -0.36f + i * 0.24f), new Vector3(2.6f, 0.045f, 0.23f), Wood.Lightened(i % 2 * 0.05f));
		foreach (var x in new[] { -1.12f, 1.12f })
			foreach (var z in new[] { -0.34f, 0.34f })
				table.Beam(new Vector3(x, 0, z), new Vector3(x, high - 0.04f, z), 0.08f, Wood.Darkened(0.15f));
		foreach (var (x, z) in new[] { (-0.85f, -0.24f), (-0.10f, -0.26f), (0.72f, -0.22f), (-0.55f, 0.26f), (0.95f, 0.24f) })
			table.Drum(new Vector3(x, high, z), new Vector3(x, high + 0.075f, z), 0.065f, 0.115f, White, 18).Drum(new Vector3(x, high + 0.066f, z), new Vector3(x, high + 0.072f, z), 0.102f, 0.105f, new Color("c8642d"), 18).Beam(new Vector3(x + 0.04f, high + 0.07f, z), new Vector3(x + 0.17f, high + 0.13f, z + 0.03f), 0.012f, Steel);
		var pot = new Vector3(0.32f, high, 0.10f);
		table.Drum(pot, pot + Vector3.Up * 0.24f, 0.175f, 0.185f, new Color("4a6a86"), 22).Drum(pot + Vector3.Up * 0.225f, pot + Vector3.Up * 0.243f, 0.168f, 0.168f, new Color("c8642d"), 22).Drum(pot + new Vector3(0.05f, 0.16f, 0), pot + new Vector3(0.16f, 0.46f, 0.04f), 0.012f, 0.012f, Steel, 8);
		foreach (var side in new[] { -1, 1 })
			table.Beam(pot + new Vector3(side * 0.185f, 0.18f, -0.05f), pot + new Vector3(side * 0.185f, 0.18f, 0.05f), 0.026f, Dark);
		// Bread, half of it gone.
		table.Box(new Vector3(-0.22f, high + 0.012f, 0.18f), new Vector3(0.42f, 0.024f, 0.20f), new Color("b98a55")).Ball(new Vector3(-0.27f, high + 0.065f, 0.18f), new Vector3(0.13f, 0.062f, 0.070f), new Color("a9682f"), 14, 7);
		return table.Stand(Vector3.Zero);
	}
}
