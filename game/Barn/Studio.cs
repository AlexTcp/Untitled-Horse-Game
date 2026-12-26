using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HorseGame.App;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Figures;
using HorseGame.Lighting;
using HorseGame.Race;
using HorseGame.Race.Scenery;

namespace HorseGame.Barn;

using Environment = Godot.Environment;

public enum Shot
{
	/// <summary>A painted portrait: head and neck, lit from the side before a dark cloth.</summary>
	Head,
	/// <summary>The photo of a win, taken in the winner's circle.</summary>
	Win,
	/// <summary>The head as an engraver cuts it, for a family tree: ink that is still to be coloured, on nothing.</summary>
	Cut,
}

/// <summary>
/// Takes the pictures of horses that the pages show. Each is made once, a few frames after it is first asked for, and kept:
/// portraits from the 3D figure, the photo of a win where it was taken on the day, unless the player was there, and the
/// photo of a race for the evening's paper.
/// </summary>
public partial class Studio : Node
{
	private static Studio _it;

	private readonly Dictionary<string, ImageTexture> _done = [];
	private readonly Queue<(string Key, Func<Task<Image>> Take)> _waiting = [];
	private readonly HashSet<string> _asked = [];
	private SubViewport _port;
	private Camera3D _camera;
	private bool _busy;

	// The painter's room.
	private ShaderMaterial _cloth, _brush, _burin;
	private MeshInstance3D _backdrop;
	private SpotLight3D _window;
	private Environment _room;
	private static readonly Vector3 ToWindow = Daylight.Toward(-14, 36);

	/// <summary>Where a picture is gone over with the brush.</summary>
	private SubViewport _easel;

	/// <summary>Pictures kept. A page holds on to those it shows.</summary>
	private const int Keeps = 90;
	private readonly Queue<string> _kept = [];

	/// <summary>A portrait, in points.</summary>
	private static readonly Vector2I Canvas = new(512, 640);

	public override void _Ready()
	{
		_it = this;
		_port = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, Size = Canvas };
		AddChild(_port);
		_port.AddChild(_camera = new Camera3D { Current = true, Near = 0.1f, Far = 200 });
		FitTheRoom();
	}

	/// <summary>A dark room with one large window to the side, and a little light from behind that draws the crest and the ears.</summary>
	private void FitTheRoom()
	{
		_camera.Environment = _room = new Environment
		{
			BackgroundMode = Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = new Color("8f97a8"), AmbientLightEnergy = 0.22f,
			SsaoEnabled = true, SsaoRadius = 0.5f, SsaoIntensity = 1.6f,
		}.Finish();
		// It falls on the head. The neck comes out of the dark, and the shoulder stays in it.
		_port.AddChild(_window = new SpotLight3D { LightColor = new Color("ffe0b4"), SpotRange = 12, SpotAttenuation = 0.6f, SpotAngle = 9.2f, SpotAngleAttenuation = 1.25f, ShadowEnabled = true, ShadowNormalBias = 2, Basis = Basis.LookingAt(-ToWindow, Vector3.Up) });
		_port.AddChild(new DirectionalLight3D { LightColor = new Color("c9d6e8"), LightEnergy = 0.55f, ShadowEnabled = true, ShadowNormalBias = 3, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, DirectionalShadowMaxDistance = 12, Basis = Basis.LookingAt(-Daylight.Toward(150, 46), Vector3.Up) });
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
		if (shot == Shot.Cut)
			return Cut(horse.Name, horse.Look);
		var won = shot == Shot.Win ? horse.Lines.FindLast(l => l.Finish == 1 && l.StableWas == SeasonState.Mine && (week == 0 || l.Week == week)) : null;
		if (shot == Shot.Win && won == null)
			return null;
		// The looks belong to it: another barn may start from the same seed with other horses.
		return won != null ? _it.Ask(WinScene.KeyOf(Game.S, horse, won), () => _it.InTheCircle(horse, won)) : _it.Ask($"{Game.S.Seed}:{horse.Id}:{Coats.Own(horse.Look)}", () => _it.Portrait(horse));
	}

	/// <summary>The head of any horse as an engraver cuts it: white is ink. Null while there is none yet.</summary>
	public static Texture2D Cut(string name, HorseLook look) => _it?.Ask($"cut:{name}:{Coats.Own(look)}", () => _it.Engrave(look));

	/// <summary>A race as the paper shows it, with one of its horses in front. Null while there is no picture yet.</summary>
	/// <param name="key">What the picture is called: the same race and horse have the same name.</param>
	public static Texture2D Press(string key, Func<RaceShow> race, int horse) => _it?.Ask(key, () =>
	{
		// Most of them are printed in black alone.
		var show = race();
		return _it.AtTheRail(show, horse, PressPhoto.Print, coloured: show.Occasion >= 3);
	});

	/// <summary>
	/// A race for the album of one of its horses. Those of today are as they were recorded, the others are put together again
	/// from the charts. Null while there is no picture yet.
	/// </summary>
	/// <param name="large">To be looked at alone, not in a strip.</param>
	/// <param name="take">False only looks whether there is one.</param>
	public static Texture2D Race(Horse horse, RaceLine line, bool large, bool take = true)
	{
		if (_it == null)
			return null;
		var key = $"race:{Game.S.Seed}:{horse.Id}:{Coats.Own(horse.Look)}:{line.Week}:{line.Race}:{large}";
		if (!take)
			return _it._done.GetValueOrDefault(key);
		RaceShow Show() => Game.Engine.Outcomes.Values.FirstOrDefault(o => o.Recording != null && o.Race.Week == line.Week && o.Race.Number == line.Race && o.Lines.Contains(line)) is { } today ? RaceShow.From(Game.Engine, today) : Remembered.Of(Game.S, Game.Content, horse, line);
		return _it.Ask(key, () => _it.AtTheRail(Show(), horse.Id, large ? PressPhoto.Print : PressPhoto.Print * 2 / 5, coloured: line.Week > 0));
	}

	private Texture2D Ask(string key, Func<Task<Image>> take)
	{
		if (_done.TryGetValue(key, out var picture))
			return picture;
		if (_asked.Add(key))
			_waiting.Enqueue((key, take));
		return null;
	}

	/// <summary>A picture that somebody else has taken.</summary>
	public static void Keep(string key, Image picture)
	{
		if (_it == null)
			return;
		_it._asked.Add(key);
		_it.File(key, picture);
	}

	private void File(string key, Image image)
	{
		image.GenerateMipmaps();
		if (!_done.ContainsKey(key))
			_kept.Enqueue(key);
		_done[key] = ImageTexture.CreateFromImage(image);
		if (_kept.Count <= Keeps)
			return;
		var oldest = _kept.Dequeue();
		_done.Remove(oldest);
		_asked.Remove(oldest);
	}

	public override void _Process(double delta)
	{
		if (!_busy && _waiting.Count > 0 && DisplayServer.GetName() != "headless")
			Take();
	}

	private async void Take()
	{
		_busy = true;
		var (key, take) = _waiting.Dequeue();
		try
		{
			if (!_done.ContainsKey(key))
				File(key, await take());
		}
		finally
		{
			// One that does not come out keeps nobody else waiting.
			_busy = false;
		}
	}

	private async Task<Image> Portrait(Horse horse)
	{
		var figure = HorseFigure.Create(horse.Look);
		_port.AddChild(figure);
		Sit(figure, horse.Look);
		await Frames(_port, 3);
		await Frames(_easel, 2);
		figure.QueueFree();
		return _easel.GetTexture().GetImage();
	}

	/// <summary>The same head on the engraver's bench: before nothing at all, in plain light, and then cut in lines.</summary>
	private async Task<Image> Engrave(HorseLook look)
	{
		var figure = HorseFigure.Create(look);
		_port.AddChild(figure);
		Sit(figure, look);
		_burin ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Barn/burin.gdshader"), RenderPriority = 127 };
		_burin.SetShaderParameter("levels", look.Coat switch { Coat.Grey => new Vector2(0.16f, 0.72f), Coat.Roan => new Vector2(0.12f, 0.62f), Coat.Black => new Vector2(0.03f, 0.40f), Coat.DarkBay => new Vector2(0.04f, 0.46f), _ => new Vector2(0.06f, 0.56f) });
		var pass = new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(2, 2) }, MaterialOverride = _burin, ExtraCullMargin = 16384, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Position = new Vector3(0, 0, -1) };
		_camera.AddChild(pass);
		var (energy, angle) = (_window.LightEnergy, _window.SpotAngle);
		(_backdrop.Visible, _window.LightEnergy, _window.SpotAngle) = (false, 7, 16);
		_camera.Environment = new Environment { BackgroundMode = Environment.BGMode.Color, BackgroundColor = Colors.Black, AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = 0.30f };
		await Frames(_port, 3);
		var image = _port.GetTexture().GetImage();
		(_backdrop.Visible, _window.LightEnergy, _window.SpotAngle, _camera.Environment) = (true, energy, angle, _room);
		pass.QueueFree();
		figure.QueueFree();
		image.Convert(Image.Format.L8);
		return image;
	}

	/// <summary>To the track, on the day of the race.</summary>
	private async Task<Image> InTheCircle(Horse horse, RaceLine won)
	{
		var day = RaceShow.Before(Game.S, Game.Content, won);
		var place = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, Size = WinnersCircle.Print };
		AddChild(place);
		var track = Racetrack.Create(day);
		place.AddChild(track);
		var circle = WinnersCircle.Create(WinScene.Of(Game.S, horse, won, day), track);
		place.AddChild(circle);
		var camera = circle.Camera();
		place.AddChild(camera);
		circle.ShowAt(WinnersCircle.Flash);
		circle.Lit = true;
		track.GiveCup();
		track.ShowAt(0, null, 0.72f);
		track.SeenFrom(camera, 0);
		// The sky needs a moment longer until it lights everything.
		await Frames(place, 6);
		place.QueueFree();
		return place.GetTexture().GetImage();
	}

	private async Task<Image> AtTheRail(RaceShow race, int horse, Vector2I size, bool coloured)
	{
		var photo = await PressPhoto.Of(race, horse, async () => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame));
		AddChild(photo);
		photo.Appear(size, 0);
		photo.ShowAt(photo.Scene.Still, still: true);
		await Frames(photo, 6);
		photo.QueueFree();
		var image = photo.GetTexture().GetImage();
		if (!coloured)
			image.Convert(Image.Format.L8);
		return image;
	}

	/// <summary>Draws a viewport so many times. The first frame may still miss its shaders and shadows.</summary>
	private async Task Frames(SubViewport viewport, int count)
	{
		viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
		for (var i = 0; i < count; i++)
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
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
