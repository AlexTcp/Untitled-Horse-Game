using Godot;

namespace HorseGame.Dev;

/// <summary>
/// The track side of the environment kit: a home stretch with its rails and poles, a starting gate of ten, a stand of
/// five modules and everything around them. Horses would run towards -x, right to left as seen from the infield.
/// </summary>
public partial class EnvTrackPreview : EnvPreview
{
	private const float Outer = 11, Inner = 33;          // the lines of the two rails

	protected override Vector2 Sun => new(-48, 27);

	protected override void Build()
	{
		Views["stand"] = (new Vector3(-27, 4.0f, 48), new Vector3(3.5f, 5.0f, 5), 38);
		Views["gate"] = (new Vector3(1.2f, 2.0f, 30.5f), new Vector3(9.6f, 1.75f, 20.4f), 40);
		Views["gate_back"] = (new Vector3(20.5f, 2.6f, 30.0f), new Vector3(11.5f, 1.6f, 21.0f), 40);
		Views["doors"] = (new Vector3(4.6f, 1.75f, 27.6f), new Vector3(10.4f, 1.45f, 24.2f), 40);
		Views["tails"] = (new Vector3(17.2f, 1.9f, 27.2f), new Vector3(11.5f, 1.3f, 24.2f), 40);
		Views["infield"] = (new Vector3(12, 7.5f, 5), new Vector3(-4, 1.5f, 38), 46);
		Views["rail"] = (new Vector3(-1.5f, 1.75f, 29.5f), new Vector3(-30, 1.2f, 33), 42);
		Views["bays"] = (new Vector3(-9, 2.2f, 17), new Vector3(3, 5.6f, -2), 46);
		Views["circle"] = (new Vector3(-37, 3.0f, 18.5f), new Vector3(-41.5f, 1.2f, 3), 42);
		Views["wide"] = (new Vector3(-60, 14, 78), new Vector3(0, 3, 6), 40);

		Ground(-320, 320, -220, 0, -0.02f, Turf, TurfDark, 9);
		Ground(-320, 320, 0, 5.5f, 0, Stone, StoneDark, 3);
		Ground(-320, 320, 5.5f, Outer - 0.4f, 0, Turf, TurfDark, 3);
		Ground(-320, 320, Outer - 0.4f, Inner + 0.4f, 0, Dirt, DirtDark, 0.16f, harrowed: true);
		Ground(-320, 320, Inner + 0.4f, 320, 0, Turf, TurfDark, 7);

		for (int i = 0; i < 5; i++)
		{
			Node3D module = Place(i is 0 or 4 ? "grandstand_end" : "grandstand_mid", (i - 2) * 12, 0, 0, mirror: i == 0);
			if (i is 0 or 4)
				Wind(module, "Pennant", -14, i == 0);
		}
		for (int metre = -110; metre < 110; metre++)
		{
			Place("rail_bar", metre + 0.5f, 0, Outer);
			Place("rail_bar", metre + 0.5f, 0, Inner, 180);
			if (metre % 3 != 0)
				continue;
			Place("rail_post", metre, 0, Outer);
			Place("rail_post", metre, 0, Inner, 180);
		}
		foreach (float x in new[] { -64f, -44, -24, -4, 16, 36 })
			Place("pole", x, 0, Inner + 1.1f);
		Place("finish_post", -15, 0, Outer - 1.3f);
		Gate(10, new Vector3(10, 0, 21.3f), -90);
		Place("tote", -9, 0, 52, 180);
		Place("winners_circle", -41.5f, 0, 2.6f);
		foreach (float x in new[] { -24f, -16, -8, 8, 16, 24 })
			Place("flowerbed", x, 0, 1.3f);
		for (int i = 0; i < 24; i++)
		{
			Place("hedge", -23 + i * 2, 0, 8.6f);
			Place("hedge", -31 + i * 2, 0, 60);
		}

		string[] broad = { "tree_a", "tree_b", "tree_c", "tree_b" };
		Trees(26, new Rect2(-95, -46, 190, 24), broad);
		Trees(8, new Rect2(-90, -16, 34, 18), broad);
		Trees(8, new Rect2(42, -16, 60, 18), broad);
		Trees(34, new Rect2(-150, 112, 300, 40), broad);
		for (int i = 0; i < 9; i++)
			Place("tree_d", 36 + i * 5.2f, 0, -19 + Rng.RandfRange(-0.4f, 0.4f), Rng.RandfRange(0, 360), scale: Rng.RandfRange(0.88f, 1.08f));
	}

	/// <summary>A gate of <paramref name="stalls"/> stalls with its two ends, the horses breaking towards the piece's +z.</summary>
	private void Gate(int stalls, Vector3 at, float turn)
	{
		var basis = new Basis(Vector3.Up, Mathf.DegToRad(turn));
		for (int i = 0; i < stalls; i++)
		{
			Vector3 p = at + basis * new Vector3((i - (stalls - 1) / 2f) * 1.05f, 0, 0);
			Node3D stall = Place("gate_stall", p.X, p.Y, p.Z, turn);
			if (i is < 7 or > 8)
				continue;
			// Two stalls stand open, front and back, to check the hinges.
			((Node3D)stall.FindChild("DoorL")).RotationDegrees = new Vector3(0, 55, 0);
			((Node3D)stall.FindChild("DoorR")).RotationDegrees = new Vector3(0, -55, 0);
			((Node3D)stall.FindChild("TailL")).RotationDegrees = new Vector3(0, -54, 0);
			((Node3D)stall.FindChild("TailR")).RotationDegrees = new Vector3(0, 54, 0);
		}
		foreach (int side in new[] { 1, -1 })
		{
			Vector3 p = at + basis * new Vector3(side * stalls * 0.525f, 0, 0);
			Place("gate_end", p.X, p.Y, p.Z, turn, mirror: side < 0);
		}
	}
}
