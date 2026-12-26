using System.Collections.Generic;
using Godot;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Mornings;

/// <summary>
/// What people have in their hands on a morning, and what stands about where they work, put together from simple forms.
/// Whatever is read lies with its face up and its top edge toward +Z.
/// </summary>
public static partial class Stuff
{
	private static readonly Color Steel = new("b4b9b7"), Paper = new("f4eddc"), Ink = new("4b4338"), Red = new("b3262c"), Black = new("232428"), Wood = new("936c48"), Dark = new("5f4531"), Brass = new("c79a4b"), White = new("f1ecdf");

	public static Node3D Phone() => new Shapes().Box(Vector3.Zero, new Vector3(0.013f, 0.152f, 0.076f), Black).Box(new Vector3(0.0075f, 0, 0), new Vector3(0.002f, 0.140f, 0.066f), new Color("4d5a6c")).Stand(Vector3.Zero);

	/// <summary>A sheet under a steel clip on a board.</summary>
	public static Node3D Clipboard()
	{
		var board = new Shapes().Box(Vector3.Zero, new Vector3(0.235f, 0.007f, 0.325f), Dark).Box(new Vector3(0, 0.005f, -0.008f), new Vector3(0.212f, 0.003f, 0.285f), Paper).Box(new Vector3(0, 0.010f, 0.146f), new Vector3(0.090f, 0.012f, 0.030f), Steel);
		Lines(board, new Vector2(0, -0.012f), new Vector2(0.18f, 0.235f), 13, 3);
		return board.Stand(Vector3.Zero);
	}

	/// <summary>The book of races, open at a page on which a date has been ringed in red.</summary>
	public static Node3D Book()
	{
		var book = new Shapes();
		foreach (var side in new[] { -1, 1 })
		{
			book.Box(new Vector3(side * 0.090f, 0, 0), new Vector3(0.178f, 0.008f, 0.262f), new Color("e6dcc6")).Box(new Vector3(side * 0.089f, 0.005f, 0), new Vector3(0.172f, 0.003f, 0.254f), Paper);
			book.Box(new Vector3(side * 0.089f, 0.0075f, 0.108f), new Vector3(0.120f, 0.0012f, 0.010f), new Color("7a2433"));
			Lines(book, new Vector2(side * 0.089f, -0.012f), new Vector2(0.142f, 0.200f), 14, side + 5);
		}
		for (var i = 0; i < 22; i++)
		{
			var turn = i * Mathf.Tau / 22;
			var next = turn + Mathf.Tau / 21;
			book.Beam(new Vector3(0.082f + 0.066f * Mathf.Cos(turn), 0.0085f, 0.030f + 0.030f * Mathf.Sin(turn)), new Vector3(0.082f + 0.066f * Mathf.Cos(next), 0.0085f, 0.030f + 0.030f * Mathf.Sin(next)), 0.0042f, Red);
		}
		return book.Stand(Vector3.Zero);
	}

	/// <summary>Three generations on one page.</summary>
	public static Node3D Pedigree()
	{
		var sheet = new Shapes().Box(Vector3.Zero, new Vector3(0.66f, 0.004f, 0.46f), Paper).Box(new Vector3(0, 0.003f, 0.200f), new Vector3(0.30f, 0.0015f, 0.016f), new Color("7a2433"));
		const float up = 0.0035f;
		// Read from the left: the horse, its parents, theirs, and theirs again. +X is on the left of whoever reads.
		for (var generation = 0; generation < 4; generation++)
		{
			var count = 1 << generation;
			var x = 0.262f - generation * 0.158f;
			for (var i = 0; i < count; i++)
			{
				var z = 0.340f * (0.5f - (i + 0.5f) / count) - 0.018f;
				sheet.Box(new Vector3(x, up, z), new Vector3(0.106f - generation * 0.010f, 0.0012f, generation == 0 ? 0.013f : 0.0075f), i % 2 == 0 ? Ink : new Color("7a2433"));
				if (generation == 3)
					continue;
				var half = 0.340f / count / 4;
				sheet.Beam(new Vector3(x - 0.066f, up, z - half), new Vector3(x - 0.066f, up, z + half), 0.0022f, Ink);
				foreach (var end in new[] { -half, half })
					sheet.Beam(new Vector3(x - 0.066f, up, z + end), new Vector3(x - 0.094f, up, z + end), 0.0022f, Ink);
			}
		}
		return sheet.Stand(Vector3.Zero);
	}

	/// <summary>Printing, too small to read: lines of words.</summary>
	private static void Lines(Shapes on, Vector2 middle, Vector2 size, int lines, int seed)
	{
		for (var line = 0; line < lines; line++)
		{
			var x = size.X / 2;
			var z = middle.Y + size.Y * (0.5f - line / (lines - 1f));
			for (var word = 0; x > -size.X / 2 + 0.012f; word++)
			{
				var wide = Mathf.Min(0.014f + 0.007f * ((line * 7 + word * 5 + seed) % 5), x + size.X / 2);
				if (line % 5 != 4)
					on.Box(new Vector3(middle.X + x - wide / 2, 0.0075f, z), new Vector3(wide, 0.0010f, size.Y / lines * 0.36f), Ink.Lightened(0.18f));
				x -= wide + 0.006f;
			}
		}
	}

	/// <summary>Who gets what, written up for everybody: a white board on a stand.</summary>
	public static Node3D Recipes(List<string> names)
	{
		const float wide = 1.42f, tall = 1.02f, foot = 0.78f, lean = 0.16f;
		var stand = new Shapes();
		foreach (var side in new[] { -1, 1 })
			stand.Beam(new Vector3(side * 0.56f, 0, 0.22f), new Vector3(side * 0.44f, 1.92f, -0.12f), 0.045f, Wood).Beam(new Vector3(side * 0.44f, 0, -0.56f), new Vector3(side * 0.42f, 1.75f, -0.10f), 0.038f, Dark);
		stand.Beam(new Vector3(-0.60f, foot - 0.03f, 0.13f), new Vector3(0.60f, foot - 0.03f, 0.13f), 0.05f, Wood);
		var all = stand.Stand(Vector3.Zero);
		var board = new Shapes().Box(Vector3.Zero, new Vector3(wide, tall, 0.022f), Steel).Box(new Vector3(0, 0, 0.012f), new Vector3(wide - 0.05f, tall - 0.05f, 0.008f), new Color("fbfaf5"));
		Color[] pens = [new("1f3f7a"), new("b3262c"), new("1f6b44"), new("2a2a2e")];
		const float row = 0.088f;
		board.Box(new Vector3(0, 0.335f, 0.0168f), new Vector3(wide - 0.14f, 0.007f, 0.001f), pens[3]).Box(new Vector3(-0.12f, -0.055f, 0.0168f), new Vector3(0.006f, 0.80f, 0.001f), pens[3]);
		var signs = new List<Label3D> { Kit.Sign("FEED", Skin.DataBold, 0.105f, pens[1], new Vector3(-0.40f, 0.408f, 0.018f)) };
		for (var i = 0; i < 9; i++)
		{
			var y = 0.270f - i * row;
			signs.Add(Kit.Sign(names[i % names.Count], Skin.TitleItalic, 0.066f, pens[i % 2 * 3], new Vector3(-0.40f, y, 0.018f)));
			// So many scoops of this, so many of that.
			var x = -0.04f;
			for (var kind = 0; kind < 3; kind++)
			{
				for (var scoop = 0; scoop < 1 + (i * 5 + kind * 3) % 4; scoop++, x += 0.032f)
					board.Beam(new Vector3(x, y - 0.022f, 0.0168f), new Vector3(x + 0.006f, y + 0.024f, 0.0168f), 0.0075f, pens[kind]);
				x += 0.052f;
			}
		}
		var hung = board.Stand(new Vector3(0, foot + tall / 2, 0.11f - lean * (tall / 2)));
		hung.Rotation = new Vector3(-lean, 0, 0);
		foreach (var sign in signs)
			hung.AddChild(sign);
		all.AddChild(hung);
		return all;
	}

	/// <summary>A pencil, its point down.</summary>
	public static Node3D Pencil() => new Shapes().Drum(new Vector3(0, -0.055f, 0), new Vector3(0, 0.095f, 0), 0.0055f, 0.0055f, new Color("d9a33a"), 6).Drum(new Vector3(0, -0.075f, 0), new Vector3(0, -0.055f, 0), 0.001f, 0.0055f, new Color("e8cfa0"), 6).Drum(new Vector3(0, 0.095f, 0), new Vector3(0, 0.110f, 0), 0.0058f, 0.0058f, Red, 6).Stand(Vector3.Zero);

	/// <summary>An anvil on a block, with shoes and a hammer.</summary>
	public static Node3D Anvil()
	{
		var iron = new Color("4a4d50");
		var anvil = new Shapes().Drum(Vector3.Zero, new Vector3(0, 0.44f, 0), 0.215f, 0.200f, Wood, 14).Drum(new Vector3(0, 0.40f, 0), new Vector3(0, 0.425f, 0), 0.212f, 0.212f, iron, 14).Box(new Vector3(0, 0.475f, 0), new Vector3(0.27f, 0.07f, 0.17f), iron).Box(new Vector3(0, 0.545f, 0), new Vector3(0.16f, 0.09f, 0.10f), iron)
			.Box(new Vector3(-0.02f, 0.625f, 0), new Vector3(0.38f, 0.085f, 0.115f), iron.Lightened(0.08f)).Drum(new Vector3(0.17f, 0.630f, 0), new Vector3(0.40f, 0.648f, 0), 0.046f, 0.006f, iron.Lightened(0.08f), 12);
		// A hammer on it, new shoes against the block.
		anvil.Beam(new Vector3(-0.17f, 0.685f, -0.04f), new Vector3(0.10f, 0.685f, 0.05f), 0.020f, new Color("b98a5a")).Beam(new Vector3(0.075f, 0.695f, 0.085f), new Vector3(0.120f, 0.695f, -0.010f), 0.036f, iron);
		for (var shoe = 0; shoe < 3; shoe++)
			for (var i = 0; i < 9; i++)
			{
				Vector3 On(int k) => new(0.30f + shoe * 0.13f + 0.058f * Mathf.Cos(0.7f + k * 0.62f + 1.57f), 0.012f + shoe % 2 * 0.004f, 0.10f + shoe * 0.05f + 0.066f * Mathf.Sin(0.7f + k * 0.62f + 1.57f));
				anvil.Beam(On(i), On(i + 1), 0.019f, Steel);
			}
		return anvil.Stand(Vector3.Zero);
	}

	/// <summary>The vet's machine in its open case, a picture on its screen.</summary>
	public static Node3D Scanner()
	{
		var (shell, edge) = (new Color("dcd8cc"), new Color("6d7478"));
		var lean = new Basis(Vector3.Right, -0.30f);
		var box = new Shapes().Box(new Vector3(0, 0.11f, 0), new Vector3(0.52f, 0.20f, 0.40f), edge).Box(new Vector3(0, 0.215f, 0), new Vector3(0.50f, 0.012f, 0.38f), shell);
		for (var i = 0; i < 10; i++)
			box.Box(new Vector3(-0.18f + i % 5 * 0.055f, 0.224f, 0.02f + i / 5 * 0.055f), new Vector3(0.038f, 0.008f, 0.036f), i == 7 ? Red : edge.Lightened(0.25f));
		var lid = new Shapes().Box(new Vector3(0, 0.19f, 0), new Vector3(0.52f, 0.38f, 0.045f), edge).Box(new Vector3(0, 0.19f, 0.024f), new Vector3(0.44f, 0.31f, 0.004f), new Color("0c1016"));
		// Tendon, bone and the shadow behind it, white on black.
		var ray = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true };
		var picture = new Shapes();
		for (var i = 0; i < 26; i++)
		{
			var turn = (i - 12.5f) * 0.045f;
			for (var k = 0; k < 11; k++)
			{
				var (near, far) = (0.05f + k * 0.0215f, 0.05f + (k + 1) * 0.0215f);
				var white = Mathf.Clamp(0.10f + 0.75f * Mathf.Exp(-Mathf.Pow((k - 3.2f - 0.6f * Mathf.Sin(i * 0.3f)) / 0.9f, 2)) + 0.95f * Mathf.Exp(-Mathf.Pow((k - 7 - 0.8f * Mathf.Cos(i * 0.22f)) / 0.6f, 2)) + 0.10f * Mathf.Sin(i * 1.9f + k * 2.7f), 0.03f, 1);
				Vector3 On(float r, float a) => new(r * Mathf.Sin(a), 0.36f - r, 0.0275f);
				picture.Face(new Color(white * 0.93f, white, white), On(near, turn), On(near, turn + 0.046f), On(far, turn + 0.046f), On(far, turn));
			}
		}
		var machine = box.Stand(Vector3.Zero);
		var cover = lid.Stand(new Vector3(0, 0.215f, -0.19f));
		cover.Basis = lean;
		cover.AddChild(picture.Stand(Vector3.Zero, ray));
		machine.AddChild(cover);
		return machine;
	}

	/// <summary>A steel bottle with its cup beside it.</summary>
	public static Node3D Thermos() => new Shapes().Drum(Vector3.Zero, new Vector3(0, 0.245f, 0), 0.046f, 0.046f, new Color("2f5a45"), 16).Drum(new Vector3(0, 0.245f, 0), new Vector3(0, 0.270f, 0), 0.046f, 0.034f, Steel, 16).Drum(new Vector3(0, 0.270f, 0), new Vector3(0, 0.330f, 0), 0.037f, 0.035f, Steel, 16)
		.Beam(new Vector3(0.052f, 0.06f, 0), new Vector3(0.078f, 0.10f, 0), 0.014f, Black).Beam(new Vector3(0.078f, 0.10f, 0), new Vector3(0.078f, 0.19f, 0), 0.014f, Black).Beam(new Vector3(0.078f, 0.19f, 0), new Vector3(0.050f, 0.23f, 0), 0.014f, Black).Stand(Vector3.Zero);

	/// <summary>Coffee. The mug's handle is on the left.</summary>
	public static Node3D Mug(Color color) => new Shapes().Drum(Vector3.Zero, new Vector3(0, 0.098f, 0), 0.040f, 0.043f, color, 16).Drum(new Vector3(0, 0.0985f, 0), new Vector3(0, 0.0990f, 0), 0.036f, 0.036f, new Color("3a2417"), 16)
		.Beam(new Vector3(0.042f, 0.078f, 0), new Vector3(0.068f, 0.070f, 0), 0.011f, color).Beam(new Vector3(0.068f, 0.072f, 0), new Vector3(0.066f, 0.034f, 0), 0.011f, color).Beam(new Vector3(0.067f, 0.034f, 0), new Vector3(0.040f, 0.024f, 0), 0.011f, color).Stand(Vector3.Zero);

	/// <summary>A little wireless with its aerial up.</summary>
	public static Node3D Radio(Color color) => new Shapes().Box(new Vector3(0, 0.095f, 0), new Vector3(0.31f, 0.19f, 0.10f), color).Box(new Vector3(0, 0.095f, 0.046f), new Vector3(0.285f, 0.165f, 0.012f), White).Drum(new Vector3(-0.065f, 0.095f, 0.050f), new Vector3(-0.065f, 0.095f, 0.057f), 0.064f, 0.060f, new Color("6b5c48"), 20)
		.Box(new Vector3(0.075f, 0.135f, 0.053f), new Vector3(0.105f, 0.036f, 0.004f), new Color("e9b95c")).Box(new Vector3(0.062f, 0.135f, 0.056f), new Vector3(0.004f, 0.034f, 0.003f), Red).Drum(new Vector3(0.050f, 0.062f, 0.050f), new Vector3(0.050f, 0.062f, 0.068f), 0.019f, 0.017f, Brass)
		.Drum(new Vector3(0.105f, 0.062f, 0.050f), new Vector3(0.105f, 0.062f, 0.068f), 0.019f, 0.017f, Brass).Beam(new Vector3(-0.09f, 0.19f, 0), new Vector3(-0.09f, 0.235f, 0), 0.012f, color).Beam(new Vector3(0.09f, 0.19f, 0), new Vector3(0.09f, 0.235f, 0), 0.012f, color)
		.Beam(new Vector3(-0.09f, 0.235f, 0), new Vector3(0.09f, 0.235f, 0), 0.014f, color).Beam(new Vector3(0.135f, 0.19f, -0.03f), new Vector3(0.245f, 0.56f, -0.03f), 0.006f, Steel).Stand(Vector3.Zero);

	/// <summary>A cat asleep, its nose under its tail.</summary>
	public static Node3D Cat()
	{
		var (fur, pale, dark) = (new Color("c9803f"), new Color("f0dcbf"), new Color("8f5324"));
		var cat = new Shapes().Ball(new Vector3(0, 0.082f, 0), new Vector3(0.185f, 0.088f, 0.145f), fur, 18, 10).Ball(new Vector3(-0.110f, 0.094f, 0.020f), new Vector3(0.095f, 0.080f, 0.105f), fur, 14, 8);
		// The head rests on the paws.
		cat.Ball(new Vector3(0.125f, 0.074f, 0.092f), new Vector3(0.062f, 0.054f, 0.060f), fur, 14, 8).Ball(new Vector3(0.135f, 0.056f, 0.140f), new Vector3(0.030f, 0.024f, 0.024f), pale, 10, 6).Ball(new Vector3(0.139f, 0.064f, 0.163f), new Vector3(0.006f, 0.005f, 0.004f), new Color("a45a55"), 6, 4);
		foreach (var side in new[] { -1, 1 })
		{
			var ear = new Vector3(0.122f + side * 0.034f, 0.108f, 0.092f);
			cat.Drum(ear, ear + new Vector3(side * 0.012f, 0.045f, -0.004f), 0.022f, 0.002f, side < 0 ? fur : dark, 6);
			cat.Beam(new Vector3(0.126f + side * 0.034f, 0.079f, 0.146f), new Vector3(0.126f + side * 0.017f, 0.077f, 0.150f), 0.0045f, dark);
		}
		// Stripes over the back, and the tail round it all.
		for (var i = 0; i < 5; i++)
			cat.Ball(new Vector3(-0.115f + i * 0.048f, 0.094f, -0.004f), new Vector3(0.010f, 0.081f - 0.004f * Mathf.Abs(i - 2), 0.137f - 0.008f * Mathf.Abs(i - 2)), dark, 14, 8);
		var before = Vector3.Zero;
		for (var i = 0; i <= 11; i++)
		{
			var turn = Mathf.Lerp(3.5f, 0.55f, i / 11f);
			var at = new Vector3(0.175f * Mathf.Cos(turn), 0.030f, 0.155f * Mathf.Sin(turn) + 0.012f);
			if (i > 0)
				cat.Drum(before, at, 0.026f - i * 0.0009f, 0.026f - i * 0.0010f, i > 9 ? pale : i % 3 == 0 ? dark : fur, 8);
			before = at;
		}
		return cat.Stand(Vector3.Zero);
	}

	/// <summary>A trunk with brass corners in the colour of the stable.</summary>
	public static Node3D Trunk(Color color)
	{
		var trunk = new Shapes().Box(new Vector3(0, 0.235f, 0), new Vector3(0.94f, 0.43f, 0.52f), color).Box(new Vector3(0, 0.475f, 0), new Vector3(0.98f, 0.055f, 0.56f), color.Lightened(0.06f)).Box(new Vector3(0, 0.01f, 0), new Vector3(0.90f, 0.03f, 0.48f), Dark);
		foreach (var x in new[] { -1, 1 })
			foreach (var y in new[] { 0.055f, 0.425f })
				trunk.Box(new Vector3(x * 0.435f, y, 0.262f), new Vector3(0.08f, 0.075f, 0.010f), Brass);
		return trunk.Box(new Vector3(0, 0.425f, 0.264f), new Vector3(0.09f, 0.085f, 0.014f), Brass).Stand(Vector3.Zero);
	}

	/// <summary>A small television, its picture toward +Z.</summary>
	/// <param name="picture">What is on.</param>
	public static Node3D Television(Material picture)
	{
		var set = new Shapes().Box(new Vector3(0, 0.235f, -0.03f), new Vector3(0.62f, 0.47f, 0.34f), new Color("3b3a3d")).Box(new Vector3(0, 0.235f, 0.145f), new Vector3(0.60f, 0.45f, 0.02f), Black).Box(new Vector3(0.262f, 0.32f, 0.158f), new Vector3(0.040f, 0.040f, 0.012f), Steel).Box(new Vector3(0.262f, 0.25f, 0.158f), new Vector3(0.040f, 0.040f, 0.012f), Steel)
			.Beam(new Vector3(-0.03f, 0.47f, -0.05f), new Vector3(-0.24f, 0.86f, -0.09f), 0.007f, Steel).Beam(new Vector3(0.03f, 0.47f, -0.05f), new Vector3(0.20f, 0.90f, -0.09f), 0.007f, Steel).Stand(Vector3.Zero);
		set.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.48f, 0.36f) }, MaterialOverride = picture, Position = new Vector3(-0.03f, 0.245f, 0.157f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		return set;
	}

	/// <summary>Breakfast for owners on a white cloth. The table is 1.7 m long and stands along X.</summary>
	public static Node3D Breakfast(Color one, Color other)
	{
		const float high = 0.76f, half = 0.85f, deep = 0.46f, hem = 0.30f;
		var table = new Shapes();
		foreach (var x in new[] { -1, 1 })
			foreach (var z in new[] { -1, 1 })
				table.Beam(new Vector3(x * 0.74f, 0, z * 0.36f), new Vector3(x * 0.74f, high - 0.03f, z * 0.36f), 0.05f, Wood);
		var cloth = new Color("fbf8f0");
		table.Box(new Vector3(0, high, 0), new Vector3(half * 2, 0.014f, deep * 2), cloth);
		// The cloth falls in folds.
		List<Vector3> edge = [];
		for (var i = 0; i <= 26; i++)
			edge.Add(new Vector3(Mathf.Lerp(half, -half, i / 26f), high, deep));
		for (var i = 1; i <= 14; i++)
			edge.Add(new Vector3(-half, high, Mathf.Lerp(deep, -deep, i / 14f)));
		for (var i = 1; i <= 26; i++)
			edge.Add(new Vector3(Mathf.Lerp(-half, half, i / 26f), high, -deep));
		for (var i = 1; i <= 14; i++)
			edge.Add(new Vector3(half, high, Mathf.Lerp(-deep, deep, i / 14f)));
		Vector3 Low(int i)
		{
			var at = edge[i % (edge.Count - 1)];
			var away = new Vector3(Mathf.Abs(at.X) > half - 0.01f ? Mathf.Sign(at.X) : 0, 0, Mathf.Abs(at.Z) > deep - 0.01f ? Mathf.Sign(at.Z) : 0).Normalized();
			return at + away * (0.030f + 0.026f * Mathf.Sin(i * 2.1f)) + Vector3.Down * (hem + 0.012f * Mathf.Cos(i * 2.1f));
		}
		for (var i = 0; i + 1 < edge.Count; i++)
		{
			Vector3[] corners = [edge[i], edge[i + 1], Low(i + 1), Low(i)];
			table.Face(cloth, corners).Face(cloth.Darkened(0.25f), corners[3], corners[2], corners[1], corners[0]);
		}
		void Plate(float x, float z)
		{
			var at = new Vector3(x, high + 0.010f, z);
			table.Drum(at, at + Vector3.Up * 0.012f, 0.085f, 0.125f, White, 24).Drum(at + Vector3.Up * 0.0125f, at + Vector3.Up * 0.0130f, 0.112f, 0.112f, one, 24).Drum(at + Vector3.Up * 0.0130f, at + Vector3.Up * 0.0140f, 0.104f, 0.104f, White, 24);
			foreach (var (dx, dz) in new[] { (-0.032f, 0.012f), (0.036f, -0.014f) })
				table.Ball(at + new Vector3(dx, 0.013f, dz), new Vector3(0.046f, 0.007f, 0.042f), new Color("fffdf6"), 12, 4, 0).Ball(at + new Vector3(dx, 0.018f, dz), new Vector3(0.017f, 0.013f, 0.017f), new Color("f2a81d"), 10, 4, 0);
			table.Box(at + new Vector3(0.018f, 0.021f, 0.062f), new Vector3(0.085f, 0.012f, 0.030f), new Color("a9582c")).Beam(at + new Vector3(0.16f, 0.002f, -0.08f), at + new Vector3(0.16f, 0.002f, 0.08f), 0.010f, Steel).Beam(at + new Vector3(-0.16f, 0.002f, -0.08f), at + new Vector3(-0.16f, 0.002f, 0.08f), 0.010f, Steel);
		}
		Plate(-0.42f, 0.20f);
		Plate(0.42f, 0.20f);
		Plate(0.05f, -0.24f);
		// Coffee in a silver pot, flowers in the colours of the stable, and the cheque under a glass.
		var pot = new Vector3(0.02f, high + 0.008f, 0.06f);
		table.Loft(Steel.Lightened(0.15f), 18, pot, (0, 0.062f, 0.062f), (0.03f, 0.078f, 0.078f), (0.10f, 0.074f, 0.074f), (0.18f, 0.048f, 0.048f), (0.21f, 0.052f, 0.052f), (0.225f, 0.020f, 0.020f), (0.25f, 0.014f, 0.014f), (0.262f, 0.002f, 0.002f))
			.Drum(pot + new Vector3(0.060f, 0.09f, 0), pot + new Vector3(0.145f, 0.20f, 0), 0.020f, 0.010f, Steel.Lightened(0.15f)).Beam(pot + new Vector3(-0.055f, 0.185f, 0), pot + new Vector3(-0.125f, 0.165f, 0), 0.014f, Dark).Beam(pot + new Vector3(-0.125f, 0.168f, 0), pot + new Vector3(-0.115f, 0.075f, 0), 0.014f, Dark);
		var vase = new Vector3(-0.17f, high + 0.008f, -0.08f);
		table.Loft(new Color("d9e2e0"), 14, vase, (0, 0.030f, 0.030f), (0.05f, 0.040f, 0.040f), (0.11f, 0.024f, 0.024f), (0.135f, 0.030f, 0.030f));
		for (var i = 0; i < 9; i++)
		{
			var out_ = new Vector3(Mathf.Cos(i * 2.4f), 0, Mathf.Sin(i * 2.4f)) * (0.020f + 0.012f * i / 2);
			var head = vase + new Vector3(0, 0.235f - 0.006f * i, 0) + out_;
			table.Beam(vase + Vector3.Up * 0.12f, head, 0.005f, new Color("4d7a3c")).Ball(head, new Vector3(0.028f, 0.022f, 0.028f), i % 3 == 2 ? White : i % 2 == 0 ? one : other, 8, 5);
		}
		foreach (var (x, z) in new[] { (-0.63f, 0.04f), (0.65f, 0.02f), (0.30f, -0.30f) })
			table.Drum(new Vector3(x, high + 0.008f, z), new Vector3(x, high + 0.014f, z), 0.055f, 0.066f, White, 18).Drum(new Vector3(x, high + 0.014f, z), new Vector3(x, high + 0.075f, z), 0.030f, 0.040f, White, 16).Drum(new Vector3(x, high + 0.0755f, z), new Vector3(x, high + 0.0760f, z), 0.035f, 0.035f, new Color("3a2417"), 16);
		return table.Box(new Vector3(0.68f, high + 0.010f, 0.33f), new Vector3(0.16f, 0.002f, 0.075f), new Color("cfe0cf")).Stand(Vector3.Zero);
	}

	/// <summary>A white garden chair. Whoever sits on it looks along +Z, the edge of the seat is at the origin.</summary>
	public static Node3D Chair()
	{
		var chair = new Shapes().Box(new Vector3(0, 0.45f, -0.20f), new Vector3(0.42f, 0.03f, 0.42f), White);
		foreach (var side in new[] { -1, 1 })
			chair.Beam(new Vector3(side * 0.18f, 0, -0.02f), new Vector3(side * 0.18f, 0.45f, -0.04f), 0.032f, White).Beam(new Vector3(side * 0.18f, 0, -0.44f), new Vector3(side * 0.18f, 0.92f, -0.46f), 0.032f, White);
		for (var i = 0; i < 3; i++)
			chair.Beam(new Vector3(-0.18f, 0.60f + i * 0.13f, -0.445f), new Vector3(0.18f, 0.60f + i * 0.13f, -0.445f), 0.045f, White);
		return chair.Stand(Vector3.Zero);
	}

	/// <summary>Where horses are hosed down: a rubber floor under a roof on posts, boards to the height of their chests. It is open to -Z.</summary>
	/// <param name="paints">The colours of the barn.</param>
	public static Node3D WashRack(Dictionary<string, Color> paints)
	{
		var (boards, trim, roof) = (paints["Door"], paints["Trim"], paints["Roof"]);
		const float half = 1.95f, deep = 3.5f, wall = 1.12f, eaves = 2.72f, ridge = 3.25f;
		var rack = new Shapes().Box(new Vector3(0, 0.03f, deep / 2), new Vector3(half * 2 + 0.3f, 0.06f, deep + 0.4f), new Color("8f8d86")).Box(new Vector3(0, 0.065f, deep / 2), new Vector3(half * 2 - 0.25f, 0.02f, deep - 0.25f), new Color("3d4246")).Box(new Vector3(0, 0.078f, deep * 0.55f), new Vector3(0.30f, 0.008f, 0.30f), Steel.Darkened(0.3f));
		foreach (var side in new[] { -1, 1 })
		{
			foreach (var z in new[] { 0f, deep })
				rack.Beam(new Vector3(side * half, 0, z), new Vector3(side * half, eaves, z), 0.13f, trim);
			for (var i = 0; i < 6; i++)
				rack.Box(new Vector3(side * half, 0.16f + i * 0.17f, deep / 2), new Vector3(0.05f, 0.155f, deep - 0.13f), boards.Lightened(i % 2 * 0.03f));
			rack.Beam(new Vector3(side * half, wall + 0.04f, 0), new Vector3(side * half, wall + 0.04f, deep), 0.10f, trim).Beam(new Vector3(side * half, eaves, -0.25f), new Vector3(side * half, eaves, deep + 0.25f), 0.12f, trim);
		}
		for (var i = 0; i < 6; i++)
			rack.Box(new Vector3(0, 0.16f + i * 0.17f, deep), new Vector3(half * 2 - 0.13f, 0.155f, 0.05f), boards.Lightened(i % 2 * 0.03f));
		rack.Beam(new Vector3(-half, wall + 0.04f, deep), new Vector3(half, wall + 0.04f, deep), 0.10f, trim);
		foreach (var z in new[] { 0f, deep })
			rack.Beam(new Vector3(-half, eaves, z), new Vector3(half, eaves, z), 0.12f, trim).Beam(new Vector3(0, eaves, z), new Vector3(0, ridge, z), 0.10f, trim);
		// The roof, seen from below and above.
		foreach (var side in new[] { -1, 1 })
		{
			var (low, high) = (new Vector3(side * (half + 0.42f), eaves - 0.10f, 0), new Vector3(0, ridge + 0.03f, 0));
			Vector3[] slope = [low + Vector3.Back * -0.45f, high + Vector3.Back * -0.45f, high + Vector3.Back * (deep + 0.45f), low + Vector3.Back * (deep + 0.45f)];
			if (side > 0)
				(slope[0], slope[1], slope[2], slope[3]) = (slope[3], slope[2], slope[1], slope[0]);
			rack.Face(roof, slope).Face(new Color("a58d6f"), slope[3] + Vector3.Down * 0.05f, slope[2] + Vector3.Down * 0.05f, slope[1] + Vector3.Down * 0.05f, slope[0] + Vector3.Down * 0.05f);
			rack.Beam(slope[0] + Vector3.Down * 0.03f, slope[1] + Vector3.Down * 0.03f, 0.09f, trim).Beam(slope[3] + Vector3.Down * 0.03f, slope[2] + Vector3.Down * 0.03f, 0.09f, trim);
		}
		// Water comes down a pipe on the post. What is needed stands on a shelf.
		rack.Drum(new Vector3(half - 0.10f, 0.3f, deep - 0.10f), new Vector3(half - 0.10f, eaves - 0.1f, deep - 0.10f), 0.022f, 0.022f, new Color("a8693a")).Drum(new Vector3(half - 0.10f, 1.30f, deep - 0.10f), new Vector3(half - 0.28f, 1.30f, deep - 0.16f), 0.018f, 0.018f, new Color("a8693a")).Drum(new Vector3(half - 0.20f, 1.30f, deep - 0.14f), new Vector3(half - 0.20f, 1.37f, deep - 0.14f), 0.035f, 0.035f, Red);
		rack.Box(new Vector3(-0.9f, wall + 0.12f, deep - 0.02f), new Vector3(1.2f, 0.03f, 0.22f), trim);
		foreach (var (x, tall, color) in new[] { (-1.38f, 0.24f, new Color("5b7fa6")), (-1.22f, 0.20f, new Color("e0c36a")), (-0.72f, 0.26f, new Color("f1ecdf")), (-0.50f, 0.17f, new Color("7a2433")) })
			rack.Drum(new Vector3(x, wall + 0.135f, deep - 0.03f), new Vector3(x, wall + 0.135f + tall, deep - 0.03f), 0.050f, 0.046f, color).Drum(new Vector3(x, wall + 0.135f + tall, deep - 0.03f), new Vector3(x, wall + 0.175f + tall, deep - 0.03f), 0.022f, 0.020f, White);
		return rack.Stand(Vector3.Zero);
	}

	/// <summary>The pool: a ring of water in a white basin, an island in the middle for whoever has the other end of the lead.</summary>
	public const float PoolOut = 6.0f, PoolIn = 1.9f, PoolRim = 0.62f, PoolLevel = 0.46f;

	public static Node3D Pool()
	{
		var (stone, tile, plank) = (new Color("e9e3d4"), new Color("3f8f97"), new Color("a98a63"));
		var pool = new Shapes();
		void Ring(float from, float to, float low, float high, Color color, bool inward)
		{
			const int sides = 72;
			for (var i = 0; i < sides; i++)
			{
				Vector3 On(int k, float r, float y) => new(r * Mathf.Cos(k * Mathf.Tau / sides), y, r * Mathf.Sin(k * Mathf.Tau / sides));
				if (low == high)
					pool.Face(color, On(i, from, low), On(i, to, low), On(i + 1, to, low), On(i + 1, from, low));
				else if (inward)
					pool.Face(color, On(i, from, low), On(i, from, high), On(i + 1, from, high), On(i + 1, from, low));
				else
					pool.Face(color, On(i + 1, from, low), On(i + 1, from, high), On(i, from, high), On(i, from, low));
			}
		}
		Ring(PoolOut, PoolOut + 0.42f, PoolRim, PoolRim, stone, false);
		Ring(PoolOut, 0, PoolRim - 0.20f, PoolRim, tile, true);
		Ring(PoolOut + 0.42f, 0, 0, PoolRim, stone, false);
		// The island is planked, with a post in the middle.
		Ring(0.02f, PoolIn, PoolRim, PoolRim, plank, false);
		Ring(PoolIn, 0, PoolRim - 0.20f, PoolRim, stone, false);
		for (var i = -4; i <= 4; i++)
		{
			var reach = Mathf.Sqrt(PoolIn * PoolIn - i * i * 0.16f);
			pool.Beam(new Vector3(i * 0.40f, PoolRim + 0.001f, -reach), new Vector3(i * 0.40f, PoolRim + 0.001f, reach), 0.012f, plank.Darkened(0.4f));
		}
		pool.Drum(new Vector3(0, PoolRim, 0), new Vector3(0, PoolRim + 1.05f, 0), 0.055f, 0.050f, White, 16).Ball(new Vector3(0, PoolRim + 1.10f, 0), new Vector3(0.075f, 0.075f, 0.075f), Brass, 14, 8);
		return pool.Stand(Vector3.Zero);
	}
}
