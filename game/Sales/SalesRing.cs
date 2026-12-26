using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Figures;
using HorseGame.Lighting;
using HorseGame.Race;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Sales;

using Environment = Godot.Environment;

/// <summary>What is led into the ring.</summary>
/// <param name="Horse">Its number in the season.</param>
/// <param name="Number">Of the lot, as it sticks on its hips. 0 for none.</param>
/// <param name="Over">Small on the board over the auctioneer, and under it what is written large.</param>
/// <param name="Leader">Who leads it.</param>
public sealed record Lot(int Horse, HorseLook Look, int Number, string Over, string Board, Outfit Leader);

/// <summary>
/// The sales pavilion in the evening: a ring of sand under a wheel of lamps, the auctioneer at a high desk behind it and the
/// buyers on their steps in the half-dark. One horse at a time is led round. Everything follows from the time; when another
/// lot is shown the lights go down for a moment, and when they come up again it is there.
/// The middle of the ring is the middle of the house. The desk stands at -Z.
/// </summary>
public sealed partial class SalesRing : Node3D
{
	// The house, as `tools/blender/env/build_sales.py` builds it: eight sides, this far from the middle.
	private const float Reach = 10.139f, Corner = 10.975f;

	/// <summary>Where the horses walk, and how fast they are led.</summary>
	private const float Path = 3.45f, Pace = 1.32f;

	/// <summary>Where a horse is when the lights come up, in turns of the ring from the side of the visitors: on its way past them.</summary>
	private const float Enters = -1.15f;

	/// <summary>Seconds in which the lights go down, and in which they come up again.</summary>
	private const double Down = 0.20, Up = 0.42;

	private sealed class Led
	{
		public Lot Lot;
		public HorseFigure Horse;
		public Person Leader;
		public readonly Decal[] Stickers = new Decal[2];
	}

	private readonly List<Action<double>> _acts = [];
	private readonly List<(Light3D Light, float Energy)> _lights = [];
	private readonly Strap _shank = new() { Visible = false };
	private Camera3D _camera;
	private Environment _air;
	private DirectionalLight3D _fill;
	private Crowd _crowd;
	private Label3D _over, _board;
	private Person _caller;
	private Led _led;
	private Lot _next;
	private double _time, _came, _dimmed = -10, _struck = -10;
	private float _aside, _raised, _less = 1;
	private View _view = new(new Vector3(-6.2f, 2.55f, 12.7f), new Vector3(0.15f, 1.66f, -0.3f), 28);

	/// <param name="people">The number the people of the season come from.</param>
	/// <param name="busy">The sale of the opening week, to which everybody comes. In other weeks half of the steps are empty.</param>
	public static SalesRing Create(ulong people = 0, bool busy = true)
	{
		var ring = new SalesRing { Name = "SalesRing" };
		var rng = Rng.Stream(people, "sales");
		ring.House();
		ring.Lights();
		ring.Buyers(rng, busy ? 1 : 0.45);
		ring.Desk(rng);
		ring.AddChild(ring._shank.Lit());
		// Its air is its own: the yard keeps standing behind other pages, with the morning in it.
		ring.AddChild(ring._camera = new Camera3D { Name = "Camera", Near = 0.2f, Far = 60, Current = true, Environment = ring._air });
		ring.AddChild(ring._fill = new DirectionalLight3D { Name = "Fill", LightColor = new Color("ffe9cc"), LightEnergy = 0.30f, LightSpecular = 0.2f, LightVolumetricFogEnergy = 0, LightCullMask = RaceField.Layer, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly });
		ring._lights.Add((ring._fill, ring._fill.LightEnergy));
		ring.ShowAt(0);
		return ring;
	}

	public override void _Process(double delta) => ShowAt(_time + delta);

	public void ShowAt(double time)
	{
		_time = time;
		if (_next != null && time - _dimmed >= Down)
			Bring();
		var light = Settings.CalmMotion ? 1 : _next != null ? 1 - (float)Mathf.SmoothStep(0, Down, time - _dimmed) : (float)Mathf.SmoothStep(0, Up, time - _came);
		foreach (var (lamp, energy) in _lights)
			lamp.LightEnergy = energy * Mathf.Lerp(0.04f, 1, light);
		_air.AmbientLightEnergy = Dusk * Mathf.Lerp(0.35f, 1, light);
		if (_led != null)
			Walk(time);
		foreach (var act in _acts)
			act(time);
		_crowd.ShowAt(time, 0.20f + 0.45f * (1 - (float)Mathf.SmoothStep(1.6, 3.4, time - _struck)));
		Aim(time);
	}

	// ---- What the page asks for ----

	/// <summary>Leads this horse in; null for an empty ring.</summary>
	public void Show(Lot lot)
	{
		if (lot?.Horse == (_next ?? _led?.Lot)?.Horse && (lot == null || lot.Number == (_next ?? _led?.Lot)?.Number))
		{
			if (lot != null)
				Write(lot);
			return;
		}
		if (_led == null && lot != null || Settings.CalmMotion)
		{
			_next = lot;
			Bring();
			return;
		}
		if (lot == null)
		{
			Leave();
			return;
		}
		if (_next == null)
			_dimmed = _time;
		_next = lot;
	}

	/// <summary>The horse in the ring or on its way there, or 0.</summary>
	public int Shown => (_next ?? _led?.Lot)?.Horse ?? 0;

	/// <summary>The hammer falls.</summary>
	public void Strike() => _struck = _time;

	/// <summary>
	/// The picture is composed for what the papers leave free, in halves of the height of the screen: its middle to the right of
	/// the middle of the screen, and above it. Where little is free it is seen from a little further, and the camera goes after the horse more.
	/// </summary>
	/// <param name="free">Width of the free part for the height of the screen.</param>
	public void Room(float aside, float raised, float free) => (_aside, _raised, _less) = (aside, raised, Mathf.Clamp(1.10f / free, 1, 1.3f));

	/// <summary>Another place to look from, for pictures.</summary>
	public void Look(Vector3 eye, Vector3 target, float fov) => _view = new View(eye, target, fov);

	/// <summary>Whether the horse is at this place on the screen.</summary>
	public bool At(Vector2 place)
	{
		if (_led == null)
			return false;
		var box = new Rect2(_camera.UnprojectPosition(_led.Horse.Transform * new Vector3(0, 1, 0)), Vector2.Zero);
		foreach (var corner in new[] { new Vector3(0, 0, 1.0f), new Vector3(0, 0, -1.0f), new Vector3(0, 1.75f, 1.2f), new Vector3(0, 1.6f, -0.9f) })
			box = box.Expand(_camera.UnprojectPosition(_led.Horse.Transform * corner));
		return box.HasPoint(place);
	}

	// ---- The horse ----

	private void Bring()
	{
		Leave();
		var lot = _next;
		_next = null;
		if (lot == null)
			return;
		_led = new Led { Lot = lot, Horse = HorseFigure.Create(lot.Look), Leader = Person.Create(lot.Leader) };
		_led.Horse.Halter();
		AddChild(_led.Horse.Lit());
		AddChild(_led.Leader.Lit());
		if (lot.Number is > 0 and <= 16)
			for (var side = 0; side < 2; side++)
				AddChild(_led.Stickers[side] = new Decal { Size = new Vector3(0.115f, 0.34f, 0.135f), TextureAlbedo = HipNumber.Of(lot.Number), UpperFade = 0.02f, LowerFade = 0.02f });
		_shank.Visible = true;
		_came = _time;
		Write(lot);
	}

	private void Leave()
	{
		if (_led != null)
		{
			_led.Horse.QueueFree();
			_led.Leader.QueueFree();
			foreach (var sticker in _led.Stickers)
				sticker?.QueueFree();
			_led = null;
		}
		_shank.Visible = false;
		(_over.Text, _board.Text) = ("", "");
	}

	private void Write(Lot lot)
	{
		if (_led != null)
			_led.Lot = lot;
		(_over.Text, _board.Text) = (lot.Over, lot.Board);
	}

	private void Walk(double time)
	{
		var (horse, leader) = (_led.Horse, _led.Leader);
		var gone = Pace * (time - _came);
		var turn = Enters + (float)(gone / Path);
		horse.Transform = On(turn, Path);
		// Something new at every step: it looks about, and mostly at the people.
		var clock = time + _led.Lot.Horse * 7.3;
		horse.Show(new Moment
		{
			Idle = clock, Jump = HorseFigure.JumpLength, Strides = gone / HorseFigure.WalkStride / horse.Height, Length = (float)HorseFigure.WalkStride, Walk = 1, Reach = -0.10f + 0.05f * Mathf.Sin((float)clock * 0.33f),
			Turn = 0.10f + 0.24f * Mathf.Sin((float)clock * 0.47f) * Mathf.Sin((float)clock * 0.19f + 1),
		});
		// At its head, on the left: that is toward the middle of the ring.
		leader.Transform = On(turn + 1.02f / Path, Path - 0.66f);
		leader.Show("lead", gone / Person.WalkSpeed / leader.Outfit.Height);
		_shank.Span(horse.Bit(true), leader.Transform * leader.Limb("Hand.R").Origin, 0.05f);
		for (var side = 0; side < 2; side++)
			if (_led.Stickers[side] is { } sticker)
				sticker.Transform = horse.Hip(side == 0);
	}

	/// <summary>A place on a circle round the middle, looking along it.</summary>
	/// <param name="turn">From +Z toward +X, the way the horses go.</param>
	private static Transform3D On(float turn, float radius) => new(new Basis(Vector3.Up, turn + Mathf.Pi / 2), new Vector3(Mathf.Sin(turn) * radius, 0, Mathf.Cos(turn) * radius));

	/// <summary>A place round the middle, looking at it.</summary>
	/// <param name="around">In degrees, 0 on +Z and 90 on +X.</param>
	private static Transform3D Toward(float around, float radius, float up = 0)
	{
		var a = Mathf.DegToRad(around);
		return new Transform3D(new Basis(Vector3.Up, a + Mathf.Pi), new Vector3(Mathf.Sin(a) * radius, up, Mathf.Cos(a) * radius));
	}

	// ---- The camera ----

	private void Aim(double time)
	{
		var sway = Settings.CalmMotion ? 0 : 1;
		var t = (float)time;
		var eye = _view.Eye + new Vector3(0.06f * Mathf.Sin(t * 0.31f), 0.015f * Mathf.Sin(t * 0.83f), 0.05f * Mathf.Sin(t * 0.23f)) * sway;
		// It goes after the horse a little: enough to keep it from the edge.
		var target = _view.Target + (_led == null ? Vector3.Zero : _led.Horse.Position * (0.15f + 1.2f * (_less - 1))) * sway;
		var wide = Mathf.Tan(Mathf.DegToRad(_view.Fov) / 2) * Mathf.Sqrt(_less);
		_camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(wide));
		_camera.Transform = new Transform3D(Basis.Identity, eye).LookingAt(target).RotatedLocal(Vector3.Up, Mathf.Atan(_aside * wide)).RotatedLocal(Vector3.Right, -Mathf.Atan(_raised * wide));
		_fill.Position = eye;
		_fill.Basis = _camera.Basis * new Basis(Vector3.Right, -0.30f);
	}

	// ---- The house ----

	/// <summary>The sides of the house round the ring, in degrees. Where the camera stands the house is left open.</summary>
	private static readonly float[] Walls = [45, 90, 135, 180, 270];

	/// <summary>The steps of the buyers.</summary>
	private static readonly float[] Steps = [45, 90, 135, 270];

	/// <summary>How high the wheel of lamps hangs, and how far from its middle the lamps do.</summary>
	private const float Wheel = 3.98f, Rim = 1.19f;

	private void House()
	{
		var evening = new StandardMaterial3D { ResourceName = "Evening", AlbedoColor = Colors.Black, EmissionEnabled = true, Emission = new Color("3c5a96"), EmissionEnergyMultiplier = 0.55f };
		void Put(string name, Transform3D place, bool shadow = true)
		{
			var piece = Kit.Piece(name);
			piece.Transform = place;
			foreach (var part in piece.FindChildren("*", "MeshInstance3D", true, false))
			{
				var mesh = (MeshInstance3D)part;
				if (!shadow)
					mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
				for (var i = 0; i < mesh.Mesh.GetSurfaceCount(); i++)
					if (mesh.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D { ResourceName: "Pane" })
						mesh.SetSurfaceOverrideMaterial(i, evening);
					else if (mesh.Mesh.SurfaceGetMaterial(i) is BaseMaterial3D { ResourceName: "Flame" } flame)
					{
						var lit = (BaseMaterial3D)flame.Duplicate();
						(lit.AlbedoColor, lit.EmissionEnabled, lit.Emission, lit.EmissionEnergyMultiplier) = (Colors.Black, true, new Color("ffcb8c"), 2.0f);
						mesh.SetSurfaceOverrideMaterial(i, lit);
					}
			}
			AddChild(piece);
		}
		foreach (var side in Walls)
			Put("sales_wall", Toward(side, Reach), shadow: false);
		Put("sales_door", Toward(225, Reach), shadow: false);
		foreach (var corner in new[] { 67.5f, 112.5f, 157.5f, 202.5f, 247.5f, 292.5f })
			Put("sales_post", Toward(corner, Corner));
		foreach (var side in Steps)
			Put("sales_stand", new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(side)), Vector3.Zero));
		Put("sales_kerb", Transform3D.Identity);
		Put("sales_wheel", new Transform3D(new Basis(Vector3.Up, 0.2f), new Vector3(0, Wheel, 0)), shadow: false);
		Put("sales_rostrum", new Transform3D(Basis.Identity, new Vector3(0, 0, -DeskAway)));
		// Sand in the ring, and bricks round it.
		var floor = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Sales/sand.gdshader") };
		floor.SetShaderParameter("path", Path);
		AddChild(new MeshInstance3D { Name = "Floor", Mesh = new PlaneMesh { Size = new Vector2(26, 26), Material = floor }, Layers = 1 });
	}

	// ---- The light ----

	/// <summary>What light there is without the lamps.</summary>
	private const float Dusk = 0.26f;

	private void Lights()
	{
		_air = new Environment
		{
			BackgroundMode = Environment.BGMode.Color, BackgroundColor = new Color("0b0a0c"),
			AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = new Color("b79a7c"), AmbientLightEnergy = Dusk,
			ReflectedLightSource = Environment.ReflectionSource.Disabled,
			SsaoEnabled = true, SsaoRadius = 1.0f, SsaoIntensity = 1.8f,
			// Dust, so that the light can be seen on its way down.
			VolumetricFogEnabled = true, VolumetricFogDensity = 0.013f, VolumetricFogAlbedo = new Color("ffe6c4"), VolumetricFogAnisotropy = 0.30f, VolumetricFogLength = 36, VolumetricFogAmbientInject = 0.05f, VolumetricFogDetailSpread = 1.4f,
		}.Finish();
		void Lamp(Light3D light)
		{
			AddChild(light);
			_lights.Add((light, light.LightEnergy));
		}
		Light3D Spot(Vector3 from, Vector3 to, float energy, float angle, string color, bool shadow, float dust) => new SpotLight3D
		{
			Transform = new Transform3D(Basis.LookingAt(to - from, Vector3.Back), from), LightColor = new Color(color), LightEnergy = energy, SpotRange = 16, SpotAttenuation = 1, SpotAngle = angle, SpotAngleAttenuation = 0.7f,
			ShadowEnabled = shadow, ShadowBlur = 1.2f, LightSize = shadow ? 0.06f : 0, LightVolumetricFogEnergy = dust, LightSpecular = 0.7f,
		};
		// From the wheel over the ring, a little toward us; and from over the desk, for the outline of the horse.
		Lamp(Spot(new Vector3(-1.4f, 7.6f, 2.4f), new Vector3(-0.1f, 0, 0.2f), 15, 37, "ffdfae", true, 1.0f));
		Lamp(Spot(new Vector3(2.6f, 7.2f, -5.4f), new Vector3(0, 0.6f, 0.3f), 13, 33, "ffd9a0", true, 0.7f));
		// The lamps of the wheel give little light of their own, but the dust under them shines.
		for (var i = 0; i < 8; i++)
		{
			var a = 0.2f + i * Mathf.Tau / 8;
			var from = new Vector3(Mathf.Cos(a) * Rim, Wheel - 0.10f, -Mathf.Sin(a) * Rim);
			Lamp(new SpotLight3D { Transform = new Transform3D(Basis.LookingAt(new Vector3(from.X * 0.16f, -1, from.Z * 0.16f), Vector3.Back), from), LightColor = new Color("ffcb84"), LightEnergy = 0.45f, SpotRange = 6, SpotAttenuation = 0.8f, SpotAngle = 20, SpotAngleAttenuation = 0.4f, LightVolumetricFogEnergy = 270, LightSpecular = 0 });
		}
		// The desk and its board.
		Lamp(Spot(new Vector3(0, 6.4f, -2.6f), new Vector3(0, 2.6f, -DeskAway - 1), 7.5f, 38, "ffd193", false, 0.2f));
		// The lamps on the posts.
		foreach (var corner in new[] { 112.5f, 157.5f, 202.5f, 247.5f })
			Lamp(new OmniLight3D { Position = Toward(corner, Corner - 0.75f, 3.25f).Origin, LightColor = new Color("ffab54"), LightEnergy = 1.7f, OmniRange = 6.5f, OmniAttenuation = 1.1f, LightVolumetricFogEnergy = 0.7f, LightSpecular = 0.3f });
	}

	// ---- The people ----

	/// <summary>How far from the middle the auctioneer's desk stands.</summary>
	private const float DeskAway = 6.55f;

	private Person Hire(Outfit outfit, Transform3D place, string clip, double clock, double rate = 1)
	{
		var person = Person.Create(outfit);
		person.Transform = place;
		AddChild(person.Lit());
		_acts.Add(time => person.Show(clip, time * rate + clock));
		return person;
	}

	private void Desk(Rng rng)
	{
		Transform3D Behind(float x, float up, float z) => new(Basis.Identity, new Vector3(x, up, z - DeskAway));
		_caller = Person.Create(Cast.For(Job.Trainer, rng) with { Woman = false, Skirt = false, Cut = HairCut.Short, Hat = Hat.None, Jacket = true, Tie = true, Coat = "#26352b", Tweed = false, Shirt = "#f1ece0", Height = 1.02f, Age = 0.6f, Hair = "#8d877e" });
		_caller.Transform = Behind(0, 1.25f, -0.62f);
		AddChild(_caller.Lit());
		_acts.Add(time =>
		{
			// He talks all the time, and when the hammer falls he points at who has bought.
			var since = (float)(time - _struck);
			var sold = Mathf.SmoothStep(0, 0.35f, since) * (1 - Mathf.SmoothStep(2.2f, 3.0f, since));
			_caller.Show("talk", time * 1.25, "point", 1.2 + since * 0.4, sold);
			_caller.TurnHead(0.30f * Mathf.Sin((float)time * 0.6f), 0.10f);
		});
		Hire(Cast.For(Job.Official, rng) with { Hat = Hat.None }, Behind(-1.95f, 0.75f, -0.70f), "phone", 3.1);
		Hire(Cast.For(Job.Official, rng) with { Hat = Hat.None }, Behind(1.95f, 0.75f, -0.66f), "folded", 0.4);
		_over = Kit.Sign("", Skin.DataBold, 0.27f, new Color("ff8420"), new Vector3(0, 4.12f, -DeskAway - 1.64f), 128);
		_board = Kit.Sign("", Skin.TitleHeavy, 0.60f, new Color("ff9630"), new Vector3(0, 3.68f, -DeskAway - 1.64f), 160);
		foreach (var sign in new[] { _over, _board })
		{
			(sign.Shaded, sign.Modulate) = (false, sign.Modulate * 1.3f);
			AddChild(sign);
		}
		AddChild(Kit.Sign("THE HORSEMEN’S SALE", Skin.TitleHeavy, 0.262f, new Color("e8c47c"), new Vector3(-0.06f, 4.915f, -DeskAway - 1.49f), 128));
	}

	private void Buyers(Rng rng, double share)
	{
		_crowd = new Crowd(rain: false) { Evening = true };
		foreach (var side in Steps)
			for (var row = 0; row < 3; row++)
			{
				var radius = 6.55f + 0.95f * row;
				var apart = Mathf.RadToDeg(0.62f / radius);
				for (var a = -17.5f; a <= 17.5f; a += apart * (float)rng.Range(0.95, 1.35))
					if (rng.Chance((row == 0 ? 0.72 : 0.86) * share) && !(side == 135 && row == 0))
					{
						var at = Toward(side + a, radius, 0.20f + 0.30f * row);
						_crowd.Add(at.Origin, at.Basis.GetEuler().Y, standing: true);
					}
			}
		_crowd.Build(this);
		// Close enough to be seen: some at the rail on the far side.
		(float Around, Job Job, string Clip)[] near = [(119, Job.Owner, "folded"), (126, Job.Trainer, "lean"), (132, Job.Owner, "talk"), (139.5f, Job.Trainer, "lean"), (147, Job.Owner, "phone"), (153, Job.Trainer, "hips")];
		foreach (var (around, job, clip) in near.Where((_, i) => share == 1 || i % 2 == 0))
			Hire(Cast.For(job, rng), Toward(around + (float)rng.Range(-0.8, 0.8), clip == "lean" ? 6.34f : 6.55f, 0.20f), clip, rng.Range(0, 9));
	}
}

/// <summary>The number that a sale sticks on the hips of a horse: black on a white oval.</summary>
public static class HipNumber
{
	private const int Size = 128;
	private static readonly Dictionary<int, Texture2D> Drawn = [];

	public static Texture2D Of(int number)
	{
		if (Drawn.TryGetValue(number, out var made))
			return made;
		var sheet = ClothNumbers.Sheet.GetImage();
		sheet.ClearMipmaps();
		var cell = sheet.GetWidth() / 4;
		var digits = sheet.GetRegion(new Rect2I((number - 1) % 4 * cell, (number - 1) / 4 * cell, cell, cell));
		digits.Resize(Size, Size, Image.Interpolation.Lanczos);
		var sticker = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
		for (var y = 0; y < Size; y++)
			for (var x = 0; x < Size; x++)
			{
				var at = (new Vector2(x + 0.5f, y + 0.5f) / Size - Vector2.One / 2) * 2;
				var away = Mathf.Pow(Mathf.Pow(Mathf.Abs(at.X), 2.6f) + Mathf.Pow(Mathf.Abs(at.Y), 2.6f), 1 / 2.6f);
				var ink = digits.GetPixel(x, y).A;
				sticker.SetPixel(x, y, new Color("f7f3e8").Lerp(new Color("1c1712"), ink) with { A = Mathf.SmoothStep(0.99f, 0.93f, away) });
			}
		sticker.GenerateMipmaps();
		return Drawn[number] = ImageTexture.CreateFromImage(sticker);
	}
}
