using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Figures;
using HorseGame.Lighting;
using HorseGame.Nature;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Barn;

/// <summary>A horse behind one of the doors.</summary>
/// <param name="Spirits">How it feels, from -1 tired to 1 fresh.</param>
public readonly record struct Lodger(int Id, string Name, HorseLook Look, bool Resting, float Spirits = 0);

/// <summary>
/// The shedrow on a working morning: one door for every stall, horses looking out over them, and a camera that walks
/// along the aisle to whichever horse is looked at. It lies behind the barn page and the title.
/// </summary>
public partial class BarnView : Node3D
{
	/// <summary>From door to door.</summary>
	private const float Step = 3.6f;

	private readonly Dictionary<string, PackedScene> _models = [];
	private readonly List<(int Horse, HorseFigure Figure)> _row = [];
	private List<Lodger> _lodgers = [];
	private Camera3D _camera;
	private Node3D _stalls;
	private TimeOfYear _year;
	private int _doors;
	private float _at, _to, _tilt;

	/// <summary>Where the camera stands and looks, from the middle of the door it visits.</summary>
	private Vector3 _eye = new(-2.4f, 1.75f, 2.85f), _look = new(0.763f, -0.142f, -0.638f);

	/// <summary>Everyone in your barn today.</summary>
	public static List<Lodger> Mine => [.. Game.S.MyHorses.Select(h => new Lodger(h.Id, h.Name, h.Look, h.Off, Words.Spirits(h)))];

	/// <param name="year">The leaves on the trees, and the light of the morning.</param>
	public static BarnView Of(List<Lodger> lodgers, int stalls, TimeOfYear year)
	{
		var view = new BarnView { Name = "BarnView", _year = year };
		view._lodgers = lodgers;
		view._doors = Doors(lodgers.Count, stalls);
		return view;
	}

	/// <summary>Another place for the camera, from the door it visits.</summary>
	public BarnView Seen(Vector3 eye, Vector3 look, float fov)
	{
		(_eye, _look) = (eye, look);
		_camera = new Camera3D { Name = "Camera", Fov = fov };
		return this;
	}

	public override void _Ready()
	{
		AddLight();
		_camera ??= new Camera3D { Name = "Camera", Fov = 40 };
		(_camera.Near, _camera.Far) = (0.1f, 600);
		AddChild(_camera);
		_camera.Current = true;
		AddChild(_stalls = new Node3D());
		Grounds();
		Build();
		House();
		Aim();
	}

	private static int Doors(int horses, int stalls) => Mathf.Max(Mathf.Max(stalls, horses), 5) + 1;

	/// <summary>Horses came or went: puts the right ones behind the doors.</summary>
	public void Sync(List<Lodger> lodgers, int stalls)
	{
		if (lodgers.SequenceEqual(_lodgers) && Doors(lodgers.Count, stalls) == _doors)
			return;
		(_lodgers, _doors) = (lodgers, Doors(lodgers.Count, stalls));
		Build();
		House();
	}

	private void House()
	{
		foreach (var (_, figure) in _row)
			figure.QueueFree();
		_row.Clear();
		for (var i = 0; i < _lodgers.Count; i++)
		{
			var figure = HorseFigure.Create(_lodgers[i].Look);
			figure.Halter();
			// Chest just behind the door, head and neck out over it.
			figure.Position = new Vector3(i * Step, 0.05f, -1.30f);
			figure.Play(_lodgers[i].Resting ? Gait.Stand : Gait.Stall, 0);
			AddChild(figure);
			_row.Add((_lodgers[i].Id, figure));
		}
	}

	/// <summary>The camera goes to stand with a horse.</summary>
	public void Visit(int horse, bool atOnce = false)
	{
		var i = _row.FindIndex(r => r.Horse == horse);
		if (i < 0)
			return;
		_to = i * Step;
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

	private void Aim()
	{
		var eye = new Vector3(_at, 0, 0) + _eye;
		_camera.LookAtFromPosition(eye, eye + _look + new Vector3(0, _tilt, 0));
	}

	/// <summary>How much of the height the page leaves free above its row of horses. With less of it the camera looks lower, and the head stays in sight.</summary>
	public void Room(float share)
	{
		_tilt = (share - 0.556f) * Mathf.DegToRad(_camera.Fov);
		Aim();
	}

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

	private void Build()
	{
		foreach (var child in _stalls.GetChildren())
			child.QueueFree();
		for (var i = 0; i < _doors; i++)
		{
			var x = i * Step;
			var stall = Place(_stalls, "barn_stall", x, 0, 0);
			if (i >= _lodgers.Count)
				((Node3D)stall.FindChild("DoorTop")).RotationDegrees = new Vector3(0, 171, 0); // nobody home
			else
				Engrave((Node3D)stall.FindChild("Plate"), _lodgers[i].Name);
			Place(_stalls, "bucket", x + 1.62f, 0.02f, 0.34f, 40 * i);
			if (i % 2 == 1)
				Place(_stalls, "lantern", x + 0.642f, 1.903f, 3.0f, 90);
			if (i % 3 == 2)
			{
				Place(_stalls, "hay_bale", x - 1.75f, 0, 1.0f, 4);
				Place(_stalls, "hay_bale", x - 1.72f, 0.37f, 1.02f, 86);
			}
		}
		Place(_stalls, "barn_end", (_doors - 0.5f) * Step, 0, 0);
		Place(_stalls, "barn_end", -0.5f * Step, 0, 0, mirror: true);
		Place(_stalls, "saddle_rack", 2.6f * Step, 0, 3.6f, 158);
		Place(_stalls, "wheelbarrow", 1.55f * Step, 0, 3.9f, -150);
	}

	/// <summary>The horse's name on the brass plate beside its door, on two lines when it is long.</summary>
	private static void Engrave(Node3D plate, string name)
	{
		const int size = 96;
		var gap = Enumerable.Range(0, name.Length).Where(i => name[i] == ' ').OrderBy(i => Mathf.Abs(i - name.Length / 2)).FirstOrDefault(-1);
		if (gap > 0 && name.Length > 9)
			name = $"{name[..gap]}\n{name[(gap + 1)..]}";
		var box = Skin.Title.GetMultilineStringSize(name, HorizontalAlignment.Center, -1, size);
		plate.AddChild(new Label3D
		{
			Text = name, Font = Skin.Title, FontSize = size, OutlineSize = 0, LineSpacing = -22, Modulate = Skin.Ink, Position = new Vector3(0, 0.004f, 0.014f), PixelSize = Mathf.Min(0.52f / box.X, 0.225f / box.Y),
		});
	}

	private void Grounds()
	{
		AddGround(-120, 120, -9, 14, Color.FromHtml("#C29A70"), Color.FromHtml("#74543A"), true);
		var (light, dark) = Foliage.Turf(_year);
		AddGround(-300, 300, -300, -9, light, dark, false);
		AddGround(-300, 300, 14, 120, light, dark, false);
		var rng = Rng.Stream(4, "barn trees");
		string[] trees = ["tree_a", "tree_b", "tree_c", "tree_b"];
		for (var i = 0; i < 26; i++)
			Tree(rng, rng.Pick(trees), (float)rng.Range(-50, 90), (float)rng.Range(-46, -18), (float)rng.Range(0.85, 1.2));
		Tree(rng, "tree_a", -11, -4, 1);
		AddChild(Foliage.Drift(_year, 0.4f));
	}

	private void Tree(Rng rng, string kind, float x, float z, float size)
	{
		var tint = Foliage.Tint(rng, _year, kind);
		var place = new Transform3D(new Basis(Vector3.Up, (float)rng.Range(0, Mathf.Tau)).Scaled(Vector3.One * size), new Vector3(x, 0, z));
		this.Strew(Foliage.Tree(kind, _year), [place], [tint], square: 200);
		if (Foliage.Sheds(_year, tint))
			this.Strew(new QuadMesh { Orientation = PlaneMesh.OrientationEnum.Y, Size = new Vector2(2, 2) }, [new Transform3D(Basis.FromScale(new Vector3(6.5f * size, 1, 6.5f * size)), new Vector3(x, 0.02f, z))], [tint], Foliage.Carpet(_year), square: 200, shadow: false);
	}

	private void AddGround(float x0, float x1, float z0, float z1, Color light, Color dark, bool raked)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Barn/yard.gdshader") };
		material.SetShaderParameter("light", light);
		material.SetShaderParameter("dark", dark);
		material.SetShaderParameter("raked", raked);
		material.SetShaderParameter("to_sun", ToSun);
		material.SetShaderParameter("dirt_map", GD.Load<Texture2D>("res://assets/textures/dirt.png"));
		material.SetShaderParameter("turf_map", GD.Load<Texture2D>("res://assets/textures/turf.png"));
		AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(x1 - x0, z1 - z0) }, MaterialOverride = material, Position = new Vector3((x0 + x1) / 2, -0.02f, (z0 + z1) / 2), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
	}

	/// <summary>The sun comes in low, under the eaves and onto the faces.</summary>
	private static readonly Vector3 ToSun = Daylight.Toward(-33, 12);

	/// <summary>Six in the morning, a little different in spring, summer and fall.</summary>
	private void AddLight()
	{
		var light = _year switch
		{
			TimeOfYear.Summer => Daylight.Morning,
			TimeOfYear.Fall => Daylight.Morning.Toward(Daylight.Evening, 0.42f),
			_ => Daylight.Morning.Toward(Daylight.Afternoon, 0.30f),
		};
		var air = light.Sky(ToSun, Color.FromHtml("#A8845A"), 3);
		Foliage.Hills(air, _year);
		// Dust in the air: where the sun gets in between the posts it can be seen.
		(air.VolumetricFogEnabled, air.VolumetricFogDensity, air.VolumetricFogAlbedo, air.VolumetricFogAnisotropy, air.VolumetricFogLength, air.VolumetricFogAmbientInject) = (true, 0.014f, Color.FromHtml("#FFE8C8"), 0.45f, 26, 0.10f);
		AddChild(new WorldEnvironment { Environment = air });
		var sun = light.Beam(ToSun, 60);
		sun.LightVolumetricFogEnergy = 1.6f;
		AddChild(sun);
	}
}
