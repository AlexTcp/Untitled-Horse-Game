using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Core;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Figures;
using HorseGame.Nature;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Race;

using Environment = Godot.Environment;

/// <summary>
/// The board with the leading trainers of the meet, beside the paddock on a quiet morning. Everybody who races here all the
/// time has a painted name on a hook, the first one on top; visitors who have won are chalked on the slate under them. After
/// a day of racing the names are rehung before our eyes. Somebody touches up the paint, and your horses are walked behind it.
/// </summary>
public sealed partial class NamesBoard : Node3D
{
	/// <summary>Where it stands beside the ring of <see cref="Grounds"/>, with its face toward +X. In here X is to its right and +Z toward us.</summary>
	private static readonly Transform3D Stands = new(new Basis(Vector3.Up, Mathf.Pi / 2), new Vector3(16.6f, 0, 5.2f));

	/// <summary>The face as `tools/blender/env/build_board.py` cuts it: left edge, foot, width and height.</summary>
	internal static readonly Rect2 Face = new(-1.17f, 0.24f, 2.34f, 2.63f);

	/// <summary>Names and numbers as that script cuts them, and the slate.</summary>
	internal static readonly Vector2 Plank = new(1.10f, 0.156f), Tile = new(0.128f, 0.142f);
	internal static readonly Rect2 Slate = new(-1.085f, 0.302f, 2.17f, 0.338f);

	/// <summary>Where things hang and are written, from left to right: the middle of each, and the right edge of the purses.</summary>
	internal const float Marks = -1.080f, Places = -0.956f, Names = -0.322f, Wins = 0.332f, Seconds = 0.480f, Thirds = 0.602f, Points = 0.750f, Purses = 1.104f;

	/// <summary>Height of the uppermost hook, and of the lowest name's.</summary>
	private const float First = 2.262f, Last = 0.852f;

	/// <summary>Everything there is to see, with whoever is painting and without: its left edge, its right edge and its top.</summary>
	private const float LeftEdge = -1.42f, RightEdge = 1.99f, Alone = 1.42f, Top = 3.05f, Foot = 0.02f;

	/// <summary>Metres from the board to the camera.</summary>
	private const float Away = 7.8f;

	// Seconds: until the first name is taken down, between one and the next, and how long it is off its hook.
	private const double Pause = 0.75, Next = 0.13, Lift = 0.22, Travel = 0.50, Hang = 0.16;

	private sealed class Hanging
	{
		public BoardName Name;
		public Node3D Holder, Plate, Count;
		public MeshInstance3D Figure;
		public Vector4 Old, New;

		/// <summary>The hooks it hung on and hangs on, counted from the top, and when it is taken down.</summary>
		public int From, To;
		public double Starts;
	}

	private sealed class Number
	{
		public MeshInstance3D Figure;
		public Vector4 Old, New;
		public double Turns;
	}

	private readonly List<Hanging> _names = [];
	private readonly List<Number> _places = [];
	private readonly List<(Led Pair, float Start, double Clock)> _walkers = [];
	private readonly List<ShaderMaterial> _written = [];
	private Grounds _grounds;
	private Node3D _stand;
	private Camera3D _camera;
	private DirectionalLight3D _fill;
	private Person _painter;
	private Node3D _brush, _pots;
	private BoardPaint _paint;
	private bool _rehangs;
	private double _time, _done;
	private int _hung;

	// How the picture is composed: points for a metre at the board, and where its middle is, in halves of the height of the screen from the middle.
	private float _scale = 271 / 450f;
	private Vector2 _middle = new(0.53f, 0);

	/// <param name="meet">Like "Summer Meet, Alder Point".</param>
	/// <param name="week">Like "Week 9", and how long the meet goes on, like "7 weeks to go".</param>
	/// <param name="rehang">Shows how they hung before the last day of racing, and then rehangs them.</param>
	/// <param name="horses">Yours, that are walked round the paddock behind it.</param>
	/// <param name="fine">Points for a metre in the pictures of the lettering.</param>
	public static NamesBoard Create(TrackDef track, TimeOfYear year, Sky sky, string meet, string week, string left, List<BoardName> names, bool rehang, IReadOnlyList<HorseLook> horses, ulong people, Silks silks, float fine)
	{
		var show = RaceShow.Empty(track, year);
		(show.Occasion, show.Sky) = (0, sky);
		var board = new NamesBoard { Name = "NamesBoard" };
		board.AddChild(board._grounds = Grounds.Create(show));
		board.AddChild(board._stand = new Node3D { Name = "Stand", Transform = Stands });
		var regulars = names.Where(n => !n.Stable.Small).ToList();
		board._rehangs = rehang && !Settings.CalmMotion && regulars.All(n => n.Before > 0) && names.Exists(n => n.Now != n.Then);
		var setting = Land.Of(show.Track);
		board.AddChild(board._paint = BoardPaint.Create(names, meet, week, left, setting, fine));
		board.Build(setting);
		board.HangUp(regulars);
		board.Company(horses, people, silks);
		// Its air is its own: the yard keeps standing behind other pages, with the morning in it.
		Environment air = null;
		if (board._grounds.GetChildren().OfType<WorldEnvironment>().FirstOrDefault() is { } world)
		{
			air = world.Environment;
			board._grounds.RemoveChild(world);
			world.Free();
		}
		board.AddChild(board._camera = new Camera3D
		{
			Name = "Camera", Near = 0.2f, Far = 1800, Current = true, Environment = air,
			// What is behind it is a little out of focus: the names are what one reads.
			Attributes = new CameraAttributesPractical { DofBlurFarEnabled = true, DofBlurFarDistance = Away + 2.5f, DofBlurFarTransition = 14, DofBlurAmount = 0.05f },
		});
		board.AddChild(board._fill = new DirectionalLight3D { Name = "Fill", LightColor = new Color("fff4e2"), LightEnergy = 0.22f, LightSpecular = 0.2f, LightCullMask = RaceField.Layer, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly });
		board.ShowAt(0);
		return board;
	}

	public override void _Process(double delta) => ShowAt(_time + delta);

	public void ShowAt(double time)
	{
		_time = time;
		foreach (var name in _names)
			Swing(name, time);
		foreach (var place in _places)
			Turn(place.Figure, place.Old, place.New, place.Turns, time);
		var down = _rehangs ? (float)((time - Pause) / 0.9) : 2;
		foreach (var material in _written)
			material.SetShaderParameter("written", Mathf.Lerp(Face.End.Y, Face.Position.Y - 0.1f, Mathf.Clamp(down, 0, 1)));
		if (_rehangs && _hung < _names.Count)
		{
			// One knock for every name that finds its hook.
			var hung = _names.Count(n => n.From == n.To || time >= n.Starts + Lift + Travel + Hang);
			if (hung > Math.Max(_hung, _names.Count(n => n.From == n.To)))
				Sound.Play("hook");
			_hung = hung;
		}
		foreach (var (pair, start, clock) in _walkers)
			Walk(pair, start, time, clock);
		Paint(time);
		Aim(time);
		_grounds.ShowAt(_camera.Position, -_camera.Basis.Z, time);
	}

	// ---- The board ----

	/// <summary>Every track has painted its own.</summary>
	private void Build(Setting setting)
	{
		var (frame, trim) = setting switch { Setting.Town => ("1f3d2b", "efe3c6"), Setting.Lake => ("f1ecdf", "2b4470"), _ => ("4d2c1c", "d9c9a4") };
		var board = Kit.Piece("board").In(new Dictionary<string, Color> { ["Frame"] = new(frame), ["Trim"] = new(trim) });
		_stand.AddChild(board.Lit());
		foreach (var (name, slate) in new[] { ("Face", false), ("Slate", true) })
		{
			var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/board_face.gdshader") };
			material.SetShaderParameter("paint", _paint.Lettering);
			material.SetShaderParameter("chalk", _paint.Chalk);
			material.SetShaderParameter("chalk_before", _rehangs ? _paint.Before() : _paint.Chalk);
			material.SetShaderParameter("shows", new Vector4(Face.Position.X, Face.Position.Y, Face.Size.X, Face.Size.Y));
			material.SetShaderParameter("is_slate", slate ? 1 : 0);
			((MeshInstance3D)board.FindChild(name)).MaterialOverride = material;
			_written.Add(material);
		}
		var bed = Kit.Piece("flowerbed").Lit();
		bed.Transform = new Transform3D(Basis.FromScale(new Vector3(0.92f, 0.62f, 0.66f)), new Vector3(0, -0.15f, 0.44f));
		_stand.AddChild(bed);
	}

	private void HangUp(List<BoardName> regulars)
	{
		var was = _rehangs ? regulars.OrderBy(n => n.Before).ToList() : regulars;
		var (hooks, count) = (new List<Transform3D>(), regulars.Count);
		float Hook(int row) => NamesBoard.Hook(row, count);
		var signs = Signs(Plank, 0);
		var enamel = Signs(Tile, 1);
		// They are rehung from below: who leads comes last.
		var moved = 0;
		for (var row = count - 1; row >= 0; row--)
		{
			var name = regulars[row];
			var from = was.IndexOf(name);
			var holder = new Node3D { Name = "Name" + row };
			var plate = new Node3D { Position = new Vector3(Names, 0, 0.026f) };
			var count3 = new Node3D { Position = new Vector3(Wins, 0, 0.026f) };
			var regions = _paint.Of(name);
			plate.AddChild(Sign("board_plank", signs, regions.Name));
			if (name.Stable.Id == SeasonState.Mine)
				plate.AddChild(Kit.Piece("board_edge").Lit());
			var figure = Sign("board_tile", enamel, regions.Wins);
			count3.AddChild(figure);
			holder.AddChild(plate);
			holder.AddChild(count3);
			_stand.AddChild(holder);
			var moves = from != row || name.Now.Wins != name.Then.Wins;
			_names.Add(new Hanging { Name = name, Holder = holder, Plate = plate, Count = count3, Figure = figure, Old = _rehangs && name.Now.Wins != name.Then.Wins ? regions.WinsThen : regions.Wins, New = regions.Wins, From = from, To = row, Starts = Pause + Next * (moves && _rehangs ? moved++ : 0) });

			// The number of the place stays with the hook.
			var place = Sign("board_tile", enamel, regions.Place);
			place.Position = new Vector3(Places, Hook(row), 0.026f);
			_stand.AddChild(place);
			var same = !_rehangs || was[row].Before == name.Place && (was[row] == name || name.Stable.Id != SeasonState.Mine && was[row].Stable.Id != SeasonState.Mine);
			_places.Add(new Number { Figure = place, Old = same ? regions.Place : _paint.Of(was[row]).PlaceThen, New = regions.Place, Turns = Pause + 0.3 + 0.05 * (count - row) });
			foreach (var x in new[] { Places, Names - 0.45f, Names + 0.45f, Wins })
				hooks.Add(new Transform3D(Basis.Identity, new Vector3(x, Hook(row) + 0.004f, 0)));
		}
		_stand.Strew(Kit.Mesh("board_hook"), hooks, square: 1000, layers: 1 | RaceField.Layer);
		_done = _rehangs ? _names.Max(n => n.Starts) + Lift + Travel + Hang : 0;
		Heights = [.. Enumerable.Range(0, count).Select(Hook)];
	}

	/// <summary>Heights of the hooks, from the top.</summary>
	private float[] Heights = [];

	private static float Hook(int row, int count) => First - row * (First - Last) / Math.Max(8, count - 1);

	/// <summary>Height of the middle of what hangs on a hook.</summary>
	internal static float Middle(int row, int count) => Hook(row, count) - Plank.Y / 2;

	private ShaderMaterial Signs(Vector2 size, float enamel)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/board_sign.gdshader") };
		material.SetShaderParameter("names", _paint.Signs);
		material.SetShaderParameter("size", size);
		material.SetShaderParameter("enamel", enamel);
		return material;
	}

	private static MeshInstance3D Sign(string piece, ShaderMaterial material, Vector4 region)
	{
		var mesh = Kit.Mesh(piece);
		var sign = new MeshInstance3D { Mesh = mesh, Layers = 1 | RaceField.Layer };
		// The ring it hangs by keeps its brass.
		for (var i = 0; i < mesh.GetSurfaceCount(); i++)
			if (mesh.SurfaceGetMaterial(i).ResourceName == "Plate")
				sign.SetSurfaceOverrideMaterial(i, material);
		sign.SetInstanceShaderParameter("region", region);
		return sign;
	}

	/// <summary>Takes a name off its hook, carries it to the other one, and lets it swing until it hangs still.</summary>
	private void Swing(Hanging n, double time)
	{
		var (from, to) = (Heights[n.From], Heights[n.To]);
		var moves = n.From != n.To;
		var t = time - n.Starts;
		if (!_rehangs || t <= 0)
		{
			n.Holder.Position = new Vector3(0, _rehangs ? from : to, 0);
			n.Plate.Rotation = n.Count.Rotation = Vector3.Zero;
			n.Figure.SetInstanceShaderParameter("region", _rehangs ? n.Old : n.New);
			return;
		}
		var lands = moves ? Lift + Travel + Hang : 0;
		var off = moves ? (float)(Mathf.SmoothStep(0, Lift, t) * (1 - Mathf.SmoothStep(Lift + Travel, lands, t))) : 0;
		var gone = moves ? (float)Mathf.SmoothStep(Lift * 0.6, Lift + Travel, t) : 1;
		// Who goes up passes in front of who goes down.
		var front = 0.10f + (to > from ? 0.07f : 0) + 0.004f * n.To;
		n.Holder.Position = new Vector3(0, Mathf.Lerp(from, to, gone) + 0.014f * off, front * off);
		// The lower edge knocks against the board and settles.
		var since = (float)(t - lands);
		var knock = since > 0 && moves ? 0.20f * Mathf.Abs(Mathf.Cos(since * 11)) * Mathf.Exp(-since * 4.6f) : 0.12f * off;
		n.Plate.Rotation = new Vector3(-knock, 0, 0);
		var turned = Turn(n.Figure, n.Old, n.New, n.Starts + lands, time);
		n.Count.Rotation = new Vector3(-knock * 0.8f, 0, 0);
		n.Count.Position = new Vector3(Wins, 0, 0.026f + turned);
	}

	/// <summary>A number is turned over: once round its upper edge, with the new one on the way back. Returns how far it stands off meanwhile.</summary>
	private float Turn(MeshInstance3D figure, Vector4 old, Vector4 now, double starts, double time)
	{
		var t = (float)((time - starts) / 0.42);
		if (!_rehangs || old == now || t >= 1 || t <= 0)
		{
			figure.SetInstanceShaderParameter("region", !_rehangs || t >= 1 ? now : old);
			figure.Rotation = Vector3.Zero;
			return 0;
		}
		figure.SetInstanceShaderParameter("region", t > 0.5f ? now : old);
		figure.Rotation = new Vector3(-Mathf.Sin(t * Mathf.Pi) * 1.5f, 0, 0);
		return 0.004f;
	}

	// ---- Who is about ----

	private void Company(IReadOnlyList<HorseLook> horses, ulong people, Silks silks)
	{
		var rng = Rng.Stream(people, "names board");
		var look = Cast.For(Job.Groom, rng) with { Shirt = "#e9e2d0", Weave = Weave.Plain, Vest = false, Legs = "#ded6c2", Hat = Hat.Cap, HatColour = "#e9e2d0" };
		_painter = Person.Create(look);
		_painter.Transform = new Transform3D(new Basis(Vector3.Up, -Mathf.Pi / 2 + 0.06f), new Vector3(1.735f, 0, 0.13f));
		_stand.AddChild(_painter.Lit());
		_stand.AddChild(_brush = new Node3D());
		_brush.AddChild(new Shapes().Beam(new Vector3(0, 0, -0.07f), new Vector3(0, 0, 0.10f), 0.009f, new Color("8a5a34")).Beam(new Vector3(0, 0, 0.10f), new Vector3(0, 0, 0.15f), 0.016f, new Color("b8893b")).Stand(Vector3.Zero));
		_pots = Kit.Piece("paint_pots").Lit();
		_pots.Transform = new Transform3D(new Basis(Vector3.Up, 0.6f), new Vector3(1.62f, 0, 0.66f));
		_stand.AddChild(_pots);

		var lap = Grounds.Ring.Lap(Grounds.Ring.Width / 2);
		for (var i = 0; i < horses.Count; i++)
		{
			var horse = HorseFigure.Create(horses[i]);
			horse.Halter();
			var pair = Led.Create(horse, Cast.Groom(i == 0 ? Rng.Stream(people, "groom") : rng, silks));
			AddChild(pair);
			_walkers.Add((pair, lap * (0.40f - 0.31f * i), rng.Range(0, 40)));
		}
	}

	private static void Walk(Led pair, float start, double time, double clock)
	{
		var gone = start + 1.35 * time;
		var at = Grounds.Ring.At((float)Mathf.PosMod(gone, Grounds.Ring.Lap(Grounds.Ring.Width / 2)), Grounds.Ring.Width / 2);
		clock += time;
		var turn = 0.08f + 0.20f * Mathf.Sin((float)clock * 0.47f) * Mathf.Sin((float)clock * 0.19f + 1);
		pair.Walk(new Transform3D(at.Basis * new Basis(Vector3.Up, Mathf.Pi / 2), at.Origin), gone, clock, turn, 0);
	}

	private void Paint(double time)
	{
		_painter.Show("brush", time * 0.62);
		_painter.TurnHead(0.05f * Mathf.Sin((float)time * 0.5f), -0.04f);
		_brush.Transform = _painter.Transform * _painter.Limb("Hand.R") * new Transform3D(new Basis(Vector3.Right, 0.2f), new Vector3(0, -0.07f, 0.02f));
	}

	// ---- The camera ----

	/// <summary>Composes the picture for what the papers leave free of the screen.</summary>
	public void Room(Rect2 free, Vector2 screen)
	{
		var half = screen.Y / 2;
		// As large as it fits: with whoever is painting while that leaves the names large enough, else without.
		var high = free.Size.Y / (Top - Foot);
		var scale = Math.Min(high, Math.Max(free.Size.X / (RightEdge - LeftEdge), Math.Min(free.Size.X / (Alone - LeftEdge + 0.06f), 250)));
		_scale = scale / half;
		// On a wide screen the paddock takes what is left over, most of it on the right.
		var spare = Math.Max(0, free.Size.X - (RightEdge - LeftEdge) * scale);
		var x = free.Position.X + spare * 0.30f - LeftEdge * scale;
		var y = free.End.Y + Foot * scale;
		_middle = new Vector2((x - screen.X / 2) / half, (half - y) / half);
		// Half a painter at the edge of the picture is worse than none.
		_painter.Visible = _brush.Visible = _pots.Visible = free.Size.X >= (RightEdge - LeftEdge) * scale * 0.97f;
		Aim(_time);
	}

	/// <summary>How high its foot is seen from, and from how far to the left.</summary>
	private Vector3 _eye = new(-0.75f, 1.50f, Away);

	/// <summary>Another place to look from, for pictures.</summary>
	public void Look(Vector3 eye) => _eye = eye;

	private void Aim(double time)
	{
		var sway = Settings.CalmMotion ? 0 : 1;
		var t = (float)time;
		var eye = _eye + new Vector3(0.025f * Mathf.Sin(t * 0.31f), 0.008f * Mathf.Sin(t * 0.83f), 0.03f * Mathf.Sin(t * 0.23f)) * sway;
		// A metre at the board takes `_scale` halves of the screen, so half of it is this wide there.
		var wide = 1 / _scale / eye.Z;
		// The middle of the foot of the board comes to its place: turned to the side, and shifted up or down by looking higher or lower.
		var side = Mathf.Atan2(-eye.X, eye.Z) - Mathf.Atan(_middle.X * wide);
		var up = Mathf.Atan(-eye.Y / eye.Z) - Mathf.Atan(_middle.Y * wide);
		_camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(wide));
		_camera.Transform = Stands * new Transform3D(new Basis(Vector3.Up, -side) * new Basis(Vector3.Right, up), eye);
		_fill.Transform = new Transform3D(_camera.Basis * new Basis(Vector3.Right, -0.30f), _camera.Position);
	}

	// ---- What the page asks for ----

	/// <summary>Whether every name hangs where it belongs.</summary>
	public bool Still => _time >= _done + 1;

	/// <summary>The stables as their names hang now, from the top.</summary>
	public IEnumerable<Stable> Hung => _names.OrderByDescending(n => n.Holder.Position.Y).Select(n => n.Name.Stable);

	/// <summary>Where a part of the face is on the screen. Heights count upward.</summary>
	public Rect2 On(Rect2 part)
	{
		var a = _camera.UnprojectPosition(Stands * new Vector3(part.Position.X, part.Position.Y, 0.03f));
		var b = _camera.UnprojectPosition(Stands * new Vector3(part.End.X, part.End.Y, 0.03f));
		return new Rect2(a, Vector2.Zero).Expand(b);
	}

	/// <summary>Everything that belongs to one name, from its place to its purses.</summary>
	public Rect2 Row(int row) => new(Face.Position.X + 0.04f, Heights[row] - Plank.Y, Face.Size.X - 0.08f, Plank.Y);

	/// <summary>The line with what is counted.</summary>
	public static readonly Rect2 Heads = new(Face.Position.X + 0.04f, 2.285f, Face.Size.X - 0.08f, 0.07f);

	/// <summary>The part of the slate where a visitor is written.</summary>
	public static Rect2 Visitor(int number, int count) => BoardPaint.Slot(number, count);
}
