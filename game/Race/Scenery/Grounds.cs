using System.Collections.Generic;
using Godot;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Figures;
using HorseGame.Nature;
using HorseGame.Ui;

namespace HorseGame.Race.Scenery;

/// <summary>
/// The paddock of a track, without horses: a walking ring on a lawn, the open stalls in which they are saddled across its
/// far end, people along the fences on both sides, and something to look at in the middle. The ring lies round the origin
/// with its straights along X, and the stalls close it on -X.
/// </summary>
public sealed partial class Grounds : Node3D
{
	/// <summary>The path they walk on.</summary>
	public static readonly Oval Ring = new(6.5f, 4.4f, 3.2f);

	/// <summary>World X of the front of the stalls, Z of the fences on both sides, and the length of a panel of them.</summary>
	private const float Stalls = -19, Side = 10.8f, Panel = 3;

	/// <summary>Of the stalls: how wide each is, and how wide the gate between the two rows of four.</summary>
	private const float Bay = 3.5f, Gate = 5.2f;

	private RaceShow _show;
	private Setting _setting;
	private Rng _rng;
	private Crowd _crowd;
	private Grass _grass;
	private ShaderMaterial _water;

	public Vector3 ToSun { get; private set; }

	public static Grounds Create(RaceShow show)
	{
		var grounds = new Grounds { Name = "Grounds", _show = show, _setting = Land.Of(show.Track), _rng = Rng.Stream(0, "paddock of " + show.Track) };
		var wet = Racetrack.Wetness(show.Going);
		(grounds.ToSun, _) = Weather.Build(grounds, show.Sky, grounds._setting, show.Year, show.Rain, wet, close: true);
		grounds.Lay(wet);
		grounds.AddChild(grounds._grass = Grass.Create(Ring, grounds.Plan, new Vector2(1, -1), show.Going));
		var style = grounds._setting switch { Setting.Town => "cinder", Setting.Park => "meridian", _ => "alder" };
		grounds.Saddling(style);
		grounds.Fences(style);
		grounds.Middle(style);
		grounds.Trees();
		grounds.Stand();
		if (show.Occasion >= 3)
			grounds.Banners();
		return grounds;
	}

	public void ShowAt(Vector3 eye, Vector3 ahead, double time)
	{
		_crowd.ShowAt(time, 0.10f);
		_grass.ShowAt(eye, ahead, time);
		_water?.SetShaderParameter("clock", (float)time);
	}

	// ---- The ground ----

	private void Plan(ShaderMaterial material)
	{
		Ring.Plan(material);
		material.SetShaderParameter("outside", new Vector2(Ring.Width, 400));
		material.SetShaderParameter("paved", new Vector2(1, -1));
		material.SetShaderParameter("yard", new Vector4(Stalls - 7, -17, Stalls + 3.6f, 17));
		material.SetShaderParameter("strip", 1.9f);
		Foliage.Lawn(material, _show.Year);
	}

	private void Lay(float wet)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/ground.gdshader") };
		Plan(material);
		material.SetShaderParameter("dirt_map", GD.Load<Texture2D>("res://assets/textures/dirt.png"));
		material.SetShaderParameter("turf_map", GD.Load<Texture2D>("res://assets/textures/turf.png"));
		var (light, dark) = Racetrack.Soil(Surface.Dirt, _setting);
		material.SetShaderParameter("dirt_light", light);
		material.SetShaderParameter("dirt_dark", dark);
		material.SetShaderParameter("to_sun", ToSun);
		material.SetShaderParameter("wire", 9999f);
		material.SetShaderParameter("wet", wet);
		material.SetShaderParameter("rain", _show.Rain ? 1 : 0);
		material.SetShaderParameter("wild", Foliage.Country(new Color("688d47"), _show.Year));
		material.SetShaderParameter("wild_other", Foliage.Country(new Color("8ea557"), _show.Year));
		AddChild(new MeshInstance3D { Name = "Ground", Mesh = new PlaneMesh { Size = new Vector2(900, 900) }, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
	}

	// ---- What is built ----

	private void Saddling(string style)
	{
		var house = Kit.Piece("saddling_" + style).Lit();
		house.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(Stalls, 0, 0));
		if (house.FindChild("Pennant") is MeshInstance3D flag)
			flag.MaterialOverride = Flags.Cloth(Skin.Burgundy, Skin.Paper, 1, 1.5f);
		AddChild(house);
		// Every stall has its number on a round plate, and the gate says what this is.
		var (plate, ink) = style switch { "cinder" => (new Vector2(3.92f, 0.20f), new Color("2a2320")), "alder" => (new Vector2(2.16f, 1.90f), new Color("fbf7ec")), _ => (new Vector2(4.86f, 0.225f), new Color("4a3b2c")) };
		for (var i = 0; i < 8; i++)
			house.AddChild(Kit.Sign($"{i + 1}", Skin.TitleHeavy, 0.42f, ink, new Vector3((i < 4 ? -1 : 1) * Gate / 2 + (i - 3.5f) * Bay, plate.X, plate.Y)));
		var (at, wide, board, letters) = style switch
		{
			"cinder" => (new Vector3(0, 5.07f, 0.60f), 3.5f, new Color("25292c"), new Color("f3e6c6")),
			"alder" => (new Vector3(0, 5.12f, 2.74f), 3.7f, new Color("2c4168"), new Color("fbf7ec")),
			_ => (new Vector3(0, 5.46f, 1.26f), 0f, Colors.Transparent, new Color("4a3b2c")),
		};
		if (wide > 0)
			house.AddChild(new Shapes().Box(at, new Vector3(wide, 0.62f, 0.08f), letters.Darkened(0.12f)).Box(at + new Vector3(0, 0, 0.02f), new Vector3(wide - 0.10f, 0.52f, 0.08f), board).Stand(Vector3.Zero));
		house.AddChild(Kit.Sign("P A D D O C K", Skin.TitleHeavy, wide > 0 ? 0.44f : 0.34f, letters, at + new Vector3(0, 0, 0.07f)));
	}

	private void Fences(string style)
	{
		List<Transform3D> panels = [], beds = [];
		_crowd = new Crowd(_show.Rain);
		var full = _show.Occasion switch { 0 => 0, 1 => 0.45, 2 => 0.78, _ => 1.0 } * (_show.Rain ? 0.7 : 1);
		foreach (var side in new[] { -1, 1 })
		{
			for (var x = -15.4f; x < 26; x += Panel)
				panels.Add(new Transform3D(Basis.Identity, new Vector3(x + Panel / 2, 0, side * Side)));
			for (var row = 0; row < 4; row++)
				for (var x = -14.8f; x < 17; x += 0.58f)
					if (_rng.Chance(full * Mathf.Pow(0.68f, row)))
						_crowd.Add(new Vector3(x + (float)_rng.Range(-0.2, 0.2), 0, side * (Side + 0.55f + row * 0.72f)), side > 0 ? Mathf.Pi : 0, true);
			for (var x = -12f; x < 18; x += 6)
				beds.Add(new Transform3D(Basis.FromScale(new Vector3(1.25f, 1, 0.9f)), new Vector3(x, 0, side * (Side - 1.15f))));
		}
		// Two beds on the lawn inside, one at each end.
		foreach (var end in new[] { -1, 1 })
			beds.Add(new Transform3D(new Basis(Vector3.Up, Mathf.Pi / 2) * Basis.FromScale(new Vector3(0.85f, 1, 0.8f)), new Vector3(end * 9.4f, 0, 0)));
		this.Strew(Kit.Mesh("fence_" + style), panels, square: 1000, layers: 1 | RaceField.Layer);
		this.Strew(Kit.Mesh("flowerbed"), beds, square: 1000, layers: 1 | RaceField.Layer);
		_crowd.Build(this);
	}

	/// <summary>In the middle: an iron fountain, an old tree with a bench round it, or a horse of bronze.</summary>
	private void Middle(string style)
	{
		switch (style)
		{
			case "cinder":
				AddChild(Kit.Piece("fountain").Lit());
				AddChild(Water());
				break;
			case "alder":
				AddChild(Kit.Piece("tree_bench").Lit());
				this.Strew(Foliage.Tree("tree_a", _show.Year), [new Transform3D(Basis.FromScale(new Vector3(0.78f, 0.86f, 0.78f)), Vector3.Zero)], [Foliage.Tint(_rng, _show.Year, "tree_a")]);
				break;
			default:
				AddChild(Kit.Piece("plinth").Lit());
				AddChild(Statue());
				break;
		}
	}

	private MultiMeshInstance3D Water()
	{
		const int drops = 420;
		_water = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/fountain.gdshader") };
		var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = drops };
		for (var i = 0; i < drops; i++)
		{
			many.SetInstanceTransform(i, Transform3D.Identity);
			many.SetInstanceCustomData(i, new Color((float)_rng.Next(), (float)_rng.Next(), (float)_rng.Next(), i % 5 < 2 ? 0 : i % 5 < 4 ? 1 : 2));
		}
		return new MultiMeshInstance3D { Multimesh = many, MaterialOverride = _water, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-2, 0, -2), new Vector3(4, 4, 4)) };
	}

	/// <summary>No horse in particular: the founders wanted one, and nobody agreed on which.</summary>
	private static HorseFigure Statue()
	{
		var bronze = new StandardMaterial3D { AlbedoColor = new Color("5a4631"), Metallic = 0.55f, Roughness = 0.42f, RimEnabled = true, Rim = 0.25f };
		var horse = HorseFigure.Create(new HorseLook());
		horse.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi * 0.5f), new Vector3(0, 1.90f, 0));
		foreach (var mesh in horse.Lit().FindChildren("*", "MeshInstance3D", true, false))
			((MeshInstance3D)mesh).MaterialOverride = bronze;
		horse.Show(new Moment { Idle = 7.3, Turn = 0.22f, Reach = -0.10f });
		return horse;
	}

	// ---- Round about ----

	private void Trees()
	{
		string[] kinds = _setting switch { Setting.Town => ["tree_b", "tree_b", "tree_a", "tree_c"], Setting.Lake => ["tree_a", Foliage.Poplar, "tree_b", Foliage.Poplar], _ => ["tree_a", "tree_c", "tree_a", "tree_b"] };
		var trees = new Dictionary<string, (List<Transform3D> Places, List<Color> Tints)>();
		void Tree(string kind, float x, float z, float size)
		{
			if (!trees.TryGetValue(kind, out var list))
				trees[kind] = list = ([], []);
			list.Places.Add(new Transform3D(new Basis(Vector3.Up, (float)_rng.Range(0, Mathf.Tau)).Scaled(Vector3.One * size), new Vector3(x, 0, z)));
			list.Tints.Add(Foliage.Tint(_rng, _show.Year, kind));
		}
		var grown = _setting == Setting.Park ? 1.15f : 0.95f;
		// Behind the stalls, and on the lawns behind the people.
		for (var z = -33f; z <= 33; z += 6)
			Tree(_rng.Pick(kinds), -32 + (float)_rng.Range(-3, 3), z + (float)_rng.Range(-1.5, 1.5), grown * (float)_rng.Range(0.85, 1.15));
		foreach (var side in new[] { -1, 1 })
			for (var x = -24f; x <= 24; x += 7.5f)
				Tree(_rng.Pick(kinds), x + (float)_rng.Range(-2, 2), side * (19 + (float)_rng.Range(0, 6)), grown * (float)_rng.Range(0.8, 1.1));
		foreach (var (kind, (places, tints)) in trees)
			this.Strew(Foliage.Tree(kind, _show.Year), places, tints, square: 200);
	}

	/// <summary>The stand turns its back to us: its roof is seen over the trees.</summary>
	private void Stand()
	{
		var style = Architecture.Of(_setting);
		var turned = new Basis(Vector3.Up, -Mathf.Pi / 2);
		var places = new List<Transform3D>();
		for (var i = -4; i <= 4; i++)
			if (style.Tower == null || i != 1)
				places.Add(new Transform3D(turned, new Vector3(-78, 0, i * 12)));
		this.Strew(Kit.Mesh(style.Stand + "_mid"), places, square: 1000);
		if (style.Tower == null)
			return;
		var tower = Kit.Piece(style.Tower);
		tower.Transform = new Transform3D(turned, new Vector3(-78, 0, 12));
		Scenery.Stand.Hoist(tower);
		Scenery.Stand.Set(Scenery.Stand.Clock(tower), _show.Hour - 0.2f);
		AddChild(tower);
	}

	/// <summary>The colours of every stable in the race, before the stalls.</summary>
	private void Banners()
	{
		var count = _show.Runners.Count;
		for (var i = 0; i < count; i++)
		{
			var side = i % 2 == 0 ? 1 : -1;
			CupDay.Banner(this, _show.Runners[i].Silks, new Vector3(Stalls + 2.9f, 0, side * (3.4f + i / 2 * 2.6f)), 0.95f, 2.5f, new Basis(Vector3.Up, Mathf.Pi / 2));
		}
	}
}
