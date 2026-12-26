using System;
using Godot;
using HorseGame.Core.Content;
using HorseGame.Core.Season;
using HorseGame.Figures;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Race.Scenery;

namespace HorseGame.Mornings;

/// <summary>The paddock of the track on an ordinary afternoon, with people along its fences: for whoever has something to learn there.</summary>
public sealed partial class PaddockPlace : Place
{
	/// <summary>The middle of the path horses walk on, from the middle of the ring.</summary>
	private const float Path = 6.0f;

	private Grounds _grounds;

	protected override Vector3 ToSun => _grounds.ToSun;

	public static PaddockPlace Of(TrackDef track, TimeOfYear year)
	{
		var place = new PaddockPlace { Name = "PaddockPlace" };
		place.AddChild(place._grounds = Grounds.Create(new RaceShow { Track = track.Name, Sky = Race.Sky.Afternoon, Going = Core.Racing.Going.Fast, Occasion = 1, Year = year, Hour = 14.5f }));
		place.SetUp();
		return place;
	}

	protected override void Seen(Camera3D camera, double time) => _grounds.ShowAt(camera.Position, -camera.Basis.Z, time);

	protected override Scene Make(string card, Party party) => card == "claim_eye" ? LookingOrdinary(party) : ThroughTheCrowd(party);

	private static Vector3 V(double x, double y, double z) => new((float)x, (float)y, (float)z);

	/// <summary>A horse led round, some way behind or before another.</summary>
	private void Round(Scene scene, HorseFigure horse, Outfit groom, double x, double pace, float low = 0)
	{
		Goes(scene, horse, Line(V(x, 0, -Path), V(x - 1, 0, -Path)), pace, low: low, start: 0.4 + x * 0.13);
		Leads(scene, horse, groom, pace, x * 0.21);
	}

	/// <summary>People everywhere, and one horse without a number that is only here to look at them.</summary>
	private Scene ThroughTheCrowd(Party party)
	{
		var scene = new Scene { Seconds = 4.2, Hooves = 0.05f, Cues = [(1.4, "snort", 0.5f)], Camera = t => new View(V(-5.6 - 0.35 * t, 1.60, -3.0), V(1.7 - 1.25 * t, 1.36, -Path + 0.2), 31) };
		Round(scene, party.Bridled(0), party.Groom, 3.3, 1.4, -0.10f);
		var other = party.Stranger(2);
		other.Tack(4);
		Round(scene, other, party.Hand(Job.Groom, "other"), 8.6, 1.4);
		return scene;
	}

	/// <summary>Somebody with a program looks after the one that nobody looks at.</summary>
	private Scene LookingOrdinary(Party party)
	{
		var scene = new Scene { Seconds = 4.2, Hooves = 0.05f, Cues = [(0.5, "page", 0.5f)], Camera = t => new View(V(3.95 - 0.06 * t, 1.78, 0.6), V(2.05 - 0.10 * t, 1.38, -4.4), 32) };
		var horse = party.Stranger(0);
		horse.Tack(6);
		Round(scene, horse, party.Hand(Job.Groom, "other"), 5.0, 1.1, 0.12f);
		var eye = Works(scene, party.Hand(Job.Trainer, "assistant"), At(2.35f, -2.25f, 180 - 16), "cup");
		Has(scene, eye, Stuff.Book(), "cup", Read(46));
		scene.Acts.Add(time => eye.TurnHead(0.10f + 0.24f * (float)Math.Clamp(time - 0.6, 0, 3) / 3, 0.02f));
		return scene;
	}
}
