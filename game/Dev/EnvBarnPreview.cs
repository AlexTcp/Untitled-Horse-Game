using Godot;

namespace HorseGame.Dev;

/// <summary>The stable side of the environment kit: a shedrow of five stalls in low morning sun, with its dressing.</summary>
public partial class EnvBarnPreview : EnvPreview
{
	private const float Step = 3.6f;

	protected override Vector2 Sun => new(-34, 15);

	protected override void Build()
	{
		Views["row"] = (new Vector3(-7.6f, 1.8f, 11.8f), new Vector3(0.6f, 2.0f, 0), 40);
		Views["stall"] = (new Vector3(1.5f, 1.65f, 4.3f), new Vector3(0.45f, 1.6f, 0), 48);
		Views["aisle"] = (new Vector3(-8.2f, 1.65f, 1.9f), new Vector3(2, 1.5f, 1.2f), 50);
		Views["end"] = (new Vector3(17.5f, 3.2f, 12), new Vector3(5.5f, 2.6f, -1.5f), 42);
		Views["props"] = (new Vector3(-1.2f, 1.5f, 8.6f), new Vector3(-0.6f, 0.6f, 4.6f), 48);

		Ground(-200, 200, -200, -8.5f, -0.02f, Turf, TurfDark, 6);
		Ground(-200, 200, -8.5f, 15, -0.02f, Dirt, DirtDark, 0.13f, harrowed: true);
		Ground(-200, 200, 15, 200, -0.02f, Turf, TurfDark, 6);

		for (int i = 0; i < 5; i++)
		{
			float x = (i - 2) * Step;
			Node3D stall = Place("barn_stall", x, 0, 0);
			if (i == 0)
				((Node3D)stall.FindChild("DoorTop")).RotationDegrees = new Vector3(0, 171, 0);     // an empty stall, shut
			if (i == 3)
				((Node3D)stall.FindChild("DoorLow")).RotationDegrees = new Vector3(0, -105, 0);    // and one that stands open
			Place("bucket", x + 1.62f, 0.02f, 0.34f, 40 * i);
			if (i % 2 == 0)
				Place("lantern", x + 0.642f, 1.903f, 3.0f, 90);      // on the hook under the beam
		}
		Wind(Place("barn_end", 2.5f * Step, 0, 0), "Vane", 24, false);
		Wind(Place("barn_end", -2.5f * Step, 0, 0, mirror: true), "Vane", 24, true);

		Place("hay_bale", 6.3f, 0, 3.75f, 4);
		Place("hay_bale", 6.35f, 0, 4.24f, -2);
		Place("hay_bale", 6.3f, 0.37f, 4.0f, 86);
		Place("saddle_rack", -1.9f, 0, 4.7f, 158);
		Place("wheelbarrow", 1.35f, 0, 5.1f, -150);
		Place("flowerbed", 9.95f, 0, -1.8f, 90);
		Place("flowerbed", 9.95f, 0, -5.4f, 90);

		string[] broad = { "tree_a", "tree_b", "tree_c", "tree_b" };
		Trees(20, new Rect2(-55, -46, 110, 26), broad);
		Place("tree_a", -17, 0, -5, 200);
		Place("tree_c", 21, 0, -8, 80);
		for (int i = 0; i < 40; i++)
		{
			Place("rail_bar", 14.5f + i, 0, 15.5f);
			if (i % 3 == 0)
				Place("rail_post", 14 + i, 0, 15.5f);
		}
	}
}
