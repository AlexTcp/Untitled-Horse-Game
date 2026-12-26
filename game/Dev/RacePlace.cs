using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core;
using HorseGame.Core.Bots;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Mornings;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Dev;

using Sky = HorseGame.Race.Sky;

/// <summary>
/// A stakes race that has been run, seen as a painter would have it: for the wide pictures over the stakes races in the
/// program. Every race has a composition of its own that goes with its name. Only the light and what stands around are made
/// up; where the horses are is how they ran.
/// </summary>
public sealed partial class RacePlace : Place
{
	/// <summary>How wide a picture is for its height.</summary>
	public const float Shape = 3.5f;

	/// <summary>Parts of the course: the gate, past the stand for the first time, the backstretch, the last bend, the home stretch.</summary>
	private enum Part { Gate, Pass, Back, Bend, Home }

	/// <param name="On">Which part of the course they are on.</param>
	/// <param name="From">Between these shares of it the moment is chosen that makes the best picture of so many horses. At the gate: seconds after it opened.</param>
	/// <param name="Around">Where the easel stands as seen from them: 0 right before them, 90 on the side of the stand, -90 in the infield, 180 behind.</param>
	/// <param name="Far">Metres between them and the easel, and how high it stands.</param>
	/// <param name="Wide">Metres from side to side of the picture.</param>
	private sealed record Shot(Part On, float From, float To, int Horses, float Around, float Far, float Up, float Wide, Sky Sky)
	{
		public bool Rain { get; init; }

		/// <summary>The rails stand between them and the easel, and are left out.</summary>
		public bool Bare { get; init; }

		/// <summary>Leaves come down between them and the easel.</summary>
		public bool Leaves { get; init; }

		public float Fill { get; init; } = 1;

		/// <summary>Something behind them that has to be in the picture.</summary>
		public Func<RacePlace, Vector3> Shows { get; init; }
		public Action<RacePlace, View> With { get; init; }
	}

	private static readonly Dictionary<string, Shot> Shots = new()
	{
		// Cinder Creek: the viaduct, the mills, cherry trees.
		["viaduct_sprint"] = new(Part.Back, 0.25f, 0.95f, 6, -78, 13, 1.9f, 17, Sky.Morning) { Bare = true, With = (p, v) => p.Train(v) },
		["crocus_stakes"] = new(Part.Back, 0.2f, 0.9f, 5, -54, 10, 0.75f, 13, Sky.Morning) { Bare = true, With = (p, v) => p.Flowers(v, Crocus) },
		["soot_and_cinders_handicap"] = new(Part.Back, 0.1f, 0.9f, 6, -124, 13, 2, 16, Sky.Evening) { Bare = true },
		["millrace_stakes"] = new(Part.Gate, 1.3f, 0, 8, 42, 12, 1.6f, 14.5f, Sky.Morning),
		["coalport_trial"] = new(Part.Home, 0.05f, 0.4f, 6, 20, 16, 1.5f, 12.5f, Sky.Afternoon),
		["lamplighter_stakes"] = new(Part.Back, 0.05f, 0.9f, 6, -78, 13, 1.9f, 16.5f, Sky.Evening) { Bare = true, With = (p, v) => p.Lamps(v) },
		["wrens_nest_stakes"] = new(Part.Bend, 0.1f, 0.8f, 6, 62, 13, 2.2f, 16, Sky.Morning),
		["cinder_creek_derby"] = new(Part.Pass, 0, 1, 6, -76, 13, 1.7f, 16.5f, Sky.Afternoon) { Bare = true, Shows = p => p.StandAt(-0.1f) },
		["iron_bridge_handicap"] = new(Part.Back, 0.1f, 0.9f, 6, -42, 14, 1.6f, 14, Sky.Overcast) { Rain = true, Bare = true, With = (p, v) => p.Train(v) },
		// Alder Point: the lake with its sails, the boathouse, poplars.
		["lakeshore_stakes"] = new(Part.Back, 0.2f, 0.95f, 6, -82, 13, 2, 17, Sky.Morning) { Bare = true },
		["swift_water_stakes"] = new(Part.Home, 0.05f, 0.7f, 6, 28, 14, 1.4f, 13.5f, Sky.Overcast) { Rain = true },
		["bluebell_mile"] = new(Part.Back, 0.2f, 0.9f, 5, -60, 10, 0.75f, 13, Sky.Morning) { Bare = true, With = (p, v) => p.Flowers(v, Bluebell) },
		["boathouse_handicap"] = new(Part.Back, 0.05f, 0.45f, 6, -84, 13, 2, 17, Sky.Afternoon) { Bare = true, Shows = p => p.Boathouse },
		["first_light_stakes"] = new(Part.Back, 0.35f, 0.95f, 5, -66, 13, 1.5f, 15, Sky.Dawn) { Bare = true, Fill = 1.6f },
		["alder_point_oaks"] = new(Part.Home, 0.5f, 1, 5, -74, 13, 1.7f, 16, Sky.Afternoon) { Bare = true, Shows = p => p.StandAt(-0.2f) },
		["ferryman_sprint"] = new(Part.Back, 0.15f, 0.9f, 6, -128, 13, 2, 15.5f, Sky.Afternoon) { Bare = true, With = (p, v) => p.Sails(v, 5) },
		["heron_island_stakes"] = new(Part.Bend, 0.2f, 0.9f, 6, 55, 14, 2.2f, 16, Sky.Morning) { With = (p, v) => p.Herons(v) },
		["regatta_derby"] = new(Part.Back, 0.02f, 0.6f, 6, -84, 14, 2.2f, 18, Sky.Afternoon) { Bare = true, Shows = p => p.Boathouse + new Vector3(-24, 0, 0), With = (p, v) => p.Sails(v, 14) },
		["jetty_stakes"] = new(Part.Back, 0.05f, 0.5f, 5, -56, 13, 1.7f, 14.5f, Sky.Morning) { Bare = true, Shows = p => p.Boathouse + new Vector3(12, 0, -20) },
		["little_dipper_stakes"] = new(Part.Home, 0.1f, 0.6f, 5, 36, 13, 1.4f, 13.5f, Sky.Evening),
		["alder_point_cup"] = new(Part.Home, 0.75f, 1, 5, -80, 13, 1.6f, 15.5f, Sky.Afternoon) { Bare = true, Shows = p => p.StandAt(0.5f) },
		["long_pier_turf_handicap"] = new(Part.Back, 0.3f, 0.9f, 7, -98, 15, 2.4f, 19, Sky.Evening) { Bare = true, With = (p, v) => p.Sails(v, 4) },
		// Meridian Park: the great stand, autumn trees.
		["harvest_moon_stakes"] = new(Part.Back, 0.2f, 0.9f, 5, -74, 13, 1.8f, 16.5f, Sky.Evening) { Bare = true },
		["meridian_sprint_prep"] = new(Part.Gate, 1.6f, 0, 8, 40, 12, 1.6f, 14.5f, Sky.Morning),
		["copper_beech_stakes"] = new(Part.Back, 0.1f, 0.9f, 6, -66, 13, 2, 16, Sky.Afternoon) { Bare = true },
		["ladies_mile"] = new(Part.Home, 0.5f, 1, 5, -72, 13, 1.7f, 16, Sky.Afternoon) { Bare = true, Shows = p => p.StandAt(-0.4f) },
		["acorn_futurity"] = new(Part.Home, 0, 0.3f, 6, 24, 15, 1.5f, 12.5f, Sky.Morning),
		["old_meridian_turf_classic"] = new(Part.Home, 0.3f, 1, 6, -86, 14, 2, 18, Sky.Afternoon) { Bare = true, Shows = p => p.StandAt(0) },
		["weathervane_handicap"] = new(Part.Back, 0.1f, 0.9f, 6, -56, 13, 1.8f, 15, Sky.Overcast) { Bare = true },
		["stonewall_lane_stakes"] = new(Part.Back, 0.1f, 0.9f, 6, -86, 13, 1.8f, 16.5f, Sky.Afternoon) { Bare = true, With = (p, v) => p.Wall(v) },
		["silver_birch_stakes"] = new(Part.Back, 0.35f, 0.95f, 6, -102, 13, 1.9f, 16.5f, Sky.Morning) { Bare = true, With = (p, v) => p.Birches(v) },
		["november_fillies_handicap"] = new(Part.Bend, 0.2f, 0.95f, 5, 38, 13, 1.6f, 14, Sky.Overcast),
		["last_leaf_stakes"] = new(Part.Home, 0.1f, 0.6f, 5, 142, 12, 1.7f, 14, Sky.Evening) { Leaves = true },
		["cup_juvenile"] = new(Part.Home, 0.05f, 0.4f, 6, 32, 14, 1.4f, 13, Sky.Morning),
		["cup_distaff"] = new(Part.Home, 0.6f, 1, 5, -64, 13, 1.7f, 15.5f, Sky.Afternoon) { Bare = true, Shows = p => p.StandAt(-0.7f) },
		["cup_sprint"] = new(Part.Gate, 1, 0, 9, 34, 13, 1.5f, 15, Sky.Afternoon),
		["cup_turf"] = new(Part.Pass, 0, 1, 7, -84, 14, 1.9f, 17.5f, Sky.Afternoon) { Bare = true, Shows = p => p.StandAt(0) },
		["meridian_cup"] = new(Part.Home, 0.6f, 0.97f, 5, -58, 12.5f, 1.4f, 14.5f, Sky.Evening) { Bare = true, Shows = p => p.StandAt(-0.5f) },
	};

	private RaceShow _show;
	private Shot _shot;
	private Racetrack _track;
	private RaceField _field;
	private Kickback _kickback;
	private Life _life;
	private RaceOrder _order;
	private Mood _mood;
	private Rng _rng;

	/// <summary>What the picture has to wait for.</summary>
	private Action _waits;

	private RacePath Path => _show.Path;

	protected override Vector3 ToSun => _track.ToSun;
	protected override FogVolume Haze => _track.Haze;

	/// <summary>Every stakes race of a season as it was run, by the name of its picture. A season bot plays the season.</summary>
	public static Dictionary<string, RaceShow> Season()
	{
		var shows = new Dictionary<string, RaceShow>();
		var names = Game.Content.Stakes.Select(s => s.Name).ToList();
		for (ulong seed = 5; seed < 40 && shows.Count < names.Count; seed++)
		{
			var engine = SeasonEngine.Start(Game.Content, new SeasonOptions { Seed = seed, Barn = "homebred", Class = 1 });
			var bot = new SeasonBot(engine, BotPlan.All[0], seed);
			while (engine.S.Phase != Phase.Over)
			{
				if (engine.S.Phase == Phase.RaceDay)
					foreach (var race in engine.S.ThisWeek.Where(r => names.Contains(r.Name) && !shows.ContainsKey(Prints.Race(r.Name)) && r.Entries.Count >= 6).ToList())
						shows[Prints.Race(race.Name)] = RaceShow.From(engine, engine.Run(race.Id));
				bot.Step();
			}
		}
		foreach (var missing in names.Where(n => !shows.ContainsKey(Prints.Race(n))))
			GD.PushError($"{missing} was never run by six horses");
		return shows;
	}

	public static RacePlace Of(string name, RaceShow show)
	{
		var shot = Shots[name[(name.LastIndexOf('/') + 1)..]];
		var turf = show.Path.Course.Surface == Surface.Turf;
		(show.Sky, show.Rain, show.Going) = (shot.Sky, shot.Rain, shot.Rain ? turf ? Going.Soft : Going.Sloppy : turf ? Going.Firm : Going.Fast);
		var place = new RacePlace { Name = "Race", _show = show, _shot = shot, _rng = Rng.Stream(0, name) };
		place.AddChild(place._track = Racetrack.Create(show));
		place.AddChild(place._field = RaceField.Create(show));
		place.AddChild(place._kickback = Kickback.Create(show, place._field, place._track));
		place.AddChild(place._life = Life.Create(show, place._field, place._track));
		var (light, dark) = place._track.Soil(show.Path.Course.Surface);
		place._field.Earth(dark.Lerp(light, 0.22f));
		(place._order, place._mood) = (new RaceOrder(show), new Mood(show));
		if (shot.Bare)
		{
			var rails = new[] { "rail_bar", "rail_post", "rail_pipe", "rail_stake" }.Select(Kit.Mesh).ToList();
			foreach (var part in place._track.FindChildren("*", nameof(MultiMeshInstance3D), true, false).Cast<MultiMeshInstance3D>().Where(m => rails.Contains(m.Multimesh.Mesh)))
				part.Visible = false;
		}
		// What drifts through the air would print as rings in the sky.
		if (!shot.Leaves)
			foreach (var air in place._track.FindChildren("*", nameof(MeshInstance3D), true, false).Cast<MeshInstance3D>().Where(m => m.MaterialOverride is ShaderMaterial { Shader.ResourcePath: "res://game/Nature/drift.gdshader" }))
				air.Visible = false;
		// From the far side the stand is a part of the distance, and not drawn as strongly as the horses are.
		if (shot.On == Part.Bend)
			foreach (var part in place._track.FindChildren("*", nameof(GeometryInstance3D), true, false).Cast<GeometryInstance3D>().Where(m => (m.Layers & RaceField.Layer) != 0))
				part.Layers = 1;
		place.SetUp();
		return place;
	}

	protected override void Seen(Camera3D camera, double time)
	{
		_track.SeenFrom(camera, time);
		_life.ShowAt(time, camera.Position);
	}

	protected override Scene Make(string card, Party party)
	{
		var (time, along, across) = Moment();
		var view = Easel(along, across);
		var scene = new Scene { Still = time, Camera = _ => view, Mist = 0.35f, Fill = _shot.Fill };
		scene.Acts.Add(t =>
		{
			_field.ShowAt(t);
			_kickback.ShowAt(t);
			_order.Update(t);
			_track.ShowAt(t, _order, _mood.At(t));
			_waits?.Invoke();
		});
		if (_shot.Bare)
			Rail(along);
		_shot.With?.Invoke(this, view);
		return scene;
	}

	// ---- Where they are, and where from ----

	/// <summary>When the leader comes to a place on the course.</summary>
	private double When(double along)
	{
		for (var time = 0.0; time < _field.End; time += 0.05)
			if (Enumerable.Range(0, _field.Now.Length).Max(i => _field.At(time, i).Along) >= along)
				return time;
		return _field.End;
	}

	/// <summary>The moment, and the place on the course to look at, that make the best picture. Every moment is judged by how the horses would stand in it.</summary>
	private (double Time, double Along, double Across) Moment()
	{
		if (_found is { } already)
			return already;
		var runners = Enumerable.Range(0, _field.Now.Length).ToList();
		if (_shot.On == Part.Gate)
		{
			var out_ = runners.Select(i => _field.At(_shot.From, i)).ToList();
			return (_found = (_shot.From, out_.Average(s => s.Along), out_.Average(s => s.Across))).Value;
		}
		var home = Path.StretchStart;
		var turn = home - Math.PI * (Path.Course.TurnRadius + RacePath.MeasuredOff);
		var pass = Path.Distance - Units.Metres(Path.Course.Furlongs);
		var (from, to) = _shot.On switch { Part.Pass => (Math.Max(40, pass - 220), pass + 30), Part.Back => (Math.Max(20, turn - Path.Course.Straight), turn), Part.Bend => (turn, home), _ => (home, Path.Distance) };
		var (best, found) = (double.MinValue, (0.0, 0.0, 0.0));
		for (var time = When(from + (to - from) * _shot.From); time <= When(from + (to - from) * _shot.To); time += 0.12)
		{
			var field = runners.Select(i => _field.At(time, i)).OrderByDescending(s => s.Along).ToList();
			for (var first = 0; first < field.Count; first++)
				for (var last = first + 1; last < field.Count && last <= first + _shot.Horses; last++)
				{
					var group = field.GetRange(first, last - first + 1);
					var (along, across) = ((group[0].Along + group[^1].Along) / 2, group.Average(s => s.Across));
					var worth = Worth(Easel(along, across), field);
					if (worth > best)
						(best, found) = (worth, (time, along, across));
				}
		}
		return (_found = found).Value;
	}

	private (double, double, double)? _found;

	/// <summary>How good a picture is: many horses, whole, well apart, and none so near that it fills the paper.</summary>
	private double Worth(View view, List<Stance> field)
	{
		var seen = new Transform3D(Basis.LookingAt(view.Target - view.Eye), view.Eye).AffineInverse();
		var half = Mathf.Tan(Mathf.DegToRad(view.Fov) / 2);
		// From -1 to 1 across the picture and up it.
		(Vector2 At, float Far) On(Vector3 place)
		{
			var p = seen * place;
			return (new Vector2(p.X / (-p.Z * half * Shape), p.Y / (-p.Z * half)), -p.Z);
		}
		var worth = 0.0;
		var stand = new List<(float At, float Size, float Far)>();
		foreach (var horse in field)
		{
			var ground = _field.Ground(horse.Along, horse.Across);
			var (middle, far) = On(ground.Origin + Vector3.Up * 1.2f);
			if (far < 3)
				continue;
			var (nose, tail) = (On(ground * new Vector3(0, 1.4f, 1.9f)).At.X, On(ground * new Vector3(0, 1.4f, -1.3f)).At.X);
			var (feet, cap) = (On(ground.Origin).At.Y, On(ground.Origin + Vector3.Up * 2.6f).At.Y);
			var (left, right) = (Math.Min(nose, tail) - 0.03f, Math.Max(nose, tail) + 0.03f);
			if (right < -1 || left > 1)
				continue;
			var size = (cap - feet) / 2;
			if (left < -1 || right > 1)
				// Only a part of it is in the picture: the nearer, the worse.
				worth -= size * 3.2 * Math.Min(1, (right - left) * 2);
			else
			{
				worth += Math.Min(1, size * 2.2);
				worth -= Math.Max(0, cap - 0.92) * 4 + Math.Max(0, -0.97 - feet) * 5;
				stand.Add((middle.X, size, far));
			}
		}
		// Whoever stands behind another is not seen.
		for (var i = 0; i < stand.Count; i++)
			for (var k = i + 1; k < stand.Count; k++)
			{
				var room = 0.10f + 0.16f * Math.Min(stand[i].Size, stand[k].Size);
				worth -= 0.9 * Math.Max(0, 1 - Math.Abs(stand[i].At - stand[k].At) / room);
			}
		if (stand.Count == 0)
			return -10;
		// All of them in one corner leave the rest empty.
		var weight = stand.Sum(s => s.Size);
		worth -= Math.Abs(stand.Sum(s => s.At * s.Size) / weight) * 1.6;
		if (_shot.Shows is { } landmark)
		{
			var (at, far) = On(landmark(this));
			worth -= far < 0 ? 6 : Math.Max(0, Math.Abs(at.X) - 0.62) * 5;
		}
		return worth;
	}

	private View Easel(double along, double across)
	{
		var ground = _field.Ground(along, across);
		var turn = Mathf.DegToRad(_shot.Around);
		var high = _shot.Wide / Shape;
		var eye = ground.Origin + _shot.Far * (Mathf.Cos(turn) * ground.Basis.Z - Mathf.Sin(turn) * ground.Basis.X) + Vector3.Up * _shot.Up;
		// Their feet stand a little over the lower edge.
		var target = ground.Origin + Vector3.Up * (0.40f * high);
		return new View(eye, target, Mathf.RadToDeg(2 * Mathf.Atan(high / 2 / eye.DistanceTo(target))));
	}

	/// <summary>A place on the course, out from the inside rail.</summary>
	private Vector3 At(double along, double across, double up = 0) => _field.Ground(along, across).Origin + Vector3.Up * (float)up;

	private double Width => Path.Course.Width;

	/// <summary>A place on the front of the stand, from -1 to 1 along it.</summary>
	private Vector3 StandAt(float along)
	{
		var (half, middle) = Stand.Extent(_track);
		return new Vector3(middle + along * half, 6, _track.StandFront + 8);
	}

	private Vector3 Boathouse => new(_track.Oval.Half * 0.55f, 3, -_track.Oval.Radius - _track.Oval.Edge - Land.Lane - 24);

	// ---- What a painter would add ----

	private void Put(Shapes shapes, Vector3 at, float turn = 0, Material material = null)
	{
		var piece = Put(shapes.Stand(at, material));
		piece.Rotation = new Vector3(0, turn, 0);
	}

	/// <summary>Something that belongs to the landscape: it is painted softly, without the strong line round it that figures have.</summary>
	private Node3D Behind(Node3D piece, float turn = 0)
	{
		AddChild(piece);
		piece.Rotation = new Vector3(0, turn, 0);
		return piece;
	}

	/// <summary>The rail on the far side of them, in place of those that were left out.</summary>
	private void Rail(double along)
	{
		var far = _shot.Around < 0 ? Width + 0.4 : -0.4;
		var white = new Color("d9d5c9");
		var rail = new Shapes();
		for (var s = along - 60; s < along + 60; s += 3)
			rail.Beam(At(s, far, 1.12), At(s + 3, far, 1.12), 0.10f, white).Beam(At(s, far, 0.62), At(s + 3, far, 0.62), 0.07f, white).Beam(At(s, far), At(s, far, 1.12), 0.09f, white);
		Behind(rail.Stand(Vector3.Zero));
	}

	private void Train(View view)
	{
		if (_track.FindChild("Train", true, false) is not Train train)
			return;
		// The time of the race runs on, but this one waits for its picture.
		var ahead = (train.Position.Z - view.Eye.Z) / (view.Target.Z - view.Eye.Z);
		var x = view.Eye.X + (view.Target.X - view.Eye.X) * ahead;
		_waits = () => train.Position = train.Position with { X = x + 30 };
	}

	/// <summary>Somewhere on the ground in front of the easel, so far from it and from -1 to 1 across the picture.</summary>
	private static Vector3 Before(View view, float far, float across)
	{
		var ahead = new Vector3(view.Target.X - view.Eye.X, 0, view.Target.Z - view.Eye.Z).Normalized();
		var half = Mathf.Tan(Mathf.DegToRad(view.Fov) / 2) * Shape;
		return new Vector3(view.Eye.X, 0, view.Eye.Z) + ahead * far + ahead.Cross(Vector3.Up) * across * half * far;
	}

	private void Flowers(View view, Func<Rng, Shapes> flower)
	{
		var kinds = Enumerable.Range(0, 9).Select(_ => flower(_rng).Build()).ToList();
		for (var i = 0; i < 230; i++)
		{
			var far = (float)_rng.Range(1.9, 6.4);
			// They stand in clumps.
			var clump = Math.Sin(i * 2.4) * 0.9 + _rng.Normal(0, 0.10);
			Put(new MeshInstance3D { Mesh = kinds[i % kinds.Count], Position = Before(view, far, (float)clump), Rotation = new Vector3(0, (float)_rng.Range(0, 6), (float)_rng.Normal(0, 0.10)), Scale = Vector3.One * (float)_rng.Range(0.8, 1.25) });
		}
	}

	private static Shapes Crocus(Rng rng)
	{
		var petal = new[] { new Color("7d56a8"), new Color("f0b429"), new Color("f3eee4"), new Color("9a78c4") }[rng.Int(0, 4)];
		var green = new Color("6f9a4a");
		var shapes = new Shapes().Beam(Vector3.Zero, new Vector3(0, 0.13f, 0), 0.016f, new Color("b9cf9a"));
		shapes.Loft(petal, 6, new Vector3(0, 0.12f, 0), (0, 0.012f, 0.012f), (0.05f, 0.045f, 0.045f), (0.11f, 0.052f, 0.052f), (0.17f, 0.018f, 0.018f));
		for (var i = 0; i < 4; i++)
		{
			var way = new Vector3(Mathf.Cos(i * 1.7f), 0, Mathf.Sin(i * 1.7f));
			shapes.Beam(way * 0.01f, way * 0.09f + Vector3.Up * 0.17f, 0.014f, green);
		}
		return shapes;
	}

	private static Shapes Bluebell(Rng rng)
	{
		var bell = new[] { new Color("4d63b8"), new Color("6a70cc"), new Color("7d6cc0") }[rng.Int(0, 3)];
		var stem = new Color("5f8a45");
		var top = new Vector3(0.10f, 0.36f, 0);
		var shapes = new Shapes().Beam(Vector3.Zero, new Vector3(0.02f, 0.24f, 0), 0.014f, stem).Beam(new Vector3(0.02f, 0.24f, 0), top, 0.011f, stem);
		for (var i = 0; i < 6; i++)
		{
			var at = new Vector3(0.02f, 0.21f, 0).Lerp(top, i / 5f) + new Vector3(0.035f, -0.03f, i % 2 * 0.05f - 0.025f);
			shapes.Drum(at, at + new Vector3(0.006f, -0.055f, 0), 0.012f, 0.028f, bell, 6);
		}
		for (var i = 0; i < 4; i++)
			shapes.Beam(Vector3.Zero, new Vector3(Mathf.Cos(i * 1.6f) * 0.12f, 0.19f, Mathf.Sin(i * 1.6f) * 0.12f), 0.018f, stem.Darkened(0.12f));
		return shapes;
	}

	/// <summary>Gas lamps behind them, just lit.</summary>
	private void Lamps(View view)
	{
		var (time, along, _) = Moment();
		var iron = new Color("23282a");
		var glow = new StandardMaterial3D { AlbedoColor = new Color("ffd890"), EmissionEnabled = true, Emission = new Color("ffc060"), EmissionEnergyMultiplier = 5, ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel };
		for (var i = -4; i <= 4; i++)
		{
			var foot = At(along + i * 6.2, Width + 2.2);
			Put(new Shapes().Drum(Vector3.Zero, new Vector3(0, 0.5f, 0), 0.16f, 0.10f, iron, 10).Drum(new Vector3(0, 0.5f, 0), new Vector3(0, 3.5f, 0), 0.055f, 0.045f, iron, 8).Beam(new Vector3(-0.32f, 3.2f, 0), new Vector3(0.32f, 3.2f, 0), 0.05f, iron)
				.Drum(new Vector3(0, 4.12f, 0), new Vector3(0, 4.36f, 0), 0.30f, 0.05f, iron, 6).Drum(new Vector3(0, 3.5f, 0), new Vector3(0, 3.56f, 0), 0.17f, 0.17f, iron, 6), foot);
			Put(new Shapes().Drum(new Vector3(0, 3.56f, 0), new Vector3(0, 4.12f, 0), 0.16f, 0.27f, Colors.White, 6), foot, 0, glow);
		}
	}

	private void Wall(View view)
	{
		var (_, along, _) = Moment();
		var stones = new[] { new Color("9a917f"), new Color("857d6d"), new Color("a79d88"), new Color("776f60") };
		var wall = new Shapes();
		for (var row = 0; row < 4; row++)
			for (var s = along - 34 + _rng.Range(0, 0.6); s < along + 34;)
			{
				var (long_, high) = (_rng.Range(0.55, 1.15), 0.36);
				var (a, b) = (At(s + 0.02, Width + 5.4 + _rng.Range(-0.04, 0.04), 0.18 + row * high), At(s + long_ - 0.02, Width + 5.4, 0.18 + row * high));
				wall.Beam(a, b, 0.34f, _rng.Pick(stones).Lightened((float)_rng.Range(0, 0.10)));
				s += long_;
			}
		Put(wall, Vector3.Zero);
	}

	private void Birches(View view)
	{
		var (_, along, _) = Moment();
		var crowns = new List<Transform3D>();
		for (var i = 0; i < 15; i++)
		{
			var foot = At(along - 30 + i * 4.1 + _rng.Range(-1.2, 1.2), Width + 7 + _rng.Range(0, 7));
			var (tall, lean) = (_rng.Range(8.5, 11.5), _rng.Range(-0.5, 0.5));
			var top = new Vector3((float)lean, (float)tall, 0);
			var tree = new Shapes().Drum(Vector3.Zero, top * 0.92f, 0.15f, 0.05f, new Color("ece8dd"), 9);
			for (var k = 0; k < 13; k++)
			{
				var at = (float)_rng.Range(0.03, 0.6);
				var way = (float)_rng.Range(0, 6.3);
				var wide = Mathf.Lerp(0.15f, 0.05f, at);
				tree.Ball(top * at + new Vector3(Mathf.Cos(way), 0, Mathf.Sin(way)) * wide * 0.72f, new Vector3(0.07f, (float)_rng.Range(0.03, 0.08), 0.07f), new Color("2f2b28"), 6, 4);
			}
			// Three thin crowns one over the other, in the gold of the poplars.
			foreach (var (up, wide, high, off) in new[] { (0.24, 0.40, 0.52, -0.5), (0.40, 0.36, 0.46, 0.55), (0.60, 0.27, 0.38, 0) })
				crowns.Add(new Transform3D(new Basis(Vector3.Up, (float)_rng.Range(0, 6.3)).Scaled(new Vector3((float)wide, (float)high, (float)wide) * (float)(tall / 10)), foot + top * (float)up + Vector3.Right * (float)off));
			Behind(tree.Stand(foot));
		}
		var grove = Behind(new Node3D());
		grove.Strew(Foliage.Tree("tree_b", TimeOfYear.Fall), crowns, [.. crowns.Select(_ => new Color(0.5f, (float)_rng.Range(0.4, 0.6), 0, 0))]);
	}

	private void Sails(View view, int count)
	{
		var ahead = (view.Target - view.Eye) with { Y = 0 };
		ahead = ahead.Normalized();
		for (var i = 0; i < count; i++)
		{
			// Out on the water, wherever the picture looks.
			var far = (float)_rng.Range(115, 260);
			var at = Before(view, far, -0.92f + 1.84f * (i + 0.5f + (float)_rng.Range(-0.35, 0.35)) / count);
			var boat = Behind(Landmarks.Boat(i).Stand(at with { Y = Land.WaterLevel }));
			boat.RotationDegrees = new Vector3(0, (float)_rng.Range(-35, 35), (float)_rng.Range(-9, -4));
			boat.Scale = Vector3.One * (float)_rng.Range(0.9, 1.25);
		}
	}

	/// <summary>Three of them on their way over: the neck folded, broad wings with dark ends, the legs trailing behind.</summary>
	private void Herons(View view)
	{
		Color grey = new("a9b4be"), dark = new("4b5663"), pale = new("ece9e0"), beak = new("d9a441"), leg = new("6e6a52");
		var pitch = Mathf.Atan2(view.Target.Y - view.Eye.Y, new Vector2(view.Target.X - view.Eye.X, view.Target.Z - view.Eye.Z).Length());
		var ahead = view.Target - view.Eye;
		foreach (var (far, across, up, beat, turn) in new[] { (17f, -0.36f, 0.60f, 0.95f, 0.50f), (20.5f, -0.13f, 0.76f, -0.30f, 0.62f), (23f, 0.09f, 0.60f, 0.42f, 0.44f) })
		{
			var bird = new Shapes().Ball(new Vector3(-0.02f, 0, 0), new Vector3(0.46f, 0.13f, 0.12f), grey, 12, 8).Ball(new Vector3(0.40f, 0.03f, 0), new Vector3(0.17f, 0.15f, 0.09f), pale, 10, 8).Ball(new Vector3(0.56f, 0.15f, 0), new Vector3(0.12f, 0.065f, 0.055f), pale, 10, 6)
				.Drum(new Vector3(0.65f, 0.15f, 0), new Vector3(1.0f, 0.11f, 0), 0.034f, 0.004f, beak, 7).Beam(new Vector3(0.62f, 0.20f, 0), new Vector3(0.34f, 0.23f, 0), 0.022f, dark)
				.Drum(new Vector3(-0.40f, -0.02f, 0), new Vector3(-1.12f, -0.09f, 0), 0.026f, 0.017f, leg, 6).Beam(new Vector3(-1.10f, -0.09f, 0), new Vector3(-1.30f, -0.08f, 0), 0.03f, leg);
			foreach (var side in new[] { -1, 1 })
			{
				// From the shoulder to the tip: the arm goes up with the beat, the hand comes after it.
				(Vector3 Lead, Vector3 Middle, Vector3 Trail) Rib(float s)
				{
					var (z, y) = (0.07f + 1.12f * s * (1 - 0.14f * Mathf.Abs(beat)), 0.06f + beat * (0.98f * s - 0.36f * s * s) + 0.20f * Mathf.Sin(Mathf.Pi * Mathf.Min(1, s * 1.25f)));
					var (lead, trail) = (0.24f + 0.20f * Mathf.Sin(Mathf.Pi * 0.75f * s) - 0.46f * s * s * s, -0.34f - 0.12f * Mathf.Sin(Mathf.Pi * s) + 0.34f * s * s * s * s);
					Vector3 At(float x) => new(x, y - 0.04f * Mathf.Abs(x), side * z);
					return (At(lead), At(Mathf.Lerp(lead, trail, 0.46f)), At(trail));
				}
				const int ribs = 8;
				for (var i = 0; i < ribs; i++)
				{
					var (a, b) = (Rib(i / (float)ribs), Rib((i + 1) / (float)ribs));
					foreach (var (face, tint) in new[] { (new[] { a.Lead, b.Lead, b.Middle, a.Middle }, i > 5 ? dark : grey), ([a.Middle, b.Middle, b.Trail, a.Trail], dark) })
						bird.Face(tint, face).Face(tint, [.. face.Reverse()]);
				}
			}
			var piece = Put(bird.Stand(Before(view, far, across) + Vector3.Up * (view.Eye.Y + far * Mathf.Tan(pitch + up * Mathf.DegToRad(view.Fov) / 2))));
			// Across the picture and a little toward the easel, so that both wings are seen.
			piece.Rotation = new Vector3(0.10f, Mathf.Atan2(-ahead.X, -ahead.Z) - turn, 0.06f);
		}
	}
}
