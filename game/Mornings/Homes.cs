using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Figures;
using HorseGame.Nature;
using HorseGame.Race.Scenery;

namespace HorseGame.Mornings;

/// <summary>
/// The barns one can begin with, each as it is on a good day at home, posed for the pictures one chooses from. Like those of
/// the letters they are never played. A barn goes by its id in `data/barns.json` after "barns/".
/// </summary>
public sealed partial class YardPlace
{
	/// <summary>Where each barn stands in its picture, in which season, and which horses are seen in it.</summary>
	private static (Setting Setting, TimeOfYear Year, HorseLook[] Horses) Known(string barn)
	{
		HorseLook Bay(double shade, FaceMark face = FaceMark.None, double height = 1) => new() { Coat = Coat.Bay, Shade = shade, Face = face, Height = height };
		HorseLook Red(double shade, FaceMark face = FaceMark.None, double height = 1, double sock = 0) => new() { Coat = Coat.Chestnut, Shade = shade, Face = face, Height = height, Socks = [sock, 0, sock, sock] };
		HorseLook Dark(double shade, FaceMark face = FaceMark.None, double height = 1) => new() { Coat = Coat.DarkBay, Shade = shade, Face = face, Height = height };
		HorseLook Grey(double shade, double height = 1) => new() { Coat = Coat.Grey, Shade = shade, Dapple = 0.9, Height = height };
		return barn switch
		{
			"homebred" => (Setting.Shore, TimeOfYear.Spring, [Grey(0.35), Bay(0.35, FaceMark.Star), Bay(0.5, FaceMark.Blaze), Red(0.35, FaceMark.Strip)]),
			"star" => (Setting.Park, TimeOfYear.Fall, [new HorseLook { Coat = Coat.Black, Shade = 0.5, Face = FaceMark.Star, Height = 1.02, Build = 0.4, Socks = [0, 0, 0.35, 0] }, Red(0.45, FaceMark.Snip)]),
			"claiming" => (Setting.Town, TimeOfYear.Summer, [Bay(0.6), Red(0.6, FaceMark.Blaze), Grey(0.2), Dark(0.5, FaceMark.Star), Bay(0.3, FaceMark.Snip), Red(0.3)]),
			"nursery" => (Setting.Lake, TimeOfYear.Spring, [Red(0.30, FaceMark.Star, 0.95, 0.4), Bay(0.45, FaceMark.None, 0.94), Dark(0.4, FaceMark.Blaze, 0.93), Grey(0.75, 0.94), Bay(0.2, FaceMark.Star, 0.92)]),
			"grass" => (Setting.Park, TimeOfYear.Summer, [Bay(0.40, FaceMark.Star), Grey(0.45), Red(0.4, FaceMark.Strip), Dark(0.45)]),
			_ => (Setting.Shore, TimeOfYear.Fall, [Dark(0.55, FaceMark.Strip), Red(0.35, FaceMark.Blaze, 1, 0.45), Bay(0.55), Bay(0.25, FaceMark.Snip)]),
		};
	}

	/// <summary>A barn at home, and who is about there.</summary>
	public static (YardPlace Place, Party Party) Home(BarnDef barn)
	{
		var (setting, year, looks) = Known(barn.Id);
		var people = 40 + (ulong)Game.Content.Barns.IndexOf(barn);
		var horses = looks.Select((look, i) => new Lodger(i + 1, "", look, false, 0.4f)).ToList();
		var place = Of(new YardPlan(barn.Name, barn.Silks, barn.Stalls, year, setting, Cast.Groom(people, barn.Silks)), horses, Math.Min(barn.Stalls, 8));
		return (place, new Party(horses, [], barn.Silks, people));
	}

	private Scene Barn(string which, Party party)
	{
		_yard.Empty();
		_yard.Clear(which is not "homebred", ends: which is "claiming");
		return which switch
		{
			"homebred" => KnownForYears(party),
			"star" => EverybodyHasHeard(party),
			"claiming" => OldPros(party),
			"nursery" => OnePatientGroom(party),
			"grass" => GreenInThePedigree(party),
			_ => NeverLetAnyonePast(party),
		};
	}

	/// <summary>Horses that look out of some doors: which one, out of which door, how low and to which side.</summary>
	private void LooksOut(Scene scene, Party party, params (int Horse, int Door, float Low, float Aside)[] row)
	{
		foreach (var (horse, door, low, aside) in row)
			Stands(scene, party.InHand(horse), At(_yard.X(door), -0.86f, aside * 14, 0.05f), horse % 3 == 1 ? "stall" : "alert", _ => (low, aside), horse * 1.7);
	}

	/// <summary>Something that belongs to the place. It is drawn with it, and not with the strong line of the figures.</summary>
	private void Belongs(string model, Transform3D at, Dictionary<string, Color> paints)
	{
		var piece = Kit.Piece(model).In(paints);
		piece.Transform = at;
		AddChild(piece);
	}

	/// <summary>The old mare on the lawn, her children at the doors, and everybody else who lives here.</summary>
	private Scene KnownForYears(Party party)
	{
		var scene = Posed(V(4.6, 1.75, 18.6), V(-0.35, 2.02, 1.2), 24.5f);
		LooksOut(scene, party, (1, 1, 0.08f, 0.35f), (2, 2, 0.02f, 0.30f), (3, 4, 0.12f, -0.15f));
		var mare = Stands(scene, party.InHand(0), At(1.55f, 7.6f, -74), "stand", _ => (1.70f, 0.12f));
		var groom = Works(scene, party.Groom, At(-1.75f, 6.8f, 66), "hold");
		groom.Beam(0.6f);
		var shank = Put(new Strap());
		scene.Acts.Add(_ => shank.Span(mare.Bit(false), groom.Transform * groom.Limb("Hand.R").Origin, 0.18f));
		Put(Stuff.Goat(), At(4.35f, 7.5f, -64));
		Put(Stuff.Cat(), At(2.72f, 2.0f, 20, 0.455f));
		return scene;
	}

	/// <summary>One horse stood up for its photograph, before a barn that has been raked twice.</summary>
	private Scene EverybodyHasHeard(Party party)
	{
		var scene = Posed(V(-0.5, 1.45, 15.2), V(0.12, 1.96, 2.0), 25.5f);
		LooksOut(scene, party, (1, 3, 0.05f, -0.40f));
		var star = Put(party.InHand(0));
		star.Transform = At(0.45f, 6.4f, -90);
		scene.Acts.Add(time => star.Rest("alert", time, -0.06f, 0.05f, apart: 1));
		Holds(scene, star, party.Groom with { Jacket = true, Coat = party.Silks.Main, Tie = true, Shirt = "#f1ece0", Legs = "#d9cfb6" }, left: false, turn: 2.1f);
		var press = Works(scene, party.Hand(Job.Photographer, "press"), At(-2.05f, 7.9f, 116), "photo");
		new HeldCamera(press, true).Show(1, 1);
		foreach (var side in new[] { -1, 1 })
			Belongs("flower_tub", At(side * 2.42f, 0.75f, 20), _yard.Colours);
		return scene;
	}

	/// <summary>Down the whole row: a head at every door but one, where a halter hangs for the next to come.</summary>
	private Scene OldPros(Party party)
	{
		var scene = Posed(V(-10.4, 1.80, 4.4), V(-1.6, 2.02, 0), 27);
		LooksOut(scene, party, (0, 1, 0.05f, -0.30f), (1, 3, 0.12f, -0.25f), (2, 4, 0.02f, -0.45f), (3, 5, 0.10f, -0.30f), (4, 6, 0.04f, -0.40f), (5, 7, 0.10f, -0.30f));
		Belongs("tack_halter", new Transform3D(Basis.FromScale(Vector3.One * 1.25f), V(_yard.X(2) + 0.05, 1.22, 0.12)), new() { ["Leather"] = new Color("8a4a24"), ["Door"] = new Color("8c2432") });
		var boss = Works(scene, party.Hand(Job.Trainer, "boss") with { Woman = false, Skirt = false, Hat = Hat.FlatCap, HatColour = "#7d6a50", Jacket = false, Vest = true, Coat = "#5b4632", Shirt = "#c9b68c", Weave = Weave.Checks, Thread = "#6e1f2b", Age = 0.7f }, At(-2.0f, 3.25f, 214), "cup");
		Has(scene, boss, Stuff.Clipboard(), "cup", Read(42));
		boss.TurnHead(0, 0.1f);
		return scene;
	}

	/// <summary>Two of five round the field at once, and somebody at the fence who has all day.</summary>
	private Scene OnePatientGroom(Party party)
	{
		var scene = Posed(V(-1.6, 1.36, 18.8), V(0.10, 1.80, 3.0), 25.5f);
		LooksOut(scene, party, (2, 1, 0.02f, 0.25f), (3, 3, 0.10f, 0.10f), (4, 5, 0.04f, -0.30f));
		for (var i = -4; i < 5; i++)
			Belongs(_yard.Fence, At(i * 3 + 0.4f, 6.4f), _yard.Colours);
		foreach (var (horse, x, z, turn, at, gallop) in new[] { (0, 0.55f, 9.4f, -78f, 0.80, 1f), (1, 3.05f, 7.9f, -98f, 0.30, 0f) })
		{
			var young = Put(HorseFigure.Create(party[horse].Look));
			young.Transform = At(x, z, turn);
			scene.Acts.Add(_ => young.Show(new Moment { Idle = 1, Jump = HorseFigure.JumpLength, Strides = at, Gallop = gallop, Reach = -0.24f, Turn = 0.20f }));
		}
		var groom = Works(scene, party.Groom, At(-2.75f, 5.84f, 16), "lean");
		groom.TurnHead(0.45f, 0);
		groom.Beam(1);
		Put("bucket", At(-3.65f, 6.75f, 20), _yard.Colours);
		return scene;
	}

	/// <summary>Deep grass, and a horse up to its knees in it.</summary>
	private Scene GreenInThePedigree(Party party)
	{
		var scene = Posed(V(3.2, 1.05, 22.8), V(-1.35, 1.72, 6.0), 25);
		LooksOut(scene, party, (3, 2, 0.08f, 0.2f), (2, 4, 0.02f, 0.1f));
		Stands(scene, HorseFigure.Create(party[0].Look), At(1.2f, 15.2f, -66), "stand", _ => (1.74f, -0.10f));
		var second = Goes(scene, party.InHand(1), Line(V(-5.3, 0, 10.2), V(8, 0, 11.0)), 1.4, low: 0.12f);
		Leads(scene, second, party.Groom, 1.4);
		return scene;
	}

	/// <summary>Out of the yard sideways, in a hurry, at a quarter to six.</summary>
	private Scene NeverLetAnyonePast(Party party)
	{
		var scene = Posed(V(2.3, 1.10, 15.6), V(-0.25, 1.92, 3.4), 27);
		LooksOut(scene, party, (2, 2, 0.02f, 0.30f), (3, 4, 0.06f, -0.10f));
		var hot = HorseFigure.Create(party[0].Look);
		hot.Tack(0, Gear.Of(party[0].Look, party.Silks));
		hot.Ride(party.Silks, "morning rider 4", Riding.Work);
		Put(hot).Transform = At(0.75f, 8.4f, 32);
		scene.Acts.Add(_ => hot.Show(new Moment { Idle = 1, Jump = HorseFigure.JumpLength, Strides = 0.36, Length = (float)HorseFigure.TrotStride, Trot = 1, Reach = -0.10f, Turn = 0.22f }));
		var clocker = Works(scene, party.Hand(Job.Trainer, "clocker") with { Woman = false, Skirt = false, Hat = Hat.Cap, HatColour = "#1C1C1E", Jacket = false, Vest = true, Coat = "#1C1C1E", Shirt = "#C2272D", Weave = Weave.Plain }, At(-1.55f, 7.0f, 52), "cup");
		Has(scene, clocker, Stuff.Stopwatch(), "cup", p => new Transform3D(new Basis(Vector3.Right, 0.6f), p.Limb("Hand.R").Origin + new Vector3(0, 0.05f, 0.05f)));
		return scene;
	}
}
