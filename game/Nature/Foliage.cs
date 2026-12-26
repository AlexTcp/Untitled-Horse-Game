using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core;
using HorseGame.Race.Scenery;

namespace HorseGame.Nature;

/// <summary>The three meets as they look outdoors: blossom, deep green, red and gold.</summary>
public enum TimeOfYear { Spring, Summer, Fall }

/// <summary>What grows at a time of year, and what the wind carries. The track and the barn share it.</summary>
public static class Foliage
{
	/// <summary>The tall slim tree of the kit.</summary>
	public const string Poplar = "tree_d";

	/// <param name="Leaves">Of the trees: each tree mixes two of these.</param>
	/// <param name="Blossom">Of the trees that flower in spring.</param>
	/// <param name="Litter">What lies on the grass: petals, daisies or leaves. How thick (0 to 1), and how long each is in metres.</param>
	/// <param name="Turf">The mown grass, light and dark.</param>
	/// <param name="Woods">The hills far off, in two colours that lie beside each other.</param>
	/// <param name="Drift">What is in the air: how many pieces, their size in metres and how fast they fall.</param>
	private sealed record Palette(string[] Leaves, string[] Blossom, (string One, string Other, float Thick, float Size) Litter, (string Light, string Dark) Turf, (string One, string Other) Woods, (string[] Colours, int Count, float Size, float Fall) Drift);

	private static readonly Dictionary<TimeOfYear, Palette> Looks = new()
	{
		[TimeOfYear.Spring] = new(["a8c85c", "93b551", "b9cd6c", "9dbf5a", "86aa4c"], ["f6bccb", "fce3e8", "f09db6"], ("f9d5de", "fbf3e4", 0.50f, 0.045f), ("83b24d", "5f923c"), ("567a3c", "94867c"), (["f9ccd8", "fdeef0", "f4b1c5"], 520, 0.030f, 0.55f)),
		[TimeOfYear.Summer] = new(["7d9f54", "6b9048", "88a85a", "72984f", "5f8743"], ["7d9f54"], ("f6f1de", "f2dc7c", 0.18f, 0.030f), ("749e4a", "548033"), ("385b4b", "4a6a45"), (["fffbe8", "fff3cf"], 130, 0.012f, 0.10f)),
		[TimeOfYear.Fall] = new(["c4432a", "e38c33", "f2c747", "b0592d", "a7a44c"], ["e0852f"], ("c9692c", "e2b04a", 0.85f, 0.095f), ("7f9b48", "5d7b35"), ("8a4f26", "5a6233"), (["d2612c", "e9b440", "b04526", "c98d35"], 330, 0.055f, 0.95f)),
	};

	private static readonly Dictionary<(string Kind, TimeOfYear Year), ArrayMesh> Trees = [];
	private static readonly Dictionary<(string Shader, TimeOfYear Year), ShaderMaterial> Worn = [];

	/// <summary>The time of year of a meet, after its id in data/meets.json.</summary>
	public static TimeOfYear Of(string meet) => meet switch { "spring" => TimeOfYear.Spring, "fall" => TimeOfYear.Fall, _ => TimeOfYear.Summer };

	/// <summary>One of the trees of the kit in the leaves of the time. Goes with numbers from <see cref="Tint"/>.</summary>
	public static ArrayMesh Tree(string kind, TimeOfYear year)
	{
		if (Trees.TryGetValue((kind, year), out var tree))
			return tree;
		Trees[(kind, year)] = tree = (ArrayMesh)Kit.Mesh(kind).Duplicate();
		for (var i = 0; i < tree.GetSurfaceCount(); i++)
			if (tree.SurfaceGetMaterial(i).ResourceName == "Leaf")
				tree.SurfaceSetMaterial(i, Wears("leaves", year));
		return tree;
	}

	/// <summary>The round of petals or leaves under a tree, for a square from -1 to 1. Goes with the tree's own numbers.</summary>
	public static ShaderMaterial Carpet(TimeOfYear year) => Wears("carpet", year);

	private static ShaderMaterial Wears(string shader, TimeOfYear year)
	{
		if (Worn.TryGetValue((shader, year), out var material))
			return material;
		Worn[(shader, year)] = material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/Nature/{shader}.gdshader") };
		material.SetShaderParameter("leaves", Colours(Looks[year].Leaves));
		// The array in the shader is longer than some of ours.
		material.SetShaderParameter("blossom", Colours([.. Enumerable.Range(0, 3).Select(i => Looks[year].Blossom[i % Looks[year].Blossom.Length])]));
		material.SetShaderParameter("blossoms", Looks[year].Blossom.Length);
		return material;
	}

	/// <summary>The numbers of one tree: which of the colours of the year it wears. In spring many of the small round ones stand in blossom, in the fall poplars are gold.</summary>
	public static Color Tint(Rng rng, TimeOfYear year, string kind)
	{
		var (first, second) = ((float)rng.Next(), (float)rng.Next());
		if (kind == Poplar)
			return year == TimeOfYear.Fall ? new Color(0.5f, 0.5f, 0, 0) : new Color(first, second, 0, 0);
		return new Color(first, second, year == TimeOfYear.Spring && rng.Chance(kind == "tree_b" ? 0.75 : 0.25) ? 1 : 0, 0);
	}

	/// <summary>Whether a tree lets anything fall: the ones in blossom, and all of them in the fall.</summary>
	public static bool Sheds(TimeOfYear year, Color tint) => year == TimeOfYear.Fall || tint.B > 0.5f;

	public static (Color Light, Color Dark) Turf(TimeOfYear year) => (new(Looks[year].Turf.Light), new(Looks[year].Turf.Dark));

	/// <summary>Colours the mown grass and what lies on it, for shaders that include courses.gdshaderinc.</summary>
	public static void Lawn(ShaderMaterial material, TimeOfYear year)
	{
		var ((light, dark), litter) = (Turf(year), Looks[year].Litter);
		material.SetShaderParameter("turf_light", light);
		material.SetShaderParameter("turf_dark", dark);
		material.SetShaderParameter("litter_one", new Color(litter.One));
		material.SetShaderParameter("litter_other", new Color(litter.Other));
		material.SetShaderParameter("littered", litter.Thick);
		material.SetShaderParameter("size", litter.Size);
	}

	/// <summary>Open country, whose colour in summer is known: fresh in spring, dry and golden in the fall.</summary>
	public static Color Country(Color summer, TimeOfYear year) => year switch
	{
		TimeOfYear.Spring => summer.Lerp(new Color("93bd50"), 0.35f), TimeOfYear.Fall => summer.Lerp(new Color("bb9848"), 0.48f), _ => summer,
	};

	/// <summary>Puts the woods of the time on the horizon.</summary>
	public static void Hills(Environment air, TimeOfYear year)
	{
		var paint = (ShaderMaterial)air.Sky.SkyMaterial;
		paint.SetShaderParameter("woods", new Color(Looks[year].Woods.One));
		paint.SetShaderParameter("woods_other", new Color(Looks[year].Woods.Other));
	}

	/// <summary>Petals, seeds or leaves in the air.</summary>
	/// <param name="share">Of the usual number.</param>
	public static MeshInstance3D Drift(TimeOfYear year, float share = 1)
	{
		var (colours, count, size, fall) = Looks[year].Drift;
		var drift = Falling.Specks("res://game/Nature/drift.gdshader", (int)(count * share));
		var material = (ShaderMaterial)drift.MaterialOverride;
		material.SetShaderParameter("colours", Colours([.. Enumerable.Range(0, 4).Select(i => colours[i % colours.Length])]));
		material.SetShaderParameter("size", size);
		material.SetShaderParameter("fall", fall);
		return drift;
	}

	private static Color[] Colours(string[] names) => [.. names.Select(n => new Color(n))];
}
