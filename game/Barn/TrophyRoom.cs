using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core;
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

/// <summary>What a season leaves behind.</summary>
/// <param name="Wins">In the order they came.</param>
/// <param name="Titles">The meets of which you were leading trainer.</param>
/// <param name="Best">Whose portrait hangs over the mantel, or null.</param>
/// <param name="Shut">The barn had to close before the season did.</param>
public sealed record DenPlan(Silks Silks, List<WinPicture> Wins, List<string> Titles, Horse Best, bool Shut);

/// <summary>Something in the room that can be looked at closely.</summary>
/// <param name="Middle">Where it is, and how large it is seen from the front, in metres.</param>
public sealed record Keepsake(string Name, string About, string More, Vector3 Middle, Vector2 Size)
{
	/// <summary>The win it is the picture of, or null.</summary>
	public WinPicture Win { get; init; }

	/// <summary>The painting over the mantel.</summary>
	public bool Portrait { get; init; }
}

/// <summary>
/// The room where a season ends, on a winter evening: every win framed on the wall, a cup on the mantel for every stakes race,
/// the horse of the season painted over it, and a fire. Like the tack room it is seen straight from the front and built for
/// one size of the screen. The yearbook lies over its left end.
/// </summary>
public sealed partial class TrophyRoom : Node3D
{
	// As `tools/blender/env/build_den.py` builds it, in metres: the ceiling, the panels, the chimney and its mantel.
	private const float Top = 3.00f, Dado = 0.86f, Breast = 0.85f, Deep = 0.30f, Shelf = 1.21f, Case = 0.80f;

	/// <summary>Metres from the wall to the camera.</summary>
	private const float Away = 6.2f;

	/// <summary>Metres between the yearbook and the first picture.</summary>
	private const float Edge = 0.06f;

	/// <summary>How many pictures there is room for.</summary>
	private const int Most = 30;

	private readonly List<Action<double>> _acts = [];
	private readonly List<Print> _waiting = [];
	private readonly Dictionary<Keepsake, (Node3D Piece, Transform3D Rests, float Near)> _things = [];
	private DenPlan _plan;
	private Vector2 _screen;
	private Camera3D _camera;
	private ShaderMaterial _wood, _lying, _beams;
	private Dictionary<string, Color> _paints;
	private float _fine, _eye, _from, _to, _wall, _hearth;
	private Keepsake _near;
	private double _time;

	/// <summary>A picture that is brought as soon as somebody has taken it.</summary>
	private sealed class Print(Func<Texture2D> ask, MeshInstance3D face, ShaderMaterial paint)
	{
		public readonly Func<Texture2D> Ask = ask;
		public readonly MeshInstance3D Face = face;
		public readonly ShaderMaterial Paint = paint;
		public double? Since;
	}

	/// <param name="screen">In points of the interface.</param>
	/// <param name="left">How much of it the yearbook covers.</param>
	public static TrophyRoom Create(DenPlan plan, Vector2 screen, float left)
	{
		var room = new TrophyRoom { Name = "TrophyRoom", _plan = plan, _screen = screen };
		var (door, trim) = Yard.House(plan.Silks);
		room._paints = new Dictionary<string, Color> { ["Door"] = door, ["Trim"] = trim };
		// The whole height of the room is seen, with some of the ceiling and more of the floor.
		room._fine = Math.Min(screen.Y / 3.83f, (screen.X - left) / 4.6f);
		room._eye = screen.Y / 2 / room._fine - 0.70f * (screen.Y / room._fine - Top);
		(room._from, room._to) = ((left - screen.X / 2) / room._fine, screen.X / 2 / room._fine);
		// Pictures, then the chimney, then a window. A wider screen shows more of the wall and the whole window.
		room._wall = Mathf.Clamp(1.72f + (room._to - room._from - 4.7f) * 0.5f, 1.5f, 2.9f);
		room._hearth = room._from + Edge + room._wall + Breast + 0.06f;
		room.Light();
		room.Walls();
		room.Fire();
		room.Window(room._hearth + Breast + 0.24f + 0.685f);
		room.Pictures();
		room.Mantel();
		room.Furnish();
		room.ShowAt(0);
		return room;
	}

	public override void _Process(double delta) => ShowAt(_time + delta);

	public void ShowAt(double time)
	{
		var past = time - _time;
		_time = time;
		foreach (var act in _acts)
			act(time);
		_waiting.RemoveAll(print => Brought(print, time));
		foreach (var (thing, (piece, rests, near)) in _things)
			if ((thing == _near ? 1f : 0f) is var wanted && near != wanted)
			{
				var now = Mathf.MoveToward(near, wanted, (float)past / 0.12f);
				_things[thing] = (piece, rests, now);
				piece.Transform = new Transform3D(rests.Basis * Basis.FromScale(Vector3.One * (1 + 0.05f * now)), rests.Origin + new Vector3(0, 0, 0.03f * now));
				foreach (var face in piece.FindChildren("Face", "", true, false))
					((MeshInstance3D)face).SetInstanceShaderParameter("looked_at", now);
			}
		// Hardly to be noticed: things nearer than the wall move a little against it.
		var t = (float)time;
		var sway = Settings.CalmMotion ? 0 : 0.020f;
		_camera.Position = new Vector3(sway * Mathf.Sin(t * 0.23f), _eye + sway * 0.4f * Mathf.Sin(t * 0.37f + 1), Away);
	}

	/// <summary>Whether a picture hangs there for good. Those that were ready before anybody came in do so at once.</summary>
	private static bool Brought(Print print, double time)
	{
		if (print.Since == null)
		{
			if (print.Ask() is not { } picture)
				return false;
			print.Paint.SetShaderParameter("photo", picture);
			print.Since = time <= 0 ? -1 : time;
		}
		var shown = (float)Math.Clamp((time - print.Since.Value) / 0.6, 0, 1);
		print.Face.SetInstanceShaderParameter("shown", Mathf.SmoothStep(0, 1, shown));
		return shown >= 1;
	}

	// ---- To be looked at ----

	/// <summary>What is seen at a point of the screen, or null.</summary>
	public Keepsake Under(Vector2 point) => _things.Keys.Where(thing => On(thing).HasPoint(point)).MaxBy(thing => thing.Middle.Z);

	/// <summary>The picture of a win on the wall, or null when there was no room for it.</summary>
	public Keepsake Of(WinPicture win) => _things.Keys.FirstOrDefault(thing => thing.Win == win);

	/// <summary>Where on the screen it is seen.</summary>
	public Rect2 On(Keepsake thing)
	{
		var half = new Vector3(thing.Size.X, -thing.Size.Y, 0) / 2;
		var corner = _camera.UnprojectPosition(thing.Middle - half);
		return new Rect2(corner, _camera.UnprojectPosition(thing.Middle + half) - corner);
	}

	/// <summary>Holds a picture a little nearer, or none.</summary>
	public void Near(Keepsake thing) => _near = thing;

	// ---- Where things are ----

	private float Points(float z) => _fine * Away / (Away - z);

	/// <summary>How far to the side something is that is seen at a point of the screen, so many metres before the wall.</summary>
	private float Across(float x, float z) => (x - _screen.X / 2) / Points(z);

	private Node3D Put(string piece, Vector3 at, float turn = 0, float scale = 1) => Put(Kit.Piece(piece).In(_paints), at, turn, scale);

	private Node3D Put(Node3D thing, Vector3 at, float turn = 0, float scale = 1)
	{
		Polish(thing);
		thing.Transform = new Transform3D(new Basis(Vector3.Up, turn).Scaled(Vector3.One * scale), at);
		AddChild(thing.Lit());
		return thing;
	}

	/// <summary>Everything of walnut gets its grain.</summary>
	private void Polish(Node node)
	{
		if (node is MeshInstance3D { Mesh: { } mesh } instance)
			for (var i = 0; i < mesh.GetSurfaceCount(); i++)
				if (mesh.SurfaceGetMaterial(i)?.ResourceName is "Walnut" or "WalnutX")
					instance.SetSurfaceOverrideMaterial(i, mesh.SurfaceGetMaterial(i).ResourceName == "Walnut" ? _wood : _lying);
		foreach (var child in node.GetChildren())
			Polish(child);
	}

	private static ShaderMaterial Paint(string shader, params (string Name, Variant Value)[] values)
	{
		var paint = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/Barn/{shader}.gdshader") };
		foreach (var (name, value) in values)
			paint.SetShaderParameter(name, value);
		return paint;
	}

	// ---- The light ----

	private void Light()
	{
		(_wood, _lying, _beams) = (Paint("den_wood"), Paint("den_wood", ("lying", 1f)), Paint("den_wood", ("lying", 2f)));
		var burns = _plan.Shut ? 0.35f : 1;
		var air = new Environment
		{
			BackgroundMode = Environment.BGMode.Color, BackgroundColor = new Color("0b0806"),
			AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = new Color("8d8794"), AmbientLightEnergy = 0.26f,
			// Only what is polished sees this sky: a dark room with lamps in it.
			Sky = new Godot.Sky { SkyMaterial = Paint("den_shine", ("fire", burns)), RadianceSize = Godot.Sky.RadianceSizeEnum.Size128 }, ReflectedLightSource = Environment.ReflectionSource.Sky,
			SsaoEnabled = true, SsaoRadius = 0.4f, SsaoIntensity = 2.0f,
		}.Finish();
		AddChild(_camera = new Camera3D { Name = "Camera", Near = 0.3f, Far = 40, Fov = Mathf.RadToDeg(2 * Mathf.Atan(_screen.Y / 2 / (_fine * Away))), Current = true, Environment = air, Position = new Vector3(0, _eye, Away) });
		AddChild(new DirectionalLight3D { Name = "Fill", LightColor = new Color("ffe9cf"), LightEnergy = 0.24f, LightSpecular = 0.05f, LightCullMask = RaceField.Layer, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly, Basis = Basis.LookingAt(new Vector3(0.12f, -0.20f, -1), Vector3.Up) });
		// The lamp of the room, over our heads.
		var middle = (_from + _to) / 2;
		var above = new Vector3(middle - 0.6f, 4.4f, 5.4f);
		AddChild(new SpotLight3D
		{
			Name = "Lamp", Transform = new Transform3D(Basis.LookingAt(new Vector3(middle, 1.5f, 0) - above, Vector3.Up), above), LightColor = new Color("ffdfb4"), LightEnergy = _plan.Shut ? 1.5f : 2.3f,
			SpotRange = 14, SpotAttenuation = 0.5f, SpotAngle = 36, SpotAngleAttenuation = 0.8f, ShadowEnabled = true, ShadowBias = 0.012f, ShadowNormalBias = 0.5f, ShadowBlur = 1.6f, LightSize = 0.06f, LightSpecular = 0.25f,
		});
	}

	/// <summary>A small lamp of brass over a picture.</summary>
	private void Lamplet(Vector3 at, float energy, float angle, float reach)
	{
		var lamp = Put("den_lamplet", at);
		((MeshInstance3D)lamp.FindChild("Glow")).MaterialOverride = Shining(new Color("ffca86"), 3.2f);
		AddChild(new SpotLight3D { Position = at + new Vector3(0, 0.03f, 0.17f), Basis = Basis.LookingAt(new Vector3(0, -1, -0.16f), Vector3.Back), LightColor = new Color("ffd9a4"), LightEnergy = energy, SpotRange = reach, SpotAttenuation = 0.9f, SpotAngle = angle, SpotAngleAttenuation = 0.7f, LightSpecular = 0.3f });
	}

	private static StandardMaterial3D Shining(Color color, float energy) => new() { AlbedoColor = Colors.Black, EmissionEnabled = true, Emission = color, EmissionEnergyMultiplier = energy };

	// ---- The room ----

	private void Walls()
	{
		var cloth = Paint("den_cloth", ("woven", Ornament.Get("damask")));
		var window = _hearth + Breast + 0.24f + 0.685f;
		// The cloth leaves the window and the chimney free.
		foreach (var (x0, x1, y0, y1) in new[] { (-8f, _hearth - 0.7f, 0f, Top), (_hearth + 0.7f, window - 0.58f, 0f, Top), (window + 0.58f, 8f, 0f, Top), (window - 0.58f, window + 0.58f, 2.56f, Top) })
			AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(x1 - x0, y1 - y0) }, Position = new Vector3((x0 + x1) / 2, (y0 + y1) / 2, 0), MaterialOverride = cloth, Layers = 1 | RaceField.Layer });
		for (var i = 0; i < 9; i++)
			foreach (var side in new[] { -1, 1 })
				if (_hearth + side * (Breast + 0.45f + i * 0.9f) is var x && x > _from - 1 && x < _to + 1)
					Put("den_wall", new Vector3(x, 0, 0));
		Put("den_breast", new Vector3(_hearth, 0, 0));

		// Overhead plaster between beams, underfoot oak.
		AddChild(new Shapes().Face(new Color("cdbf9f"), new Vector3(-8, Top, 0), new Vector3(-8, Top, 9), new Vector3(8, Top, 9), new Vector3(8, Top, 0)).Stand(Vector3.Zero));
		var beams = new Shapes();
		for (var i = -4; i <= 4; i++)
			beams.Box(new Vector3(_hearth + i * 1.45f + 0.72f, Top - 0.055f, 4.6f), new Vector3(0.15f, 0.11f, 9), Colors.White);
		var over = beams.Stand(Vector3.Zero, _beams);
		// The lamp of the room hangs lower than they do.
		over.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
		AddChild(over);
		AddChild(new MeshInstance3D { Name = "Floor", Mesh = new PlaneMesh { Size = new Vector2(16, 9) }, Position = new Vector3(0, 0, 4.5f), MaterialOverride = Paint("den_floor") });
	}

	private void Fire()
	{
		var at = new Vector3(_hearth, 0, Deep);
		Put("den_hearth", at);
		Put("den_fender", at);
		Put("den_irons", new Vector3(_hearth + 1.01f, 0, 0.50f), 0.2f);
		if (!_plan.Shut)
			Put("den_basket", new Vector3(_hearth - 1.16f, 0, 0.72f), 0.16f, 0.92f);
		var grate = Put("den_grate", at);
		var burns = _plan.Shut ? 0.42f : 1;
		var (logs, ash) = (Paint("den_ember", ("strength", burns)), Paint("den_ember", ("coals", 1f), ("strength", burns)));
		var wood = (MeshInstance3D)grate.FindChild("Logs");
		for (var i = 0; i < wood.Mesh.GetSurfaceCount(); i++)
			if (wood.Mesh.SurfaceGetMaterial(i).ResourceName == "Bark")
				wood.SetSurfaceOverrideMaterial(i, logs);
		((MeshInstance3D)grate.FindChild("Ash")).MaterialOverride = ash;

		// Flames between the logs, on sheets one behind the other.
		var flames = Paint("den_fire");
		if (!_plan.Shut)
			foreach (var (own, x, y, z, wide, high, lean) in new[] { (0.0f, 0.00f, 0.15f, -0.30f, 0.62f, 0.62f, 0.0f), (0.37f, -0.06f, 0.17f, -0.20f, 0.52f, 0.52f, 0.25f), (0.71f, 0.07f, 0.14f, -0.095f, 0.50f, 0.40f, -0.2f), (0.17f, -0.02f, 0.11f, -0.012f, 0.40f, 0.24f, 0.1f) })
			{
				var sheet = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(wide, high) }, Position = at + new Vector3(x, y + high / 2, z), MaterialOverride = flames, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
				sheet.SetInstanceShaderParameter("own", new Vector3(own, 1, lean));
				AddChild(sheet);
			}
		var sparks = Paint("den_spark");
		if (!_plan.Shut && !Settings.CalmMotion)
		{
			var rng = Rng.Stream(0, "sparks");
			var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = new Vector2(0.007f, 0.007f) }, InstanceCount = 26 };
			for (var i = 0; i < many.InstanceCount; i++)
			{
				many.SetInstanceTransform(i, Transform3D.Identity);
				many.SetInstanceCustomData(i, new Color((float)rng.Next(), (float)rng.Next(), (float)rng.Next(), (float)rng.Next()));
			}
			AddChild(new MultiMeshInstance3D { Multimesh = many, Position = at + new Vector3(0, 0.14f, -0.12f), MaterialOverride = sparks, CustomAabb = new Aabb(new Vector3(-0.4f, 0, -0.2f), new Vector3(0.8f, 0.8f, 0.4f)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		}

		var inside = new OmniLight3D { Name = "Embers", Position = at + new Vector3(0, 0.34f, -0.15f), LightColor = new Color("ff7a2a"), OmniRange = 0.95f, OmniAttenuation = 1.4f, LightSpecular = 0.2f };
		var glow = new OmniLight3D { Name = "Glow", LightColor = new Color("ff8a3c"), OmniRange = 4.6f, OmniAttenuation = 1.25f, ShadowEnabled = true, ShadowBias = 0.04f, ShadowNormalBias = 1.2f, ShadowBlur = 2.2f, LightSize = 0.08f, LightSpecular = 0.7f };
		AddChild(inside);
		AddChild(glow);
		_acts.Add(time =>
		{
			foreach (var paint in new[] { flames, logs, ash, sparks })
				paint.SetShaderParameter("time", time % 3600);
			var t = (float)time;
			var flicker = Settings.CalmMotion ? 0 : 0.10f * Mathf.Sin(t * 7.1f) * Mathf.Sin(t * 2.3f + 1) + 0.07f * Mathf.Sin(t * 12.7f + 2) + 0.05f * Mathf.Sin(t * 23.0f + 4);
			(inside.LightEnergy, glow.LightEnergy) = (1.1f * burns * (1 + flicker), 2.0f * burns * (1 + 0.8f * flicker));
			glow.Position = at + new Vector3(0.012f * Mathf.Sin(t * 5.3f), 0.42f + 0.05f * flicker, 0.26f);
		});
	}

	private void Window(float x)
	{
		Put("den_window", new Vector3(x, 0, 0));
		var night = Paint("den_night");
		AddChild(new MeshInstance3D { Name = "Night", Mesh = new QuadMesh { Size = new Vector2(1.7f, 2.1f), CenterOffset = new Vector3(0, 0.95f, 0) }, Position = new Vector3(x, 0.86f, -0.36f), MaterialOverride = night, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		_acts.Add(time => night.SetShaderParameter("time", Settings.CalmMotion ? 5 : time % 3600));
		foreach (var side in new[] { -1, 1 })
		{
			var curtain = Put("den_curtain", new Vector3(x + side * (0.685f + 0.21f), 0, 0.012f));
			if (side > 0)
				curtain.Scale = new Vector3(-1, 1, 1);
		}
		// Moonlight on the snow comes in.
		AddChild(new SpotLight3D { Name = "Moonlight", Position = new Vector3(x + 0.3f, 2.3f, -0.12f), Basis = Basis.LookingAt(new Vector3(-0.25f, -1.0f, 0.95f), Vector3.Up), LightColor = new Color("8fb0f0"), LightEnergy = 1.6f, SpotRange = 4.5f, SpotAttenuation = 0.8f, SpotAngle = 46, SpotAngleAttenuation = 0.8f, LightSpecular = 0.4f });
	}

	// ---- The wins ----

	private void Pictures()
	{
		// All of them, but the wall has an end. Those that mattered most hang large.
		var wins = _plan.Wins.OrderByDescending(w => w.Big).ThenByDescending(w => w.Earned).Take(Most).ToList();
		var middle = _from + Edge + _wall / 2;
		var ceiling = Top - 0.28f;
		if (_plan.Titles.Count > 0)
		{
			Titles(middle, ceiling);
			ceiling -= 0.21f;
		}
		foreach (var side in _wall > 2.2f ? new[] { -0.28f, 0.28f } : [0])
			Lamplet(new Vector3(middle + side * _wall, Top - 0.235f, 0.002f), 1.5f, 62, 2.8f);
		if (wins.Count == 0)
		{
			Bare(new Vector3(middle, 1.85f, 0));
			return;
		}
		const float foot = Case + 0.22f;
		var large = Math.Min(wins.Count(w => w.Big) + 1, wins.Count >= 9 ? 2 : 1);
		var order = wins.Take(large).Concat(wins.Skip(large).OrderBy(w => w.Week)).ToList();
		var spots = Arrange(order.Count, large, new Vector2(_wall, ceiling - foot));
		var rng = Rng.Stream(0, "frames");
		foreach (var (i, win) in order.Index())
		{
			var spot = spots[i];
			var at = new Vector3(middle + spot.GetCenter().X, (ceiling + foot) / 2 - spot.GetCenter().Y, 0.004f);
			var (piece, face, paint) = Framed(spot.Size, win.Big, i < large ? win.Name : null, 1.5f, i < large || !win.Big ? 1 : 0.6f, rng);
			// No nail is ever quite in the middle.
			piece.Transform = new Transform3D(new Basis(Vector3.Back, Mathf.DegToRad((float)rng.Range(-0.45, 0.45))), at);
			AddChild(piece.Lit());
			var horse = Game.S.Horse(win.Horse);
			_waiting.Add(new Print(() => Studio.Of(horse, Shot.Win, win.Week), face, paint));
			_things[new Keepsake(win.Name, win.Race, $"Week {win.Week}, {win.Jockey} up", at, spot.Size) { Win = win }] = (piece, piece.Transform, 0);
		}
	}

	/// <summary>Finds room for so many pictures, the first few of them as large as four of the others.</summary>
	/// <returns>Their places, from the middle of the wall to the right and down.</returns>
	private static List<Rect2> Arrange(int count, int large, Vector2 wall)
	{
		// A small picture is three wide and two high, and its frame and the gap to the next one belong to it.
		const float gap = 0.024f, rim = 0.034f, widest = 0.60f;
		static float High(float wide) => (wide - gap - rim) / 1.5f + rim + gap;
		static float Wide(float high) => (high - gap - rim) * 1.5f + rim + gap;
		(int Columns, int Rows, float Wide) best = default;
		for (var columns = 2; columns <= 10; columns++)
		{
			var rows = Math.Max((count + 3 * large + columns - 1) / columns, large > 1 && columns < 4 ? 4 : 2);
			var wide = Math.Min(Math.Min(wall.X / columns, widest), Wide(wall.Y / rows));
			if (wide > best.Wide + 0.001f)
				best = (columns, rows, wide);
		}
		var cell = new Vector2(best.Wide, High(best.Wide));
		var taken = new bool[best.Columns, best.Rows];
		var places = new List<Rect2>();
		var corner = -cell * new Vector2(best.Columns, best.Rows) / 2;
		for (var i = 0; i < large; i++)
		{
			var beside = large > 1 && best.Columns >= 4;
			var (column, row) = beside ? (best.Columns / 2 - 2 + 2 * i, (best.Rows - 2) / 2) : ((best.Columns - 2) / 2, (best.Rows - 2 * large) / 2 + 2 * i);
			foreach (var (x, y) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
				taken[column + x, row + y] = true;
			places.Add(new Rect2(corner + cell * new Vector2(column, row), cell * 2).Grow(-gap / 2));
		}
		for (var row = 0; row < best.Rows; row++)
		{
			var free = Enumerable.Range(0, best.Columns).Where(c => !taken[c, row]).ToList();
			var here = Math.Min(free.Count, count - places.Count);
			// A last row that is not full hangs in the middle.
			var aside = free.Count == best.Columns ? (best.Columns - here) * cell.X / 2 : 0;
			foreach (var column in free.Take(here))
				places.Add(new Rect2(corner + cell * new Vector2(column, row) + new Vector2(aside, 0), cell).Grow(-gap / 2));
		}
		return places;
	}

	// How far in and how high, from the outer edge of a moulding to the picture.
	private static readonly Vector2[] Gilt = [new(0, 0), new(0, 0.018f), new(0.005f, 0.028f), new(0.014f, 0.031f), new(0.022f, 0.024f), new(0.028f, 0.019f), new(0.036f, 0.022f), new(0.042f, 0.016f), new(0.046f, 0.006f)];
	private static readonly Vector2[] Plain = [new(0, 0), new(0, 0.012f), new(0.004f, 0.017f), new(0.010f, 0.017f), new(0.014f, 0.011f), new(0.017f, 0.005f)];

	private static ShaderMaterial _gilt;

	/// <summary>A frame with its picture: gilt for a stakes race, dark wood for the others.</summary>
	/// <param name="name">Written under it by hand, for a large one.</param>
	/// <param name="shape">Width of the picture for its height.</param>
	/// <param name="grows">How broad its moulding is.</param>
	private static (Node3D Piece, MeshInstance3D Face, ShaderMaterial Paint) Framed(Vector2 size, bool gilt, string name, float shape, float grows, Rng rng)
	{
		var section = gilt ? Gilt : Plain;
		var color = gilt ? Colors.White : new[] { new Color("4a2a18"), new Color("2b2019"), new Color("6b4226") }[rng.Int(0, 3)];
		var frame = new Shapes();
		Vector3 Corner(int corner, int i)
		{
			var half = size / 2 - Vector2.One * section[i].X * grows;
			return new Vector3((corner & 3) is 1 or 2 ? half.X : -half.X, (corner & 3) >= 2 ? half.Y : -half.Y, section[i].Y * grows);
		}
		for (var side = 0; side < 4; side++)
			for (var i = 0; i + 1 < section.Length; i++)
				frame.Face(color, Corner(side, i), Corner(side, i + 1), Corner(side + 1, i + 1), Corner(side + 1, i));
		var piece = new Node3D();
		var moulding = new MeshInstance3D { Mesh = frame.Build(gilt ? _gilt ??= Paint("den_gilt") : null, thin: false) };
		if (gilt)
		{
			moulding.SetInstanceShaderParameter("half_size", size / 2);
			moulding.SetInstanceShaderParameter("deep", section[^1].X * grows);
		}
		piece.AddChild(moulding);

		var inside = size - Vector2.One * section[^1].X * grows * 2;
		// Large ones lie on card, with room for a name under them; small ones have a white edge.
		var (edge, under) = name != null ? (0.024f, 0.066f) : (0.005f, 0.005f);
		var high = Math.Min(inside.Y - edge - under, (inside.X - 2 * edge) / shape);
		var picture = new Vector2(high * shape, high);
		var up = (under - edge) / 2;
		piece.AddChild(new Shapes().Face(new Color("e9dfc6"), new Vector3(-inside.X / 2, -inside.Y / 2, 0.003f), new Vector3(-inside.X / 2, inside.Y / 2, 0.003f), new Vector3(inside.X / 2, inside.Y / 2, 0.003f), new Vector3(inside.X / 2, -inside.Y / 2, 0.003f)).Stand(Vector3.Zero));
		var paint = Paint("den_photo");
		var face = new MeshInstance3D { Name = "Face", Mesh = new QuadMesh { Size = picture }, Position = new Vector3(0, up, 0.0045f), MaterialOverride = paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		piece.AddChild(face);
		if (name != null)
			piece.AddChild(Kit.Sign(name, Skin.Hand, Math.Min(0.050f, inside.X * 1.5f / name.Length), new Color("2c3450"), new Vector3(0, -inside.Y / 2 + 0.034f, 0.0046f)));
		return (piece, face, paint);
	}

	/// <summary>Nothing won: a hook, and the place that was kept free for a picture.</summary>
	private void Bare(Vector3 at)
	{
		AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.92f, 0.64f) }, Position = at + new Vector3(0, 0, 0.0015f), MaterialOverride = Paint("den_cloth", ("woven", Ornament.Get("damask")), ("ground", new Color("35543f")), ("raised", new Color("77906a"))) });
		Put("tack_hook", at + new Vector3(0, 0.36f, 0));
	}

	/// <summary>A plank in gold letters for every meet you were leading trainer of.</summary>
	private void Titles(float middle, float top)
	{
		var size = new Vector2(0.47f, 0.126f);
		const float fine = 620;
		var all = new Vector2(size.X, _plan.Titles.Count * size.Y);
		var names = Letterer.Picture(this, all * fine, Colors.Black, d =>
		{
			foreach (var (i, title) in _plan.Titles.Index())
			{
				var plate = new Rect2(new Vector2(0, i * size.Y) * fine, size * fine);
				var ground = Skin.GreenDeep;
				d.DrawRect(plate, ground);
				d.DrawRect(plate.Grow(-0.0095f * fine), new Color(Skin.BrassLight, 0.8f), false, 0.0028f * fine);
				var x = plate.GetCenter().X;
				d.Word("LEADING TRAINER", Skin.DataBold, 0.029f * fine, new Vector2(x, plate.Position.Y + 0.034f * fine), Skin.BrassLight, 0.5f);
				d.Sign(title, Skin.TitleHeavy, 0.064f * fine, new Vector2(x, plate.Position.Y + 0.079f * fine), new Color("f6cf7a"), ground.Darkened(0.6f), ground, 0.5f, 0.42f * fine);
			}
		});
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/board_sign.gdshader") };
		material.SetShaderParameter("names", names);
		material.SetShaderParameter("size", size);
		var mesh = Kit.Mesh("tack_sign");
		var scale = Math.Min(1.16f, (_wall - 0.06f) / (_plan.Titles.Count * 0.49f));
		foreach (var (i, _) in _plan.Titles.Index())
		{
			var sign = new MeshInstance3D { Mesh = mesh, Layers = 1 | RaceField.Layer, Scale = Vector3.One * scale };
			for (var s = 0; s < mesh.GetSurfaceCount(); s++)
				if (mesh.SurfaceGetMaterial(s).ResourceName == "Plate")
					sign.SetSurfaceOverrideMaterial(s, material);
			sign.SetInstanceShaderParameter("region", new Vector4(0, (float)i / _plan.Titles.Count, 1, 1f / _plan.Titles.Count));
			sign.Position = new Vector3(middle + (i - (_plan.Titles.Count - 1) / 2f) * 0.49f * scale, top, 0.010f);
			AddChild(sign);
		}
	}

	// ---- Over the fire ----

	private void Mantel()
	{
		var shelf = new Vector3(_hearth, Shelf, Deep + 0.125f);
		if (_plan.Best is { } best)
		{
			var size = new Vector2(1.06f, 1.26f);
			var at = new Vector3(_hearth, 1.985f, Deep - 0.010f);
			var (piece, face, paint) = Framed(size, true, null, 0.8f, 1.75f, Rng.Stream(0, "portrait"));
			paint.SetShaderParameter("glass", 0f);
			piece.Position = at;
			AddChild(piece.Lit());
			_waiting.Add(new Print(() => Studio.Of(best, Shot.Head), face, paint));
			var mine = _plan.Wins.Where(w => w.Horse == best.Id).ToList();
			_things[new Keepsake(best.Name, "Horse of the season", mine.Count > 0 ? $"{Words.Count(mine.Count, "win")} in your colours" : "In your colours", at, size) { Portrait = true }] = (piece, piece.Transform, 0);
			// The painter has lettered the name on the canvas, as they did when nobody had a camera.
			var wide = ((QuadMesh)face.Mesh).Size;
			var name = Kit.Sign(best.Name.ToUpperInvariant(), Skin.Title, Math.Min(0.058f, 1.12f / best.Name.Length), new Color("d9ab58"), new Vector3(-wide.X / 2 + 0.040f, wide.Y / 2 - 0.060f, 0.0052f));
			name.HorizontalAlignment = HorizontalAlignment.Left;
			piece.AddChild(name);
			Lamplet(new Vector3(_hearth, at.Y + size.Y / 2 + 0.012f, Deep + 0.004f), 1.3f, 58, 1.9f);
		}
		if (!_plan.Shut)
			Put("den_garland", new Vector3(_hearth, Shelf - 0.022f, Deep + 0.236f));

		var cups = _plan.Wins.Where(w => w.Big).OrderByDescending(w => w.Cup).ThenByDescending(w => w.Earned).Take(11).ToList();
		Cups(cups, shelf);
		if (cups.Count == 0)
			Put("den_clock", shelf + new Vector3(0, 0, -0.015f), 0.04f);
		if (cups.Count < 6)
			foreach (var side in new[] { -1, 1 })
				foreach (var x in cups.Count < 4 ? new[] { 0.60f, 0.71f } : [0.70f])
					Candle(shelf + new Vector3(side * x, 0, x > 0.65f ? 0.02f : -0.03f), x > 0.65f ? 0.92f : 1.08f);
	}

	/// <summary>The greatest in the middle, the others to both sides of it, each a little smaller, one before and one behind the next.</summary>
	private void Cups(List<WinPicture> cups, Vector3 shelf)
	{
		var row = cups.Index().OrderBy(c => c.Index % 2 == 0 ? -c.Index : c.Index).Select(c =>
		{
			var high = c.Item.Cup ? 0.40f : Math.Max(0.31f - 0.012f * c.Index, 0.22f);
			var cup = Trophy.Create(c.Item.Race, high, c.Item.Cup);
			return (Win: c.Item, Cup: cup, High: high, Wide: ((MeshInstance3D)cup.GetChild(0)).Mesh.GetAabb().Size.X, Behind: c.Index / 2 % 2 == 0);
		}).ToList();
		if (row.Count == 0)
			return;
		// Handles may reach over each other only where one stands before the other.
		var at = new List<float> { 0 };
		for (var i = 1; i < row.Count; i++)
			at.Add(at[^1] + (row[i - 1].Wide + row[i].Wide) / 2 * (row[i - 1].Behind == row[i].Behind ? 1.02f : 0.80f));
		var (from, to) = (at[0] - row[0].Wide / 2, at[^1] + row[^1].Wide / 2);
		var scale = Math.Min(1, 1.50f / (to - from));
		foreach (var (i, (win, cup, high, wide, behind)) in row.Index())
		{
			var spot = shelf + new Vector3((at[i] - (from + to) / 2) * scale, 0, behind ? -0.026f : 0.040f);
			Put(cup, spot, 0, scale);
			// With its foot, and what stands on its lid.
			var tall = high * (win.Cup ? 1.35f : 1.16f) * scale;
			_things[new Keepsake(win.Race, $"Won by {win.Name}", $"Week {win.Week}, {win.Jockey} up", spot + new Vector3(0, tall / 2, 0), new Vector2(wide * 0.78f * scale, tall)) { Win = win }] = (cup, cup.Transform, 0);
		}
	}

	private void Candle(Vector3 at, float scale)
	{
		Put("den_candle", at, 0, scale);
		if (_plan.Shut)
			return;
		var paint = Paint("den_fire", ("candle", 1f));
		var flame = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(0.026f, 0.052f) }, Position = at + new Vector3(0, 0.334f * scale + 0.024f, 0.001f), MaterialOverride = paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		flame.SetInstanceShaderParameter("own", new Vector3(at.X * 3.7f, 1, 0));
		AddChild(flame);
		_acts.Add(time => paint.SetShaderParameter("time", Settings.CalmMotion ? 0 : time % 3600));
	}

	// ---- What stands about ----

	private void Furnish()
	{
		var middle = _from + Edge + _wall / 2;
		Put("den_shelf", new Vector3(middle, 0, 0.066f));
		Put(Stuff.Radio(new Color("7c2f2c")), new Vector3(middle + 0.58f, Case, 0.21f), -0.12f, 0.92f);
		Put(Stuff.Helmet(_paints["Door"], _paints["Trim"]), new Vector3(middle - 0.55f, Case, 0.22f), 0.5f, 0.95f);

		AddChild(new MeshInstance3D { Name = "Rug", Mesh = new PlaneMesh { Size = new Vector2(2.5f, 1.5f) }, Position = new Vector3(_hearth + 0.10f, 0.007f, 1.72f), MaterialOverride = Paint("den_rug", ("woven", Ornament.Get("damask")), ("size", new Vector2(2.5f, 1.5f))) });
		if (_plan.Shut)
		{
			// Half of it is packed. The cat has found itself a place all the same.
			Put("den_crate", new Vector3(middle - 0.42f, 0, 0.84f), 0.20f, 0.92f);
			Put(Stuff.Trunk(_paints["Door"]), new Vector3(_hearth - 1.05f, 0, 0.98f), 0.16f, 0.92f);
			Put(Stuff.Cat(), new Vector3(_hearth - 0.98f, 0.503f * 0.92f, 1.00f), -0.35f);
		}
		else
			Put(Stuff.Cat(), new Vector3(_hearth - 0.36f, 0.008f, 1.24f), -0.45f, 1.12f);

		// Your chair, turned to the fire, and a lamp to read by.
		var seat = Math.Min(Across(_screen.X - 108, 1.15f), _hearth + 1.62f);
		Put("den_chair", new Vector3(seat, 0, 1.15f), Mathf.DegToRad(-52));
		var stand = new Vector3(_hearth + Breast + 0.26f, 0, 0.42f);
		var lamp = Put("den_lamp", stand);
		var shade = (MeshInstance3D)lamp.FindChild("Screen");
		(shade.MaterialOverride, shade.CastShadow) = (Paint("den_shade", ("energy", _plan.Shut ? 0f : 2.2f)), GeometryInstance3D.ShadowCastingSetting.Off);
		if (!_plan.Shut)
			AddChild(new OmniLight3D { Name = "Reading", Position = stand + new Vector3(0, 1.46f, 0), LightColor = new Color("ffcf94"), LightEnergy = 1.5f, OmniRange = 2.9f, OmniAttenuation = 1.1f, LightSpecular = 0.4f });
	}
}
