using System;
using System.Linq;
using Godot;
using HorseGame.Figures;
using HorseGame.Race;

namespace HorseGame.Mornings;

/// <summary>What the cards look like that are played round the barn. Each follows the line that is written on its card.</summary>
public sealed partial class YardPlace
{
	protected override Scene Make(string card, Party party)
	{
		if (card.StartsWith("letters/"))
			return Letter(card[8..], party);
		if (card.StartsWith("barns/"))
			return Barn(card[6..], party);
		_yard.Without([.. party.Horses.Select(h => h.Id)]);
		_yard.Night(card is "early_start" or "film_study");
		_yard.Clear(card is "race_routine" or "quiet_morning" or "feed_program" or "point_for_race" or "pedigree_study" or "film_study" or "repeat_dose" or "favourite_groom" or "rider_up");
		return card switch
		{
			"massage" => Bodywork(party),
			"farrier" => NewShoes(party),
			"vet_scan" => SecondOpinion(party),
			"bran_mash" => Mash(party),
			"ice_bandages" => ColdLegs(party),
			"swim" => Swim(party),
			"turnout" => TurnedOut(party),
			"race_routine" => WalkOver(party),
			"quiet_morning" => NoVisitors(party),
			"favourite_groom" => LeftPocket(party),
			"feed_program" => ElevenRecipes(party),
			"point_for_race" => CircleTheDate(party),
			"pedigree_study" => ThreeGenerations(party),
			"film_study" => Again(party),
			"extra_set" => TwoAndAThermos(party),
			"early_start" => LightsOn(party),
			"bloodstock_agent" => TwoYouShouldSee(party),
			"owners_breakfast" => Eggs(party),
			"repeat_dose" => TheOtherOne(party),
			"rider_up" => Acquainted(party),
			_ => Graze(party),
		};
	}

	// ---- Care ----

	/// <summary>Out on the good grass, with somebody at the other end of the shank who has nowhere to be.</summary>
	private Scene Graze(Party party)
	{
		var scene = new Scene { Cues = [(0.3, "munch", 0.6f), (2.3, "munch", 0.5f)], Camera = t => new View(V(-3.4 + 0.16 * t, 1.15, 15.6), V(-0.62, 1.10, 7.4), 24.5f) };
		var horse = Stands(scene, party.InHand(0), At(1.0f, 7.4f, -104), "stand", t => (1.72f + Sway(t, 1.7, 0.06), Sway(t, 0.8, 0.16)));
		var groom = Works(scene, party.Groom, At(-2.35f, 6.7f, 62), "hold");
		var shank = Put(new Strap());
		scene.Acts.Add(_ => shank.Span(horse.Bit(false), groom.Transform * groom.Limb("Hand.R").Origin, 0.16f));
		Breathes(horse, 3.1);
		return scene;
	}

	/// <summary>Good hands along the topline, and a horse that is half asleep.</summary>
	private Scene Bodywork(Party party)
	{
		var scene = new Scene { Cues = [(1.9, "snort", 0.6f)], Camera = t => new View(V(-2.4 - 0.12 * t, 1.75, 11.0), V(0.0, 1.22, 4.6), 26) };
		var horse = Stands(scene, party.InHand(0), At(0.3f, 4.6f, -96), "stall", t => (0.62f + Sway(t, 0.9, 0.05), 0.05f));
		Works(scene, party.Hand(Job.Groom, "hands") with { Hat = Hat.None, Shirt = "#e8e2d2", Weave = Weave.Plain }, At(0.62f, 3.74f, 6), "rub");
		Breathes(horse, 4.2, start: 0.4);
		return scene;
	}

	/// <summary>A forefoot between the farrier's knees, the rasp going.</summary>
	private Scene NewShoes(Party party)
	{
		var scene = new Scene { Cues = [(0.5, "nail", 0.5f), (1.1, "nail", 0.45f), (1.7, "nail", 0.5f)], Camera = t => new View(V(-1.9, 1.3, 11.5 - 0.10 * t), V(-0.42, 1.08, 4.6), 27) };
		var horse = Stands(scene, party.InHand(0), At(0.4f, 4.6f, -90), "shod", t => (0.10f, 0.35f * Mathf.SmoothStep(0.8f, 1.8f, (float)t)));
		var farrier = Works(scene, party.Hand(Job.Groom, "farrier") with { Vest = true, Coat = "#54371f", Legs = "#5d3f28", Shirt = "#8f3a34", Weave = Weave.Checks, Thread = "#2a2422" }, Transform3D.Identity, "shoe");
		// The hoof decides where the knees are.
		scene.Acts.Add(_ => farrier.Transform = new Transform3D(horse.Basis.Orthonormalized() * new Basis(Vector3.Up, Mathf.Pi), (horse.Limb("HoofF.L").Origin * new Vector3(1, 0, 1)) + horse.Basis.Z * 0.24f));
		Put(Stuff.Anvil(), At(-1.95f, 5.35f, 24));
		Holds(scene, horse, party.Groom, left: false);
		Breathes(horse, 3.6, start: 0.2);
		return scene;
	}

	/// <summary>The vet down at a foreleg with the pictures of it.</summary>
	private Scene SecondOpinion(Party party)
	{
		var scene = new Scene { Cues = [(0.5, "click", 0.4f), (2.4, "snort", 0.5f)], Camera = t => new View(V(-3.6, 1.15, 10.2 - 0.08 * t), V(-0.45, 1.0, 4.5), 28) };
		var horse = Stands(scene, party.InHand(0), At(0.5f, 4.5f, -82), "stand", _ => (0.55f, -0.35f));
		Works(scene, party.Hand(Job.Groom, "vet") with { Shirt = "#5d8580", Weave = Weave.Plain, Vest = false, Hat = Hat.None, Legs = "#5d8580", Boots = false }, At(-0.95f, 5.25f, 128), "kneel");
		Put(Stuff.Scanner(), At(-2.05f, 5.9f, -10));
		Holds(scene, horse, party.Groom, left: false);
		Breathes(horse, 3.4, start: 0.3);
		return scene;
	}

	/// <summary>Everyone hears the bucket.</summary>
	private Scene Mash(Party party)
	{
		var scene = new Scene { Cues = [(0.2, "hoof_step", 0.3f), (2.2, "snort", 0.6f)], Camera = t => new View(V(-6.2 + 0.2 * t, 1.5, 5.6), V(0.1 + 0.55 * t, 1.38, 0.4), 34) };
		var groom = Walks(scene, party.Groom, Line(V(-2.6, 0, 1.75), V(6, 0, 1.75)), 1.15, "carry");
		var bucket = Bucket(scene, groom, _yard.Colours);
		Vapour.Steam(_ => bucket.Transform.Translated(new Vector3(0, 0.36f, 0)), new Vector3(0.24f, 0.04f, 0.24f), 26, 0.34f, 0.52f, 0.95f, 2.0);
		for (var i = 0; i < Math.Min(party.Horses.Count + party.Others.Count, 5); i++)
		{
			var place = i;
			InStall(scene, party, i, i, t => (Sway(t, 1.3, 0.06, place) - 0.05f, -0.55f + 0.16f * (float)t), "alert", 14);
		}
		_yard.Empty();
		return scene;
	}

	/// <summary>Cold water on the legs, and steam off a back that has just come in from work.</summary>
	private Scene ColdLegs(Party party)
	{
		var scene = new Scene { Cues = [(1.7, "snort", 0.6f)], Mist = 0.8f, Camera = t => new View(V(3.2 - 0.10 * t, 1.55, 1.9), V(0.35, 1.38, 9.4), 30), Easel = _ => new View(V(2.05, 1.28, 4.0), V(0.30, 1.42, 9.6), 27) };
		Put(Stuff.WashRack(_yard.Colours), At(0.5f, 8.2f));
		var horse = Stands(scene, party.InHand(0), At(0.75f, 10.0f, 180 + 24, 0.07f), "stand", t => (0.30f + Sway(t, 0.7, 0.05), 0.22f));
		horse.Soak(0.85f, 0);
		var groom = Works(scene, party.Groom, At(-0.62f, 8.55f, 62), "hose");
		Vector3 Hand() => groom.Transform * groom.Limb("Hand.R").Origin + groom.Transform.Basis.Z * 0.10f;
		Hose(scene, Hand, V(-0.95, 0.10, 8.7), V(-1.1, 0.10, 9.6), V(0.2, 0.10, 11.0), V(1.6, 0.10, 11.4), V(2.2, 1.28, 11.5));
		Jet(scene, Hand, () => horse.Limb("HoofF.R").Origin + new Vector3(0, 0.34f, 0));
		// The heat of the work goes off its back.
		Vapour.Steam(_ => horse.Transform.Translated(new Vector3(0, 1.52f, 0)), new Vector3(0.44f, 0.16f, 1.45f), 40, 0.34f, 0.42f, 0.34f, 2.6);
		Breathes(horse, 2.4);
		return scene;
	}

	/// <summary>Round the island on a long lead, all lungs.</summary>
	private Scene Swim(Party party)
	{
		var middle = V(0, 0, 27);
		const float way = 3.95f;
		const double pace = 0.95;
		var scene = new Scene { Cues = [(0.7, "snort", 0.7f), (2.6, "snort", 0.6f)], Seconds = 4.2, Mist = 0.7f, Camera = t => new View(middle + V(1.6 - 0.12 * t, 1.62, -8.4), middle + V(0.15 - 0.30 * t, 0.86, -2.9), 32) };
		Put(Stuff.Pool(), new Transform3D(Basis.Identity, middle));
		var water = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Mornings/pool.gdshader") };
		Put(new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * (Stuff.PoolOut * 2 + 0.1f), SubdivideWidth = 0, SubdivideDepth = 0 }, Position = middle + Vector3.Up * Stuff.PoolLevel, MaterialOverride = water, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		// Round it goes, to the right as we see it.
		Transform3D On(double gone, float radius, float up)
		{
			var turn = (float)(0.50 - gone / way);
			return new Transform3D(new Basis(Vector3.Up, -turn - Mathf.Pi / 2), middle + new Vector3(Mathf.Sin(turn) * radius, up, -Mathf.Cos(turn) * radius));
		}
		var horse = Goes(scene, party.InHand(0), gone => On(gone, way, Stuff.PoolLevel - 1.44f + 0.025f * Mathf.Sin((float)gone * 6)), pace, trot: true, low: -0.10f);
		var groom = Walks(scene, party.Groom, gone => On(gone, 1.30f, Stuff.PoolRim) * new Transform3D(new Basis(Vector3.Up, -0.55f), Vector3.Zero), pace, "lead");
		var shank = Put(new Strap());
		scene.Acts.Add(time =>
		{
			shank.Span(horse.Bit(true), groom.Transform * groom.Limb("Hand.R").Origin, 0.30f);
			var chest = horse.Transform * new Vector3(0, 0, 0.55f);
			water.SetShaderParameter("swimmer", new Vector4(chest.X, chest.Z, horse.Basis.Z.X / horse.Height, horse.Basis.Z.Z / horse.Height));
			water.SetShaderParameter("clock", (float)time);
		});
		horse.Soak(0.9f, 0);
		// It is warmer than the morning.
		Vapour.Steam(_ => new Transform3D(Basis.Identity, middle + Vector3.Up * (Stuff.PoolLevel + 0.05f)), new Vector3(10.5f, 0.05f, 10.5f), 44, 0.80f, 0.16f, 0.17f, 4.4);
		Breathes(horse, 1.15, pace, 0.2);
		return scene;
	}

	/// <summary>A field, a friend over the fence, and nothing on.</summary>
	private Scene TurnedOut(Party party)
	{
		const float line = 17.4f;
		var scene = new Scene { Hooves = 0.12f, Ground = "turf", Camera = t => new View(V(1.4 - 0.45 * t, 1.12, 7.2), V(1.9 - 1.15 * t, 1.22, 16), 31) };
		for (var i = -8; i < 9; i++)
			Put(_yard.Fence, At(i * 3, line), _yard.Colours);
		var loose = HorseFigure.Create(party[0].Look);
		Goes(scene, loose, gone => At(4.6f - (float)gone, line - 3.1f + 0.35f * Mathf.Sin((float)gone * 0.5f), -90 + 6 * Mathf.Cos((float)gone * 0.5f)), 3.3, trot: true, low: -0.16f, aside: 0.12f);
		Breathes(loose, 0.9, 3.3);
		var friend = Stands(scene, HorseFigure.Create(party[1].Look), At(1.75f, line + 0.95f, 180 - 14), "alert", t => (-0.02f, -0.10f + 0.28f * (float)t));
		Breathes(friend, 2.9, start: 0.5);
		return scene;
	}

	/// <summary>Same groom, same time, same way.</summary>
	private Scene WalkOver(Party party)
	{
		var scene = new Scene { Seconds = 4.2, Hooves = 0.08f, Camera = t => new View(V(6.4 + 0.65 * t, 1.42, 6.2), V(-0.2 + 1.15 * t, 1.28, 1.9), 29) };
		var horse = Goes(scene, party.Bridled(0), Line(V(-1.6, 0, 1.75), V(9, 0, 2.3)), 1.45);
		Leads(scene, horse, party.Groom, 1.45);
		Breathes(horse, 1.8, 1.45);
		return scene;
	}

	/// <summary>The wireless low, and nobody comes.</summary>
	private Scene NoVisitors(Party party)
	{
		var scene = new Scene { Cues = [(0.8, "munch", 0.5f), (2.8, "munch", 0.4f)], Seconds = 4.2, Camera = t => new View(V(7.9 - 0.16 * t, 1.62, 4.7), V(2.9 - 0.10 * t, 0.98, 0.9), 32) };
		_yard.Empty();
		for (var i = 0; i < 5; i++)
		{
			var place = i;
			InStall(scene, party, i, 4 - i, t => (0.62f + 0.13f * (place % 3) + Sway(t, 0.5, 0.05, place * 1.3), 0.20f - 0.13f * (place % 3)), turn: 18 - 9 * (i % 3));
		}
		Bales((5.05f, 2.05f, 12, 0), (6.05f, 2.25f, -10, 0));
		Put(Stuff.Radio(new Color("7a2433")), At(4.82f, 2.08f, 24, 0.455f));
		Put(Stuff.Cat(), At(5.72f, 2.24f, 34, 0.455f));
		return scene;
	}

	/// <summary>It knows which pocket.</summary>
	private Scene LeftPocket(Party party)
	{
		var scene = new Scene { Cues = [(1.0, "munch", 0.6f)], Camera = t => new View(V(-1.15 + 0.10 * t, 1.55, 8.3), V(0.42, 1.36, 4.7), 26) };
		var horse = Stands(scene, party.InHand(0), At(2.35f, 4.35f, -84), "stand", t => (0.74f + Sway(t, 3.1, 0.035), 0.10f + Sway(t, 2.3, 0.05)));
		var groom = Works(scene, party.Groom, Transform3D.Identity, "stand");
		horse.Rest("stand", 0, 0.74f, 0.10f);
		var pocket = horse.Nose.Origin;
		groom.Transform = At(pocket.X - 0.17f, pocket.Z + 0.03f, 14);
		groom.Beam(0.9f);
		scene.Acts.Add(time => groom.TurnHead(0.50f, 0.30f + Sway(time, 1.1, 0.05)));
		Breathes(horse, 2.8, start: 0.6);
		return scene;
	}

	/// <summary>All of it on the board.</summary>
	private Scene ElevenRecipes(Party party)
	{
		var scene = new Scene { Cues = [(0.5, "page", 0.5f), (2.2, "munch", 0.4f)], Camera = t => new View(V(-1.5 + 0.12 * t, 1.72, 9.6), V(0.42, 1.04, 2.4), 27) };
		_yard.Empty();
		for (var i = 0; i < 5; i++)
		{
			var place = i;
			InStall(scene, party, i, i, t => (0.10f + Sway(t, 1.1, 0.07, place), Mathf.Clamp((2.4f - place) * 0.25f, -0.5f, 0.5f)), "alert", (2.4f - i) * 9);
		}
		string[] names = [.. party.Horses.Concat(party.Others).Select(h => h.Name.Split(' ')[^1])];
		Put(Stuff.Recipes([.. names]), At(1.62f, 3.3f, -14));
		Works(scene, party.Groom, At(0.10f, 3.35f, 66), "point");
		for (var i = 0; i < 5; i++)
			Put("bucket", At(-2.9f + i * 0.62f, 4.35f + 0.05f * (i % 2), 30 * i), _yard.Colours);
		return scene;
	}

	// ---- Office ----

	/// <summary>Over the shoulder, at the date with the ring round it.</summary>
	private Scene CircleTheDate(Party party)
	{
		var scene = new Scene { Cues = [(0.6, "page", 0.6f)], Camera = t => new View(V(-1.72 + 0.05 * t, 1.95, 4.45), V(-0.72, 1.30, 1.6), 35) };
		var door = 2;
		_yard.Empty();
		InStall(scene, party, 0, door, t => (0.28f + Sway(t, 0.8, 0.05), 0.12f), "alert", 10);
		var outfit = party.Hand(Job.Trainer, "assistant");
		var trainer = Works(scene, outfit, At(_yard.X(door) + 0.72f, 2.35f, 180 + 28), "cup");
		Has(scene, trainer, Stuff.Book(), "cup", Read(38, 0.02f));
		scene.Acts.Add(_ => trainer.TurnHead(0.05f, 0.34f));
		return scene;
	}

	/// <summary>A pencil over a page on a bale, and somebody whose family it is looks on.</summary>
	private Scene ThreeGenerations(Party party)
	{
		var scene = new Scene { Cues = [(0.5, "page", 0.6f)], Camera = t => new View(V(-1.9 + 0.08 * t, 2.15, 5.7), V(0.52, 0.98, 1.7), 26) };
		_yard.Empty();
		InStall(scene, party, 0, 3, t => (0.72f + Sway(t, 0.9, 0.05), -0.30f), "stand", -16);
		Bales((0.72f, 2.35f, 4, 0));
		Put(Stuff.Pedigree(), new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(94)), V(0.72, 0.468, 2.35)));
		var reader = Works(scene, party.Hand(Job.Trainer, "assistant") with { Hat = Hat.None }, At(0.05f, 2.35f, 90), "kneel");
		Has(scene, reader, Stuff.Pencil(), "kneel", p => new Transform3D(new Basis(Vector3.Right, 0.6f), p.Limb("Hand.R").Origin + new Vector3(0, 0.02f, 0.09f)));
		InStall(scene, party, 1, 1, t => (0.05f, 0.35f), "stall", 12);
		return scene;
	}

	/// <summary>The third horse, once more.</summary>
	private Scene Again(Party party)
	{
		var scene = new Scene { Cues = [(0.1, "click", 0.7f)], Seconds = 4.4, Fill = 0.12f, Mist = 0.8f, Camera = t => new View(V(2.55 - 0.05 * t, 1.42, 5.35), V(0.10, 1.02, 1.55), 31) };
		_yard.Empty();
		InStall(scene, party, 0, 2, t => (0.12f + Sway(t, 0.7, 0.04), 0.22f), "alert", 14);
		InStall(scene, party, 1, 3, t => (0.30f + Sway(t, 0.6, 0.05), -0.35f), "stand", -14);
		var picture = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Mornings/replay.gdshader") };
		picture.SetShaderParameter("film", GD.Load<Texture2D>("res://assets/textures/replay.webp"));
		var (trunk, set) = (V(-0.75, 0, 2.15), V(-0.75, 0.50, 2.15));
		var turned = new Basis(Vector3.Up, Mathf.DegToRad(58));
		Put(Stuff.Trunk(_yard.Colours["Door"]), new Transform3D(turned, trunk));
		Put(Stuff.Television(picture), new Transform3D(turned, set));
		var glow = Put(new OmniLight3D { Position = set + turned.Z * 0.45f + Vector3.Up * 0.28f, LightColor = new Color("a9c8ee"), LightEnergy = 3.2f, OmniRange = 4.5f, OmniAttenuation = 1.4f, LightVolumetricFogEnergy = 0.4f });
		scene.Acts.Add(time =>
		{
			picture.SetShaderParameter("clock", (float)time);
			glow.LightEnergy = 3.2f + Sway(time, 17, 0.25) + Sway(time, 7.3, 0.35);
		});
		Bales((0.78f, 2.85f, -32, 0));
		Works(scene, party.Hand(Job.Trainer, "assistant"), At(0.62f, 2.72f, -122), "sit");
		Put(Stuff.Mug(new Color("e8e2d2")), At(1.12f, 3.02f, 200, 0.458f));
		return scene;
	}

	/// <summary>Two riders of their own, and coffee.</summary>
	private Scene TwoAndAThermos(Party party)
	{
		var scene = new Scene { Cues = [(1.6, "snort", 0.4f)], Camera = t => new View(V(-2.7 + 0.12 * t, 1.42, 9.6), V(0.05, 1.12, 4.0), 27) };
		Outfit Rider(int which) => party.Afoot(which);
		Bales((0.15f, 4.55f, 6, 0), (-0.95f, 4.5f, -8, 0));
		var one = Works(scene, Rider(1), At(-0.92f, 4.86f, 14), "sit");
		var two = Works(scene, Rider(2), At(1.05f, 4.35f, -34), "shelter", 1.1);
		Has(scene, two, Stuff.Mug(new Color(party.Silks.Main)), "shelter", p => new Transform3D(Basis.Identity, p.Limb("Hand.R").Origin + new Vector3(0, -0.01f, 0.085f)));
		Vapour.Steam(_ => new Transform3D(Basis.Identity, two.Transform * (two.Limb("Hand.R").Origin + new Vector3(0, 0.10f, 0.085f))), new Vector3(0.05f, 0.01f, 0.05f), 9, 0.17f, 0.30f, 0.75f, 1.5);
		Has(scene, one, Stuff.Mug(new Color("e8e2d2")), "sit", p => new Transform3D(Basis.Identity, p.Limb("Hand.L").Origin + new Vector3(-0.055f, -0.015f, 0.065f)), "Hand.L");
		Put(Stuff.Thermos(), At(0.20f, 4.60f, 30, 0.458f));
		// Their horses are ready.
		var waiting = Stands(scene, party.Saddled(0, -1), At(2.3f, 2.3f, -66), "stand", t => (0.22f + Sway(t, 0.7, 0.05), 0.15f), 0.6);
		Holds(scene, waiting, party.Groom, left: false);
		Breathes(waiting, 3.2, start: 0.7);
		return scene;
	}

	/// <summary>Four in the morning.</summary>
	private Scene LightsOn(Party party)
	{
		var scene = new Scene { Cues = [(1.2, "snort", 0.5f), (2.8, "munch", 0.4f)], Seconds = 4.2, Fill = 0.10f, Mist = 0.9f, Camera = t => new View(V(-7.4 + 0.16 * t, 1.62, 7.0), V(0.0 + 0.35 * t, 1.62, 0.6), 34) };
		_yard.Empty();
		for (var i = 0; i < 5; i++)
		{
			var place = i;
			InStall(scene, party, i, i, t => (0.06f + Sway(t, 0.9, 0.06, place), -0.35f + 0.06f * place), i % 2 == 0 ? "alert" : "stall", 10 - 5 * i);
		}
		var groom = Walks(scene, party.Groom with { Vest = true, Coat = "#3a4656" }, Line(V(-1.6, 0, 1.9), V(6, 0, 1.8)), 1.1, "carry");
		Bucket(scene, groom, _yard.Colours);
		return scene;
	}

	/// <summary>Not a word to anybody.</summary>
	private Scene TwoYouShouldSee(Party party)
	{
		var scene = new Scene { Cues = [(1.8, "snort", 0.5f)], Camera = t => new View(V(1.9, 1.62, 2.9), V(0.35 - 0.05 * t, 1.46, 8.2), 29) };
		var agent = Works(scene, party.Hand(Job.Owner, "agent") with { Woman = false, Skirt = false, Cut = HairCut.Short, Jacket = true, Coat = "#6a5a44", Tweed = true, Tie = true, Legs = "#4d4a44", Shirt = "#dfe4ea", Hat = Hat.Fedora, HatColour = "#7d6a50" }, At(1.15f, 6.3f, 168), "phone");
		Rings(scene, agent);
		scene.Acts.Add(time => agent.TurnHead(0.55f * (float)Math.Sin(Math.Max(0, time - 0.5) * 1.5), 0));
		foreach (var (horse, x, z, turn, who) in new[] { (0, -1.75f, 10.6f, 108f, "one"), (1, -3.9f, 13.6f, 100f, "two") })
		{
			var figure = Stands(scene, party.Stranger(horse), At(x, z, turn), "alert", t => (0.05f + Sway(t, 0.8, 0.05, horse), -0.2f), horse * 1.9);
			Holds(scene, figure, party.Hand(Job.Groom, who), left: horse == 0);
			Breathes(figure, 3.0 + horse * 0.4, start: horse);
		}
		return scene;
	}

	/// <summary>Eggs, optimism, and a cheque or two.</summary>
	private Scene Eggs(Party party)
	{
		var scene = new Scene { Cues = [(0.4, "coins", 0.12f), (1.9, "page", 0.4f)], Camera = t => new View(V(-2.7 + 0.12 * t, 1.62, 11.4), V(0.05, 1.10, 5.6), 27) };
		Put(Stuff.Breakfast(new Color(party.Silks.Main), new Color(party.Silks.Second)), At(0, 6.0f, 4));
		foreach (var (x, z, turn, who, clip) in new[] { (-1.24f, 6.05f, 78f, "owner one", "sit"), (1.26f, 5.95f, -74f, "owner two", "sit") })
		{
			Put(Stuff.Chair(), At(x, z, turn));
			Works(scene, party.Hand(Job.Owner, who), At(x, z, turn), clip, x + 2);
		}
		Works(scene, party.Hand(Job.Trainer, "assistant"), At(0.10f, 4.85f, 6), "talk");
		Vapour.Steam(_ => new Transform3D(Basis.Identity, V(0.16, 1.00, 6.06)), new Vector3(0.05f, 0.01f, 0.05f), 10, 0.18f, 0.32f, 0.75f, 1.6);
		return scene;
	}

	/// <summary>It worked for the other one.</summary>
	private Scene TheOtherOne(Party party)
	{
		var scene = new Scene { Cues = [(0.9, "munch", 0.6f), (2.6, "munch", 0.5f)], Camera = t => new View(V(0.05 - 0.05 * t, 1.62, 6.9), V(0, 1.36, 0.6), 27) };
		_yard.Empty();
		// The one that has had it already, and the one that is next.
		InStall(scene, party, 1, 2, t => (0.02f, -0.42f + Sway(t, 0.7, 0.06)), "alert", 10);
		InStall(scene, party, 0, 3, t => (0.52f + Sway(t, 2.4, 0.05), 0.24f), "stand", -8);
		var groom = Works(scene, party.Groom, At(0.12f, 1.72f, 70), "hold");
		var bucket = Put("bucket", Transform3D.Identity, _yard.Colours);
		scene.Acts.Add(_ => bucket.Transform = new Transform3D(new Basis(Vector3.Up, 0.4f), groom.Transform * groom.Limb("Hand.R").Origin + new Vector3(0.05f, -0.44f, 0)));
		Put("bucket", At(-1.55f, 1.05f, 20), _yard.Colours);
		return scene;
	}

	/// <summary>How do you do.</summary>
	private Scene Acquainted(Party party)
	{
		var scene = new Scene { Cues = [(1.3, "snort", 0.6f)], Camera = t => new View(V(-3.4 + 0.10 * t, 1.55, 5.6), V(-1.15, 1.45, 0.9), 27) };
		const int door = 2;
		_yard.Empty();
		InStall(scene, party, 0, door, t => (0.56f + 0.10f * Mathf.SmoothStep(0.6f, 2.2f, (float)t), -0.20f), "alert", -8);
		InStall(scene, party, 1, door + 1, t => (0.05f + Sway(t, 0.9, 0.05), -0.40f), "stall", -14);
		// A hand on its forehead, and a word.
		var rider = Works(scene, party.Afoot(0) with { Legs = "#ece6da" }, At(_yard.X(door) - 0.74f, 0.98f, 74), "brush", 0, 0.45);
		rider.Beam(0.6f);
		return scene;
	}
}
