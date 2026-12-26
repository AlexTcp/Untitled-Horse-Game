using Godot;
using HorseGame.Core;
using HorseGame.Core.Horses;

namespace HorseGame.Figures;

/// <summary>What somebody does at the track. It decides what they wear.</summary>
public enum Job { Outrider, GateCrew, Starter, Groom, Photographer, Trainer, Owner, Official }

/// <summary>
/// Dresses people for their work. Who they are (build, age, skin, hair) comes from the numbers of the stream alone, so the
/// same stream always gives the same person. All of them are made up.
/// </summary>
public static class Cast
{
	private static readonly string[] Skins = ["#e4bda2", "#d8a98b", "#cb9a78", "#b57f5c", "#93603f", "#744a30", "#573523"];
	private static readonly string[] Fair = ["#3a2618", "#56381f", "#7a5531", "#a97d47", "#8c4423", "#c39a5c"];
	private static readonly string[] Dark = ["#17110d", "#1f1610", "#2d1e14", "#3a2618"];
	private static readonly string[] Shirts = ["#d9d2bf", "#4f7282", "#7d3a35", "#c9a45a", "#5f7355", "#8fa3ad", "#b8855f", "#e6e0d2"];
	private static readonly string[] Threads = ["#7c2f33", "#2f4a63", "#2f4f3a", "#5b4632"];
	private static readonly string[] Denim = ["#3d4a63", "#34405a", "#4d5a72", "#57503f", "#6b5f48"];
	private static readonly string[] Suits = ["#4a4132", "#2f3949", "#5d553f", "#3c4a3c", "#6a5a44", "#43343a"];
	private static readonly string[] Frocks = ["#a9506a", "#6f86a8", "#d8b25a", "#5f8a74", "#c77a52", "#e3cfc0"];

	/// <param name="accent">A colour of the place they work for: shirts of the crew, coats of the outriders, bands and ties.</param>
	/// <param name="festive">A day of big races.</param>
	public static Outfit For(Job job, Rng rng, string accent = "#7a1f2b", bool festive = false)
	{
		var woman = rng.Chance(job switch { Job.GateCrew => 0.12, Job.Starter => 0.2, Job.Outrider => 0.4, Job.Trainer => 0.35, _ => 0.45 });
		var skin = rng.Int(0, Skins.Length);
		var age = (float)(job is Job.Owner or Job.Trainer or Job.Starter ? rng.Range(0.35, 1) : rng.Range(0, 0.65));
		var beard = !woman && rng.Chance(0.4) ? (float)rng.Range(0.35, 1) : 0;
		var bald = !woman && age > 0.4f && rng.Chance(0.3);
		var plain = new Outfit
		{
			Woman = woman, Height = (float)rng.Normal(1, 0.03, 0.93, 1.07), Age = age, Beard = beard, Moustache = !woman && (beard > 0.7f || rng.Chance(0.18)),
			Skin = Skins[skin], Hair = age > 0.75f ? "#9a958e" : rng.Pick(skin < 3 ? Fair : Dark), Eyes = skin < 3 && rng.Chance(0.5) ? "#4f6b78" : "#4a3524",
			Cut = woman ? rng.Chance(0.5) ? HairCut.Bun : HairCut.Bob : bald ? HairCut.Bald : HairCut.Short, Band = accent,
		};
		return job switch
		{
			Job.Outrider => festive
				? plain with { Hat = Hat.Helmet, HatColour = "#17171b", Jacket = true, Coat = accent, Shirt = "#ece6d8", Legs = "#e0d9c6", Boots = true, Shoes = "#1b1310", Gloves = true, Cut = Under(plain) }
				: plain with { Hat = Hat.Helmet, HatColour = "#23262b", Vest = true, Coat = accent, Shirt = "#ddd6c6", Legs = "#b9aa86", Boots = true, Shoes = "#2a1b12", Gloves = true, Cut = Under(plain) },
			Job.GateCrew => plain with { Hat = Hat.Helmet, HatColour = "#e8e3d6", Vest = true, Coat = "#232c39", Shirt = accent, Legs = "#3b465c", Shoes = "#2b1d13", Gloves = true, Cut = Under(plain) },
			Job.Starter => plain with { Hat = woman ? Hat.Sunhat : Hat.Fedora, HatColour = woman ? "#dcc894" : "#8a7655", Jacket = true, Tie = !woman, Coat = "#33412f", Shirt = "#e6e0d2", Legs = "#8d8060", Cut = Under(plain) },
			Job.Groom => Working(plain, rng),
			Job.Photographer => plain with { Hat = rng.Chance(0.6) ? Hat.Cap : Hat.None, HatColour = "#3b4450", Vest = true, Coat = "#7d6f52", Shirt = rng.Pick(Shirts), Legs = rng.Pick(Denim), Cut = Under(plain) },
			Job.Trainer => Dressed(plain, rng, rng.Pick(Suits), tie: rng.Chance(0.5)),
			Job.Official => Dressed(plain, rng, "#2c3a2f", tie: true) with { Legs = "#8d8060" },
			_ => woman ? InHerBest(plain, rng) : Dressed(plain, rng, rng.Pick(Suits), tie: true),
		};
	}

	/// <summary>A groom in the colours of the stable.</summary>
	public static Outfit Groom(Rng rng, Silks silks) => For(Job.Groom, rng) with { Shirt = Hex(silks.Main), Weave = Weave.Plain, Vest = false, Hat = Hat.Cap, HatColour = Hex(silks.CapMain) };

	/// <summary>Who looks after your own horses: the same person all season.</summary>
	/// <param name="people">The number the people of a season come from.</param>
	public static Outfit Groom(ulong people, Silks silks) => Groom(Rng.Stream(people, "groom"), silks);

	public static string Hex(string colour) => colour.StartsWith('#') ? colour : "#" + colour;

	/// <summary>A hat hides a bald head, and nobody ties a bun into a helmet.</summary>
	private static HairCut Under(Outfit o) => o.Cut == HairCut.Bob ? HairCut.Bun : o.Cut;

	private static Outfit Working(Outfit plain, Rng rng)
	{
		var hat = plain.Woman && plain.Cut == HairCut.Bob ? Hat.None : rng.Pick([Hat.Cap, Hat.Cap, Hat.FlatCap, Hat.None]);
		return plain with
		{
			Hat = hat, HatColour = hat == Hat.FlatCap ? "#6b5f4c" : rng.Pick(["#24402f", "#5b1a22", "#2f3b4d", "#c2b083"]), Weave = rng.Pick([Weave.Plain, Weave.Checks, Weave.Checks, Weave.Stripes]),
			Shirt = rng.Pick(Shirts), Thread = rng.Pick(Threads), Vest = rng.Chance(0.35), Coat = rng.Pick(["#33523f", "#4c3a2a", "#3a4656"]), Legs = rng.Pick(Denim), Boots = rng.Chance(0.55), Shoes = rng.Pick(["#33281f", "#2b3a30", "#3a2519"]),
		};
	}

	/// <summary>A dress, or a skirt with a jacket or a light blouse, and as often as not a hat.</summary>
	private static Outfit InHerBest(Outfit plain, Rng rng)
	{
		var (frock, over, kind) = (rng.Pick(Frocks), rng.Pick(Frocks), rng.Int(0, 3));
		return plain with
		{
			Hat = rng.Chance(0.55) ? Hat.Sunhat : Hat.None, HatColour = rng.Pick(["#e2cf9c", "#efe6d4", frock]), Skirt = true, Legs = frock, Shirt = kind == 0 ? frock : rng.Pick(["#efe6dc", "#e8d9c8", "#dfe4ea"]), Jacket = kind == 1, Coat = over,
			Weave = kind == 2 && rng.Chance(0.5) ? Weave.Stripes : Weave.Plain, Thread = over, Shoes = rng.Pick(["#3a2519", "#7a2f35", "#e0d6c4"]),
		};
	}

	private static Outfit Dressed(Outfit plain, Rng rng, string coat, bool tie) => plain with
	{
		Hat = plain.Woman ? Hat.None : rng.Pick([Hat.Fedora, Hat.FlatCap, Hat.None]), HatColour = rng.Pick(["#7d6a50", "#5b5142", "#8b7c61"]), Jacket = true, Coat = coat, Tweed = rng.Chance(0.6), Tie = tie && !plain.Woman,
		Shirt = rng.Pick(["#e9e4d8", "#dfe4ea", "#e8dcc6"]), Legs = rng.Pick(["#7d7054", "#4d4a44", "#3f4654", coat]), Shoes = "#2a1a12",
	};
}
