using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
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
	/// <summary>Seconds the field stands in the gate before the start.</summary>
	private const double InTheGate = 5;

	/// <summary>Seconds after the winner until the result comes up.</summary>
	private const double UntilOfficial = 7.5;

	/// <summary>The player has seen enough.</summary>
	public event Action Done;

	/// <summary>Moments for sound: "bell", "gates", "roar", "wire", "photo", "result".</summary>
	public event Action<string> Cue;

	/// <summary>0 to 1, for a sound layer: how loud the hooves are where the camera is, and the crowd.</summary>
	public float HoofLevel { get; private set; }
	public float CrowdLevel { get; private set; }

	/// <summary>Seconds since the gate opened, below 0 before. The race clock starts a little later.</summary>
	public double Time { get; private set; } = -InTheGate;

	private double _speed = 1;
	private bool _paused;
	private CameraChoice _choice;
	private RaceShow _show;
	private RaceField _field;
	private Racetrack _track;
	private Director _director;
	private Camera3D _camera;
	private RaceHud _hud;
	private readonly List<(double At, string Name)> _cues = [];
	private double _wire;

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
		world.AddChild(_camera = new Camera3D { Name = "Camera", Near = 0.15f, Far = 1800, Current = true });
		_field.ShowAt(Time);
		// The player's own camera follows the best placed of the player's horses, or the winner.
		var mine = _show.Result.Runners.Find(r => _show.Runners[r.Index].Mine) ?? _show.Result.Runners[0];
		_director = new Director(_show, _field, mine.Index);
		AddChild(_hud = RaceHud.Create(this, _show, _field).Cover());
		_cues.AddRange([(0, "bell"), (0, "gates"), (TurnForHome(), "roar"), (_wire, "wire"), (_wire + UntilOfficial, "result")]);
		_hud.ShowControls();
		Seek(Time);
	}

	/// <summary>When the leader enters the stretch.</summary>
	private double TurnForHome()
	{
		var recording = _show.Recording;
		var i = recording.Frames.FindIndex(f => f.Max(r => r.S) >= recording.Path.StretchStart);
		return i * RaceRecording.FrameTime;
	}

	public override void _Process(double delta)
	{
		if (_paused)
			return;
		var before = Time;
		Time += delta * _speed;
		foreach (var (at, name) in _cues)
			if (before < at && at <= Time)
				Cue?.Invoke(name);
		Render(delta, false);
	}

	/// <summary>Shows the race at any moment. No cues sound on the way.</summary>
	public void Seek(double time)
	{
		Time = Math.Max(-InTheGate, time);
		Render(0, true);
	}

	private void Render(double delta, bool jump)
	{
		_field.ShowAt(Time);
		var view = _director.Look(Time, _choice);
		_camera.Fov = view.Fov;
		_camera.LookAtFromPosition(view.Eye, view.Target);
		_hud.Update(Time, _field.Now, delta, jump);
		_hud.ShowResult(Time >= _wire + UntilOfficial);
	}

	public void TogglePause() => Paused = !Paused;

	public void Replay()
	{
		Speed = 1;
		Seek(-1.5);
	}

	public void SkipToEnd() => Seek(_wire + UntilOfficial);

	public void NextCamera() => Camera = (CameraChoice)(((int)Camera + 1) % 3);

	public void Leave() => Done?.Invoke();

	public override void _UnhandledKeyInput(InputEvent input)
	{
		if (input is not InputEventKey { Pressed: true, Echo: false } key)
			return;
		switch (key.Keycode)
		{
			case Key.Space: TogglePause(); break;
			case Key.Key1: Speed = 1; break;
			case Key.Key2: Speed = 2; break;
			case Key.Key4: Speed = 4; break;
			case Key.Tab: SkipToEnd(); break;
			case Key.C: NextCamera(); break;
			case Key.R: Replay(); break;
			case Key.Enter when _hud.ResultShown: Leave(); break;
			case Key.Escape:
				if (_hud.ResultShown)
					Leave();
				else
					SkipToEnd();
				break;
			default: return;
		}
		GetViewport().SetInputAsHandled();
	}
}
