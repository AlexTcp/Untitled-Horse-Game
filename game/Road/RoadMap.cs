using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Mornings;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Race.Scenery;

namespace HorseGame.Road;

using Environment = Godot.Environment;

/// <summary>What the map shows.</summary>
/// <param name="Leg">1 on the way to the second meet, 2 to the third.</param>
/// <param name="From">The season that ends, and with it the colours of the country.</param>
/// <param name="To">The next one.</param>
/// <param name="Coats">Of the horses that travel.</param>
public sealed record RoadPlan(int Leg, TimeOfYear From, TimeOfYear To, Silks Silks, IReadOnlyList<Color> Coats);

/// <summary>
/// The country the season goes through, as a painted map with everything standing on it: hills, woods, towns and the four tracks.
/// The vans of the barn drive along its road, and the next season spreads over the paper as they pass.
/// </summary>
public sealed partial class RoadMap : Node3D
{
	private readonly List<Action<double>> _acts = [];
	private Country _land;
	private RoadPlan _plan;
	private Route _road;
	private Vans _vans;
	private Camera3D _camera;
	private ShaderMaterial _paper, _leaves, _way;
	private float _before, _front = -1;
	private double _time;
	private double? _left;
	private View _rest = new(new Vector3(0, 24, 20), Vector3.Zero, 34);
	private Func<double, Vector3> _funnel;
	private Vapour _dust;

	/// <summary>Seconds from one track to the next.</summary>
	public const double Trip = 10.5;

	/// <summary>The vans have arrived.</summary>
	public event Action Arrived;

	public static RoadMap Create(RoadPlan plan)
	{
		var map = new RoadMap { Name = "RoadMap", _plan = plan, _land = Country.Get() };
		map._road = map._land.Legs[plan.Leg];
		map._before = map._land.Legs.Take(plan.Leg).Sum(l => l.Length);
		map.Light();
		map.Paper();
		map.Grow();
		map.Build();
		map.Tracks();
		map.Rails();
		map.Water();
		map.AddChild(map._vans = Vans.Create(map._land, map._road, Yard.House(plan.Silks).Door, Yard.House(plan.Silks).Trim, plan.Coats));
		map.AddChild(new MeshInstance3D
		{
			Name = "Pen", Mesh = new QuadMesh { Size = Vector2.One }, CustomAabb = new Aabb(Vector3.One * -500, Vector3.One * 1000), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Road/pen.gdshader"), RenderPriority = 127 },
		});
		map.Smoke();
		map.Leaves_();
		map.Drive(0);
		map.ShowAt(0);
		return map;
	}

	public override void _Process(double delta)
	{
		ShowAt(_time + delta);
		if (_time - _left >= Trip)
		{
			SetProcess(false);
			Arrived?.Invoke();
		}
	}

	public void ShowAt(double time)
	{
		_time = time;
		if (_left is { } left)
			Travel((float)(time - left));
		else
		{
			var sway = Settings.CalmMotion ? 0 : 0.10f;
			Look(_rest with { Eye = _rest.Eye + new Vector3(Mathf.Sin((float)time * 0.21f), 0, Mathf.Sin((float)time * 0.16f + 1) * 0.6f) * sway });
		}
		foreach (var act in _acts)
			act(time);
	}

	// ---- The way to the next track ----

	/// <summary>The vans leave.</summary>
	public void Leave() => _left = _time;

	/// <summary>For pictures: how it looks so many seconds after the vans have left.</summary>
	public void ShowTrip(float seconds)
	{
		_left = _time - seconds;
		ShowAt(_time);
	}

	/// <summary>How far they have come after so many seconds, 0 to 1: they gather way, and slow down before the gate.</summary>
	private static float Share(float seconds)
	{
		// The area under a line that rises for a while, stays level and falls again.
		const float start = 0.5f, stop = (float)Trip - 0.9f, rise = 1.7f, fall = 2.2f;
		var t = Mathf.Clamp(seconds - start, 0, stop - start);
		var whole = stop - start - (rise + fall) / 2;
		var end = stop - start - fall;
		var far = t < rise ? t * t / rise / 2 : t < end ? t - rise / 2 : end - rise / 2 + (t - end) - (t - end) * (t - end) / fall / 2;
		return far / whole;
	}

	private void Travel(float seconds)
	{
		var share = Share(seconds);
		var speed = (Share(seconds + 0.05f) - Share(seconds - 0.05f)) * 10 * _road.Length;
		Drive(share, speed / 2, share + 1.7f * Mathf.Pow(Mathf.Clamp((seconds - (float)Trip * 0.62f) / ((float)Trip * 0.36f), 0, 1), 1.6f));
		if (Settings.CalmMotion)
		{
			Look(_rest);
			return;
		}
		// Down to the vans, along with them, and up again before the next track. The eye takes the bends wider than the road.
		var (at, ahead) = (Vector2.Zero, Vector2.Zero);
		for (var i = -4; i <= 4; i++)
		{
			at += _road.At(Along(share) - 0.4f + i * 0.35f) / 9;
			ahead += _road.At(Along(share) + 0.9f + i * 0.35f) / 9;
		}
		var turn = Mathf.Lerp(-0.62f, 0.50f, share);
		var chase = new View(_land.On(at) + new Vector3(Mathf.Sin(turn) * 3.5f, 2.55f, Mathf.Cos(turn) * 3.5f), _land.On((at + ahead) / 2, 0.15f), 32);
		var next = _land.Tracks[_plan.Leg + 1];
		var there = new View(_land.On(next.Middle) + new Vector3(0.6f, 5.3f, 7.7f), _land.On(next.Middle + new Vector2(0.1f, 0.75f)), 32);
		var (down, up) = (Mathf.SmoothStep(0.2f, 3.0f, seconds), Mathf.SmoothStep((float)Trip - 3.6f, (float)Trip - 0.6f, seconds));
		Look(Between(Between(_rest, chase, down), there, up));
	}

	private static View Between(View a, View b, float t) => new(a.Eye.Lerp(b.Eye, t), a.Target.Lerp(b.Target, t), Mathf.Lerp(a.Fov, b.Fov, t));

	private float Along(float share) => Mathf.Lerp(_vans?.Long + 0.35f ?? 0, _road.Length - 0.10f, share);

	/// <summary>Looks at the whole way to the next track, so that it fills what the papers leave free.</summary>
	/// <param name="free">Of the screen, in its points.</param>
	public void Frame(Rect2 free, Vector2 screen)
	{
		const float fov = 32, down = 50;
		var next = _land.Tracks[_plan.Leg + 1];
		var start = _road.At(0.2f);
		var seen = new[] { _land.On(start + new Vector2(-0.3f, 0.35f)), _land.On(next.Middle + new Vector2(next.Long / 2 + 0.2f, 0)), _land.On(next.Middle - new Vector2(0, next.Wide / 2 + 0.4f), 0.5f), _land.On(next.Written + new Vector2(2.35f, 0.4f)) };
		var ahead = new Vector3(0, -Mathf.Sin(Mathf.DegToRad(down)), -Mathf.Cos(Mathf.DegToRad(down)));
		var up = new Vector3(0, -ahead.Z, ahead.Y);
		var long_ = screen.Y / 2 / Mathf.Tan(Mathf.DegToRad(fov / 2));
		var (target, away) = ((seen[0] + seen[1]) / 2, 22f);
		for (var turn = 0; turn < 24; turn++)
		{
			var eye = target - ahead * away;
			var box = new Rect2();
			foreach (var (i, point) in seen.Index())
			{
				var to = point - eye;
				var on = screen / 2 + new Vector2(to.X, -to.Dot(up)) * long_ / to.Dot(ahead);
				box = i == 0 ? new Rect2(on, Vector2.Zero) : box.Expand(on);
			}
			var more = Mathf.Max(box.Size.X / free.Size.X, box.Size.Y / free.Size.Y);
			var off = (box.GetCenter() - free.GetCenter()) * away / long_;
			target += new Vector3(off.X, 0, off.Y / Mathf.Sin(Mathf.DegToRad(down)));
			away *= Mathf.Lerp(1, more, 0.7f);
		}
		_rest = new View(target - ahead * away, target, fov);
		if (_left == null)
			Look(_rest);
	}

	/// <summary>Puts the vans so far along their way, 0 to 1, and turns the season behind them.</summary>
	/// <param name="front">How far the season has come, if it is to run ahead of the vans.</param>
	public void Drive(float share, float speed = 0, float front = -1)
	{
		var far = Along(share);
		_vans.ShowAt(far, _time, speed);
		_way.SetShaderParameter("done", _before + far);
		_front = share <= 0 ? -1 : Mathf.Max(share, front);
		foreach (var material in new[] { _paper, _leaves })
			material.SetShaderParameter("front", _front);
	}

	public void Look(View view)
	{
		_camera.LookAtFromPosition(view.Eye, view.Target, Vector3.Up);
		_camera.Fov = view.Fov;
	}

	// ---- Light ----

	private void Light()
	{
		var (sun, sky, bright) = _plan.To switch { TimeOfYear.Fall => (new Color("ffe2b8"), new Color("c4c8d6"), 1.42f), _ => (new Color("fff4e0"), new Color("c4ccda"), 1.36f) };
		var air = new Environment
		{
			BackgroundMode = Environment.BGMode.Color, BackgroundColor = new Color("1d1510"), AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = sky, AmbientLightEnergy = 0.54f, ReflectedLightSource = Environment.ReflectionSource.Disabled,
			TonemapMode = Environment.ToneMapper.Linear, SsaoEnabled = true, SsaoRadius = 0.22f, SsaoIntensity = 1.6f, SsaoPower = 1.4f,
		};
		AddChild(_camera = new Camera3D { Name = "Camera", Near = 0.2f, Far = 120, Current = true, Environment = air });
		// From the left, as the hills of the map are shaded.
		AddChild(new DirectionalLight3D
		{
			Name = "Sun", Basis = Basis.LookingAt(-new Vector3(-0.80f, 0.66f, 0.30f).Normalized(), Vector3.Up), LightColor = sun, LightEnergy = bright, LightAngularDistance = 0.8f, ShadowEnabled = true, ShadowBias = 0.03f, ShadowNormalBias = 1.4f, ShadowBlur = 1.0f,
			DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits, DirectionalShadowBlendSplits = true, DirectionalShadowMaxDistance = 48, DirectionalShadowSplit1 = 0.14f, DirectionalShadowSplit2 = 0.32f, DirectionalShadowSplit3 = 0.60f, LightSpecular = 0.2f,
		});
	}

	// ---- The map ----

	private static string Wash(TimeOfYear year) => $"res://assets/prints/map/{year.ToString().ToLowerInvariant()}.webp";

	private void Paper()
	{
		_paper = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Road/country.gdshader") };
		_paper.SetShaderParameter("ink", GD.Load<Texture2D>("res://assets/prints/map/ink.webp"));
		_paper.SetShaderParameter("before", GD.Load<Texture2D>(Wash(_plan.From)));
		_paper.SetShaderParameter("after", GD.Load<Texture2D>(Wash(_plan.To)));
		_paper.SetShaderParameter("size", _land.Size);
		AddChild(new MeshInstance3D { Name = "Paper", Mesh = _land.Ground(_plan.Leg), MaterialOverride = _paper });
		// The table under it.
		AddChild(new MeshInstance3D { Name = "Table", Mesh = new PlaneMesh { Size = new Vector2(200, 160) }, Position = new Vector3(0, -0.05f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("5a3a26"), Roughness = 0.6f } });
		// The way of the whole season, in red pencil.
		var (points, uvs) = (new List<Vector3>(), new List<Vector2>());
		var far = 0f;
		foreach (var leg in _land.Legs)
		{
			for (var at = 0f; at < leg.Length; at += 0.06f)
			{
				var way = (leg.At(at + 0.03f) - leg.At(at - 0.03f)).Normalized();
				var side = new Vector2(-way.Y, way.X) * 0.0425f;
				points.AddRange([_land.On(leg.At(at) - side, 0.006f), _land.On(leg.At(at) + side, 0.006f)]);
				uvs.AddRange([new Vector2(far + at, 0), new Vector2(far + at, 1)]);
			}
			far += leg.Length;
		}
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
		arrays[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
		var ribbon = new ArrayMesh();
		ribbon.AddSurfaceFromArrays(Mesh.PrimitiveType.TriangleStrip, arrays);
		_way = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Road/way.gdshader") };
		AddChild(new MeshInstance3D { Name = "Way", Mesh = ribbon, MaterialOverride = _way, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
	}

	private static readonly Dictionary<TimeOfYear, string[]> Leaves = new()
	{
		[TimeOfYear.Spring] = ["a2c65a", "8cb650", "bcd368", "7cab4e", "f8dcdc"], [TimeOfYear.Summer] = ["689a48", "588a46", "80ac52", "4f8046", "74a34a"], [TimeOfYear.Fall] = ["cf5a2c", "e39a35", "efc446", "a9482a", "b9a43c"],
	};

	private static readonly Dictionary<TimeOfYear, string[]> Orchard = new()
	{
		[TimeOfYear.Spring] = ["fbe0e0", "fdf0ea", "f7cdd2", "fce8e2", "f5d8d8"], [TimeOfYear.Summer] = ["6b9a44", "5f9142", "76a34b", "6b9a44", "5f9142"], [TimeOfYear.Fall] = ["c9702f", "d98a35", "b9562c", "d98a35", "c9702f"],
	};

	private static readonly string[] Firs = ["4f7d58", "578660", "467354", "5e8c5e", "4f7d58"];

	private void Grow()
	{
		_leaves = Foliage_(Leaves[_plan.From], Leaves[_plan.To]);
		var orchard = Foliage_(Orchard[_plan.From], Orchard[_plan.To]);
		var firs = Foliage_(Firs, Firs);
		var rng = Rng.Stream(3, "map");
		for (var kind = 0; kind < 5; kind++)
		{
			var (places, tints) = (new List<Transform3D>(), new List<Color>());
			foreach (var tree in _land.Trees(kind))
			{
				var at = new Vector2(tree.X, tree.Z);
				places.Add(new Transform3D(new Basis(Vector3.Up, (float)rng.Range(0, Mathf.Tau)).Scaled(new Vector3(tree.Size, tree.Size * (float)rng.Range(0.88, 1.12), tree.Size)), _land.On(at)));
				// Only some of the trees in the woods are in blossom.
				var which = (float)rng.Next();
				if (kind != 3 && which >= 0.8f && rng.Chance(0.55))
					which -= 0.4f;
				tints.Add(new Color((_land.Turns(at, _plan.Leg) + 1) / 4, which, (float)rng.Next(), (float)rng.Next()));
			}
			this.Strew(Miniatures.Tree(kind), places, tints, kind switch { 2 => firs, 3 => orchard, _ => _leaves }, square: 8);
		}
		_acts.Add(_ => orchard.SetShaderParameter("front", _front));
	}

	private static ShaderMaterial Foliage_(string[] before, string[] after)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Road/leaves.gdshader") };
		material.SetShaderParameter("before", before.Select(c => new Color(c)).ToArray());
		material.SetShaderParameter("after", after.Select(c => new Color(c)).ToArray());
		return material;
	}

	private MeshInstance3D Put(Mesh mesh, Vector2 at, float turn = 0, float size = 1, float up = 0)
	{
		var thing = new MeshInstance3D { Mesh = mesh, MaterialOverride = Vans.Look, Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(turn)).Scaled(Vector3.One * size), _land.On(at, up)) };
		AddChild(thing);
		return thing;
	}

	private void Build()
	{
		var rng = Rng.Stream(4, "map");
		for (var kind = 0; kind < 8; kind++)
		{
			var places = new List<Transform3D>[Miniatures.Paints];
			foreach (var house in _land.Houses(kind))
			{
				var at = new Vector2(house.X, house.Z);
				(places[rng.Int(0, places.Length)] ??= []).Add(new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(house.Turn)).Scaled(Vector3.One * house.Size), _land.On(at)));
			}
			for (var paint = 0; paint < places.Length; paint++)
				if (places[paint] != null)
					this.Strew(Miniatures.House(kind, paint), places[paint], material: Vans.Look, square: 12);
		}
		for (var kind = -1; kind < 2; kind++)
			this.Strew(Miniatures.Beast(kind), [.. _land.Beasts(kind).Select(b => new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(b.Turn)), _land.On(new Vector2(b.X, b.Z))))], material: Vans.Look, square: 12);
		foreach (var (at, turn, length, wide) in _land.Bridges)
			Put(Miniatures.Bridge(length, wide).Build(Vans.Look), at, turn);
		Put(Miniatures.Lighthouse, new Vector2(-15.25f, 10.15f), -20, 1.15f);
	}

	private void Tracks()
	{
		foreach (var track in _land.Tracks)
		{
			var turn = Mathf.DegToRad(track.Turn);
			Vector2 On(float along, float across) => track.Middle + new Vector2(along * Mathf.Cos(turn) + across * Mathf.Sin(turn), -along * Mathf.Sin(turn) + across * Mathf.Cos(turn));
			var (walls, roof) = track.Id switch { "cinder" => (new Color("a05a45"), new Color("51555c")), "alder" => (new Color("ece9dc"), new Color("6e8793")), "meridian" => (new Color("d8c9a6"), new Color("47604f")), _ => (new Color("b9a98c"), new Color("7d5138")) };
			Put(Miniatures.Stand(track.Id, walls, roof), On(0.1f, -track.Wide / 2 - 0.22f), track.Turn, track.Id == "meridian" ? 1.25f : track.Id == "saltmarsh" ? 0.85f : 1.05f);
			Put(Miniatures.Post, On(0.42f, -track.Wide / 2 - 0.045f), 0, 1.1f);
		}
		// Your row of boxes stands by the road at the track you leave, with your flag over it.
		var (door, trim) = Yard.House(_plan.Silks);
		var boxes = Miniatures.Boxes(door, trim).Build(Vans.Look);
		var start = _road.At(0.5f);
		Put(boxes, start + new Vector2(0.1f, -0.30f), 0, 0.9f);
	}

	// ---- What moves ----

	private void Rails()
	{
		var line = _land.Railway;
		var (from, to) = (line.Length * 0.40f, line.Length * 0.74f);
		float High(float far) => 0.012f + 0.40f * Mathf.SmoothStep(from - 1.4f, from + 0.9f, far) * (1 - Mathf.SmoothStep(to - 0.9f, to + 1.4f, far));
		AddChild(new MeshInstance3D { Name = "Viaduct", Mesh = Miniatures.Viaduct(line, from - 1.0f, to + 1.0f, High, _land.Height), MaterialOverride = Vans.Look });
		var train = new List<(Node3D Car, float Back)>();
		for (var i = 0; i < 6; i++)
		{
			var car = new MeshInstance3D { Mesh = i == 0 ? Miniatures.Engine : Miniatures.Coach, MaterialOverride = Vans.Look };
			AddChild(car);
			train.Add((car, i == 0 ? 0 : 0.02f + i * 0.236f));
		}
		float Head(double time) => (float)((time * 0.42 + 9.5) % (line.Length + 9)) - 0.5f;
		_funnel = time =>
		{
			var far = Head(time) + 0.08f;
			return far > 0.3f && far < line.Length - 0.4f ? _land.On(line.At(far), High(far) + 0.16f) : Vector3.Down * 50;
		};
		_acts.Add(time =>
		{
			// Out of the west and into the hill; then a while nothing.
			var head = Head(time);
			foreach (var (car, back) in train)
			{
				var far = head - back;
				car.Visible = far > 0.3f && far < line.Length - 0.35f;
				if (!car.Visible)
					continue;
				var (a, b) = (_land.On(line.At(far + 0.07f), High(far + 0.07f) + 0.012f), _land.On(line.At(far - 0.07f), High(far - 0.07f) + 0.012f));
				var along = (a - b).Normalized();
				var across = along.Cross(Vector3.Up).Normalized();
				car.Transform = new Transform3D(new Basis(along, across.Cross(along), across).Scaled(Vector3.One * 1.15f), (a + b) / 2);
			}
		});
	}

	/// <summary>Smoke over the mills and the train, and the dust of the road.</summary>
	private void Smoke()
	{
		var smoke = Vapour.Create(new Vector3(-0.8f, 0.66f, 0.3f));
		_dust = Vapour.Create(new Vector3(-0.8f, 0.66f, 0.3f));
		foreach (var (puffs, shade, lit) in new[] { (smoke, "8d8884", "e2dad0"), (_dust, "d9c39a", "fff6e2") })
		{
			var look = (ShaderMaterial)puffs.MaterialOverride;
			look.SetShaderParameter("soft", 0.03f);
			look.SetShaderParameter("shade", new Color(shade));
			look.SetShaderParameter("lit", new Color(lit));
			AddChild(puffs);
		}
		foreach (var mill in _land.Houses(4))
		{
			var top = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(mill.Turn)).Scaled(Vector3.One * mill.Size), _land.On(new Vector2(mill.X, mill.Z))) * Miniatures.Chimney;
			smoke.Steam(_ => new Transform3D(Basis.Identity, top), Vector3.One * 0.01f, 10, 0.20f, 0.075f, 0.75f, 5.5);
		}
		smoke.Steam(time => new Transform3D(Basis.Identity, _funnel(time)), Vector3.One * 0.01f, 16, 0.13f, 0.055f, 0.80f, 3.2);
		for (var i = 0; i <= _vans.Count - 1; i++)
		{
			var van = i;
			_dust.Steam(time => new Transform3D(Basis.Identity, _left is not { } left || time < left ? Vector3.Down * 50 : _vans.Tail(van, Along(Share((float)(time - left))))), new Vector3(0.09f, 0.01f, 0.09f), 16, 0.34f, 0.10f, 1.0f, 1.5);
		}
		_acts.Add(smoke.ShowAt);
		_acts.Add(time =>
		{
			_dust.Visible = _left != null;
			if (_dust.Visible)
				_dust.ShowAt(time);
		});
	}

	/// <summary>Where the season turns, the wind takes the blossom or the leaves along.</summary>
	private void Leaves_()
	{
		var rng = Rng.Stream(6, "map");
		var colors = (_plan.To == TimeOfYear.Fall ? new[] { "d9602c", "e8a03a", "f0c84c", "b04a2a" } : ["ffeeee", "f9d5da", "fff8f0", "f4c3cc"]).Select(c => new Color(c)).ToArray();
		var many = new MultiMesh
		{
			TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, InstanceCount = 520, VisibleInstanceCount = 0,
			// Oval, and see-through by name only, so that the pen does not go round every one of them.
			Mesh = new Shapes().Face(Colors.White, new Vector3(-0.020f, 0, 0), new Vector3(-0.010f, 0.010f, 0.004f), new Vector3(0.008f, 0.011f, 0.004f), new Vector3(0.022f, 0, 0), new Vector3(0.008f, -0.011f, 0.004f), new Vector3(-0.010f, -0.010f, 0.004f))
				.Build(new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha }, thin: false),
		};
		var all = new (Vector3 Home, float Turns, float Own, Color Color)[many.InstanceCount];
		for (var i = 0; i < all.Length; i++)
		{
			var far = (float)rng.Range(0.3, _road.Length);
			var home = _road.At(far) + new Vector2((float)rng.Normal(0, 0.9, -2, 2), (float)rng.Normal(0, 0.9, -2, 2));
			all[i] = (_land.On(home, (float)rng.Range(0.10, 0.34)), _land.Turns(home, _plan.Leg), (float)rng.Next(), rng.Pick(colors));
		}
		AddChild(new MultiMeshInstance3D { Name = "Leaves", Multimesh = many, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-30, 0, -20), new Vector3(60, 6, 40)) });
		_acts.Add(time =>
		{
			var used = 0;
			if (_left != null)
				foreach (var (home, turns, own, color) in all)
				{
					var age = (_front - turns) / 0.16f;
					if (age is <= 0 or >= 1)
						continue;
					var (whirl, high) = (own * 40 + age * 9, Mathf.Sin(age * Mathf.Pi * 0.75f) * 0.42f);
					var at = home + new Vector3(age * 0.75f + Mathf.Sin(whirl) * 0.10f, high, -age * 0.20f + Mathf.Cos(whirl) * 0.10f);
					many.SetInstanceTransform(used, new Transform3D(Basis.FromEuler(new Vector3(whirl * 1.3f, whirl, own * 6 + age * 5)).Scaled(Vector3.One * Mathf.Min(1, (1 - age) * 4)), at));
					many.SetInstanceColor(used++, color);
				}
			many.VisibleInstanceCount = used;
		});
	}

	private void Water()
	{
		var rng = Rng.Stream(5, "map");
		void Sail(Vector2 middle, Vector2 reach, int kind, double pace, float size)
		{
			var boat = new MeshInstance3D { Mesh = Miniatures.Boat(kind), MaterialOverride = Vans.Look };
			AddChild(boat);
			var phase = rng.Range(0, Mathf.Tau);
			Vector3 At(double t) => new(middle.X + reach.X * Mathf.Cos((float)(t * pace + phase)), 0.012f, middle.Y + reach.Y * Mathf.Sin((float)(t * pace + phase)));
			_acts.Add(time =>
			{
				var (at, way) = (At(time), (At(time + 0.5) - At(time)).Normalized());
				var lean = 0.10f + 0.05f * Mathf.Sin((float)(time * 0.9 + phase));
				boat.Transform = new Transform3D((new Basis(way, Vector3.Up, way.Cross(Vector3.Up)) * new Basis(Vector3.Right, lean) * new Basis(Vector3.Back, 0.03f * Mathf.Sin((float)(time * 1.6 + phase)))).Scaled(Vector3.One * size), at);
			});
		}
		Sail(new Vector2(1.6f, -7.3f), new Vector2(1.6f, 0.5f), 0, 0.050, 1.25f);
		Sail(new Vector2(4.6f, -7.4f), new Vector2(1.5f, 0.6f), 0, -0.043, 1.15f);
		Sail(new Vector2(3.2f, -9.3f), new Vector2(2.4f, 0.35f), 0, 0.031, 1.0f);
		Sail(new Vector2(6.3f, -8.2f), new Vector2(0.8f, 0.7f), 0, 0.060, 1.1f);
		Sail(new Vector2(-20.6f, 10.9f), new Vector2(2.0f, 0.5f), 1, 0.030, 1.5f);
		Sail(new Vector2(-17.5f, 11.4f), new Vector2(1.6f, 0.6f), 1, -0.036, 1.35f);
		Sail(new Vector2(-10.2f, 12.6f), new Vector2(1.3f, 0.25f), 0, 0.034, 1.35f);
	}
}
