using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Barn;
using HorseGame.Core.Racing;
using HorseGame.Race.Hud;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Race;

/// <summary>
/// Shows a race that has been run: the track, the horses, the cameras and the words over them. It plays the recording and
/// decides nothing. Its only clock is <see cref="Time"/>, and everything on the screen follows from it.
/// </summary>
public partial class RaceView : Control
{
	/// <summary>Seconds before the start at which the picture begins: first the stand, then the field in the gate.</summary>
	private double Opening => Director.ToTheGate + 3.4 + (_field?.Parade?.Length ?? 0);

	/// <summary>Seconds after the winner until the result comes up.</summary>
	private const double UntilOfficial = 7.5;

	/// <summary>The strides that are shown a second time, slowly and from the other side: seconds from the wire.</summary>
	private const double AgainFrom = -1.30, AgainUntil = 0.46;

	/// <summary>The player has seen enough.</summary>
	public event Action Done;

	/// <summary>Moments for sound: "bell", "gates", "roar", "wire", "photo", "result".</summary>
	public event Action<string> Cue;

	/// <summary>How loud the hooves are where the camera is, 0 to 1. Nothing sounds during a pause.</summary>
	public float HoofLevel => _paused ? 0 : _hooves;

	/// <summary>How loud the crowd is, 0 to 1.</summary>
	public float CrowdLevel { get; private set; }

	/// <summary>Seconds since the gate opened, below 0 before. The race clock starts a little later.</summary>
	public double Time { get; private set; }

	private double _speed = 1;
	private bool _paused;
	private float _hooves;
	private CameraChoice _choice;
	private RaceShow _show;
	private RaceField _field;
	private Kickback _kickback;
	private Racetrack _track;
	private Life _life;
	private Director _director;
	private Camera3D _camera;
	private DirectionalLight3D _fill;
	private RaceHud _hud;
	private RaceOrder _order;
	private Mood _mood;
	private Photo _photo;
	private Wipe _wipe;
	private CameraAttributesPractical _lens;

	/// <summary>The moment of the race that is being shown once more, below 0 when none is.</summary>
	private double _again = -1;
	private readonly List<(double At, string Name)> _cues = [];
	private double _wire;

	/// <summary>When a finish is close, the time between which its last strides are slowed.</summary>
	private (double From, double Until) _close = (double.MaxValue, double.MaxValue);

	// The winner's circle, when the player has won: seconds since they came in, below 0 while the race is shown.
	private double _won = -1;
	private WinnersCircle _circle;
	private WinPrint _print;
	private SubViewport _plate;

	/// <summary>Frames until the picture is taken. It takes a few until everything in it is drawn as it should be.</summary>
	private int _exposing;

	/// <summary>Before anything is shown the horses pose on the wire for the photo. It takes some frames until they are drawn that way.</summary>
	private int _posing;

	public static RaceView Create(RaceShow show) => new RaceView { Name = "RaceView", _show = show, MouseFilter = MouseFilterEnum.Ignore }.Cover();

	/// <summary>1, 2 or 4 times as fast as life. Choosing a speed also ends a pause.</summary>
	public double Speed
	{
		get => _speed;
		set
		{
			(_speed, _paused) = (value, false);
			_hud?.ShowControls();
		}
	}

	public bool Paused
	{
		get => _paused;
		set
		{
			_paused = value;
			_hud?.ShowControls();
		}
	}

	public CameraChoice Camera
	{
		get => _choice;
		set
		{
			_choice = value;
			_hud?.ShowControls();
		}
	}

	public override void _Ready()
	{
		_wire = _show.Result.FinalTime + _show.Recording.ClockStart;
		var world = new Node3D { Name = "World" };
		AddChild(world);
		world.AddChild(_track = Racetrack.Create(_show));
		world.AddChild(_field = RaceField.Create(_show));
		world.AddChild(_kickback = Kickback.Create(_show, _field, _track));
		world.AddChild(_life = Life.Create(_show, _field, _track));
		var (light, dark) = _track.Soil(_show.Recording.Path.Course.Surface);
		_field.Earth(dark.Lerp(light, 0.22f));
		world.AddChild(_camera = new Camera3D { Name = "Camera", Near = 0.15f, Far = 1800, Current = true });
		// Where the sun stands behind the horses as they are seen, a soft light from the camera keeps their coats and silks alive.
		world.AddChild(_fill = new DirectionalLight3D { Name = "Fill", LightColor = new Color("fff4e2"), LightSpecular = 0.25f, LightCullMask = RaceField.Layer, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly });
		_field.ShowAt(_wire);
		// The player's own camera follows the best placed of the player's horses, or the winner.
		var results = _show.Result.Runners;
		var mine = results.Find(r => _show.Runners[r.Index].Mine) ?? results[0];
		(_director, _order, _mood) = (new Director(_show, _field, _track, mine.Index, _life.Between), new RaceOrder(_show), new Mood(_show));
		AddChild(_hud = RaceHud.Create(this, _show, _field, _order).Cover());
		_cues.AddRange([(0, "bell"), (0, "gates"), (TurnForHome(), "roar"), (_wire, "wire"), (Official, "result")]);
		if (results.Count > 1 && results[1].Behind < 0.5)
			_close = (_wire - 1.2, results[1].Time + _show.Recording.ClockStart + 0.5);
		if (Photo.Taken(_show))
		{
			_cues.Add((_wire + Photo.Up, "photo"));
			var line = _track.WireAt(0);
			_photo = Photo.Create(_show, line, (float)Math.Max(_field.Now[results[0].Index].Across, _field.Now[results[1].Index].Across)).Place(0, 0.5f, 0, 0.5f, 40, -28, 40, -28);
			_photo.GrowVertical = GrowDirection.Both;
			AddChild(_photo);
			_posing = 3;
		}
		if (_show.Win != null)
			SetUpTheCircle(world);
		_hud.ShowControls();
		AddChild(_wipe = Wipe.Create());
		// In slow motion the stand is a little out of focus, and the horses stand out from it.
		_lens = new CameraAttributesPractical { DofBlurFarEnabled = true, DofBlurFarTransition = 26, DofBlurAmount = 0.045f };
		Seek(-Opening);
	}

	/// <summary>When the finish is shown again: once the winner is past, but before a photo goes up.</summary>
	private double AgainAt => _wire + (Photo.Taken(_show) ? Photo.Up - 0.4 : 2.4);

	/// <summary>When the result is official. A photo has to be looked at first.</summary>
	private double Official => _wire + (Photo.Taken(_show) ? UntilOfficial + 2 : UntilOfficial);

	/// <summary>When the leader enters the stretch.</summary>
	private double TurnForHome()
	{
		var recording = _show.Recording;
		var i = recording.Frames.FindIndex(f => f.Max(r => r.S) >= recording.Path.StretchStart);
		return i * RaceRecording.FrameTime;
	}

	public override void _Process(double delta)
	{
		if (_posing > 0)
		{
			// The camera looks at the gate meanwhile.
			if (--_posing == 1)
				_photo.Take();
			if (_posing == 0)
				Render(0, true);
			return;
		}
		if (_paused)
			return;
		_wipe.Step(delta);
		if (_won >= 0)
		{
			InTheCircle(delta);
			return;
		}
		if (_again >= 0)
		{
			// Slower and slower toward the wire.
			var before_ = _again;
			_again += delta * Math.Min(_speed, 2) * Mathf.Lerp(0.62, 0.27, Mathf.SmoothStep(_wire - 1.2, _wire - 0.35, _again));
			if (before_ < _wire && _wire <= _again)
				Cue?.Invoke("photo");
			if (_again >= _wire + AgainUntil)
				GoOn();
			Render(delta, false);
			return;
		}
		var before = Time;
		Time += delta * _speed * Pace(Time);
		foreach (var (at, name) in _cues)
			if (before < at && at <= Time)
				Cue?.Invoke(name);
		if (before < AgainAt && AgainAt <= Time && _speed < 4 && !_wipe.Busy)
			_wipe.Run(() => Again(AgainFrom));
		Render(delta, false);
	}

	/// <summary>Shows the finish again, from so many seconds after the wire (below 0: before it).</summary>
	public void Again(double from)
	{
		_again = _wire + from;
		_hud.ShowAgain(true);
		Render(0, true);
	}

	/// <summary>On to the gate, or back to the race where it was left.</summary>
	private void GoOn()
	{
		if (!_wipe.Busy)
			_wipe.Run(() => Seek(Math.Max(Time, -Director.ToTheGate)));
	}

	/// <summary>The last strides of a close finish go by at a third of the pace.</summary>
	private double Pace(double time) => 1 - 0.68 * Mathf.SmoothStep(_close.From, _close.From + 0.35, time) * (1 - Mathf.SmoothStep(_close.Until - 0.35, _close.Until, time));

	/// <summary>Shows the race at any moment. No cues sound on the way.</summary>
	public void Seek(double time)
	{
		(Time, _again) = (Math.Max(-Opening, time), -1);
		if (_won >= 0)
			Among(false);
		if (time < -Director.ToTheGate || time >= Official)
			_wipe.Stop();
		_hud.ShowAgain(false);
		Render(0, true);
	}

	private void Render(double delta, bool jump)
	{
		// The moment on the screen: a little of the race is shown a second time.
		var now = _again >= 0 ? _again : Time;
		if (_posing == 0)
		{
			_field.ShowAt(now);
			_kickback.ShowAt(now);
		}
		_order.Update(now);
		var mood = _mood.At(now);
		_track.ShowAt(now, _order, mood);
		var view = _again >= 0 ? _director.Again(now) : _director.Look(now, _choice);
		_camera.Fov = view.Fov;
		_camera.LookAtFromPosition(view.Eye, view.Target);
		_camera.Attributes = _again >= 0 || Parading ? _lens : null;
		_lens.DofBlurFarDistance = view.Eye.DistanceTo(view.Target) + 9;
		// The result covers the right of the screen: the horses move over to the middle of the rest.
		var aside = 0.3f * (float)Mathf.SmoothStep(Official - 1.5, Official + 0.5, Time);
		_camera.RotateObjectLocal(Vector3.Down, Mathf.Atan(aside * Mathf.Tan(Mathf.DegToRad(view.Fov) / 2) * Size.X / Size.Y));
		_track.SeenFrom(_camera, now);
		_life.ShowAt(now, view.Eye);
		LightFromTheCamera(view.Eye);
		_hud.Update(now, _field.Now, delta, jump);
		_hud.ShowResult(_again < 0 && Time >= Official);
		_photo?.ShowAt(_again < 0 && Time < Official ? Time - _wire : -1);
		(_hooves, CrowdLevel) = (_again >= 0 ? 0 : Hooves(view.Eye), mood * (0.55f + 0.15f * _show.Occasion) * (_again >= 0 ? 0.6f : 1));
	}

	private void LightFromTheCamera(Vector3 eye)
	{
		_fill.Position = eye;
		_fill.Basis = _camera.Basis * new Basis(Vector3.Right, -0.35f);
		_fill.LightEnergy = Mathf.Lerp(_show.Rain ? 0.65f : 0.40f, 0.08f, Mathf.Clamp(_camera.Basis.Z.Dot(_track.ToSun) * 1.6f, 0, 1));
	}

	/// <summary>How loud the hooves are at the camera: every horse adds to it by its speed, and less with distance.</summary>
	private float Hooves(Vector3 ear)
	{
		var silence = 1f;
		foreach (var horse in _field.Now)
		{
			var far = ear.DistanceTo(_field.Spot(horse)) / 14;
			silence *= 1 - 0.75f * Math.Min(1, horse.Speed / 16) / (1 + far * far);
		}
		return 1 - silence;
	}

	public void TogglePause() => Paused = !Paused;

	public void Replay()
	{
		Speed = 1;
		Seek(-1.5);
	}

	public void SkipToEnd() => Seek(Official);

	public void NextCamera() => Camera = (CameraChoice)(((int)Camera + 1) % 3);

	public void Leave() => Done?.Invoke();

	// ---- The winner's circle ----

	private void SetUpTheCircle(Node3D world)
	{
		world.AddChild(_circle = WinnersCircle.Create(_show.Win, _track));
		_circle.Visible = false;
		AddChild(_plate = new SubViewport { Size = WinnersCircle.Print, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled });
		_plate.AddChild(_circle.Camera());
		AddChild(_print = WinPrint.Create(_show, _plate.GetTexture(), Leave).Cover());
	}

	/// <summary>From the result to where the winner is led in.</summary>
	public void GoToTheCircle()
	{
		_paused = false;
		if (!_wipe.Busy)
			_wipe.Run(() => Circle(0));
	}

	/// <summary>Shows any moment in the winner's circle, by the seconds since they came in.</summary>
	public void Circle(double time)
	{
		if (_circle == null)
			return;
		if (_won < 0)
			Among(true);
		(_won, _exposing) = (time, 0);
		if (time >= WinnersCircle.Flash)
			Press();
		RenderCircle();
	}

	/// <summary>Changes between the race and the winner's circle.</summary>
	private void Among(bool circle)
	{
		_won = circle ? 0 : -1;
		_field.Visible = _kickback.Visible = _life.Visible = _hud.Visible = !circle;
		_circle.Visible = _print.Visible = circle;
		if (circle)
			_track.GiveCup();
	}

	/// <summary>The photographer presses the button.</summary>
	private void Press()
	{
		(_exposing, _circle.Lit, _fill.Visible) = (4, true, false);
		_plate.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
		Cue?.Invoke("photo");
	}

	private void InTheCircle(double delta)
	{
		// Nobody moves while the picture is taken.
		if (_exposing > 0)
		{
			if (--_exposing == 0)
			{
				_plate.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
				(_circle.Lit, _fill.Visible) = (false, true);
				Studio.Keep(_show.Win.Key, _plate.GetTexture().GetImage());
			}
			return;
		}
		var before = _won;
		_won += delta;
		if (before < WinnersCircle.Flash && WinnersCircle.Flash <= _won)
		{
			_won = WinnersCircle.Flash;
			Press();
		}
		RenderCircle();
	}

	private void RenderCircle()
	{
		_circle.ShowAt(_won);
		var now = Math.Max(Time, Official) + _won;
		_track.ShowAt(now, _order, 0.72f);
		var view = _circle.Look(_won);
		_camera.Fov = view.Fov;
		_camera.LookAtFromPosition(view.Eye, view.Target);
		_camera.Attributes = _lens;
		_lens.DofBlurFarDistance = view.Eye.DistanceTo(view.Target) + 3.5f;
		_track.SeenFrom(_camera, now);
		LightFromTheCamera(view.Eye);
		_print.ShowAt(_won - WinnersCircle.Flash);
		(_hooves, CrowdLevel) = (0, 0.34f + 0.10f * _show.Occasion);
	}

	/// <summary>The runners are walking past the stand, or are about to.</summary>
	private bool Parading => _field.Parade != null && Time < -Director.ToTheGate;

	/// <summary>A click anywhere ends the parade or the slow motion. Nothing else can be clicked while they run.</summary>
	public override void _Input(InputEvent input)
	{
		if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
			return;
		if (_won is >= 0 and < WinnersCircle.Flash && !_wipe.Busy)
		{
			Circle(WinnersCircle.Flash);
			GetViewport().SetInputAsHandled();
			return;
		}
		if (_again < 0 && !Parading)
			return;
		GoOn();
		GetViewport().SetInputAsHandled();
	}

	public override void _UnhandledKeyInput(InputEvent input)
	{
		if (input is not InputEventKey { Pressed: true, Echo: false } key)
			return;
		if (_won >= 0)
		{
			if (key.Keycode is not (Key.Space or Key.Enter or Key.Escape) || _wipe.Busy)
				return;
			if (_won < WinnersCircle.Flash)
				Circle(WinnersCircle.Flash);
			else
				Leave();
			GetViewport().SetInputAsHandled();
			return;
		}
		if ((_again >= 0 || Parading) && key.Keycode is Key.Space or Key.Enter or Key.Escape)
		{
			GoOn();
			GetViewport().SetInputAsHandled();
			return;
		}
		switch (key.Keycode)
		{
			case Key.Space: TogglePause(); break;
			case Key.Key1: Speed = 1; break;
			case Key.Key2: Speed = 2; break;
			case Key.Key4: Speed = 4; break;
			case Key.Tab: SkipToEnd(); break;
			case Key.C: NextCamera(); break;
			case Key.R: Replay(); break;
			case Key.Enter when _hud.ResultShown:
				if (_circle != null)
					GoToTheCircle();
				else
					Leave();
				break;
			case Key.Escape:
				if (_hud.ResultShown)
					Leave();
				else
					TogglePause();
				break;
			default: return;
		}
		GetViewport().SetInputAsHandled();
	}
}
