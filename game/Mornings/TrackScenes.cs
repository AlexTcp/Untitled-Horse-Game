using System;
using System.Linq;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Figures;
using HorseGame.Race;
using HorseGame.Race.Scenery;

namespace HorseGame.Mornings;

/// <summary>What the cards look like that are played on the track. Each follows the line that is written on its card.</summary>
public sealed partial class TrackPlace
{
	private const RunnerFlags Easy = Mount.Easy, Work = RunnerFlags.None, Asked = RunnerFlags.Asked;

	protected override Scene Make(string card, Party party) => card switch
	{
		"steady_gallop" => Steady(party),
		"two_minute_lick" => Lick(party),
		"long_gallop" => LongGallop(party),
		"first_set" => FirstSet(party),
		"big_string" => WholeString(party),
		"gallop_in_company" => Company(party),
		"grass_gallop" => OnTheGrass(party),
		"second_string" => SecondLot(party),
		"good_hands" => GoodHands(party),
		"breeze_four" => AtThePole(party),
		"breeze_five" => UnderTheRail(party),
		"easy_half" => EasyHalf(party),
		"blowout" => FlatOut(party),
		"gallop_out" => PastTheWire(party),
		"quick_quarter" => ChangeOfGear(party),
		"company_work" => OnTerms(party),
		"gate_breeze" => LoadedAndGone(party),
		"over_the_dogs" => OutsideTheCones(party),
		"sit_and_sprint" => EverythingAtOnce(party),
		"all_weather" => AllWeather(party),
		"bullet_work" => Bullet(party),
		"ask_the_question" => Question(party),
		"gate_schooling" => WalkInStand(party),
		"gate_man" => LikeStatues(party),
		"sit_behind" => DirtInTheFace(party),
		"baby_school" => SlowLessons(party),
		"stable_pony" => WithThePony(party),
		"old_campaigner" => OldHandFirst(party),
		"switch_leads" => OntoTheOther(party),
		"blinkers" => CupsOnTheHood(party),
		"easy_jog" => WrongWay(party),
		"walk_the_course" => RubberBoots(party),
		"clockers_notebook" => BeforeSunrise(party),
		"watch_works" => OnTheRail(party),
		"secretary" => BothAProblem(party),
		"call_a_favour" => HeHatesThat(party),
		_ when card.StartsWith("letters/") => Letter(card[8..], party),
		_ => Nameless(card, party),
	};

	/// <summary>A new card without a scene of its own gallops, and whoever added it is told.</summary>
	private Scene Nameless(string card, Party party)
	{
		GD.PushError($"The card \"{card}\" has no scene");
		return Steady(party);
	}

	private static double Ease(double from, double to, double x) => Mathf.SmoothStep(from, to, x);

	// ---- Gallops ----

	/// <summary>Along with it down the middle of the track, the mist on the infield full of sun.</summary>
	private Scene Steady(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Hooves = 0.55f, Camera = t => Along(field, t, 1.6 - 0.5 * t, 17, 1.25, 30) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Home + 60, 8.5, 11.2));
		return scene;
	}

	/// <summary>Quicker, on the far turn, the rider folded down and keeping hold.</summary>
	private Scene Lick(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Hooves = 0.7f, Camera = t => Along(field, t, 6.4 - 0.4 * t, 8.6, 1.25, 27, 0.35, 1.30) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Home - 150, 5, 13.4, RunnerFlags.Pulling));
		return scene;
	}

	/// <summary>Far away round the turn with the whole country before the sun.</summary>
	private Scene LongGallop(Party party)
	{
		RaceField field = null;
		var turn = Home + Straight + Math.PI * (Path.Course.TurnRadius + 1) * 0.40;
		var scene = new Scene { Seconds = 4.4, Mist = 0.6f, Hooves = 0.25f, Camera = t => new View(Against(At(turn, 9, 0), 34, 2.6f, 4), At(turn - 5 + 3 * t, 9, 4.2), 33) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, turn - 20, 9, 11));
		return scene;
	}

	/// <summary>One behind another out of the sunrise.</summary>
	private Scene FirstSet(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Seconds = 4.2, Mist = 0.16f, Hooves = 0.5f, Camera = t => { var at = At(Home + 26.5 + 9.4 * t, 8, 0); return new View(Against(At(Home + 48, 8, 0), 46, 1.5f, -3), at + Vector3.Up * 2.5f, 11.5f); }, Easel = t => new View(At(Home + 42.5 + 10.6 * t, 3.6, 1.25), At(Home + 27.4 + 10.6 * t, 7.6, 1.32), 22) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Home + 30, 8, 10.6), new Mount(1, Home + 24.5, 8.6, 10.6), new Mount(2, Home + 19, 7.7, 10.6));
		return scene;
	}

	/// <summary>Everybody goes out, one after the other, past the barns of the backstretch.</summary>
	private Scene WholeString(Party party)
	{
		var middle = Back + Straight * 0.5;
		var scene = new Scene { Seconds = 4.4, Hooves = 0.1f, Camera = t => new View(At(middle + 21.0 + 0.6 * t, 4.4, 1.6), At(middle + 6.6 + 1.1 * t, 11.4, 1.35), 27) };
		var string_ = Math.Clamp(party.Horses.Count, 4, 7);
		for (var i = 0; i < string_; i++)
			Jogs(scene, party, i, middle + 10 - i * 3.9, 12 + 0.5 * Math.Sin(i * 2.1), 1.72, false, false, i);
		return scene;
	}

	/// <summary>Head and head round there.</summary>
	private Scene Company(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Hooves = 0.75f, Camera = t => Along(field, t, 5.4 - 0.5 * t, 3.4, 1.15, 28, 0.5, 1.35) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Home + 110, 6.6, 11.8), new Mount(1, Home + 109.5, t => 8.1, t => 11.8 + 0.25 * Math.Sin(t * 1.4), _ => Easy));
		return scene;
	}

	/// <summary>Low in the wet grass as it goes by.</summary>
	private Scene OnTheGrass(Party party)
	{
		RaceField field = null;
		var (middle, at) = (Middle(Surface.Turf), Home + 120);
		var scene = new Scene { Hooves = 0.5f, Ground = "turf", Camera = t => From(At(at, middle + 6.0, 0.42), field, t, 27, 0.2, 1.25) };
		field = Gallop(scene, party, Surface.Turf, new Mount(0, at - 21, middle, 11.4));
		return scene;
	}

	/// <summary>Two of them and the assistant's cap, away into the light.</summary>
	private Scene SecondLot(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Hooves = 0.55f, Camera = t => Along(field, t, -7.2 - 0.3 * t, 9.4, 1.9, 27, 2, 1.5) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Back + 150, 6.6, 10.4), new Mount(1, Back + 149.2, 8.2, 10.4));
		return scene;
	}

	/// <summary>Close on the rider's hands and the horse's ears.</summary>
	private Scene GoodHands(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Hooves = 0.55f, Camera = t => Along(field, t, 2.6 - 0.25 * t, 12.6, 1.75, 22, 0.35, 1.72) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Home + 70, 8.2, 10.8) { Rider = party.Horsewoman });
		return scene;
	}

	// ---- Works ----

	/// <summary>Half a mile against the clock: past the pole.</summary>
	private Scene AtThePole(Party party)
	{
		RaceField field = null;
		var pole = Wire - Core.Racing.Units.Metres(1);
		var scene = new Scene { Hooves = 0.85f, Camera = t => new View(At(pole + 3.5, 11.5, 1.2), At(pole - 2.2 + 1.5 * t, 1.4, 1.65), 34) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, pole - 27, 1.7, 16.5, Work));
		return scene;
	}

	/// <summary>From under the inside rail before the empty stand.</summary>
	private Scene UnderTheRail(Party party)
	{
		RaceField field = null;
		var at = Wire - 60;
		var scene = new Scene { Hooves = 0.95f, Camera = t => From(At(at + 4, 0.55, 0.48), field, t, 37, 0.5, 1.45) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, at - 24, 3.4, 16.4, Work));
		return scene;
	}

	/// <summary>Just enough, well within itself, down the backstretch.</summary>
	private Scene EasyHalf(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Hooves = 0.7f, Camera = t => Along(field, t, 1.0 + 0.3 * t, 10.6, 1.35, 30, 0.2) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Back + 140, 1.9, 14.4, RunnerFlags.Pulling));
		return scene;
	}

	/// <summary>Flat out, straight at us, the dust standing behind it.</summary>
	private Scene FlatOut(Party party)
	{
		RaceField field = null;
		var at = Wire - 130;
		var scene = new Scene { Seconds = 3.6, Mist = 0.3f, Hooves = 1, Camera = t => From(At(at + 78, 4.6, 0.95), field, t, 9.5f - 0.6f * (float)t, 0.5, 1.45), Easel = t => Along(field, t, 8.4, 5.6, 0.75, 25, 0.5, 1.40) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, at, 2.6, 17.4, Asked));
		return scene;
	}

	/// <summary>Through the finish and on.</summary>
	private Scene PastTheWire(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Seconds = 4.2, Hooves = 0.85f, Camera = t => From(At(Wire + 5, 13.4, 1.3), field, t, 32, 0.8, 1.5) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Wire - 26, t => 2.2 + 0.4 * Math.Max(0, t - 1.6), t => 16 - 0.45 * Math.Max(0, t - 1.6), t => t > 2.4 ? Easy : Work));
		return scene;
	}

	/// <summary>The camera keeps its speed. The horse does not.</summary>
	private Scene ChangeOfGear(Party party)
	{
		RaceField field = null;
		double Pace(double t) => 13.4 + 4.4 * Ease(1.0, 2.6, t);
		var scene = new Scene { Hooves = 0.9f, Camera = t => { var at = field.At(t + Before, 0); var car = Home + 92 + 14.2 * t; return new View(At(car, 11.8, 1.2), At(at.Along + 0.3, at.Across, 1.35), 31); } };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Home + 90, _ => 2.4, Pace, t => t > 1.0 ? Asked : RunnerFlags.Pulling));
		return scene;
	}

	/// <summary>A length apart, then on terms.</summary>
	private Scene OnTerms(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Hooves = 1, Camera = t => Along(field, t, 7.6 - 0.4 * t, 8.4, 1.1, 27, 1.7 - 0.25 * t, 1.4) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Home + 96, _ => 3.7, t => 16.9 - 0.7 * Ease(2.2, 3.6, t), t => t < 2.6 ? Asked : Work), new Mount(1, Home + 98.6, 2.2, 16.2, Work));
		return scene;
	}

	/// <summary>Loaded, latched and gone.</summary>
	private Scene LoadedAndGone(Party party)
	{
		RaceField field = null;
		const double opens = 0.9;
		var (gate, across) = (Back + 110, 4.0);
		var scene = new Scene { Hooves = 0.8f, Cues = [(opens, "gate_bell", 0.8f)], Camera = t => { var at = field.At(t - opens, 0); return new View(At(gate + 9.4, across + 8.4, 1.2), At(Mathf.Lerp(gate + 0.4, at.Along + 0.4, Ease(opens, opens + 0.8, t)), across + 2.2, 1.5), 31); }, Still = opens + 0.52, Easel = t => new View(At(gate + 8.6, across + 7.4, 1.15), At(gate + 2.0, across + 3.4, 1.42), 27) };
		field = Breaks(scene, party, gate, across, opens, 0, 5, 2);
		Works(scene, party.Hand(Job.GateCrew, "crew"), Beside(gate + 0.9, across + 6.6, 120), "hips");
		return scene;
	}

	/// <summary>A turf work outside the cones.</summary>
	private Scene OutsideTheCones(Party party)
	{
		RaceField field = null;
		var (middle, at) = (Middle(Surface.Turf), Home + 130);
		var scene = new Scene { Hooves = 0.75f, Ground = "turf", Camera = t => From(At(at + 5, middle - 5.4, 0.62), field, t, 31, 0.5, 1.3) };
		for (var i = -14; i < 16; i++)
			Put(Cone()).Transform = Ground(at + i * 3.4, middle - 2.6);
		field = Gallop(scene, party, Surface.Turf, new Mount(0, at - 27, middle - 0.4, 15.6, Work));
		return scene;
	}

	private static MeshInstance3D Cone()
	{
		var (orange, white) = (new Color("e2601f"), new Color("efeadd"));
		return new Shapes().Box(new Vector3(0, 0.02f, 0), new Vector3(0.38f, 0.04f, 0.38f), orange).Drum(new Vector3(0, 0.04f, 0), new Vector3(0, 0.30f, 0), 0.14f, 0.095f, orange).Drum(new Vector3(0, 0.30f, 0), new Vector3(0, 0.44f, 0), 0.095f, 0.066f, white)
			.Drum(new Vector3(0, 0.44f, 0), new Vector3(0, 0.70f, 0), 0.066f, 0.022f, orange).Stand(Vector3.Zero);
	}

	/// <summary>Half asleep, then everything at once.</summary>
	private Scene EverythingAtOnce(Party party)
	{
		RaceField field = null;
		var middle = Middle(Surface.Turf);
		double Pace(double t) => 12.2 + 5.8 * Ease(1.3, 2.9, t);
		var scene = new Scene { Mist = 0.45f, Hooves = 0.8f, Ground = "turf", Camera = t => Along(field, t, 11.5 - 5.6 * Ease(1.3, 3.8, t), middle + 1.7, 1.05, 21, 0.6, 1.45) };
		field = Gallop(scene, party, Surface.Turf, new Mount(0, Home + 60, _ => middle, Pace, t => t > 1.3 ? Asked : RunnerFlags.Pulling));
		return scene;
	}

	/// <summary>On the synthetic, rain or shine.</summary>
	private Scene AllWeather(Party party)
	{
		RaceField field = null;
		var middle = Middle(Surface.Synthetic);
		var scene = new Scene { Hooves = 0.6f, Camera = t => Along(field, t, 3.4 - 0.5 * t, middle - 6.4, 1.2, 30, 0.3) };
		field = Gallop(scene, party, Surface.Synthetic, new Mount(0, Home + 100, middle, 15, Work));
		return scene;
	}

	/// <summary>Past the clocker, who looks at the watch twice.</summary>
	private Scene Bullet(Party party)
	{
		RaceField field = null;
		var at = Wire - 90;
		var scene = new Scene { Hooves = 1, Still = 1.88, Camera = t => new View(At(at - 2.0, Width + 4.1, 1.72), At(at + 2.6, 4, 1.42), 34) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, at - 28, 7.0, 17.6, Asked));
		var clocker = Put(Person.Create(party.Hand(Job.Trainer, "clocker") with { Hat = Hat.FlatCap, Jacket = true, Coat = "#5a5648" }));
		clocker.Transform = Beside(at - 1.75, Width + 1.15, 78);
		var glasses = new HeldCamera(clocker, false);
		scene.Acts.Add(time => glasses.Show(time, 1 - (float)Ease(2.0, 2.8, time)));
		return scene;
	}

	/// <summary>Down on it, hands going, right against the light.</summary>
	private Scene Question(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Hooves = 1, Camera = t => Along(field, t, 3.7 - 0.45 * t, 7.8, 1.45, 24, 0.65, 1.55) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Home + 90, 2.6, 17.3, Asked));
		return scene;
	}

	// ---- Schooling ----

	/// <summary>Walk in, stand. Then the doors, and off.</summary>
	private Scene WalkInStand(Party party)
	{
		RaceField field = null;
		const double opens = 1.7;
		var (gate, across) = (Back + 110, 4.0);
		var scene = new Scene { Seconds = 4.4, Hooves = 0.6f, Cues = [(opens, "gate_bell", 0.7f)], Camera = t => new View(At(gate + 7.2, across + 6.2, 1.5), At(gate + 0.4 + 2.2 * Ease(opens + 0.3, opens + 1.9, t), across + 2.3, 1.62), 30), Still = 2.02, Easel = t => new View(At(gate + 6.4, across + 1.7, 1.55), At(gate + 0.5, across + 2.45, 1.50), 27) };
		field = Breaks(scene, party, gate, across, opens, 0.4, 5, 2);
		// One of the crew stands on the ledge at its head.
		Works(scene, party.Hand(Job.GateCrew, "crew"), Beside(gate + 0.72, across + 3 * RaceSim.StallWidth - 0.30, 180) * new Transform3D(Basis.Identity, new Vector3(0, 0.54f, 0)), "hold");
		return scene;
	}

	/// <summary>He whistles two notes, and nobody moves.</summary>
	private Scene LikeStatues(Party party)
	{
		var (gate, across) = (Back + 110, 4.0);
		var scene = new Scene { Camera = t => new View(At(gate + 8.6 - 0.2 * t, across + 5.6, 1.45), At(gate + 0.4, across + 2.5, 1.55), 31), Easel = t => new View(At(gate + 6.4, across + 3.9, 1.35), At(gate + 1.0, across + 1.9, 1.42), 28) };
		Breaks(scene, party, gate, across, 60, 0, 5, 1, 3);
		Works(scene, party.Hand(Job.GateCrew, "gate man") with { Hat = Hat.Cap, Beard = 0.9f }, Beside(gate + 2.5, across + 1.5, 180 - 34), "point");
		return scene;
	}

	/// <summary>Tucked in on the rail behind two others.</summary>
	private Scene DirtInTheFace(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Hooves = 1, Camera = t => Along(field, t, 1.2 + 0.3 * t, 12.0, 1.3, 32, 2.3, 1.3) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Home + 90, 2.1, 15.2, RunnerFlags.Covered | RunnerFlags.Pulling), new Mount(1, Home + 94.6, 1.7, 15.2, Work), new Mount(2, Home + 94.0, 3.2, 15.2, Work));
		return scene;
	}

	/// <summary>The gate, the pony, the noise: a slow walk past all of it.</summary>
	private Scene SlowLessons(Party party)
	{
		var gate = Back + 110;
		var scene = new Scene { Hooves = 0.1f, Camera = t => new View(At(gate + 6.4 + 0.3 * t, 13.4, 1.4), At(gate + 0.3 + 1.1 * t, 8.9, 1.45), 32) };
		Breaks(scene, party, gate - 2.5, 1.6, 60, 0, 5);
		Jogs(scene, party, 0, gate - 1.8, 9.9, 1.55, false, false);
		Pony(scene, party, gate - 1.0, 8.4, 1.55, false);
		return scene;
	}

	/// <summary>Side by side with a friend who has seen it all.</summary>
	private Scene WithThePony(Party party)
	{
		var scene = new Scene { Hooves = 0.3f, Camera = t => new View(At(Home + 76.4 + 3.4 * t, 11.6, 1.3), At(Home + 70.9 + 3.6 * t, 8.1, 1.35), 31) };
		Jogs(scene, party, 0, Home + 69.9, 8.9, 3.6, true, false);
		Pony(scene, party, Home + 70.6, 7.3, 3.6, true);
		return scene;
	}

	/// <summary>A steady horse with a deep saddle, and somebody on it who has done this for years.</summary>
	private void Pony(Scene scene, Party party, double from, double across, double pace, bool trot)
	{
		var pony = HorseFigure.Create(new Core.Horses.HorseLook { Coat = Core.Horses.Coat.Roan, Shade = 0.35, Height = 0.93, Build = 0.9, Dapple = 0.4, Face = Core.Horses.FaceMark.Blaze, FaceSize = 0.8, Socks = [0.4, 0.4, 0.5, 0.5] });
		pony.Saddle(new Color(party.Silks.Main), new Color("e9e0cc"));
		var rider = Person.Create(party.Hand(Job.Outrider, "pony"));
		pony.Carry(rider);
		Goes(scene, pony, gone => Ground(from + gone, across), pace, trot);
		scene.Acts.Add(time => rider.Show("mount", time));
		Breathes(pony, trot ? 0.8 : 2.1, pace, 0.4);
	}

	/// <summary>An old hand goes first.</summary>
	private Scene OldHandFirst(Party party)
	{
		var scene = new Scene { Hooves = 0.35f, Camera = t => new View(At(Back + 139.4 + 3.5 * t, 0.8, 1.35), At(Back + 136.8 + 3.7 * t, 8, 1.35), 39) };
		Jogs(scene, party, 1, Back + 137.6, 8, 3.7, true, false, 1);
		Jogs(scene, party, 0, Back + 133.6, 8.3, 3.7, true, false);
		return scene;
	}

	/// <summary>Out of the turn and onto the other lead.</summary>
	private Scene OntoTheOther(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Hooves = 0.8f, Camera = t => Along(field, t, 6.6 - 0.2 * t, 5.6, 0.85, 25, 0.5, 1.2) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Home - 24, _ => 2.6, _ => 14.6, t => t < 1.7 ? Work : RunnerFlags.RightLead));
		return scene;
	}

	/// <summary>Look ahead and get on with it.</summary>
	private Scene CupsOnTheHood(Party party)
	{
		RaceField field = null;
		var scene = new Scene { Hooves = 0.7f, Camera = t => Along(field, t, 3.5 - 0.3 * t, 11.0, 1.8, 19, 1.0, 1.7) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, Home + 80, 7, 12.6, Work) { Blinkers = true });
		return scene;
	}

	/// <summary>Back the wrong way at a jog, along the outside rail.</summary>
	private Scene WrongWay(Party party)
	{
		var from = Home + 160;
		var scene = new Scene { Seconds = 4.2, Hooves = 0.25f, Camera = t => new View(At(from - 1.8 - 3.45 * t, Width - 9.2, 1.3), At(from - 0.1 - 3.6 * t, Width - 2.6, 1.35), 31) };
		Jogs(scene, party, 0, from, Width - 2.6, 3.6, true, true);
		return scene;
	}

	// ---- People ----

	/// <summary>Rubber boots, seven in the morning.</summary>
	private Scene RubberBoots(Party party)
	{
		var (middle, from) = (Middle(Surface.Turf), Back + 150);
		var scene = new Scene { Seconds = 4.2, Camera = t => new View(At(from + 5.2 + 1.0 * t, middle - 2.5, 0.62), At(from + 0.2 + 1.2 * t, middle, 1.02), 28) };
		var outfit = party.Hand(Job.Trainer, "assistant") with { Hat = Hat.FlatCap, Boots = true, Shoes = "#5f8f3d", Legs = "#8d8060", Jacket = true };
		var walker = Put(Person.Create(outfit));
		scene.Acts.Add(time =>
		{
			walker.Transform = Ground(from + 1.2 * time, middle);
			walker.Show("walk", 1.2 * time / Person.WalkSpeed / outfit.Height);
			// Always an eye on the ground.
			walker.TurnHead(0.25f * Mathf.Sin((float)time * 0.9f), 0.45f);
		});
		return scene;
	}

	/// <summary>He sees everything before sunrise and writes it down.</summary>
	private Scene BeforeSunrise(Party party)
	{
		RaceField field = null;
		var at = Wire - 40;
		var scene = new Scene { Hooves = 0.4f, Camera = t => new View(At(at - 3.6 + 0.10 * t, Width - 2.6, 1.66), At(at + 0.10, Width + 1.2, 1.38), 19), Still = -1, Easel = _ => new View(At(at - 2.3, Width + 3.6, 1.62), At(at + 0.35, Width - 0.4, 1.30), 32) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(1, at - 50, 6, 11));
		var clocker = Put(Person.Create(party.Hand(Job.Trainer, "clocker") with { Hat = Hat.FlatCap, Jacket = true, Coat = "#5a5648" }));
		clocker.Transform = Beside(at, Width + 1.15, 118);
		// For the picture he writes: that is at a moment before the first horse comes by.
		var glasses = new HeldCamera(clocker, false);
		var notes = Has(scene, clocker, Stuff.Clipboard(), "cup", Read(42));
		scene.Acts.Insert(0, time =>
		{
			notes.Visible = time < 0;
			if (time < 0)
				clocker.Show("cup", 1);
			else
				glasses.Show(time, (float)Ease(0.4, 1.2, time));
			glasses.Seen(time >= 0);
			clocker.TurnHead(0, time < 0 ? 0.30f : 0);
		});
		return scene;
	}

	/// <summary>Two people before the empty stand, one of them with a list that is too short.</summary>
	private Scene BothAProblem(Party party)
	{
		var at = Wire + 24;
		var scene = new Scene { Seconds = 4.2, Mist = 0.6f, Camera = t => new View(At(at + 6.0, Width + 1.9 + 0.08 * t, 1.55), At(at, Width + 2.35, 1.30), 28) };
		var secretary = Works(scene, party.Hand(Job.Official, "secretary"), Beside(at, Width + 1.70, -72), "cup");
		Has(scene, secretary, Stuff.Clipboard(), "cup", Read(42));
		scene.Acts.Add(time => secretary.TurnHead(0.04f, 0.30f - 0.42f * (float)Ease(1.2, 2.0, time)));
		Works(scene, party.Hand(Job.Trainer, "assistant"), Beside(at - 0.10, Width + 2.95, 62), "talk", 0.7);
		return scene;
	}

	/// <summary>On the telephone at the rail while the others gallop by.</summary>
	private Scene HeHatesThat(Party party)
	{
		RaceField field = null;
		var at = Wire - 70;
		var scene = new Scene { Hooves = 0.4f, Camera = t => new View(At(at - 1.9, Width + 4.6, 1.60), At(at + 1.0, Width - 3.0, 1.42), 30) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(1, at - 14, 8.4, 11));
		var agent = Works(scene, party.Hand(Job.Photographer, "jockeys' agent") with { Woman = false, Skirt = false, Cut = HairCut.Short, Hat = Hat.Cap, HatColour = "#7a2433", Jacket = true, Vest = false, Coat = "#3f4654", Shirt = "#e8dcc6" }, Beside(at, Width + 1.25, -128), "phone");
		Rings(scene, agent);
		scene.Acts.Add(time => agent.TurnHead(-0.35f + 0.5f * (float)Ease(1.4, 2.4, time), 0.12f));
		return scene;
	}

	/// <summary>Lean on the rail with a coffee and just look at them.</summary>
	private Scene OnTheRail(Party party)
	{
		RaceField field = null;
		var at = Wire - 100;
		var scene = new Scene { Seconds = 4.4, Hooves = 0.5f, Still = 2.85, Camera = t => new View(At(at - 3.4 + 0.15 * t, Width + 4.6, 1.75), At(at + 2.2, 6, 1.35), 33) };
		field = Gallop(scene, party, Surface.Dirt, new Mount(0, at - 26, 7.5, 10.8), new Mount(1, at - 33, 8.4, 10.8));
		var place = 0;
		foreach (var (job, who, clip, x) in new[] { (Job.Trainer, "assistant", "lean", -3.2), (Job.Owner, "owner", "lean", -2.1), (Job.Groom, "hotwalker", "folded", -0.75) })
			Works(scene, party.Hand(job, who), Beside(at + x, Width + (clip == "lean" ? 0.42 : 0.95), 90), clip, place++ * 1.3);
		return scene;
	}
}
