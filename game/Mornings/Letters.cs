using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Figures;
using HorseGame.Race;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Mornings;

/// <summary>
/// What the letters tell of, posed for the prints at their head. They are never played: the print room takes one picture of
/// each. A letter goes by its number in `data/events.json` after "letters/".
/// </summary>
public sealed partial class YardPlace
{
	private Scene Letter(string which, Party party)
	{
		_yard.Night(which is "bad_night" or "no_runners");
		_yard.Clear(which is not ("young_rider" or "film_crew" or "sponsor"));
		return which switch
		{
			"rain_barrel" => RoofLeaks(party),
			"good_hay" => EightyBales(party),
			"young_rider" => KidWithAHelmet(party),
			"film_crew" => LocalNews(party),
			"owner_visit" => ThreePartners(party),
			"old_trainer" => ManOnTheBucket(party),
			"shipping_fever" => NextDoor(party),
			"tack_sale" => EverythingMustGo(party),
			"school_visit" => TwentyTwo(party),
			"vet_bill" => GapAtTen(party),
			"bad_night" => SomebodysWedding(party),
			"lost_goat" => MovedIn(party),
			"sponsor" => NameOnTheBlanket(party),
			"two_opinions" => GroomAgainstRider(party),
			"spare_stall" => RoomForOneMore(party),
			"jocks_room" => SlowDay(party),
			"no_runners" => AsleepByNine(party),
			_ => null,
		};
	}

	/// <summary>A picture that is taken from one place.</summary>
	private static Scene Posed(Vector3 eye, Vector3 seen, float fov) => new() { Still = 1, Camera = _ => new View(eye, seen, fov) };

	/// <summary>Horses that look out of all stalls but some, each a little different from the next.</summary>
	private void Row(Scene scene, Party party, Func<int, (float Low, float Aside)> head, params int[] without)
	{
		_yard.Empty();
		var next = 0;
		for (var door = 0; door < Doors; door++)
			if (!without.Contains(door))
			{
				var (which, place) = (next++, door);
				InStall(scene, party, which, door, _ => head(place), door % 3 == 1 ? "stall" : "alert", 8 - 5 * (door % 4));
			}
	}

	/// <summary>Water comes in over the end stall, into everything that will hold it.</summary>
	private Scene RoofLeaks(Party party)
	{
		var scene = Posed(V(3.7, 1.55, 9.2), V(4.15, 1.52, 0.8), 29);
		Row(scene, party, door => door == 5 ? (0.55f, 0.35f) : (0.10f, -0.45f), 0);
		foreach (var (x, z, turn) in new[] { (5.0f, 1.45f, 10f), (5.75f, 1.75f, 70f), (6.75f, 1.35f, 140f) })
		{
			Put("bucket", At(x, z, turn), _yard.Colours);
			Puddle(x - 0.15f, z + 0.42f, 0.62f + 0.12f * Mathf.Sin(turn));
			var drops = new Shapes();
			for (var i = 0; i < 11; i++)
			{
				var from = 3.15 - i * 0.26 - 0.03 * (i % 3);
				drops.Beam(V(x + 0.012 * (i % 3 - 1), from, z), V(x + 0.012 * (i % 3 - 1), from - 0.10 - 0.05 * (i % 2), z), 0.022f, new Color("dfeaf0"));
			}
			for (var i = 0; i < 7; i++)
				drops.Beam(V(x + 0.10 * Math.Sin(i * 0.9), 0.43, z + 0.10 * Math.Cos(i * 0.9)), V(x + 0.21 * Math.Sin(i * 0.9), 0.56 - 0.03 * (i % 2), z + 0.21 * Math.Cos(i * 0.9)), 0.016f, new Color("dfeaf0"));
			Put(drops.Stand(Vector3.Zero, Glows(1)), Transform3D.Identity);
		}
		Works(scene, party.Groom, At(3.95f, 2.15f, 100), "hips").TurnHead(0, 0);
		var helper = Works(scene, party.Hand(Job.Groom, "helper"), At(2.65f, 2.0f, 82), "carry");
		Bucket(scene, helper, _yard.Colours);
		return scene;
	}

	/// <summary>Water that stands on the walk.</summary>
	private void Puddle(float x, float z, float wide) => Put(new MeshInstance3D
	{
		Mesh = new CylinderMesh { TopRadius = wide, BottomRadius = wide * 1.02f, Height = 0.012f, RadialSegments = 28 }, Position = V(x, 0.012, z), Scale = new Vector3(1, 1, 0.42f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("9db4b4"), Roughness = 0.2f },
	});

	/// <summary>The second cutting, and a customer who has decided.</summary>
	private Scene EightyBales(Party party)
	{
		var scene = Posed(V(0.05, 1.55, 15.0), V(0.05, 1.10, 4.6), 27.5f);
		var bales = new List<(float, float, float, float)>();
		for (var row = 0; row < 4; row++)
			for (var i = 0; i < 4 - (row > 2 ? 2 : 0); i++)
				bales.Add((-0.55f + i * 1.14f + row % 2 * 0.14f, 4.3f + 0.05f * (i % 2), 3 * (i % 3) - 3, row * 0.462f));
		Bales([.. bales, (3.85f, 5.4f, 24, 0), (0.6f, 5.35f, -8, 0)]);
		var horse = Stands(scene, party.InHand(2), At(-3.05f, 4.75f, 92), "stand", _ => (0.62f, 0.06f));
		Holds(scene, horse, party.Groom, left: true, turn: 1.4f);
		var farmer = Works(scene, party.Hand(Job.Trainer, "hay man") with { Woman = false, Hat = Hat.FlatCap, HatColour = "#7d6a50", Vest = true, Jacket = false, Coat = "#6b5136", Shirt = "#9db0b8", Weave = Weave.Checks, Thread = "#5b4632", Tie = false, Cut = HairCut.Short, Beard = 0.9f }, At(3.05f, 5.2f, -24), "folded");
		farmer.Beam(0.6f);
		return scene;
	}

	/// <summary>Good hands, and a helmet that belongs to somebody larger.</summary>
	private Scene KidWithAHelmet(Party party)
	{
		var scene = Posed(V(-0.3, 1.45, 12.4), V(-0.4, 1.10, 4.6), 27);
		var horse = Stands(scene, party.InHand(1), At(-2.3f, 4.5f, 84), "stand", _ => (0.62f, 0.10f));
		Holds(scene, horse, party.Groom, left: true, turn: 1.3f);
		var kid = Works(scene, party.Afoot(3) with { Height = 0.80f, Head = 1.14f, Age = 0, Beard = 0, Moustache = false, Vest = false, Silks = null, Hat = Hat.Helmet, HatColour = "#7a2433", Shirt = "#e0b24a", Weave = Weave.Stripes, Thread = "#f1ece0" }, At(0.02f, 4.85f, -88), "brush", 0.6);
		kid.Beam(1);
		var trainer = Works(scene, party.Hand(Job.Trainer, "assistant"), At(1.75f, 4.7f, -70), "folded");
		trainer.Beam(0.4f);
		return scene;
	}

	/// <summary>Lights, cables, a presenter in unsuitable shoes.</summary>
	private Scene LocalNews(Party party)
	{
		var scene = Posed(V(0.0, 1.60, 15.2), V(-0.05, 1.16, 4.8), 27);
		var horse = Stands(scene, party.InHand(0), At(-1.55f, 4.5f, 62), "alert", _ => (-0.02f, 0.25f));
		Holds(scene, horse, party.Groom, left: true, turn: 1.5f);
		var presenter = Works(scene, party.Hand(Job.Owner, "presenter") with { Woman = true, Skirt = true, Jacket = true, Tie = false, Coat = "#c23b45", Legs = "#c23b45", Shoes = "#c23b45", Shirt = "#f4efe4", Cut = HairCut.Bob, Hat = Hat.None, Hair = "#c39a5c", Age = 0.2f }, At(0.95f, 5.4f, 52), "cup");
		Has(scene, presenter, Stuff.Microphone(), "cup", p => new Transform3D(new Basis(Vector3.Right, 0.35f), p.Limb("Hand.R").Origin + new Vector3(0, 0.04f, 0.05f)));
		presenter.Beam(1);
		var operator_ = Works(scene, party.Hand(Job.Photographer, "operator"), At(3.05f, 6.7f, -128), "photo");
		new HeldCamera(operator_, true).Show(1, 1);
		Put(Stuff.Lamp(), At(-3.45f, 3.7f, 58));
		var cable = Put(new Cord(0.022f, new Color("232428")));
		scene.Acts.Add(_ => cable.Run([V(-3.45, 0.03, 3.7), V(-3.3, 0.03, 5.6), V(-2.6, 0.03, 6.9), V(-1.3, 0.03, 6.3), V(0.2, 0.03, 7.0), V(1.6, 0.03, 6.6), V(2.9, 0.03, 7.4), V(5.4, 0.03, 7.2)]));
		return scene;
	}

	/// <summary>One box of pastries, and a great many questions.</summary>
	private Scene ThreePartners(Party party)
	{
		var scene = Posed(V(0.0, 1.62, 9.4), V(-0.15, 1.38, 1.3), 28);
		Row(scene, party, door => door switch { 2 => (0.62f, 0.42f), 3 => (0.05f, -0.50f), _ => (0.10f, 0.45f - 0.18f * door) });
		var one = Works(scene, party.Hand(Job.Owner, "partner one") with { Woman = true, Skirt = true, Hat = Hat.Sunhat, HatColour = "#e8d9a8", Band = "#a83b52", Shirt = "#cf6f86", Legs = "#cf6f86", Weave = Weave.Plain, Jacket = false }, At(-0.30f, 2.15f, -62), "cup");
		Has(scene, one, Stuff.Pastries(), "cup", Read(6, 0.03f));
		one.Beam(1);
		Works(scene, party.Hand(Job.Owner, "partner two") with { Woman = false, Skirt = false, Cut = HairCut.Short, Jacket = true, Tie = true, Coat = "#4f6a8c", Legs = "#d9cfb6", Hat = Hat.Fedora, HatColour = "#c9b68c", Shirt = "#f1ece0" }, At(0.80f, 2.15f, -88), "point").Beam(0.7f);
		Works(scene, party.Hand(Job.Owner, "partner three") with { Woman = false, Skirt = false, Cut = HairCut.Bald, Jacket = true, Tie = false, Coat = "#8a6a3c", Hat = Hat.None, Age = 0.9f, Beard = 0.9f, Hair = "#d9d4c8" }, At(1.85f, 2.2f, -96), "hips").Beam(0.7f);
		Works(scene, party.Hand(Job.Trainer, "assistant"), At(-2.75f, 2.05f, 82), "talk", 0.7);
		return scene;
	}

	/// <summary>Nobody has introduced him. He has seen better horses, and worse trainers.</summary>
	private Scene ManOnTheBucket(Party party)
	{
		var scene = Posed(V(0.45, 1.35, 10.6), V(0.25, 1.08, 2.6), 27);
		Row(scene, party, door => (0.10f + 0.08f * (door % 2), 0.4f - 0.16f * door), 1);
		var horse = Goes(scene, party.InHand(5), Line(V(-3.2, 0, 2.2), V(6, 0, 2.2)), 1.4, aside: -0.45f, low: 0.10f);
		Leads(scene, horse, party.Groom, 1.4);
		var bucket = Put("bucket", new Transform3D(new Basis(Vector3.Right, Mathf.Pi) * new Basis(Vector3.Up, 0.6f), V(2.05, 0.41, 3.75)), _yard.Colours);
		bucket.Scale = Vector3.One * 1.08f;
		var man = Works(scene, party.Hand(Job.Trainer, "old man") with { Woman = false, Skirt = false, Age = 1, Hair = "#ece8dc", Beard = 0.95f, Moustache = true, Cut = HairCut.Short, Hat = Hat.FlatCap, HatColour = "#7d6a50", Jacket = true, Tweed = true, Coat = "#6f5f45", Shirt = "#d9d2bf", Tie = false, Legs = "#57503f" }, At(2.05f, 3.72f, -72), "sit");
		Has(scene, man, Stuff.Mug(new Color("e8e2d2")), "sit", p => new Transform3D(Basis.Identity, p.Limb("Hand.L").Origin + new Vector3(-0.055f, -0.015f, 0.065f)), "Hand.L");
		scene.Acts.Add(_ => man.TurnHead(-0.10f, -0.12f));
		return scene;
	}

	/// <summary>A cough on the other side of the wall, and a rope that is meant to stop it.</summary>
	private Scene NextDoor(Party party)
	{
		var scene = Posed(V(-0.8, 1.55, 10.2), V(-0.75, 1.24, 1.6), 28);
		Row(scene, party, door => door is 1 or 2 ? (0.86f, door == 1 ? 0.2f : -0.2f) : (0.02f, -0.62f));
		foreach (var door in new[] { 1, 2 })
			Vapour.Steam(_ => new Transform3D(Basis.Identity, V(_yard.X(door) + (door == 1 ? 0.10 : -0.10), 1.02, 1.62)), new Vector3(0.16f, 0.10f, 0.22f), 10, 0.22f, 0.10f, 0.75f, 1.2);
		var vet = Works(scene, party.Hand(Job.Groom, "vet") with { Shirt = "#5d8580", Weave = Weave.Plain, Vest = false, Hat = Hat.None, Legs = "#5d8580", Boots = false }, At(_yard.X(1) + 0.80f, 1.15f, -78), "brush", 0.3);
		vet.TurnHead(0, 0);
		// As far as the next barn may come.
		foreach (var x in new[] { -5.2f, -2.4f, 0.4f })
			Put(new Shapes().Drum(V(0, 0, 0), V(0, 0.95, 0), 0.030f, 0.030f, new Color("f1ecdf"), 10).Ball(V(0, 0.98, 0), V(0.045, 0.045, 0.045), new Color("b3262c"), 10, 6).Stand(Vector3.Zero), At(x, 2.9f));
		var rope = Put(new Cord(0.016f, new Color("b3262c")));
		scene.Acts.Add(_ => rope.Run([V(-8.0, 0.80, 2.9), V(-6.6, 0.64, 2.9), V(-5.2, 0.86, 2.9), V(-3.8, 0.64, 2.9), V(-2.4, 0.86, 2.9), V(-1.0, 0.64, 2.9), V(0.4, 0.86, 2.9)]));
		var groom = Works(scene, party.Groom, At(1.55f, 3.5f, -112), "folded");
		groom.TurnHead(0, 0);
		Works(scene, party.Hand(Job.Trainer, "assistant"), At(2.35f, 3.2f, -100), "hips");
		return scene;
	}

	/// <summary>Forty years on a lawn, and somebody who is off to a boat.</summary>
	private Scene EverythingMustGo(Party party)
	{
		var scene = Posed(V(0.0, 1.75, 14.4), V(0.0, 0.92, 5.2), 26);
		Row(scene, party, door => (0.12f, 0.35f - 0.14f * door));
		Put("wheelbarrow", At(-3.85f, 4.7f, 38), _yard.Colours);
		Put(Stuff.Trunk(new Color("7a2433")), At(-1.95f, 5.0f, 8));
		Put(Stuff.Radio(new Color("4a6a86")), At(-2.15f, 5.0f, 14, 0.50f));
		Put("lantern", At(-1.62f, 5.0f, 0, 0.50f), _yard.Colours);
		Put("saddle_rack", At(-0.55f, 5.1f, -12), _yard.Colours);
		Put("saddle_rack", At(0.75f, 5.0f, 10), _yard.Colours);
		Put(Stuff.Chair(), At(1.95f, 5.3f, -18));
		Put(Stuff.Lifebelt(), new Transform3D(new Basis(Vector3.Up, -0.32f) * new Basis(Vector3.Right, -0.22f), V(1.93, 0.78, 5.12)));
		for (var i = 0; i < 4; i++)
			Put("bucket", At(-0.95f + 0.62f * i + (i > 1 ? 1.7f : 0), 6.25f + 0.05f * (i % 2), 40 * i), _yard.Colours);
		var buyer = Works(scene, party.Hand(Job.Trainer, "assistant"), At(-3.05f, 6.35f, 128), "hips");
		buyer.TurnHead(0, 0);
		var seller = Works(scene, party.Hand(Job.Trainer, "seller") with { Woman = false, Skirt = false, Age = 0.95f, Hair = "#e4e0d6", Beard = 0.9f, Cut = HairCut.Short, Hat = Hat.Cap, HatColour = "#f1ecdf", Jacket = true, Tweed = false, Coat = "#2c3d5c", Shirt = "#f1ece0", Weave = Weave.Stripes, Thread = "#3a567f", Tie = false, Legs = "#e6dfcc" }, At(3.15f, 5.2f, -28), "wave", 0.9);
		seller.Beam(1);
		return scene;
	}

	/// <summary>All of them, at once.</summary>
	private Scene TwentyTwo(Party party)
	{
		var scene = Posed(V(0.4, 1.95, 11.0), V(0.0, 1.10, 2.2), 27);
		Row(scene, party, door => door switch { 2 => (0.92f, 0.10f), 3 => (0.80f, -0.12f), 1 => (0.20f, 0.5f), 4 => (0.20f, -0.5f), _ => (0.05f, 0) });
		string[] shirts = ["#d9574a", "#e0b24a", "#4f7fa8", "#5f9a63", "#e8e0cf", "#d98a94", "#7a6bb0", "#e07f3c"];
		string[] doing = ["stand", "point", "stand", "wave", "stand", "clap", "hips", "stand", "folded"];
		for (var i = 0; i < 22; i++)
		{
			var row = i < 8 ? 0 : i < 15 ? 1 : 2;
			var place = i - row switch { 0 => 0, 1 => 8, _ => 15 };
			var (x, z) = (-2.15f + place * 0.62f + row * 0.22f + 0.07f * Mathf.Sin(i * 5.1f), 2.35f + row * 0.72f + 0.09f * Mathf.Cos(i * 3.3f));
			var base_ = party.Hand(Job.Groom, $"child {i}");
			var child = Works(scene, base_ with
			{
				Height = 0.62f + 0.07f * Mathf.Abs(Mathf.Sin(i * 2.3f)), Head = 1.30f, Age = 0, Beard = 0, Moustache = false, Vest = false, Jacket = false, Tie = false, Boots = false, Cut = base_.Woman ? HairCut.Bob : HairCut.Short,
				Skirt = base_.Woman && i % 3 == 0, Hat = i % 4 == 1 ? Hat.Cap : Hat.None, HatColour = shirts[(i + 3) % shirts.Length], Shirt = shirts[i * 5 % shirts.Length], Weave = i % 3 == 0 ? Weave.Stripes : Weave.Plain, Thread = "#f1ece0", Legs = i % 2 == 0 ? "#3d4a63" : "#6b5f48",
			}, At(x, z, i is 17 or 20 ? 20 : i == 12 ? 95 : 180 + 16 * Mathf.Sin(i * 1.7f) - x * 9), doing[i % doing.Length], i * 0.37);
			child.Beam(1);
			if (i % 2 == 0)
				child.AddChild(Moved(Stuff.Satchel(new Color(shirts[(i + 5) % shirts.Length])), V(0, 0.80, -0.16)));
		}
		Works(scene, party.Hand(Job.Owner, "teacher") with { Woman = true, Skirt = true, Hat = Hat.None, Cut = HairCut.Bun, Jacket = false, Shirt = "#f1ece0", Weave = Weave.Plain, Legs = "#5b6f8a", Age = 0.5f }, At(3.10f, 3.1f, -118), "talk", 0.8).Beam(0.5f);
		Works(scene, party.Groom, At(-2.95f, 1.7f, 74), "hips").Beam(0.7f);
		return scene;
	}

	private static Node3D Moved(Node3D thing, Vector3 to)
	{
		thing.Position = to;
		return thing;
	}

	/// <summary>All day on the backstretch, with a gap at ten.</summary>
	private Scene GapAtTen(Party party)
	{
		var scene = Posed(V(0.0, 1.65, 15.6), V(0.05, 1.08, 4.4), 27);
		Row(scene, party, door => (0.10f, 0.3f - 0.12f * door));
		Put(Stuff.Van(new Color("ece6d6"), new Color("4f8a72")), At(2.55f, 3.6f, 118));
		var vet = Works(scene, party.Hand(Job.Groom, "vet") with { Shirt = "#5d8580", Weave = Weave.Plain, Vest = false, Hat = Hat.None, Legs = "#5d8580", Boots = false }, At(-0.45f, 6.1f, -58), "cup");
		Has(scene, vet, Stuff.Clipboard(), "cup", Read(42));
		scene.Acts.Add(_ => vet.TurnHead(0, 0.28f));
		Put(Stuff.Trunk(new Color("4f8a72")), At(0.45f, 6.4f, 24)).Scale = Vector3.One * 0.62f;
		var horse = Stands(scene, party.InHand(3), At(-3.6f, 5.2f, 76), "stand", _ => (0.30f, 0.12f));
		Holds(scene, horse, party.Groom, left: true, turn: 1.5f);
		return scene;
	}

	/// <summary>Eleven at night, and everybody is up.</summary>
	private Scene SomebodysWedding(Party party)
	{
		var scene = Posed(V(11.4, 1.25, 15.8), V(6.9, 3.60, 0), 35);
		Row(scene, party, door => (-0.16f, door % 2 == 0 ? 0.55f : -0.55f));
		foreach (var (x, y, wide, color, seed) in new[] { (1.6f, 6.4f, 2.7f, "ffc23c", 2), (7.3f, 4.7f, 1.35f, "ff6fae", 4), (11.0f, 5.7f, 2.5f, "ff5a3a", 1), (14.4f, 4.2f, 1.25f, "4fb4ff", 3) })
			Put(Burst(wide, new Color(color), seed)).Position = V(x, y, -15);
		var horse = Stands(scene, party.InHand(4), At(6.9f, 5.4f, -96), "alert", _ => (-0.22f, 0.35f));
		Holds(scene, horse, party.Groom, left: true, turn: 1.6f);
		var hand = Works(scene, party.Hand(Job.Trainer, "assistant") with { Hat = Hat.None }, At(9.3f, 5.2f, 158), "hips");
		scene.Acts.Add(_ => hand.TurnHead(-0.2f, -0.5f));
		Put(new OmniLight3D { Position = V(6.4, 2.6, 7.4), LightColor = new Color("ffb45e"), LightEnergy = 2.4f, OmniRange = 9, LightVolumetricFogEnergy = 0.4f });
		return scene;
	}

	/// <summary>What has only light and colour, and no outline in the print.</summary>
	private static StandardMaterial3D Glows(float much) => new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color(much, much, much, 0.98f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, DisableFog = true };

	/// <summary>A rocket as it bursts: drops of light on their way out, each with a tail.</summary>
	private static MeshInstance3D Burst(float wide, Color color, int seed)
	{
		var sparks = new Shapes();
		const int many = 64;
		for (var i = 0; i < many; i++)
		{
			var up = 1 - 2 * (i + 0.5f) / many;
			var turn = i * 2.39996f + seed;
			var way = new Vector3(Mathf.Sqrt(1 - up * up) * Mathf.Cos(turn), up, Mathf.Sqrt(1 - up * up) * Mathf.Sin(turn));
			var far = wide * (0.80f + 0.20f * Mathf.Abs(Mathf.Sin(i * 7.7f)));
			var fall = Vector3.Down * wide * 0.10f;
			sparks.Beam(way * far * 0.42f, way * far * 0.75f + fall * 0.4f, wide * 0.016f, color).Beam(way * far * 0.75f + fall * 0.4f, way * far + fall, wide * 0.028f, color.Lightened(0.5f));
		}
		return sparks.Stand(Vector3.Zero, Glows(1.1f));
	}

	/// <summary>It refuses to leave, and the nervous one has stopped pacing.</summary>
	private Scene MovedIn(Party party)
	{
		var scene = Posed(V(0.65, 1.45, 8.8), V(0.45, 1.20, 1.4), 27);
		Row(scene, party, door => door switch { 2 => (0.62f, 0.36f), 3 => (0.12f, -0.55f), _ => (0.08f, 0.45f - 0.18f * door) });
		Bales((0.05f, 1.95f, -8, 0));
		var goat = Put(Stuff.Goat(), At(0.12f, 1.92f, -86, 0.46f));
		goat.Scale = Vector3.One * 1.12f;
		var groom = Works(scene, party.Groom, At(2.35f, 2.5f, -84), "hips");
		groom.Beam(0.3f);
		scene.Acts.Add(_ => groom.TurnHead(0.05f, 0.12f));
		return scene;
	}

	/// <summary>For a month, on both sides.</summary>
	private Scene NameOnTheBlanket(Party party)
	{
		var scene = Posed(V(0.4, 1.40, 13.0), V(0.5, 1.08, 4.6), 27);
		var horse = Stands(scene, party.InHand(5), At(0.35f, 4.6f, -90), "stand", _ => (0.08f, 0.30f));
		var blanket = Put(Stuff.Blanket(new Color("f0c93f"), new Color("a8292f"), "GOOD OATS"));
		scene.Acts.Add(_ => blanket.Transform = horse.Transform);
		Holds(scene, horse, party.Groom, left: true, turn: 1.5f);
		var agent = Works(scene, party.Hand(Job.Owner, "feed company") with { Woman = false, Skirt = false, Cut = HairCut.Short, Jacket = true, Tie = true, Band = "#a8292f", Coat = "#a8292f", Legs = "#e6dfcc", Shirt = "#f4efe4", Hat = Hat.Fedora, HatColour = "#e6d9b0" }, At(2.75f, 5.3f, -60), "point");
		agent.Beam(1);
		Works(scene, party.Hand(Job.Trainer, "assistant"), At(3.65f, 4.8f, -78), "folded");
		return scene;
	}

	/// <summary>A quiet week, or more work: it depends whom you ask.</summary>
	private Scene GroomAgainstRider(Party party)
	{
		var scene = Posed(V(0.0, 1.60, 10.2), V(0.0, 1.32, 1.8), 27);
		Row(scene, party, door => (0.10f + 0.10f * (door % 2), door < 3 ? 0.35f : -0.35f));
		Works(scene, party.Groom, At(-1.15f, 3.0f, 78), "folded");
		Works(scene, party.Afoot(1), At(1.15f, 3.0f, -52), "point");
		var trainer = Works(scene, party.Hand(Job.Trainer, "assistant"), At(0.02f, 4.1f, 180), "hips");
		scene.Acts.Add(_ => trainer.TurnHead(0.35f, 0));
		Bales((-3.1f, 2.0f, 6, 0), (-3.0f, 2.05f, -4, 0.462f));
		return scene;
	}

	/// <summary>The end of the row, if you move fast.</summary>
	private Scene RoomForOneMore(Party party)
	{
		var scene = Posed(V(3.6, 1.55, 9.4), V(4.35, 1.35, 1.2), 28);
		Row(scene, party, door => (0.06f, -0.55f + 0.05f * door), 5);
		// Bedding and a bucket stand ready for whoever it will be.
		Bales((7.55f, 1.35f, -14, 0), (7.50f, 1.32f, 6, 0.462f), (5.25f, 0.98f, 3, 0));
		Put("bucket", At(5.25f, 0.98f, 30, 0.462f), _yard.Colours);
		var man = Works(scene, party.Hand(Job.Official, "stall man") with { Woman = false, Skirt = false, Cut = HairCut.Short, Jacket = false, Tie = true, Vest = true, Coat = "#4c3a2a", Hat = Hat.FlatCap, HatColour = "#6b5f4c", Shirt = "#e6e0d2" }, At(4.55f, 2.25f, 118), "point");
		man.Beam(0.4f);
		var trainer = Works(scene, party.Hand(Job.Trainer, "assistant"), At(2.75f, 2.75f, 96), "folded");
		trainer.TurnHead(0, 0);
		return scene;
	}

	/// <summary>Soup, and talk about horses. Not all of them are discreet.</summary>
	private Scene SlowDay(Party party)
	{
		var middle = V(0, 0.18, 21);
		var scene = Posed(middle + V(0.1, 1.72, 7.8), middle + V(0.05, 1.24, 0.8), 27);
		var silks = Game.Content.Barns.Select(b => b.Silks).ToList();
		Put(Stuff.JocksRoom(silks), new Transform3D(Basis.Identity, middle));
		Put(Stuff.Soup(), new Transform3D(Basis.Identity, middle + V(0, 0, 2.1)));
		foreach (var (x, z, turn, rider, wears, clip) in new[] { (-1.02f, 1.34f, 12f, 0, 1, "sit"), (-0.12f, 1.28f, -4f, 3, 4, "sit"), (0.82f, 1.34f, -20f, 5, 5, "sit"), (1.98f, 1.75f, -62f, 7, 2, "talk") })
		{
			if (clip == "sit")
				Put(Stuff.Chair(), new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(turn)), middle + V(x, 0, z)));
			var colours = silks[wears % silks.Count];
			Works(scene, party.Afoot(rider) with { Hat = Hat.None, Silks = colours, Legs = "#f1ece0", Shoes = "#1b1310" }, new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(turn)), middle + V(x, 0, z)), clip, rider * 0.7).Beam(0.8f);
		}
		var visitor = Works(scene, party.Hand(Job.Trainer, "assistant"), new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(74)), middle + V(-1.98, 0, 1.75)), "cup", 0.4);
		Has(scene, visitor, Stuff.Mug(new Color("e8e2d2")), "cup", p => new Transform3D(Basis.Identity, p.Limb("Hand.R").Origin + new Vector3(0, -0.01f, 0.085f)));
		Vapour.Steam(_ => new Transform3D(Basis.Identity, middle + V(0.32, 1.02, 2.2)), new Vector3(0.20f, 0.02f, 0.20f), 22, 0.26f, 0.42f, 0.80f, 2.0);
		return scene;
	}

	/// <summary>Nobody ran today. The horses are asleep by nine.</summary>
	private Scene AsleepByNine(Party party)
	{
		var scene = Posed(V(1.6, 1.60, 8.8), V(0.2, 1.32, 0.9), 29);
		Row(scene, party, door => (0.80f + 0.10f * (door % 2), 0.12f * (door % 3 - 1)), 4);
		Bales((2.75f, 1.75f, 10, 0));
		Put(Stuff.Cat(), At(2.70f, 1.75f, 24, 0.455f));
		Put(new OmniLight3D { Position = V(1.2, 2.4, 3.4), LightColor = new Color("ffb45e"), LightEnergy = 1.6f, OmniRange = 7, LightVolumetricFogEnergy = 0.3f });
		return scene;
	}
}

public sealed partial class TrackPlace
{
	private Scene Letter(string which, Party party) => which switch
	{
		"track_super" => BigHarrow(party),
		"clinic" => MeasuringStride(party),
		_ => null,
	};

	/// <summary>One free afternoon, and you are the committee.</summary>
	private Scene BigHarrow(Party party)
	{
		var at = Home + 90;
		var scene = new Scene { Still = 1, Mist = 0.4f, Camera = _ => new View(At(at + 3.6, Width - 1.2, 1.55), At(at + 0.35, 9.6, 1.12), 33) };
		var place = Ground(at - 1.6, 9.4) * new Transform3D(new Basis(Vector3.Up, -0.30f), Vector3.Zero);
		Put(Stuff.Tractor()).Transform = place;
		Put(Stuff.Harrow()).Transform = place * new Transform3D(Basis.Identity, new Vector3(0, 0, -1.55f));
		var chief = Works(scene, party.Hand(Job.Official, "superintendent") with { Woman = false, Skirt = false, Cut = HairCut.Short, Jacket = false, Tie = false, Vest = true, Coat = "#b5562f", Boots = true, Legs = "#57503f", Hat = Hat.Cap, HatColour = "#3f7148", Shirt = "#d9d2bf" }, Beside(at + 1.9, 11.2, -52), "point");
		chief.Beam(0.5f);
		var trainer = Works(scene, party.Hand(Job.Trainer, "assistant"), Beside(at + 3.35, 10.9, 178), "folded");
		trainer.TurnHead(0, 0);
		Works(scene, party.Hand(Job.Trainer, "second trainer"), Beside(at + 4.1, 11.7, 196), "hips");
		return scene;
	}

	/// <summary>Poles to read it from, and somebody who writes it down.</summary>
	private Scene MeasuringStride(Party party)
	{
		var at = Home + 120;
		var scene = new Scene { Still = 1, Mist = 0.5f, Camera = _ => new View(At(at + 0.4, Width - 1.5, 1.50), At(at + 0.3, 8, 1.18), 31) };
		for (var i = -4; i <= 4; i++)
			Put(Stuff.Rod()).Transform = Beside(at + i * 1.5, 6.3, 0);
		Jogs(scene, party, 1, at - 3.7, 8.0, 3.6, true, false);
		Put(Stuff.Measure()).Transform = Beside(at + 2.75, 11.6, 122);
		var one = Works(scene, party.Hand(Job.Official, "science") with { Woman = true, Skirt = false, Cut = HairCut.Bun, Jacket = true, Tie = false, Coat = "#f1ece0", Legs = "#3d4a63", Hat = Hat.None, Shirt = "#7ea0b8" }, Beside(at + 3.35, 11.9, 118), "cup");
		Has(scene, one, Stuff.Clipboard(), "cup", Read(42));
		scene.Acts.Add(_ => one.TurnHead(0, 0.25f));
		Works(scene, party.Hand(Job.Photographer, "student") with { Vest = false, Jacket = true, Coat = "#f1ece0", Hat = Hat.None, Beard = 0.5f }, Beside(at - 3.1, 10.9, 62), "point").Beam(0.6f);
		return scene;
	}
}
