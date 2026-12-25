using System.Collections.Generic;
using Godot;
using HorseGame.App;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Figures;
using HorseGame.Ui;

namespace HorseGame.Barn;

public enum Shot
{
	/// <summary>Head and neck, for lists and tiles.</summary>
	Head,
	/// <summary>The whole horse from the side, as in a sales catalogue.</summary>
	Side,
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
	private DirectionalLight3D _sun;
	private Node3D _circle;
	private Label3D _sign;
	private bool _busy;

	public override void _Ready()
	{
		_it = this;
		_port = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, Size = new Vector2I(640, 480) };
		AddChild(_port);
		var sky = new ProceduralSkyMaterial
		{
			SkyTopColor = Color.FromHtml("#8FB4C4"), SkyHorizonColor = Color.FromHtml("#EBD9B4"), SkyCurve = 0.30f, GroundHorizonColor = Color.FromHtml("#DCC79A"), GroundBottomColor = Color.FromHtml("#8E9A6C"), GroundCurve = 0.05f, SunAngleMax = 1,
		};
		_port.AddChild(new WorldEnvironment
		{
			Environment = new Environment
			{
				BackgroundMode = Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = sky }, AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = Color.FromHtml("#C9D6DC"), AmbientLightEnergy = 0.55f,
				TonemapMode = Environment.ToneMapper.Linear, TonemapExposure = 1.1f,
			},
		});
		_sun = new DirectionalLight3D { LightColor = Color.FromHtml("#FFE9C6"), LightEnergy = 1.1f, ShadowEnabled = true, DirectionalShadowMaxDistance = 24, Basis = Basis.LookingAt(new Vector3(-0.75f, -0.72f, -0.55f), Vector3.Up) };
		_port.AddChild(_sun);
		var grass = new StandardMaterial3D { AlbedoColor = Color.FromHtml("#8AA562"), Roughness = 1 };
		_port.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(80, 80) }, MaterialOverride = grass });
		_port.AddChild(_camera = new Camera3D { Current = true, Near = 0.1f, Far = 200 });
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
		var key = $"{Game.S.Seed}:{horse.Id}:{horse.Blinkers}:{number}:{track}:{shot}";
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
		_port.Size = shot == Shot.Head ? new Vector2I(420, 320) : new Vector2I(840, 560);
		if (_circle != null)
			_circle.Visible = shot == Shot.Win;
		switch (shot)
		{
			case Shot.Head:
				figure.Play(Gait.Alert, 0);
				_camera.Fov = 17;
				_camera.LookAtFromPosition(new Vector3(3.3f, 2.0f, 4.3f), new Vector3(0, 1.86f * figure.Height, 1.02f));
				break;
			case Shot.Side:
				figure.Play(Gait.Stand, 0);
				_camera.Fov = 26;
				_camera.LookAtFromPosition(new Vector3(7.2f, 1.45f, 0.75f), new Vector3(0, 1.02f, 0.16f));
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
				figure.Tack(number, blinkers);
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
		var image = _port.GetTexture().GetImage();
		image.GenerateMipmaps();
		_done[key] = ImageTexture.CreateFromImage(image);
		_port.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
		figure.QueueFree();
		_busy = false;
	}
}
