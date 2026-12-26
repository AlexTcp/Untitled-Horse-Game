using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Core;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Figures;
using HorseGame.Lighting;
using HorseGame.Mornings;
using HorseGame.Race;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Barn;

using Environment = Godot.Environment;
using Sky = HorseGame.Race.Sky;

/// <summary>Equal cards of a deck, pinned over each other.</summary>
/// <param name="Fresh">One of them has come since the wall was last looked at.</param>
public sealed record Pile(Card Card, CardFamily Family, int Count, bool Fresh);

/// <summary>What there is in the tack room.</summary>
/// <param name="People">The number the people of the season come from.</param>
/// <param name="Horses">Whose bridles hang there.</param>
/// <param name="Crew">Who is on the payroll: the name, and what they are.</param>
/// <param name="Slate">What is chalked on the slate, the first line large.</param>
public sealed record TackPlan(Silks Silks, ulong People, Sky Sky, List<Pile> Piles, List<string> Horses, List<(string Name, string Job)> Crew, List<string> Slate);

/// <summary>
/// The tack room, looked at straight from the front: the deck pinned to its wall by family, bridles, halters and your silks on
/// hooks under it, and the crew at the long bench. It is built for one size of the screen, because everything has its place in
/// the picture: whatever hangs on the wall is laid out in points of the screen and then put where the camera sees it there.
/// </summary>
public sealed partial class TackRoom : Node3D
{
	/// <summary>Points of the screen for a metre at the wall, whatever the window, and metres from the wall to the camera.</summary>
	private const float Fine = 270, Away = 6.2f;

	// Metres from the wall: where the crew stands, and the bench as `tools/blender/env/build_tack.py` builds it, whose top is a metre high.
	private const float Crew = 0.98f, Bench = 1.46f, Back = 1.15f, Front = 1.74f, Top = 1;

	/// <summary>How many people there is room for at the bench: your groom and four on the payroll, or a rider while there are fewer.</summary>
	public const int Places = 5;

	private readonly List<Action<double>> _acts = [];
	private Vector2 _screen;
	private Pinboard _board;
	private Camera3D _camera;
	private DirectionalLight3D _fill;
	private Dictionary<string, Color> _paints;
	private float _eye, _hooks, _sharp;
	private double _time;

	/// <param name="screen">In points of the interface.</param>
	/// <param name="sharp">Pixels of the window for each of those points.</param>
	public static TackRoom Create(TackPlan plan, Vector2 screen, float sharp)
	{
		var room = new TackRoom { Name = "TackRoom", _screen = screen, _sharp = sharp };
		var (door, trim) = Yard.House(plan.Silks);
		room._paints = new Dictionary<string, Color> { ["Door"] = door, ["Trim"] = trim, ["Frame"] = door.Darkened(0.10f) };
		// The bench is seen a hand's breadth over the lower edge, and the eye is where that is so.
		room._eye = Top + (screen.Y / 2 - Mathf.Clamp(152 + (screen.Y - 900) * 0.34f, 100, 190)) / Points(Front);
		// The wall is free down to where the heads of a crew that sits at the bench would be.
		var foot = room.On(new Vector3(0, 1.52f, Crew)).Y - 8;
		var families = plan.Piles.GroupBy(p => p.Family).Select(g => g.Count()).ToList();
		room._board = Pinboard.Of(families, new Rect2(26, 106, screen.X - 52, foot - 106));
		room.Lights(plan.Sky);
		room.Wall(plan);
		room.Pin(plan.Piles);
		room.People(plan);
		room.Hang(plan);
		room.ShowAt(0);
		return room;
	}

	/// <summary>Where the cards hang, in points of the screen.</summary>
	public Pinboard Board => _board;

	/// <summary>The middle of a place at the bench, in points of the screen.</summary>
	public float Place(int number) => _screen.X * (number + 0.5f) / Places;

	/// <summary>Where the front edge of the bench is seen, and the heads of the crew.</summary>
	public float Edge => On(new Vector3(0, Top, Front)).Y;
	public float Heads { get; private set; }

	public override void _Process(double delta) => ShowAt(_time + delta);

	public void ShowAt(double time)
	{
		_time = time;
		foreach (var act in _acts)
			act(time);
		// Hardly to be noticed: things nearer than the wall move a little against it.
		var t = (float)time;
		var sway = Settings.CalmMotion ? 0 : 0.022f;
		_camera.Position = new Vector3(sway * Mathf.Sin(t * 0.27f), _eye + sway * 0.4f * Mathf.Sin(t * 0.41f + 1), Away);
	}

	// ---- Where things are ----

	private static float Points(float z) => Fine * Away / (Away - z);

	/// <summary>The place so many metres before the wall that is seen at a point of the screen.</summary>
	private Vector3 At(float x, float y, float z = 0) => new((x - _screen.X / 2) / Points(z), _eye + (_screen.Y / 2 - y) / Points(z), z);

	/// <summary>Where on the screen a place is seen.</summary>
	private Vector2 On(Vector3 place) => new(_screen.X / 2 + place.X * Points(place.Z), _screen.Y / 2 - (place.Y - _eye) * Points(place.Z));

	private Node3D Put(string piece, Vector3 at, float turn = 0, float scale = 1) => Put(Kit.Piece(piece).In(_paints), at, turn, scale);

	private Node3D Put(Node3D thing, Vector3 at, float turn = 0, float scale = 1)
	{
		thing.Transform = new Transform3D(new Basis(Vector3.Up, turn).Scaled(Vector3.One * scale), at);
		AddChild(thing.Lit());
		return thing;
	}

	/// <summary>Something on the bench, by where it is seen from left to right.</summary>
	private Node3D OnBench(Node3D thing, float x, float z = Bench, float turn = 0, float scale = 1) => Put(thing, new Vector3((x - _screen.X / 2) / Points(z), Top, z), turn, scale);

	private Node3D OnBench(string piece, float x, float z = Bench, float turn = 0, float scale = 1) => OnBench(Kit.Piece(piece).In(_paints), x, z, turn, scale);

	// ---- The room ----

	private void Lights(Sky sky)
	{
		var night = sky is Sky.Evening;
		var air = new Environment
		{
			BackgroundMode = Environment.BGMode.Color, BackgroundColor = new Color("0b0a0c"),
			AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = new Color(night ? "7f8bb0" : "c4bcb0"), AmbientLightEnergy = night ? 0.25f : 0.36f,
			ReflectedLightSource = Environment.ReflectionSource.Disabled,
			SsaoEnabled = true, SsaoRadius = 0.45f, SsaoIntensity = 2.2f,
			// Dust in the light.
			VolumetricFogEnabled = true, VolumetricFogDensity = 0.016f, VolumetricFogAlbedo = new Color("ffe9cc"), VolumetricFogAnisotropy = 0.35f, VolumetricFogLength = 14, VolumetricFogAmbientInject = 0.05f, VolumetricFogDetailSpread = 1.2f,
		}.Finish();
		AddChild(_camera = new Camera3D { Name = "Camera", Near = 0.3f, Far = 40, Fov = Mathf.RadToDeg(2 * Mathf.Atan(_screen.Y / 2 / (Fine * Away))), Current = true, Environment = air, Position = new Vector3(0, _eye, Away) });
		AddChild(_fill = new DirectionalLight3D { Name = "Fill", LightColor = new Color("fff1dc"), LightEnergy = night ? 0.10f : 0.15f, LightSpecular = 0.1f, LightCullMask = RaceField.Layer, LightVolumetricFogEnergy = 0, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly, Basis = Basis.LookingAt(new Vector3(0.10f, -0.22f, -1), Vector3.Up) });
		// The lamp of the room hangs over our heads. In the evening it is all there is, and leaves the corners dark.
		AddChild(new SpotLight3D
		{
			Name = "Lamp", Transform = new Transform3D(Basis.LookingAt(new Vector3(-0.5f, -2.9f, -6.6f), Vector3.Up), new Vector3(0.8f, 4.75f, 7.0f)), LightColor = new Color(night ? "ffd6a6" : "fff2e2"), LightEnergy = night ? 5.0f : 3.1f,
			SpotRange = 18, SpotAttenuation = 0.6f, SpotAngle = night ? 34 : 42, SpotAngleAttenuation = night ? 1.1f : 0.6f, ShadowEnabled = true, ShadowBias = 0.012f, ShadowNormalBias = 0.5f, ShadowBlur = 1.3f, LightSize = 0.05f, LightSpecular = 0.12f, LightVolumetricFogEnergy = 0.3f,
		});
		Sun(sky);
	}

	/// <summary>The sun comes through a window outside the picture and draws its panes on the wall.</summary>
	private void Sun(Sky sky)
	{
		// From the left in the morning, from the right in the afternoon; in the evening there is a moon.
		var side = sky is Sky.Afternoon ? 1 : -1;
		var to = new Vector3(side * 0.66f, sky is Sky.Evening ? 0.42f : 0.31f, 0.69f).Normalized();
		(Color Color, float Energy) light = sky switch { Sky.Afternoon => (new Color("ffc98a"), 2.0f), Sky.Evening => (new Color("7f9ce8"), 0.85f), _ => (new Color("ffdcb0"), 1.7f) };
		AddChild(new DirectionalLight3D
		{
			Name = "Sun", Basis = Basis.LookingAt(-to, Vector3.Up), LightColor = light.Color, LightEnergy = light.Energy, LightAngularDistance = 0.55f, ShadowEnabled = true, ShadowBias = 0.03f, ShadowNormalBias = 0.6f, ShadowBlur = 0.9f,
			DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, DirectionalShadowMaxDistance = 12, LightVolumetricFogEnergy = 22,
		});
		// The light on the wall begins this far from the middle of the picture, and the window is two metres beyond that.
		var from = At(_screen.X * (side < 0 ? 0.13f : 0.87f), 0).X;
		var wall = from + side * 2.0f;
		float Deep(float away) => away * to.Z / Mathf.Abs(to.X);
		var (near, far, high, low) = (Deep(2.0f), Deep(4.3f), At(0, 128).Y + 2.0f * to.Y / Mathf.Abs(to.X), At(0, 128).Y + 2.0f * to.Y / Mathf.Abs(to.X) - 2.1f);
		var bars = new Shapes();
		void Bar(float z0, float z1, float y0, float y1, float thick) => bars.Box(new Vector3(wall, (y0 + y1) / 2, (z0 + z1) / 2), new Vector3(thick, y1 - y0, z1 - z0), Colors.Black);
		Bar(-12, 16, -6, low, 0.12f);
		Bar(-12, 16, high, 16, 0.12f);
		Bar(-12, near, low, high, 0.12f);
		Bar(far, 16, low, high, 0.12f);
		for (var i = 1; i < 4; i++)
			Bar(Mathf.Lerp(near, far, i / 4f) - (i == 2 ? 0.055f : 0.022f), Mathf.Lerp(near, far, i / 4f) + (i == 2 ? 0.055f : 0.022f), low, high, 0.05f);
		for (var i = 1; i < 3; i++)
			Bar(near, far, Mathf.Lerp(low, high, i / 3f) - 0.022f, Mathf.Lerp(low, high, i / 3f) + 0.022f, 0.05f);
		var frame = bars.Stand(Vector3.Zero);
		foreach (var mesh in frame.FindChildren("*", "GeometryInstance3D", true, false).Append(frame).OfType<GeometryInstance3D>())
			mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
		AddChild(frame);
	}

	private void Wall(TackPlan plan)
	{
		// Everybody paints a tack room green. A little of the house's own colour got into the pot.
		var boards = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Barn/tack_wall.gdshader") };
		boards.SetShaderParameter("paint", new Color("83907b").Lerp(_paints["Door"], 0.10f));
		AddChild(new MeshInstance3D { Name = "Wall", Mesh = new QuadMesh { Size = new Vector2(18, 7) }, Position = new Vector3(0, 2, 0), MaterialOverride = boards });
		_hooks = _board.Foot + 46;
		foreach (var x in new[] { -4.4f, 0, 4.4f })
		{
			// Its own drawers would only be streaked by the shadow of its edge.
			foreach (var mesh in Put("tack_bench", new Vector3(x, Top, Bench)).FindChildren("*", "GeometryInstance3D", true, false))
				((GeometryInstance3D)mesh).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
			Put("tack_rail", new Vector3(x, At(0, 80).Y, 0));
			Put("tack_rail", new Vector3(x, At(0, _hooks).Y, 0));
		}
		Signs(plan.Piles);
	}

	/// <summary>A sign over every family, in its colour, with how many cards there are of it.</summary>
	private void Signs(List<Pile> piles)
	{
		var size = new Vector2(0.47f, 0.126f);
		const float fine = 620;
		var families = piles.GroupBy(p => p.Family).ToList();
		if (families.Count == 0)
			return;
		var all = new Vector2(size.X, families.Count * size.Y);
		var names = Letterer.Picture(this, all * fine, Colors.Black, d =>
		{
			foreach (var (i, family) in families.Index())
			{
				var plate = new Rect2(new Vector2(0, i * size.Y) * fine, size * fine);
				var ground = Words.FamilyColor(family.Key);
				d.DrawRect(plate, ground);
				d.DrawRect(plate.Grow(-0.0105f * fine), new Color(Skin.BrassLight, 0.75f), false, 0.0028f * fine);
				var middle = plate.GetCenter().Y;
				d.DrawTextureRect(Icons.Get(Words.FamilyIcon(family.Key)), new Rect2(plate.Position.X + 0.032f * fine, middle - 0.034f * fine, 0.068f * fine, 0.068f * fine), false, Skin.BrassLight);
				d.Sign(family.Key.ToString(), Skin.TitleHeavy, 0.074f * fine, new Vector2(plate.Position.X + 0.116f * fine, middle), Skin.Paper, ground.Darkened(0.55f), ground, 0, 0.245f * fine);
				d.Word(family.Sum(p => p.Count).ToString(), Skin.DataBold, 0.078f * fine, new Vector2(plate.End.X - 0.034f * fine, middle), Skin.BrassLight, 1);
			}
		});
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/board_sign.gdshader") };
		material.SetShaderParameter("names", names);
		material.SetShaderParameter("size", size);
		var mesh = Kit.Mesh("tack_sign");
		foreach (var (i, _) in families.Index())
		{
			var sign = new MeshInstance3D { Mesh = mesh, Layers = 1 | RaceField.Layer };
			for (var s = 0; s < mesh.GetSurfaceCount(); s++)
				if (mesh.SurfaceGetMaterial(s).ResourceName == "Plate")
					sign.SetSurfaceOverrideMaterial(s, material);
			sign.SetInstanceShaderParameter("region", new Vector4(0, (float)i / families.Count, 1, 1f / families.Count));
			var (left, right) = _board.Groups[i];
			sign.Position = At((left + right) / 2, 80, 0.026f) + new Vector3(0, size.Y / 2, 0);
			AddChild(sign);
		}
	}

	// ---- The deck on the wall ----

	private static ArrayMesh _paper;

	/// <summary>One card, a metre high like all that is drawn at its full size: its round corners are cut, and it has enough points to bend.</summary>
	private static ArrayMesh Paper()
	{
		if (_paper != null)
			return _paper;
		var (wide, high, round) = (CardView.Face.X / Fine, CardView.Face.Y / Fine, 9 / Fine);
		var downs = new List<float> { 0, round * 0.08f, round * 0.29f, round * 0.62f, round };
		for (var i = 1; i < 10; i++)
			downs.Add(Mathf.Lerp(round, high - round, i / 10f));
		downs.AddRange(Enumerable.Range(0, 5).Select(i => high - downs[4 - i]));
		const int across = 8;
		var tool = new SurfaceTool();
		tool.Begin(Mesh.PrimitiveType.Triangles);
		foreach (var down in downs)
		{
			var edge = Math.Min(down, high - down);
			var half = wide / 2 - (edge < round ? round - Mathf.Sqrt(Math.Max(0, round * round - (round - edge) * (round - edge))) : 0);
			for (var i = 0; i <= across; i++)
			{
				var x = half * (2f * i / across - 1);
				tool.SetNormal(Vector3.Back);
				tool.SetUV(new Vector2(x / wide + 0.5f, down / high));
				// It turns round its pin.
				tool.AddVertex(new Vector3(x, Pinned / Fine - down, 0));
			}
		}
		for (var row = 0; row < downs.Count - 1; row++)
			for (var i = 0; i < across; i++)
			{
				var a = row * (across + 1) + i;
				foreach (var corner in new[] { a, a + 1, a + across + 2, a, a + across + 2, a + across + 1 })
					tool.AddIndex(corner);
			}
		return _paper = tool.Commit();
	}

	/// <summary>How far under its upper edge a card is pinned.</summary>
	private const float Pinned = 8;

	private void Pin(List<Pile> piles)
	{
		if (piles.Count == 0)
			return;
		var fine = Mathf.Clamp(_board.Scale * _sharp * 1.6f, 1, 2.4f);
		const float margin = 2;
		var cell = (CardView.Face * fine).Ceil() + new Vector2(margin, margin) * 2;
		var columns = Math.Clamp(Mathf.CeilToInt(Mathf.Sqrt(piles.Count * cell.Y / cell.X)), 1, piles.Count);
		var all = cell * new Vector2(columns, (piles.Count + columns - 1) / columns);
		var port = Still.Of(all, Skin.PaperEdge.Darkened(0.3f));
		AddChild(port);
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Barn/pinned_card.gdshader") };
		material.SetShaderParameter("cards", port.GetTexture());
		var pins = new List<Transform3D>();
		var rng = Rng.Stream(0, "pinned");
		for (var i = 0; i < piles.Count; i++)
		{
			var (pile, (spot, covered)) = (piles[i], _board.Piles[i]);
			var view = CardView.Of(pile.Card, fine);
			(view.Flat, view.Position, view.Size) = (true, cell * new Vector2(i % columns, i / columns) + new Vector2(margin, margin), CardView.Face * fine);
			if (covered)
				view.Showing = _board.Shows;
			port.AddChild(view);
			var inner = new Rect2(view.Position, view.Size).Grow(-0.8f);
			var region = new Vector4(inner.Position.X / all.X, inner.Position.Y / all.Y, inner.Size.X / all.X, inner.Size.Y / all.Y);

			var starts = pile.Fresh && !Settings.CalmMotion ? 0.7 + 0.45 * piles.Take(i).Count(p => p.Fresh) : -1;
			var column = piles.Take(i).Count(p => p.Family == pile.Family);
			var deep = 0.007f + 0.016f * (_board.Shows < CardView.Face.X ? column : 0);
			// Those that lie over each other bend alike, or one would cut through the other.
			var bend = _board.Shows < CardView.Face.X ? new Vector2(0.022f, 0.022f) : new Vector2((float)rng.Range(0.010, 0.050), (float)rng.Range(0.010, 0.050));
			for (var k = pile.Count - 1; k >= 0; k--)
			{
				var sheet = new MeshInstance3D { Mesh = Paper(), MaterialOverride = material, Layers = 1 | RaceField.Layer };
				sheet.SetInstanceShaderParameter("region", region);
				sheet.SetInstanceShaderParameter("curl", bend);
				var at = At(spot.GetCenter().X + 5.5f * k * _board.Scale, spot.Position.Y + (Pinned - 4.5f * k) * _board.Scale, deep + 0.0055f * (pile.Count - 1 - k));
				var hangs = new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad((float)rng.Range(-1.1, 1.1) + k * 0.8f)).Scaled(Vector3.One * _board.Scale), at);
				sheet.Transform = hangs;
				AddChild(sheet);
				if (k > 0)
					continue;
				var pin = new Transform3D(Basis.FromScale(Vector3.One * 1.35f), at + new Vector3(0, 0, 0.002f));
				if (starts < 0)
					pins.Add(pin);
				else
					Arrives(sheet, hangs, pin, starts);
				if (pile.Count > 1)
					Tag(pile.Count, at, starts);
			}
		}
		this.Strew(Kit.Mesh("tack_pin"), pins, square: 1000, layers: 1 | RaceField.Layer);
	}

	/// <summary>A new card is brought to the wall and pinned up.</summary>
	private void Arrives(Node3D sheet, Transform3D hangs, Transform3D pin, double starts)
	{
		var tack = Kit.Piece("tack_pin").Lit();
		tack.Transform = pin;
		AddChild(tack);
		var knocked = false;
		_acts.Add(time =>
		{
			var t = (float)Math.Clamp((time - starts) / 0.55, 0, 1);
			var left = (1 - t) * (1 - t) * (1 - t);
			sheet.Visible = t > 0;
			sheet.Transform = new Transform3D(new Basis(Vector3.Back, 0.25f * left) * hangs.Basis, hangs.Origin + new Vector3(0.25f, -0.55f, 1.9f) * left);
			tack.Visible = t >= 1;
			if (t < 1 || knocked)
				return;
			knocked = true;
			Sound.Play("nail", 0.7f);
		});
	}

	/// <summary>How many there are of a card, on a tag that hangs from its pin.</summary>
	private void Tag(int count, Vector3 at, double starts)
	{
		var tag = new Shapes().Drum(new Vector3(0, -0.066f, 0), new Vector3(0, -0.066f, 0.003f), 0.058f, 0.058f, new Color("8a5a34"), 28).Drum(new Vector3(0, -0.066f, 0.003f), new Vector3(0, -0.066f, 0.0034f), 0.052f, 0.052f, new Color("e2b878"), 28).Beam(new Vector3(0, -0.018f, 0.002f), new Vector3(0, 0, 0.004f), 0.004f, new Color("8a6a44")).Stand(Vector3.Zero);
		tag.AddChild(Kit.Sign($"×{count}", Skin.TitleHeavy, 0.086f, new Color("3d1118"), new Vector3(0, -0.064f, 0.0046f)));
		Put(tag, at + new Vector3(0, 0, 0.006f)).Rotation = new Vector3(-0.05f, 0, 0.06f);
		if (starts >= 0)
			_acts.Add(time => tag.Visible = time >= starts + 0.6);
	}

	// ---- What hangs under it ----

	private void Hang(TackPlan plan)
	{
		var spots = new List<float>();
		for (var x = 46f; x < _screen.X - 24; x += 97)
			if (_stands.All(p => Mathf.Abs(p - x) > 82))
				spots.Add(x);
		// Your silks hang where most of them can be seen.
		var silks = Enumerable.Range(0, Places - 1).Select(i => (Place(i) + Place(i + 1)) / 2).Concat(Enumerable.Range(0, Places).Select(Place))
			.OrderByDescending(x => Math.Min(_stands.Min(p => Mathf.Abs(p - x)), 190) - 0.05f * Mathf.Abs(x - _screen.X * 0.52f)).First();
		spots.RemoveAll(x => Mathf.Abs(x - silks) < 125);
		// The cap hangs from the rail, the jacket on a hanger under it.
		Jacket(plan.Silks, At(silks, _hooks) + new Vector3(0, -0.175f, 0));
		var hooks = new List<Transform3D> { new(Basis.Identity, At(silks, _hooks) + new Vector3(0, -0.175f, 0)) };
		foreach (var (i, x) in spots.Index())
		{
			var at = At(x, _hooks, 0.024f);
			if (i < plan.Horses.Count)
			{
				Put("tack_bridle", at);
				var plate = new Shapes().Box(new Vector3(0, 0, 0.002f), new Vector3(0.325f, 0.050f, 0.004f), new Color("c79a4b")).Stand(Vector3.Zero);
				plate.AddChild(Kit.Sign(plan.Horses[i].ToUpperInvariant(), Skin.DataBold, 0.036f * Math.Min(1, 18f / plan.Horses[i].Length), new Color("2a1c10"), new Vector3(0, 0, 0.0052f)));
				Put(plate, At(x, _hooks - 27));
			}
			else
			{
				hooks.Add(new Transform3D(Basis.Identity, at));
				if ((i - plan.Horses.Count) % 3 != 2)
					Put("tack_halter", at + new Vector3(0, 0.012f, 0.010f));
			}
		}
		this.Strew(Kit.Mesh("tack_hook"), hooks, square: 1000, layers: 1 | RaceField.Layer);
	}

	private void Jacket(Silks silks, Vector3 at)
	{
		var jacket = Put("tack_silks", at + new Vector3(0, 0, 0.030f));
		foreach (var (part, node, pattern, main, second) in new[] { (0, "Body", (int)silks.Pattern, silks.Main, silks.Second), (1, "Sleeves", (int)silks.Sleeves, silks.SleeveMain, silks.SleeveSecond), (2, "Cap", (int)silks.Cap, silks.CapMain, silks.CapSecond) })
		{
			var cloth = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Barn/tack_silks.gdshader") };
			cloth.SetShaderParameter("part", part);
			cloth.SetShaderParameter("pattern", pattern);
			cloth.SetShaderParameter("main", Color.FromHtml(main));
			cloth.SetShaderParameter("second", Color.FromHtml(second));
			((MeshInstance3D)jacket.FindChild(node)).MaterialOverride = cloth;
		}
	}

	// ---- The crew ----

	/// <summary>Where people stand, in points of the screen.</summary>
	private readonly List<float> _stands = [];

	private void People(TackPlan plan)
	{
		var rng = Rng.Stream(plan.People, "tack room");
		Heads = Math.Max(_board.Foot + 12, On(new Vector3(0, 1.80f, Crew)).Y);
		Stand(Cast.Groom(plan.People, plan.Silks), "groom", 122, rng);
		Slate(plan.Slate, 248);
		foreach (var (i, (name, job)) in plan.Crew.Index())
			Stand(Faces.Of(name.Split(' ')[0]), job, Place(i + 1) - 42, rng);
		if (plan.Crew.Count < Places - 1)
			Stand(Cast.For(Job.Outrider, Rng.Stream(plan.People, "tack room rider"), plan.Silks.Main), "rider", Place(Places - 1) - 36, rng);
		// What lies about where nobody stands.
		for (var i = plan.Crew.Count + 1; i < Places - 1; i++)
			switch (i)
			{
				case 1:
					OnBench("tack_saddle", Place(i) - 20, turn: 0.24f, scale: 1.12f);
					break;
				case 2:
					OnBench("tack_box", Place(i) - 58, turn: -0.18f, scale: 1.1f);
					OnBench("tack_jar", Place(i) + 34, 1.36f, scale: 1.1f);
					break;
				default:
					OnBench(Stuff.Radio(new Color("8c3a34")), Place(i) - 74, 1.34f, 0.20f, 1.05f);
					OnBench(Stuff.Cat(), Place(i) + 66, 1.50f, -0.3f, 0.95f);
					break;
			}
	}

	/// <summary>Somebody at the bench, with what belongs to their work.</summary>
	/// <param name="x">Where they are seen, in points of the screen.</param>
	private void Stand(Outfit outfit, string job, float x, Rng rng)
	{
		_stands.Add(x);
		var person = Person.Create(outfit);
		var clock = rng.Range(0, 30);
		var beside = x + 104;
		// Behind a bench that reaches to their chest they lean on it: what they would hold is out of sight.
		var low = Heads - On(new Vector3(0, 1.80f, Crew)).Y > 40;
		var clip = low && job is "assistant" or "rider" or "gate_man" ? "lean" : job switch { "rider" or "assistant" or "gate_man" => "cup", "jockey_agent" => "phone", "farrier" or "vet_tech" or "head_groom" => "folded", "groom" or "colt_breaker" or "turf_rider" => "lean", "nutritionist" or "agent" => "talk", _ => "hips" };
		person.Show(clip, 0);
		// They sit or stand so that their heads end under the cards, tall ones a little higher than others.
		var top = person.Limb("Head").Origin.Y + 0.215f * outfit.Height;
		var place = new Vector3((x - _screen.X / 2) / Points(Crew), At(0, Heads, Crew).Y - top + (outfit.Height - 1.03f) * 0.5f, Crew);
		// Everybody turns a little toward the middle of the room.
		person.Transform = new Transform3D(new Basis(Vector3.Up, -place.X * 0.09f), place);
		AddChild(person.Lit());
		var aside = (float)rng.Range(0, 6);
		_acts.Add(time =>
		{
			person.Show(clip, clock + time);
			var t = (float)time * 0.31f + aside;
			person.TurnHead(0.30f * Mathf.Sin(t) * Mathf.Sin(t * 0.37f + 1), 0.05f * Mathf.Sin(t * 1.3f));
		});
		void Holds(Node3D thing, Func<Person, Transform3D> how, string limb = "Hand.R") => _acts.Add(Grip.On(person, thing, clip, how, limb));
		void Mug(Color color)
		{
			if (low)
				OnBench(Stuff.Mug(color), beside - 26, 1.58f, 0.5f);
			else
				Holds(Stuff.Mug(color), Grip.Mug);
		}
		switch (job)
		{
			case "groom":
				break;
			case "rider":
				Mug(new Color("e9e0cc"));
				OnBench(Stuff.Helmet(_paints["Door"], _paints["Trim"]), beside + 12, 1.40f, -0.5f);
				break;
			case "assistant":
				Mug(new Color("b5453f"));
				OnBench("tack_jar", beside + 34, 1.40f);
				OnBench(Leaning(Stuff.Clipboard()), beside - 14, 1.38f, -0.25f);
				break;
			case "head_groom":
				OnBench("tack_rugs", beside + 22, 1.36f, -0.16f, 0.92f);
				OnBench("tack_soap", beside - 6, 1.62f, 0.2f);
				break;
			case "exercise_rider":
				OnBench(Stuff.Helmet(new Color("33415c"), Skin.BrassLight), beside, 1.42f, -0.4f);
				OnBench("tack_soap", beside + 44, 1.60f, -0.3f, 0.9f);
				break;
			case "gate_man":
				Mug(new Color("37506b"));
				OnBench(Stuff.Rope(new Color("b9a27a")), beside + 6, 1.44f, 0.3f, 1.1f);
				break;
			case "clocker":
				// Large enough to be known from here.
				OnBench(Stuff.Papers(), beside + 34, 1.36f, -0.25f);
				OnBench(Stuff.Stopwatch(), beside - 34, 1.54f, 0.15f, 2.2f).Translate(new Vector3(0, 0.032f, 0));
				break;
			case "vet_tech":
				OnBench(Stuff.Scanner(), beside + 24, 1.38f, -0.22f, 0.74f);
				OnBench(Stuff.Bottles(), beside - 38, 1.60f, 0.1f, 0.9f);
				break;
			case "farrier":
				OnBench(Stuff.Smithy(), beside + 14, 1.44f, -0.30f, 1.1f);
				break;
			case "nutritionist":
				OnBench(Stuff.Oats(), beside + 12, 1.40f, -0.15f, 1.05f);
				break;
			case "agent":
				OnBench(Leaning(Stuff.Book()), beside + 40, 1.36f, -0.35f);
				OnBench(Stuff.Papers(), beside - 6, 1.50f, 0.25f, 0.9f);
				break;
			case "jockey_agent":
				Holds(Stuff.Phone(), Grip.Ear, "Head");
				OnBench(Stuff.Mug(new Color("e9e0cc")), beside - 16, 1.52f, 0.4f);
				OnBench(Stuff.Papers(), beside + 34, 1.38f, 0.25f, 0.9f);
				break;
			case "turf_rider":
				OnBench(Stuff.Helmet(new Color("5a7a45"), Skin.Paper), beside, 1.42f, -0.4f);
				OnBench(Stuff.Rope(new Color("6d8a55")), beside + 52, 1.56f, 0.2f, 0.7f);
				break;
			case "colt_breaker":
				OnBench(Stuff.Rope(new Color("a4703c")), beside + 10, 1.46f, 0.1f, 1.15f);
				break;
		}
	}

	/// <summary>Something to read, set up so that it can be read from here.</summary>
	private static Node3D Leaning(Node3D paper)
	{
		var stand = new Node3D();
		stand.AddChild(paper);
		paper.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.Pi) * new Basis(Vector3.Right, Mathf.DegToRad(-68)), new Vector3(0, 0.152f, 0));
		return stand;
	}

	/// <summary>The slate leans on the bench beside your groom.</summary>
	private void Slate(List<string> lines, float x)
	{
		var slate = Kit.Piece("tack_slate");
		var face = new Rect2(-0.200f, 0.030f, 0.400f, 0.300f);
		const float fine = 700;
		var chalk = Letterer.Picture(this, face.Size * fine, Colors.Black, d =>
		{
			var white = new Color("f4f1e6");
			d.Word(lines[0], Skin.Hand, 0.074f * fine, new Vector2(face.Size.X / 2, 0.044f) * fine, white, 0.5f, 0.37f * fine);
			d.DrawPolyline([new Vector2(0.050f, 0.084f) * fine, new Vector2(0.200f, 0.080f) * fine, new Vector2(0.350f, 0.085f) * fine], white with { A = 0.7f }, 0.004f * fine, true);
			for (var i = 1; i < lines.Count; i++)
			{
				var cut = lines[i].IndexOf(' ');
				var y = 0.122f + (i - 1) * 0.055f;
				d.Word(lines[i][..cut], Skin.Hand, 0.066f * fine, new Vector2(0.108f, y) * fine, new Color("ffdf86"), 1);
				d.Word(lines[i][(cut + 1)..], Skin.Hand, 0.058f * fine, new Vector2(0.128f, y) * fine, white, 0, 0.25f * fine);
			}
		});
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/board_face.gdshader") };
		material.SetShaderParameter("paint", chalk);
		material.SetShaderParameter("chalk", chalk);
		material.SetShaderParameter("chalk_before", chalk);
		material.SetShaderParameter("shows", new Vector4(face.Position.X, face.Position.Y, face.Size.X, face.Size.Y));
		material.SetShaderParameter("is_slate", 1);
		material.SetShaderParameter("written", -10);
		((MeshInstance3D)slate.FindChild("Slate")).MaterialOverride = material;
		OnBench(slate, x, 1.36f, scale: 1.12f).Basis = new Basis(Vector3.Up, 0.10f) * new Basis(Vector3.Right, -0.16f) * Basis.FromScale(Vector3.One * 1.12f);
	}
}
