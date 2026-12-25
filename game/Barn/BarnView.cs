using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Figures;

namespace HorseGame.Barn;

/// <summary>
/// The shedrow on a working morning, behind the barn page: one door for every stall, your horses looking out over them,
/// and a camera that walks along the row to whichever horse is looked at.
/// </summary>
public partial class BarnView : Node3D
{
	/// <summary>From door to door.</summary>
	private const float Step = 3.6f;

	private readonly Dictionary<string, PackedScene> _models = [];
	private readonly List<(int Horse, HorseFigure Figure)> _row = [];
	private readonly RandomNumberGenerator _rng = new();
	private Camera3D _camera;
	private Node3D _stalls;
	private int _doors = -1;
	private float _at, _to;

	public override void _Ready()
	{
		var season = Game.Content.Meet(Game.S.Week).Id;
		AddLight(season);
		AddChild(_camera = new Camera3D { Fov = 34, Near = 0.1f, Far = 600, Current = true });
		AddChild(_stalls = new Node3D());
		Grounds();
		Sync();
		Walk(0, atOnce: true);
	}

	/// <summary>Puts the right horses behind the doors.</summary>
	public void Sync()
	{
		var horses = Game.S.MyHorses.ToList();
		if (_doors != Doors(horses.Count))
			Build(_doors = Doors(horses.Count));
		if (horses.Select(h => h.Id).SequenceEqual(_row.Select(r => r.Horse)))
			return;
		foreach (var (_, figure) in _row)
			figure.QueueFree();
		_row.Clear();
		for (var i = 0; i < horses.Count; i++)
		{
			var figure = HorseFigure.Create(horses[i].Look);
			// Chest just behind the door, head and neck out over it.
			figure.Position = new Vector3(i * Step, 0.05f, -1.30f);
			figure.Play(horses[i].Off ? Gait.Stand : Gait.Stall, 0);
			AddChild(figure);
			_row.Add((horses[i].Id, figure));
		}
	}

	private static int Doors(int horses) => Mathf.Max(Mathf.Max(Game.S.Stalls, horses), 5) + 1;

	/// <summary>The camera goes to stand with a horse. It pricks its ears at the visitor.</summary>
	public void Visit(int horse)
	{
		var i = _row.FindIndex(r => r.Horse == horse);
		if (i >= 0)
			Walk(i, atOnce: false);
	}

	private void Walk(int door, bool atOnce)
	{
		_to = door * Step;
		if (atOnce || Settings.CalmMotion)
			_at = _to;
		Aim();
	}

	public override void _Process(double delta)
	{
		if (Mathf.IsEqualApprox(_at, _to, 0.002f))
			return;
		_at = Mathf.Lerp(_at, _to, 1 - Mathf.Exp(-(float)delta * 4.2f));
		Aim();
	}

	/// <summary>
	/// The pages leave the middle of the upper half free, so the horse looked at stands there: the camera looks past it to
	/// the right and down.
	/// </summary>
	private void Aim() => _camera.LookAtFromPosition(new Vector3(_at - 2.3f, 1.72f, 5.9f), new Vector3(_at + 0.62f, 1.02f, 0));

	// ---- The place ----

	private Node3D Place(Node parent, string model, float x, float y, float z, float turn = 0, bool mirror = false, float scale = 1)
	{
		if (!_models.TryGetValue(model, out var scene))
			_models[model] = scene = GD.Load<PackedScene>($"res://assets/models/env/{model}.glb");
		var node = scene.Instantiate<Node3D>();
		node.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(turn)) * Basis.FromScale(new Vector3(mirror ? -scale : scale, scale, scale)), new Vector3(x, y, z));
		parent.AddChild(node);
		return node;
	}

	private void Build(int doors)
	{
		foreach (var child in _stalls.GetChildren())
			child.QueueFree();
		_rng.Seed = 11;
		for (var i = 0; i < doors; i++)
		{
			var x = i * Step;
			var stall = Place(_stalls, "barn_stall", x, 0, 0);
			if (i >= Game.S.MyHorses.Count())
				((Node3D)stall.FindChild("DoorTop")).RotationDegrees = new Vector3(0, 171, 0); // nobody home
			Place(_stalls, "bucket", x + 1.62f, 0.02f, 0.34f, 40 * i);
			if (i % 2 == 1)
				Place(_stalls, "lantern", x + 0.642f, 1.903f, 3.0f, 90);
			if (i % 3 == 2)
			{
				Place(_stalls, "hay_bale", x - 1.75f, 0, 1.0f, 4);
				Place(_stalls, "hay_bale", x - 1.72f, 0.37f, 1.02f, 86);
			}
		}
		Place(_stalls, "barn_end", (doors - 0.5f) * Step, 0, 0);
		Place(_stalls, "barn_end", -0.5f * Step, 0, 0, mirror: true);
		Place(_stalls, "saddle_rack", 2.6f * Step, 0, 3.6f, 158);
		Place(_stalls, "wheelbarrow", 1.55f * Step, 0, 3.9f, -150);
	}

	private void Grounds()
	{
		AddGround(-120, 120, -9, 14, Color.FromHtml("#B08A63"), Color.FromHtml("#99744F"), true);
		AddGround(-300, 300, -300, -9, Color.FromHtml("#86A75E"), Color.FromHtml("#76964F"), false);
		AddGround(-300, 300, 14, 120, Color.FromHtml("#86A75E"), Color.FromHtml("#76964F"), false);
		_rng.Seed = 4;
		string[] trees = ["tree_a", "tree_b", "tree_c", "tree_b"];
		for (var i = 0; i < 26; i++)
			Place(this, trees[_rng.RandiRange(0, 3)], _rng.RandfRange(-50, 90), 0, _rng.RandfRange(-46, -18), _rng.RandfRange(0, 360), scale: _rng.RandfRange(0.85f, 1.2f));
		Place(this, "tree_a", -11, 0, -4, 200);
	}

	private void AddGround(float x0, float x1, float z0, float z1, Color light, Color dark, bool raked)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Barn/yard.gdshader") };
		material.SetShaderParameter("light", light);
		material.SetShaderParameter("dark", dark);
		material.SetShaderParameter("raked", raked);
		AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(x1 - x0, z1 - z0) }, MaterialOverride = material, Position = new Vector3((x0 + x1) / 2, -0.02f, (z0 + z1) / 2), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
	}

	/// <summary>Six in the morning, a little different in spring, summer and fall.</summary>
	private void AddLight(string season)
	{
		var (top, low, sun, haze) = season switch
		{
			"summer" => ("#6BA4C6", "#F6E3B8", "#FFEBC4", "#EFE0BE"),
			"fall" => ("#8AA7BC", "#F2C79A", "#FFD9A2", "#E8C9A4"),
			_ => ("#8DB2C4", "#EED9BE", "#FFE6CC", "#E4DCCB"),
		};
		var sky = new ProceduralSkyMaterial
		{
			SkyTopColor = Color.FromHtml(top), SkyHorizonColor = Color.FromHtml(low), SkyCurve = 0.13f, GroundHorizonColor = Color.FromHtml(low), GroundBottomColor = Color.FromHtml("#8D9A72"), GroundCurve = 0.06f, SunAngleMax = 30, SunCurve = 0.10f,
		};
		AddChild(new WorldEnvironment
		{
			Environment = new Environment
			{
				BackgroundMode = Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = sky }, AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = Color.FromHtml("#B4CFE0"), AmbientLightEnergy = 0.55f,
				TonemapMode = Environment.ToneMapper.Linear, TonemapExposure = 1.12f, SsaoEnabled = true, SsaoRadius = 0.9f, SsaoIntensity = 1.4f,
				FogEnabled = true, FogLightColor = Color.FromHtml(haze), FogDensity = season == "summer" ? 0.0010f : 0.0030f, FogSkyAffect = 0, FogSunScatter = 0.10f,
			},
		});
		var towards = new Vector3(-0.42f, 0.36f, 0.83f);
		AddChild(new DirectionalLight3D { LightColor = Color.FromHtml(sun), LightEnergy = 1.08f, LightAngularDistance = 0.5f, ShadowEnabled = true, ShadowBlur = 1.2f, DirectionalShadowMaxDistance = 60, Basis = Basis.LookingAt(-towards, Vector3.Up) });
	}
}
