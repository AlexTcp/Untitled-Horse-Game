using Godot;
using HorseGame.Race.Scenery;

namespace HorseGame.Mornings;

/// <summary>What lies on the bench of the tack room beside whoever works there. Its foot is at the origin, and it is seen from +Z.</summary>
public static partial class Stuff
{
	/// <summary>A watch with a button on top, its face toward +Z. Its middle is the origin.</summary>
	public static Node3D Stopwatch()
	{
		var it = new Shapes().Drum(new Vector3(0, 0, -0.008f), new Vector3(0, 0, 0.006f), 0.034f, 0.032f, Steel, 20).Drum(new Vector3(0, 0, 0.006f), new Vector3(0, 0, 0.0075f), 0.028f, 0.028f, White, 20).Drum(new Vector3(0, 0.033f, 0), new Vector3(0, 0.050f, 0), 0.006f, 0.008f, Steel, 8);
		it.Beam(new Vector3(0, 0, 0.0085f), new Vector3(0.012f, 0.018f, 0.0085f), 0.003f, Black).Beam(new Vector3(0, 0, 0.0085f), new Vector3(-0.007f, 0.004f, 0.0085f), 0.003f, Red);
		// The cord round the neck.
		return it.Beam(new Vector3(0, 0.050f, 0), new Vector3(0.030f, 0.110f, -0.03f), 0.005f, Red).Stand(Vector3.Zero);
	}

	/// <summary>What a farrier has on the bench: a small anvil, a hammer against it, and new shoes.</summary>
	public static Node3D Smithy()
	{
		var iron = new Color("565a5e");
		var it = new Shapes().Box(new Vector3(0, 0.020f, 0), new Vector3(0.20f, 0.04f, 0.13f), iron).Box(new Vector3(0, 0.070f, 0), new Vector3(0.11f, 0.07f, 0.08f), iron).Box(new Vector3(-0.015f, 0.130f, 0), new Vector3(0.27f, 0.060f, 0.09f), iron.Lightened(0.10f)).Drum(new Vector3(0.118f, 0.134f, 0), new Vector3(0.270f, 0.147f, 0), 0.032f, 0.005f, iron.Lightened(0.10f), 12);
		it.Beam(new Vector3(-0.200f, 0.012f, 0.135f), new Vector3(0.075f, 0.030f, 0.115f), 0.017f, new Color("b98a5a")).Beam(new Vector3(0.080f, 0.030f, 0.070f), new Vector3(0.074f, 0.030f, 0.165f), 0.032f, iron);
		// Shoes hang on the horn and lean against the foot.
		for (var shoe = 0; shoe < 3; shoe++)
			for (var i = 0; i < 10; i++)
			{
				var (lean, away) = (0.30f + shoe * 0.05f, new Vector3(-0.210f + shoe * 0.040f, 0.064f, 0.050f + shoe * 0.026f));
				Vector3 On(int k)
				{
					var turn = -0.95f + k * 0.50f - Mathf.Pi / 2 + 0.24f;
					return away + new Vector3(0.050f * Mathf.Cos(turn + 1.4f), 0.060f * Mathf.Sin(turn + 1.4f), -0.060f * Mathf.Sin(turn + 1.4f) * lean);
				}
				it.Beam(On(i), On(i + 1), 0.013f, shoe == 1 ? new Color("8f6a4a") : Steel);
			}
		return it.Stand(Vector3.Zero);
	}

	/// <summary>A rider's helmet with its cover, seen half from the front.</summary>
	public static Node3D Helmet(Color cover, Color button)
	{
		var it = new Shapes().Ball(new Vector3(0, 0.055f, 0), new Vector3(0.108f, 0.112f, 0.130f), cover, 20, 12, -0.22f, 1).Ball(new Vector3(0, 0.168f, 0), new Vector3(0.012f, 0.010f, 0.012f), button, 8, 6);
		it.Drum(new Vector3(0, 0.012f, 0), new Vector3(0, 0.034f, 0), 0.112f, 0.112f, Black, 20).Box(new Vector3(0, 0.030f, 0.140f), new Vector3(0.150f, 0.010f, 0.070f), cover.Darkened(0.25f));
		return it.Stand(Vector3.Zero);
	}

	/// <summary>A sack of oats with its top rolled down, and a scoop in it.</summary>
	public static Node3D Oats()
	{
		var (sack, oats) = (new Color("c2a474"), new Color("d8b878"));
		var it = new Shapes().Loft(sack, 16, Vector3.Zero, (0, 0.100f, 0.075f), (0.05f, 0.128f, 0.098f), (0.16f, 0.122f, 0.094f), (0.215f, 0.112f, 0.086f)).Drum(new Vector3(0, 0.200f, 0), new Vector3(0, 0.235f, 0), 0.118f, 0.112f, sack.Lightened(0.12f), 16).Ball(new Vector3(0, 0.222f, 0), new Vector3(0.100f, 0.030f, 0.080f), oats, 16, 6);
		it.Drum(new Vector3(0.030f, 0.245f, 0.010f), new Vector3(0.095f, 0.300f, 0.020f), 0.036f, 0.040f, Steel, 12).Beam(new Vector3(0.090f, 0.300f, 0.020f), new Vector3(0.160f, 0.352f, 0.026f), 0.016f, Wood);
		return it.Box(new Vector3(0, 0.110f, 0.098f), new Vector3(0.110f, 0.090f, 0.004f), Paper).Box(new Vector3(0, 0.125f, 0.101f), new Vector3(0.075f, 0.014f, 0.003f), Red).Box(new Vector3(0, 0.098f, 0.101f), new Vector3(0.080f, 0.006f, 0.003f), Ink).Stand(Vector3.Zero);
	}

	/// <summary>A pile of papers with a book on it, spectacles on top.</summary>
	public static Node3D Papers()
	{
		var it = new Shapes().Box(new Vector3(0, 0.014f, 0), new Vector3(0.29f, 0.028f, 0.22f), Paper).Box(new Vector3(0.010f, 0.034f, 0.006f), new Vector3(0.27f, 0.012f, 0.20f), new Color("dfd2b4")).Box(new Vector3(-0.006f, 0.060f, 0), new Vector3(0.25f, 0.040f, 0.18f), new Color("6e1f2b")).Box(new Vector3(-0.002f, 0.060f, 0.004f), new Vector3(0.25f, 0.030f, 0.18f), White);
		foreach (var side in new[] { -1, 1 })
			for (var i = 0; i < 10; i++)
			{
				Vector3 On(int k) => new(side * 0.028f + 0.020f * Mathf.Cos(k * Mathf.Tau / 10), 0.098f + 0.016f * Mathf.Sin(k * Mathf.Tau / 10), 0.060f);
				it.Beam(On(i), On(i + 1), 0.0045f, Black);
			}
		return it.Beam(new Vector3(-0.008f, 0.100f, 0.060f), new Vector3(0.008f, 0.100f, 0.060f), 0.004f, Black).Beam(new Vector3(0.048f, 0.100f, 0.060f), new Vector3(0.052f, 0.084f, -0.040f), 0.0045f, Black).Beam(new Vector3(-0.048f, 0.100f, 0.060f), new Vector3(-0.052f, 0.084f, -0.040f), 0.0045f, Black).Stand(Vector3.Zero);
	}

	/// <summary>A rope in a coil, with a snap at its end.</summary>
	public static Node3D Rope(Color color)
	{
		var it = new Shapes();
		for (var lap = 0; lap < 4; lap++)
			for (var i = 0; i < 16; i++)
			{
				Vector3 On(int k) => new((0.105f - lap % 2 * 0.018f) * Mathf.Cos(k * Mathf.Tau / 16), 0.012f + lap * 0.019f, (0.080f - lap % 2 * 0.014f) * Mathf.Sin(k * Mathf.Tau / 16));
				it.Drum(On(i), On(i + 1), 0.0115f, 0.0095f, lap % 2 == 0 ? color : color.Lightened(0.10f), 8);
			}
		return it.Drum(new Vector3(0.095f, 0.070f, 0.02f), new Vector3(0.175f, 0.012f, 0.085f), 0.0105f, 0.0105f, color, 8).Beam(new Vector3(0.175f, 0.010f, 0.085f), new Vector3(0.225f, 0.008f, 0.110f), 0.016f, Brass).Stand(Vector3.Zero);
	}

	/// <summary>Bottles, a roll of bandage and a jar: what a vet leaves on the bench.</summary>
	public static Node3D Bottles() => new Shapes().Drum(Vector3.Zero, new Vector3(0, 0.150f, 0), 0.036f, 0.036f, new Color("7a4a24"), 14).Drum(new Vector3(0, 0.150f, 0), new Vector3(0, 0.190f, 0), 0.034f, 0.014f, new Color("7a4a24"), 14).Drum(new Vector3(0, 0.190f, 0), new Vector3(0, 0.215f, 0), 0.016f, 0.016f, White, 12).Drum(new Vector3(0, 0.045f, 0), new Vector3(0, 0.115f, 0), 0.0368f, 0.0368f, Paper, 14)
		.Drum(new Vector3(0.092f, 0, 0.022f), new Vector3(0.092f, 0.100f, 0.022f), 0.034f, 0.034f, new Color("4f7f8f"), 14).Drum(new Vector3(0.092f, 0.100f, 0.022f), new Vector3(0.092f, 0.124f, 0.022f), 0.030f, 0.030f, Steel, 14).Drum(new Vector3(0.092f, 0.025f, 0.022f), new Vector3(0.092f, 0.080f, 0.022f), 0.0348f, 0.0348f, Paper, 14)
		.Drum(new Vector3(-0.085f, 0.036f, 0.030f), new Vector3(-0.085f, 0.036f, 0.110f), 0.036f, 0.036f, White, 16).Drum(new Vector3(-0.085f, 0.036f, 0.1101f), new Vector3(-0.085f, 0.036f, 0.1105f), 0.012f, 0.012f, new Color("b9ad98"), 12).Stand(Vector3.Zero);
}
