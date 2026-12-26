using System.Collections.Generic;
using Godot;
using HorseGame.App;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Figures;
using HorseGame.Lighting;
using HorseGame.Ui;

namespace HorseGame.Barn;

using Environment = Godot.Environment;

public enum Shot
{
	/// <summary>A painted portrait: head and neck, lit from the side before a dark cloth.</summary>
	Head,
	/// <summary>In the winner's circle, jockey up.</summary>
	Win,
}

/// <summary>
/// Takes the pictures of horses that the pages show. Each is made once from the 3D figure, a few frames after it is first
/// asked for, and kept.
/// </summary>
public partial class Studio : Node
{
	private static Studio _it;

	private readonly Dictionary<string, ImageTexture> _done = [];
	private readonly Queue<(string Key, HorseLook Look, Silks Silks, int Number, string Track, bool Blinkers, Shot Shot)> _waiting = [];
	private readonly HashSet<string> _asked = [];
	private SubViewport _port;
	private Camera3D _camera;
	private Node3D _circle;
	private Label3D _sign;
	private bool _busy;

	// Out of doors, and in the painter's room.
	private Environment _morning, _room;
	private Node3D _outside, _inside;
	private ShaderMaterial _cloth, _brush;
	private MeshInstance3D _backdrop;
	private SpotLight3D _window;
	private static readonly Vector3 ToWindow = Daylight.Toward(-14, 36);

	/// <summary>Where a picture is gone over with the brush.</summary>
	private SubViewport _easel;

	/// <summary>Pictures kept. A page holds on to those it shows.</summary>
	private const int Keeps = 60;
	private readonly Queue<string> _kept = [];

	/// <summary>A portrait, in points.</summary>
	private static readonly Vector2I Canvas = new(512, 640);

	public override void _Ready()
	{
		_it = this;
		_port = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, Size = new Vector2I(640, 480) };
		AddChild(_port);
		// The same morning as over the barn, with the sun well to one side: it draws every muscle.
		var toSun = Daylight.Toward(96, 30);
		_morning = Daylight.Morning.Sky(toSun, Color.FromHtml("#8AA562"), 3);
		_port.AddChild(_outside = new Node3D());
		_outside.AddChild(Daylight.Morning.Beam(toSun, 24));
		var grass = new StandardMaterial3D { AlbedoColor = Color.FromHtml("#6E9246"), Roughness = 1 };
		_outside.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(80, 80) }, MaterialOverride = grass });
		_port.AddChild(_camera = new Camera3D { Current = true, Near = 0.1f, Far = 200 });
		FitTheRoom();
	}

	/// <summary>A dark room with one large window to the side, and a little light from behind that draws the crest and the ears.</summary>
	private void FitTheRoom()
	{
		_room = new Environment
		{
			BackgroundMode = Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = new Color("8f97a8"), AmbientLightEnergy = 0.22f,
			SsaoEnabled = true, SsaoRadius = 0.5f, SsaoIntensity = 1.6f,
		}.Finish();
		_port.AddChild(_inside = new Node3D());
		// It falls on the head. The neck comes out of the dark, and the shoulder stays in it.
		_inside.AddChild(_window = new SpotLight3D { LightColor = new Color("ffe0b4"), SpotRange = 12, SpotAttenuation = 0.6f, SpotAngle = 9.2f, SpotAngleAttenuation = 1.25f, ShadowEnabled = true, ShadowNormalBias = 2, Basis = Basis.LookingAt(-ToWindow, Vector3.Up) });
		_inside.AddChild(new DirectionalLight3D { LightColor = new Color("c9d6e8"), LightEnergy = 0.55f, ShadowEnabled = true, ShadowNormalBias = 3, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, DirectionalShadowMaxDistance = 12, Basis = Basis.LookingAt(-Daylight.Toward(150, 46), Vector3.Up) });
		_cloth = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Barn/backdrop.gdshader") };
		_camera.AddChild(_backdrop = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1, 1) }, MaterialOverride = _cloth, Position = new Vector3(0, 0, -9), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		_brush = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Barn/painting.gdshader") };
		_brush.SetShaderParameter("plate", _port.GetTexture());
		_easel = new SubViewport { Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, Size = Canvas };
		AddChild(_easel);
		_easel.AddChild(new TextureRect { Texture = _port.GetTexture(), Material = _brush, StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = Canvas });
	}

	/// <summary>
	/// The cloths a painter would hold against each coat: always the same one for the same horse. Most horses are bays, so
	/// there are most for them.
	/// </summary>
	private static (Color Dark, Color Light) Cloth(HorseLook look)
	{
		(string Dark, string Light)[] fit = look.Coat switch
		{
			Coat.Bay => [("171a12", "6d6a3c"), ("0f191b", "3d626a"), ("1c120e", "7a4a34"), ("17150f", "7d7560")],
			Coat.DarkBay => [("1b1710", "8a7443"), ("141a13", "66784f"), ("1c1210", "8a5140")],
			Coat.Chestnut => [("101a16", "3f6152"), ("0f1620", "415a78"), ("16180f", "5e6238")],
			Coat.Grey => [("1b0f0d", "64332a"), ("0e131d", "33476a"), ("101711", "3a5238")],
			Coat.Black => [("20180f", "a37f4b"), ("1d1512", "95604a"), ("171b14", "7c8a5e")],
			_ => [("11181c", "47616c"), ("18121a", "5b4460")],
		};
		var (dark, light) = fit[(int)(Coats.Own(look).Y * fit.Length * 0.9999f)];
		return (new Color(dark), new Color(light));
	}

	/// <summary>The picture, or null while it is not made yet.</summary>
	/// <param name="week">The week of the win to show, or 0 for the latest.</param>
	public static Texture2D Of(Horse horse, Shot shot, int week = 0)
	{
		if (_it == null)
			return null;
		var number = 0;
		var track = "";
		Silks silks = null;
		if (shot == Shot.Win)
		{
			// In the colours it won in: its present owner's, unless it has changed hands since.
			silks = Game.S.Me.Silks;
			var line = horse.Lines.FindLast(l => l.Finish == 1 && l.StableWas == SeasonState.Mine && (week == 0 || l.Week == week));
			number = line?.Post ?? 1;
			track = Game.Content.Tracks.Find(t => t.Code == line?.Track)?.Name ?? "";
		}
		// The looks belong to it: another barn may start from the same seed with other horses.
		var key = $"{Game.S.Seed}:{horse.Id}:{Coats.Own(horse.Look)}:{horse.Blinkers}:{number}:{track}:{shot}";
		if (_it._done.TryGetValue(key, out var picture))
			return picture;
		if (_it._asked.Add(key))
			_it._waiting.Enqueue((key, horse.Look, silks, number, track, horse.Blinkers, shot));
		return null;
	}

	public override void _Process(double delta)
	{
		if (!_busy && _waiting.Count > 0 && DisplayServer.GetName() != "headless")
			Take();
	}

	private async void Take()
	{
		_busy = true;
		var (key, look, silks, number, track, blinkers, shot) = _waiting.Dequeue();
		var figure = HorseFigure.Create(look);
		_port.AddChild(figure);
		var painted = shot == Shot.Head;
		_port.Size = painted ? Canvas : new Vector2I(840, 560);
		_camera.Environment = painted ? _room : _morning;
		(_inside.Visible, _backdrop.Visible, _outside.Visible) = (painted, painted, !painted);
		if (_circle != null)
			_circle.Visible = shot == Shot.Win;
		switch (shot)
		{
			case Shot.Head:
				Sit(figure, look);
				break;
			default:
				if (_circle == null)
				{
					_circle = GD.Load<PackedScene>("res://assets/models/env/winners_circle.glb").Instantiate<Node3D>();
					_circle.Position = new Vector3(-2.6f, 0, 0);
					_circle.RotationDegrees = new Vector3(0, 90, 0);
					_port.AddChild(_circle);
					// On the board behind, in the part the horse's head does not hide.
					_sign = new Label3D
					{
						Font = Skin.DataBold, FontSize = 96, PixelSize = 0.0023f, OutlineSize = 0, LineSpacing = -20, Modulate = Skin.Green, HorizontalAlignment = HorizontalAlignment.Left, Position = new Vector3(-1.47f, 1.83f, -5.57f),
					};
					_circle.AddChild(_sign);
				}
				_sign.Text = track.ToUpperInvariant().Replace(' ', '\n');
				figure.Tack(number, Gear.Of(look, silks, blinkers));
				figure.Ride(silks);
				figure.Play(Gait.Alert, 0);
				_camera.Fov = 30;
				_camera.LookAtFromPosition(new Vector3(7.0f, 1.7f, 1.9f), new Vector3(0, 1.32f, 0.12f));
				break;
		}
		_port.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
		// The first frame may still miss its shaders and shadows.
		for (var i = 0; i < 3; i++)
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		if (painted)
		{
			_easel.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
			for (var i = 0; i < 2; i++)
				await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			_easel.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
		}
		var image = (painted ? _easel : _port).GetTexture().GetImage();
		image.GenerateMipmaps();
		_done[key] = ImageTexture.CreateFromImage(image);
		_kept.Enqueue(key);
		if (_kept.Count > Keeps)
		{
			var oldest = _kept.Dequeue();
			_done.Remove(oldest);
			_asked.Remove(oldest);
		}
		_port.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
		figure.QueueFree();
		_busy = false;
	}

	/// <summary>Has a horse sit for its portrait. No two hold their heads quite alike.</summary>
	private void Sit(HorseFigure figure, HorseLook look)
	{
		figure.Halter();
		var own = Coats.Own(look).X;
		figure.Show(new Moment { Idle = 0.5 + own * 2, Reach = -0.06f + 0.16f * own });
		_camera.Fov = 9.0f;
		var middle = new Vector3(-0.02f, 1.725f * figure.Height, 1.036f * figure.Height);
		_camera.LookAtFromPosition(middle + Daylight.Toward(-56, 1) * 7.4f, middle);
		_window.Position = figure.Eye + new Vector3(0, -0.03f, 0) + ToWindow * 5;
		// A pale coat throws back more light than the eye likes.
		_window.LightEnergy = look.Coat switch { Coat.Grey => 6.2f, Coat.Roan => 8, Coat.Black or Coat.DarkBay => 12, _ => 9.5f };
		var (dark, light) = Cloth(look);
		_cloth.SetShaderParameter("dark", dark);
		_cloth.SetShaderParameter("light", light);
		_cloth.SetShaderParameter("own", own);
		// The cloth fills the picture.
		var high = 2 * Mathf.Tan(Mathf.DegToRad(_camera.Fov / 2)) * 9 * 1.02f;
		_backdrop.Scale = new Vector3(high * Canvas.X / Canvas.Y, high, 1);
		_brush.SetShaderParameter("focus", _camera.UnprojectPosition(figure.Eye) / Canvas);
	}
}
