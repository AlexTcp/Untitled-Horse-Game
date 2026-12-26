using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Figures;
using HorseGame.Lighting;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Barn;

/// <summary>Whose yard it is and where it stands at the moment.</summary>
/// <param name="Stalls">How many there are. The row shows as many of them as it needs.</param>
/// <param name="Groom">Who looks after the horses.</param>
public sealed record YardPlan(string Name, Silks Silks, int Stalls, TimeOfYear Year, Setting Setting, Outfit Groom)
{
	/// <summary>Your own, this week.</summary>
	public static YardPlan Now => At(Game.S.Week, Game.S.Me.Name, Game.S.Me.Silks, Game.S.Stalls, Game.S.Seed);

	/// <summary>The one a season with this number opens with.</summary>
	public static YardPlan First(string name, Silks silks, int stalls, ulong seed) => At(1, name, silks, stalls, seed);

	private static YardPlan At(int week, string name, Silks silks, int stalls, ulong seed)
	{
		var meet = Game.Content.Meet(week);
		return new YardPlan(name, silks, stalls, Foliage.Of(meet.Id), Land.Of(Game.Content.Track(meet.Track).Name), Cast.Groom(Rng.Derive(seed, "people"), silks));
	}
}

/// <summary>
/// The stable yard early in the morning, seen straight from the front like a stage: one door for every stall with a horse
/// looking out of it, and the horse you are with out on the lawn, held by its groom. The barn is built the way the track of
/// the meet builds, its doors are in the colours of the stable, and round it is the time of year.
/// </summary>
public sealed partial class Yard : Node3D
{
	/// <summary>From door to door, as tools/blender/env/build_yard.py has it.</summary>
	private const float Wide = 2.4f;

	/// <summary>The boards for the names: their middle and half their height.</summary>
	private const float Board = 2.93f, BoardHalf = 0.41f;

	/// <summary>The walk along the row, from the wall out.</summary>
	private static readonly Oval Path = new(200, 0.2f, 3.3f);

	/// <summary>
	/// From this high up the row behind is seen over the back of the horse in front, and its ears end below the boards.
	/// </summary>
	private const float EyeHeight = 2.1f;

	private const float Fov = 40;

	/// <summary>How far the chosen horse is turned away from the camera, in degrees: 90 would be its plain side.</summary>
	private const float Turned = 62;

	/// <summary>Seconds and metres of the steps with which it comes out.</summary>
	private const float Steps = 1.0f;

	/// <summary>The sun comes in low, under the eaves and onto the faces.</summary>
	private static readonly Vector3 ToSun = Daylight.Toward(-33, 15);

	/// <summary>One horse of the barn: in its stall, or out in front.</summary>
	private sealed class Boarder
	{
		public Lodger Who;
		public HorseFigure In;
		public Node3D Door;
		public double Clock;
		public float Aside, Wanted, Open;
		public int Side;
	}

	private YardPlan _plan;
	private readonly List<Boarder> _row = [];
	private Camera3D _camera;
	private Node3D _barn, _house, _shade;
	private Grass _grass;
	private Person _groom;
	private Strap _shank;
	private double _time;
	private Rect2 _free = new(0, 58, 1200, 652);
	private Vector2 _screen = new(1600, 900);

	// The horse in front, and the one that has just made way for it.
	private HorseFigure _out, _gone;
	private int _chosen, _pointed;
	private bool _left;
	private float _come = 1, _going = 1;
	private Vector3 _spot;

	public static Yard Of(YardPlan plan, List<Lodger> lodgers)
	{
		var yard = Backdrop(plan, lodgers);
		yard.AddChild(yard._camera = new Camera3D { Name = "Camera", Fov = Fov, Near = 0.2f, Far = 600 });
		yard.Shades();
		yard.AddChild(yard._groom = Person.Create(plan.Groom));
		yard.AddChild(yard._shank = new Strap());
		yard._groom.Visible = yard._shank.Visible = false;
		return yard;
	}

	/// <summary>The yard as a place where something else goes on: no camera, and nobody is led out.</summary>
	/// <param name="mist">Whether the night's mist still lies on the lawn.</param>
	public static Yard Backdrop(YardPlan plan, List<Lodger> lodgers, bool mist = false)
	{
		var yard = new Yard { Name = "Yard", _plan = plan };
		yard.Light(mist);
		yard.Lay();
		yard.Trees(mist);
		yard.Build(lodgers);
		return yard;
	}

	/// <summary>The mist on the lawn, if there is any.</summary>
	public FogVolume Haze { get; private set; }

	/// <summary>What the barn is painted with, by the names of the materials.</summary>
	public Dictionary<string, Color> Colours => Paints();

	/// <summary>The kind of fence they have here, in panels of three metres.</summary>
	public string Fence => _plan.Setting switch { Setting.Town => "fence_cinder", Setting.Park => "fence_meridian", _ => "fence_alder" };

	/// <summary>Four in the morning: a little light in the sky, and the lamps on the posts burn. Or it is day again.</summary>
	public void Night(bool dark)
	{
		if (dark && _night == null)
		{
			_night = Daylight.Night.Sky(ToSun, new Color("2c3a3c"), _plan.Setting switch { Setting.Shore => 0, Setting.Town => 1, Setting.Lake => 2, _ => 3 });
			Mist.In(_night, _sun);
			AddChild(_lamps = new Node3D { Name = "Lamps" });
			for (var i = 1; i < Doors; i += 2)
			{
				var at = new Vector3(At(i, Doors) + Wide / 2, 1.98f, 0.36f);
				_lamps.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.055f, Height = 0.13f }, Position = at with { Z = 0.27f }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = new Color("ffd58a") * 5 } });
				_lamps.AddChild(new OmniLight3D { Position = at + new Vector3(0, 0.05f, 0.62f), LightColor = new Color("ffb45e"), LightEnergy = 4.6f, OmniRange = 10, OmniAttenuation = 1.0f, LightVolumetricFogEnergy = 1.6f, ShadowEnabled = true, LightSpecular = 0.5f });
			}
		}
		_world.Environment = dark ? _night : _day;
		(_sun.LightColor, _sun.LightEnergy, _sun.LightVolumetricFogEnergy) = dark ? (Daylight.Night.Sun, Daylight.Night.Strength, 1.5f) : _sunny;
		if (_lamps != null)
			_lamps.Visible = dark;
	}

	private WorldEnvironment _world;
	private DirectionalLight3D _sun;
	private Godot.Environment _day, _night;
	private (Color, float, float) _sunny;
	private Node3D _lamps;

	/// <summary>Horses that are not in their stalls at the moment. The others look out.</summary>
	public void Without(List<int> away)
	{
		foreach (var b in _row.Where(b => b.In != null))
			b.In.Visible = !away.Contains(b.Who.Id);
	}

	/// <summary>All stalls are empty: somebody else puts horses into them.</summary>
	public void Empty()
	{
		foreach (var b in _row.Where(b => b.In != null))
			b.In.Visible = false;
	}

	/// <summary>Whether bales, barrow and saddles stand about in front of the row, or the walk is clear.</summary>
	/// <param name="ends">Whether the flowers at the ends of the row are out of the way too.</param>
	public void Clear(bool walk, bool ends = false)
	{
		_things.Visible = !walk;
		_flowers.Visible = !ends;
	}

	private Node3D _things, _flowers;

	/// <summary>Where a door is along the row.</summary>
	public float X(int door) => At(door, Doors);

	/// <summary>What is only there close to a camera.</summary>
	public void SeenFrom(Camera3D camera, double time) => _grass.ShowAt(camera.Position, -camera.Basis.Z, time);

	public override void _Ready()
	{
		if (_camera == null)
			return;
		_camera.Current = true;
		Aim();
	}

	/// <summary>Horses came or went, or stalls were built.</summary>
	public void Sync(int stalls, List<Lodger> lodgers)
	{
		if (stalls == _plan.Stalls && lodgers.Select(l => l.Id).SequenceEqual(_row.Where(b => b.In != null).Select(b => b.Who.Id)))
		{
			for (var i = 0; i < lodgers.Count; i++)
				_row[i].Who = lodgers[i];
			return;
		}
		_plan = _plan with { Stalls = stalls };
		Build(lodgers);
		if (_camera == null)
			return;
		Aim();
		var chosen = _chosen;
		_chosen = 0;
		Visit(chosen, true);
	}

	/// <summary>Another barn takes the place of this one: other stalls and horses, other colours, and another name on the gable.</summary>
	public void Become(YardPlan plan, List<Lodger> lodgers)
	{
		_plan = plan;
		Build(lodgers);
	}

	/// <summary>The barn is painted in other colours, and there may be another name on its gable. The paint takes a moment to come.</summary>
	public void Paint(Silks silks, string name)
	{
		_plan = _plan with { Silks = silks, Name = name };
		_coats ??= Own();
		var (from, to) = (_coat, House(silks));
		void Coat(float share)
		{
			_coat = (from.Door.Lerp(to.Door, share), from.Trim.Lerp(to.Trim, share));
			foreach (var (paint, door) in _coats)
				paint.AlbedoColor = door ? _coat.Door : _coat.Trim;
			Gable();
		}
		_fresh?.Kill();
		if (Settings.CalmMotion || from == to)
			Coat(1);
		else
			(_fresh = CreateTween()).TweenMethod(Callable.From<float>(Coat), 0f, 1f, 0.35);
	}

	/// <summary>The colours of the stable on the barn as they are at the moment.</summary>
	private (Color Door, Color Trim) _coat;

	/// <summary>Whatever is painted in them, and whether like the doors or like the woodwork. Null while the paint is that of the kit.</summary>
	private List<(BaseMaterial3D Paint, bool Door)> _coats;
	private Tween _fresh;

	/// <summary>Gives this yard paint of its own. That of the kit is shared by all yards in the same colours.</summary>
	private List<(BaseMaterial3D, bool)> Own()
	{
		var coats = new List<(BaseMaterial3D, bool)>();
		foreach (var row in _stalls.GetChildren().OfType<MultiMeshInstance3D>())
		{
			var mesh = (ArrayMesh)row.Multimesh.Mesh.Duplicate();
			for (var i = 0; i < mesh.GetSurfaceCount(); i++)
				if (mesh.SurfaceGetMaterial(i) is BaseMaterial3D { ResourceName: "Door" or "Trim" } old)
				{
					var paint = (BaseMaterial3D)old.Duplicate();
					mesh.SurfaceSetMaterial(i, paint);
					coats.Add((paint, paint.ResourceName == "Door"));
				}
			row.Multimesh.Mesh = mesh;
		}
		// The pieces with parts of their own were painted one by one.
		foreach (var piece in _barn.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
			for (var i = 0; i < piece.GetSurfaceOverrideMaterialCount(); i++)
				if (piece.GetSurfaceOverrideMaterial(i) is BaseMaterial3D { ResourceName: "Door" or "Trim" } paint)
					coats.Add((paint, paint.ResourceName == "Door"));
		return coats;
	}

	/// <summary>The name of the stable on a board across the gable.</summary>
	private void Gable()
	{
		_board?.QueueFree();
		_barn.AddChild(_board = new Node3D { Name = "Board" });
		const float letters = 0.42f, high = 4.26f;
		var wide = Skin.Title.GetStringSize(_plan.Name, fontSize: 96).X * letters / 96 + 0.55f;
		_board.AddChild(new Shapes().Box(new Vector3(0, high, 0.62f), new Vector3(wide, 0.60f, 0.05f), _coat.Door.Darkened(0.18f)).Box(new Vector3(0, high, 0.60f), new Vector3(wide + 0.10f, 0.70f, 0.04f), new Color("c79a4b")).Stand(Vector3.Zero));
		_board.AddChild(Kit.Sign(_plan.Name, Skin.Title, letters, new Color("f6ecd2"), new Vector3(0, high + 0.01f, 0.655f)));
	}

	private Node3D _stalls, _board;

	// ---- What is where on the screen ----

	/// <summary>The part of the screen in which the yard is seen, the rest being covered by the page.</summary>
	public void Frame(Rect2 free, Vector2 screen)
	{
		(_free, _screen) = (free, screen);
		if (IsInsideTree())
			Aim();
	}

	private float Focal => _screen.Y / 2 / Mathf.Tan(Mathf.DegToRad(Fov / 2));

	private int Doors => _row.Count;

	private static float At(int door, int doors) => (door - (doors - 1) / 2f) * Wide;

	/// <summary>
	/// Sets up the camera so that the row fills the width of the free part, its boards stand below the top of it and the
	/// hooves of the horse in front above its lower edge.
	/// </summary>
	private void Aim()
	{
		var horizon = _free.Position.Y + _free.Size.Y * 0.44f;
		var tilt = Mathf.Atan((_screen.Y / 2 - horizon) / Focal);
		var scale = Mathf.Min(_free.Size.X / (Doors * Wide + 0.5f), _free.Size.Y * 0.098f);
		var far = Focal / scale / Mathf.Cos(tilt);
		var middle = (_screen.X / 2 - _free.GetCenter().X) / scale;
		_camera.Transform = new Transform3D(new Basis(Vector3.Right, -tilt), new Vector3(middle, EyeHeight, far));
		// The long shadows of trees behind the camera end just before the hooves of the horse in front.
		_shade.Position = new Vector3(middle, 0, far - Away() + 1.7f);
		if (_chosen != 0)
			Stand();
	}

	/// <summary>How far in front of the camera a horse has its hooves right above the lower edge of the free part.</summary>
	private float Away() => EyeHeight / Mathf.Tan(-_camera.Rotation.X + Mathf.Atan((_free.End.Y - 20 - _screen.Y / 2) / Focal));

	/// <summary>Where a door is on the screen: from the top of the board over it to the ground.</summary>
	public Rect2 Door(int door)
	{
		var x = At(door, Doors);
		var (from, to) = (_camera.UnprojectPosition(new Vector3(x - Wide / 2, Board + BoardHalf, 0)), _camera.UnprojectPosition(new Vector3(x + Wide / 2, 0, 0)));
		return new Rect2(from, to - from);
	}

	/// <summary>The middle of the board over a door, on the screen.</summary>
	public Vector2 Plate(int door) => _camera.UnprojectPosition(new Vector3(At(door, Doors), Board, 0.1f));

	/// <summary>Where on the screen the horse in front has its head.</summary>
	public Vector2 Head => _out == null ? _free.GetCenter() : _camera.UnprojectPosition(new Transform3D(Facing(_left), _spot) * new Vector3(0, 2.1f, 1.1f));

	/// <summary>The part of the lawn, on the screen, that the horse in front leaves free: behind its tail.</summary>
	public Rect2 Lawn
	{
		get
		{
			var (top, bottom) = (_camera.UnprojectPosition(new Vector3(0, 0, 1.5f)).Y, _free.End.Y - 6);
			var tail = _out == null ? _free.Position.X : _camera.UnprojectPosition(new Transform3D(Facing(_left), _spot) * new Vector3(0, 1, -1.35f)).X;
			return _left || _out == null ? new Rect2(tail, top, _free.End.X - tail, bottom - top) : new Rect2(_free.Position.X, top, tail - _free.Position.X, bottom - top);
		}
	}

	/// <summary>Whether a place on the screen is on the horse in front.</summary>
	public bool Touches(Vector2 at)
	{
		if (_out == null)
			return false;
		var body = new Transform3D(Facing(_left), _spot);
		foreach (var (from, to, thick) in Limbs)
		{
			var (a, b) = (_camera.UnprojectPosition(body * from), _camera.UnprojectPosition(body * to));
			var reach = thick * Focal / (_camera.Position.Z - _spot.Z);
			if (Geometry2D.GetClosestPointToSegment(at, a, b).DistanceTo(at) < reach)
				return true;
		}
		return false;
	}

	/// <summary>A horse as a few thick lines: trunk, neck, head, fore and hind legs.</summary>
	private static readonly (Vector3 From, Vector3 To, float Thick)[] Limbs =
	[
		(new(0, 1.18f, -0.72f), new(0, 1.18f, 0.45f), 0.42f), (new(0, 1.42f, 0.62f), new(0, 2.02f, 1.08f), 0.24f), (new(0, 2.0f, 1.14f), new(0, 1.52f, 1.46f), 0.18f),
		(new(0, 0.75f, 0.5f), new(0, 0.1f, 0.5f), 0.24f), (new(0, 0.75f, -0.7f), new(0, 0.1f, -0.85f), 0.24f),
	];

	// ---- The horses ----

	/// <summary>Goes and stands with a horse: it is led out, and the one before it goes back in.</summary>
	public void Visit(int horse, bool atOnce = false)
	{
		if (horse == _chosen)
			return;
		var at = _row.FindIndex(b => b.In != null && b.Who.Id == horse);
		if (at < 0)
		{
			_out?.QueueFree();
			(_out, _chosen) = (null, 0);
			_groom.Visible = _shank.Visible = false;
			return;
		}
		_gone?.QueueFree();
		(_gone, _going) = (_out, 0);
		_chosen = horse;
		atOnce |= Settings.CalmMotion;
		_come = atOnce ? 1 : 0;
		if (atOnce)
		{
			_gone?.QueueFree();
			_gone = null;
		}
		var boarder = _row[at];
		_out = HorseFigure.Create(boarder.Who.Look);
		_out.Halter(boarder.Who.Resting ? new Gear { Front = new Color("f1ece0"), Hind = new Color("f1ece0") } : null);
		AddChild(_out);
		Stand();
		_out.Play(atOnce ? Rest(boarder.Who) : Gait.Walk, 0);
		_groom.Play(atOnce ? "hold" : "lead", 0);
		_groom.Visible = _shank.Visible = true;
		foreach (var b in _row.Where(b => b.In != null))
			b.In.Visible = b != boarder;
		_Process(0);
	}

	/// <summary>How a horse stands about: sharp ones look at everything, tired ones doze.</summary>
	private static Gait Rest(Lodger horse) => horse.Spirits > 0.4f ? Gait.Alert : Gait.Stand;

	private static Basis Facing(bool left) => new(Vector3.Up, Mathf.DegToRad(left ? -Turned : Turned));

	/// <summary>
	/// The place for the horse in front: its head before its own door, its body toward the middle of the picture. That way it
	/// hides nobody.
	/// </summary>
	private void Stand()
	{
		var at = _row.FindIndex(b => b.Who.Id == _chosen && b.In != null);
		if (at < 0)
			return;
		var axis = -_camera.Rotation.X;
		var far = Away();
		var scale = Focal / (far * Mathf.Cos(axis) + EyeHeight * Mathf.Sin(axis));
		var door = Plate(at).X;
		_left = at < Doors / 2f - 0.25f;
		var body = 1.02f * scale;
		var x = Mathf.Clamp(door + (_left ? body : -body), _free.Position.X + 2.22f * scale, _free.End.X - 2.22f * scale);
		_spot = new Vector3(_camera.Position.X + (x - _screen.X / 2) / scale, 0, _camera.Position.Z - far);
	}

	public override void _Process(double delta)
	{
		_time += delta;
		foreach (var b in _row)
			Mind(b, (float)delta);
		if (_camera == null)
			return;
		Lead((float)delta);
		_grass.ShowAt(_camera.Position, -_camera.Basis.Z, Settings.CalmMotion ? 0 : _time);
	}

	/// <summary>Whom the pointer is on, or 0: that horse pricks its ears and looks at you.</summary>
	public void Point(int horse)
	{
		if (horse == _pointed)
			return;
		foreach (var b in _row.Where(b => b.In != null))
			if (b.Who.Id == horse)
				b.In.Play(Gait.Alert, 0.3);
			else if (b.Who.Id == _pointed)
				b.In.Play(b.Who.Resting ? Gait.Stand : Gait.Stall, 0.5);
		_pointed = horse;
	}

	/// <summary>A horse in its stall looks one way for a while, then the other.</summary>
	private void Mind(Boarder b, float delta)
	{
		var open = b.In != null && b.Who.Id == _chosen ? 1 : 0;
		if (!Mathf.IsEqualApprox(b.Open, open))
		{
			b.Open = delta == 0 ? open : Mathf.MoveToward(b.Open, open, delta * 2.4f);
			((Node3D)b.Door.FindChild("DoorLow")).RotationDegrees = new Vector3(0, -128 * Mathf.SmoothStep(0, 1, b.Open), 0);
		}
		if (b.In == null || !b.In.Visible)
			return;
		b.Clock -= delta;
		if (b.Clock <= 0)
		{
			b.Clock = 2.5 + GD.Randf() * 6;
			b.Wanted = b.Side * (0.20f + GD.Randf() * 0.65f) * (GD.Randf() < 0.22f ? -0.7f : 1);
		}
		var wanted = b.Who.Id == _pointed ? -b.In.Rotation.Y * 0.8f : b.Wanted;
		b.Aside = delta == 0 ? wanted : Mathf.Lerp(b.Aside, wanted, 1 - Mathf.Exp(-delta * 2.2f));
		b.In.Aside = b.Aside;
	}

	/// <summary>The horse in front, on its way out or standing, with its groom.</summary>
	private void Lead(float delta)
	{
		if (_gone != null)
		{
			_going = Mathf.Min(1, _going + delta / 0.22f);
			Dim(_gone, _going);
			if (_going >= 1)
			{
				_gone.QueueFree();
				_gone = null;
			}
		}
		if (_out == null)
			return;
		var walking = _come < 1;
		_come = Mathf.Min(1, _come + delta / Steps);
		if (walking && _come >= 1)
		{
			_out.Play(Rest(_row.Find(b => b.Who.Id == _chosen).Who), 0.45);
			_groom.Play("hold", 0.45);
		}
		Dim(_out, 1 - Mathf.Clamp(_come * Steps / 0.22f, 0, 1));
		var facing = Facing(_left);
		var back = (1 - _come) * Steps * (float)HorseFigure.WalkStride * _out.Height;
		_out.Transform = new Transform3D(facing, _spot - facing.Z * back);
		var who = _row.Find(b => b.Who.Id == _chosen).Who;
		_out.Low = -0.13f * who.Spirits;
		_out.Aside = (_left ? 1 : -1) * 0.10f + 0.22f * Mathf.Sin((float)_time * 0.41f) * Mathf.Sin((float)_time * 0.17f + 1);
		// Beyond its head, turned to it and half to us. That leaves the horses in the doors on both sides to be seen.
		var side = _left ? 1 : -1;
		_groom.Transform = _out.Transform * new Transform3D(new Basis(Vector3.Up, side * (walking ? 0 : 1.9f)), new Vector3(side * -0.46f, 0, 1.60f * _out.Height));
		_shank.Span(_out.Bit(_left), _groom.Transform * _groom.Limb("Hand.R").Origin, 0.06f);
	}

	private static void Dim(Node3D figure, float share)
	{
		foreach (var mesh in figure.FindChildren("*", "GeometryInstance3D", true, false))
			((GeometryInstance3D)mesh).Transparency = share;
	}

	// ---- The barn ----

	/// <summary>The colours of a stable on wood: the darker one of its silks on the doors, and woodwork tinted by the lighter one.</summary>
	public static (Color Door, Color Trim) House(Silks silks)
	{
		var (main, second) = (new Color(silks.Main), new Color(silks.Second));
		var (dark, light) = main.Luminance <= second.Luminance ? (main, second) : (second, main);
		return (dark.Lerp(new Color("3a3a34"), 0.10f), new Color("f3e9d2").Lerp(light, 0.22f));
	}

	private Dictionary<string, Color> Paints()
	{
		var (door, trim) = House(_plan.Silks);
		var paints = new Dictionary<string, Color>(Architecture.Of(_plan.Setting).Barns)
		{
			["Door"] = door, ["Trim"] = trim,
			// The lamps are out by day.
			["Flame"] = new Color("b59a68"),
			["Petal"] = _plan.Year switch { TimeOfYear.Spring => new Color("f2a3ba"), TimeOfYear.Fall => new Color("e2912f"), _ => new Color("d9454b") },
		};
		return paints;
	}

	private void Build(List<Lodger> lodgers)
	{
		_barn?.QueueFree();
		_house?.QueueFree();
		_fresh?.Kill();
		(_board, _coats, _coat) = (null, null, House(_plan.Silks));
		_row.Clear();
		AddChild(_barn = new Node3D { Name = "Row" });
		AddChild(_house = new Node3D { Name = "Horses" });
		// Your horses and the next free stall. A long row of empty ones would only make the horses small.
		var doors = Math.Max(Math.Max(Math.Min(_plan.Stalls, 8), lodgers.Count + (lodgers.Count < _plan.Stalls ? 1 : 0)), 4);
		var paints = Paints();
		var rng = Rng.Stream(0, "yard");
		var (baskets, lamps) = (new List<Transform3D>(), new List<Transform3D>());
		for (var i = 0; i < doors; i++)
		{
			var x = At(i, doors);
			(i % 2 == 0 ? baskets : lamps).Add(new Transform3D(Basis.Identity, new Vector3(x, 0, 0)));
			var door = Kit.Piece("yard_door").In(paints);
			door.Position = new Vector3(x, 0, 0);
			_barn.AddChild(door);
			var boarder = new Boarder { Door = door, Side = i % 2 == 0 ? 1 : -1 };
			_row.Add(boarder);
			if (i >= lodgers.Count)
			{
				// Nobody lives here.
				((Node3D)door.FindChild("ShutterL")).RotationDegrees = new Vector3(0, 172, 0);
				((Node3D)door.FindChild("ShutterR")).RotationDegrees = new Vector3(0, -172, 0);
				continue;
			}
			boarder.Who = lodgers[i];
			boarder.In = HorseFigure.Create(lodgers[i].Look);
			boarder.In.Halter();
			// Chest just behind the door, head and neck out over it.
			boarder.In.Transform = new Transform3D(new Basis(Vector3.Up, boarder.Side * (float)rng.Range(0.20, 0.42)), new Vector3(x - boarder.Side * 0.12f, 0.05f, -0.86f));
			boarder.In.Play(lodgers[i].Resting ? Gait.Stand : Gait.Stall, 0);
			_house.AddChild(boarder.In);
		}
		_barn.AddChild(_stalls = new Node3D { Name = "Stalls" });
		_stalls.Strew(Kit.Mesh("yard_stall_a", paints), baskets, square: 200);
		_stalls.Strew(Kit.Mesh("yard_stall_b", paints), lamps, square: 200);
		var half = doors * Wide / 2;
		foreach (var side in new[] { -1, 1 })
		{
			var end = Kit.Piece("yard_end").In(paints);
			end.Transform = new Transform3D(Basis.FromScale(new Vector3(side, 1, 1)), new Vector3(side * half, 0, 0));
			_barn.AddChild(end);
		}
		var loft = Kit.Piece("yard_loft").In(paints);
		_barn.AddChild(loft);
		var vane = Kit.Piece("yard_vane").In(new Dictionary<string, Color> { ["Iron"] = new("171b1d") });
		vane.Transform = new Transform3D(new Basis(Vector3.Up, -0.25f).Scaled(Vector3.One * 0.62f), new Vector3(-half * 0.62f, 5.22f, -3.1f));
		_barn.AddChild(vane);
		Gable();
		About(half, paints);
	}

	/// <summary>What stands about: flowers or pumpkins, hay, a barrow, the trough.</summary>
	private void About(float half, Dictionary<string, Color> paints)
	{
		_barn.AddChild(_things = new Node3D { Name = "Things" });
		_barn.AddChild(_flowers = new Node3D { Name = "Flowers" });
		void Put(string model, float x, float z, float turn = 0, float size = 1, float y = 0)
		{
			var piece = Kit.Piece(model).In(paints);
			piece.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(turn)).Scaled(Vector3.One * size), new Vector3(x, y, z));
			(model switch { "hay_bale" or "wheelbarrow" or "saddle_rack" => _things, "flower_tub" => _flowers, _ => _barn }).AddChild(piece);
		}
		foreach (var side in new[] { -1, 1 })
		{
			Put("flower_tub", side * (half + 0.95f), 0.9f, 40 * side, 1.15f);
			if (_plan.Year == TimeOfYear.Fall)
				Put("pumpkins", side * (half + 2.1f), 1.1f, 25 * side, 1.2f);
		}
		Put("hay_bale", half * 0.40f, 1.9f, 8, 1.1f);
		Put("hay_bale", half * 0.40f + 1.05f, 2.0f, -14, 1.1f);
		Put("hay_bale", half * 0.40f + 0.5f, 1.95f, 4, 1.1f, 0.41f);
		Put("wheelbarrow", -half * 0.36f, 2.2f, 24, 1.05f);
		Put("saddle_rack", half * 0.82f, 2.1f, -160, 1.05f);
		Put("trough", half + 2.6f, 2.6f, -14);
		// A fence runs off to both sides.
		var rails = new List<Transform3D>();
		foreach (var side in new[] { -1, 1 })
			for (var i = 0; i < 16; i++)
				rails.Add(new Transform3D(Basis.Identity, new Vector3(side * (half + 1.9f + i * 3), 0, -3.4f)));
		_barn.Strew(Kit.Mesh(_plan.Setting switch { Setting.Town => "fence_cinder", Setting.Park => "fence_meridian", _ => "fence_alder" }), rails, square: 200);
	}

	// ---- Round about ----

	private void Plan(ShaderMaterial material)
	{
		Path.Plan(material);
		material.SetShaderParameter("outside", new Vector2(60, 9000));
		material.SetShaderParameter("paved", new Vector2(1, -1));
		material.SetShaderParameter("yard", new Vector4(-13.5f, -6.8f, 13.5f, 0.15f));
		material.SetShaderParameter("strip", 2.1f);
		Foliage.Lawn(material, _plan.Year);
	}

	private void Lay()
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/ground.gdshader") };
		Plan(material);
		material.SetShaderParameter("dirt_map", GD.Load<Texture2D>("res://assets/textures/dirt.png"));
		material.SetShaderParameter("turf_map", GD.Load<Texture2D>("res://assets/textures/turf.png"));
		var (light, dark) = Racetrack.Soil(Surface.Dirt, _plan.Setting);
		material.SetShaderParameter("dirt_light", light);
		material.SetShaderParameter("dirt_dark", dark);
		material.SetShaderParameter("to_sun", ToSun);
		material.SetShaderParameter("wire", 9999f);
		material.SetShaderParameter("wild", Foliage.Country(new Color("688d47"), _plan.Year));
		material.SetShaderParameter("wild_other", Foliage.Country(new Color("8ea557"), _plan.Year));
		AddChild(new MeshInstance3D { Name = "Ground", Mesh = new PlaneMesh { Size = new Vector2(900, 900) }, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		AddChild(_grass = Grass.Create(Path, Plan, new Vector2(1, -1), Going.Fast));
	}

	/// <param name="around">On the other side of the lawn, too, for whoever looks away from the barn.</param>
	private void Trees(bool around)
	{
		var rng = Rng.Stream(0, "yard trees");
		string[] kinds = _plan.Setting switch { Setting.Town => ["tree_b", "tree_a", "tree_c"], Setting.Lake => ["tree_a", Foliage.Poplar, "tree_b"], _ => ["tree_a", "tree_c", "tree_b"] };
		var trees = new Dictionary<string, (List<Transform3D> Places, List<Color> Tints)>();
		var carpets = (Places: new List<Transform3D>(), Tints: new List<Color>());
		void Tree(string kind, float x, float z, float size)
		{
			if (!trees.TryGetValue(kind, out var list))
				trees[kind] = list = ([], []);
			var tint = Foliage.Tint(rng, _plan.Year, kind);
			list.Places.Add(new Transform3D(new Basis(Vector3.Up, (float)rng.Range(0, Mathf.Tau)).Scaled(Vector3.One * size), new Vector3(x, 0, z)));
			list.Tints.Add(tint);
			if (!Foliage.Sheds(_plan.Year, tint))
				return;
			carpets.Places.Add(new Transform3D(Basis.FromScale(new Vector3(6.5f * size, 1, 6.5f * size)), new Vector3(x, 0.02f, z)));
			carpets.Tints.Add(tint);
		}
		// Behind the barn, and thicker toward the sides, where one sees past it.
		for (var x = -46f; x <= 46; x += 6.4f)
			Tree(rng.Pick(kinds), x + (float)rng.Range(-2.2, 2.2), -27 - (float)rng.Range(0, 9), (float)rng.Range(0.75, 1.15));
		for (var x = -84f; x <= 84; x += 7.5f)
			Tree(rng.Pick(kinds), x + (float)rng.Range(-3, 3), -50 - (float)rng.Range(0, 18), (float)rng.Range(0.8, 1.2));
		foreach (var side in new[] { -1, 1 })
			Tree("tree_b", side * 15.5f, -5, 0.9f);
		foreach (var (kind, (places, tints)) in trees)
			this.Strew(Foliage.Tree(kind, _plan.Year), places, tints, square: 300);
		if (around)
		{
			trees.Clear();
			var line = Rng.Stream(0, "yard trees beyond");
			(rng, var before) = (line, rng);
			for (var turn = -112f; turn <= 112; turn += 5.2f)
				foreach (var far in new[] { 52f, 78f })
				{
					var way = Daylight.Toward(turn + (float)rng.Range(-2, 2), 0) * (far + (float)rng.Range(-7, 9));
					Tree(rng.Pick(kinds), way.X, way.Z + 10, (float)rng.Range(0.75, 1.1));
				}
			rng = before;
			// They let the sun through, low as it is.
			foreach (var (kind, (places, tints)) in trees)
				this.Strew(Foliage.Tree(kind, _plan.Year), places, tints, square: 300, shadow: false);
		}
		if (carpets.Places.Count > 0)
			this.Strew(new QuadMesh { Orientation = PlaneMesh.OrientationEnum.Y, Size = new Vector2(2, 2) }, carpets.Places, carpets.Tints, Foliage.Carpet(_plan.Year), square: 300, shadow: false);
		AddChild(Foliage.Drift(_plan.Year, 0.4f));
	}

	/// <summary>Trees behind the camera, never seen but by their shadows. Those are as long as the sun is low.</summary>
	private void Shades()
	{
		var rng = Rng.Stream(0, "yard shades");
		var (places_, tints_) = (new List<Transform3D>(), new List<Color>());
		var ground = new Vector2(ToSun.X, ToSun.Z) / ToSun.Y;
		for (var x = -16f; x <= 16; x += 3.4f)
		{
			var size = (float)rng.Range(0.55, 0.8);
			var top = 9.2f * size;
			places_.Add(new Transform3D(new Basis(Vector3.Up, (float)rng.Range(0, Mathf.Tau)).Scaled(Vector3.One * size), new Vector3(x + ground.X * top, 0, ground.Y * top)));
			tints_.Add(Foliage.Tint(rng, TimeOfYear.Summer, "tree_b"));
		}
		AddChild(_shade = new Node3D { Name = "Shade" });
		_shade.Strew(Foliage.Tree("tree_b", TimeOfYear.Summer), places_, tints_, square: 400);
	}

	/// <summary>Six in the morning, a little different in spring, summer and fall.</summary>
	private void Light(bool mist)
	{
		var light = _plan.Year switch
		{
			TimeOfYear.Summer => Daylight.Morning.Toward(Daylight.Evening, 0.16f),
			TimeOfYear.Fall => Daylight.Morning.Toward(Daylight.Evening, 0.38f) with { Shade = 0.70f },
			_ => Daylight.Morning.Toward(Daylight.Evening, 0.06f),
		};
		var air = light.Sky(ToSun, Foliage.Turf(_plan.Year).Light, _plan.Setting switch { Setting.Shore => 0, Setting.Town => 1, Setting.Lake => 2, _ => 3 });
		Foliage.Hills(air, _plan.Year);
		// Mist hangs under the trees behind the barn until the sun has been at it for a while.
		(air.FogMode, air.FogDepthBegin, air.FogDepthEnd, air.FogDepthCurve) = (Godot.Environment.FogModeEnum.Depth, 27, 150, 0.55f);
		(air.FogDensity, air.FogLightColor, air.FogSunScatter) = (0.62f, light.Horizon.Lerp(light.Air, 0.40f), 0.2f);
		AddChild(_world = new WorldEnvironment { Environment = _day = air });
		var sun = _sun = light.Beam(ToSun, 60);
		sun.LightAngularDistance = 0;
		AddChild(sun);
		if (!mist)
			return;
		Mist.In(air, sun);
		_sunny = (sun.LightColor, sun.LightEnergy, sun.LightVolumetricFogEnergy);
		AddChild(Haze = Mist.Over(thick: 0.022f));
	}
}
