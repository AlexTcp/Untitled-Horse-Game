using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>
/// Everything written over the race. It keeps out of the picture: a slim strip along the bottom edge, the course and the
/// clock in one corner, the caller's words without a box, and buttons that are only there while somebody moves the mouse.
/// </summary>
public partial class RaceHud : Control
{
	/// <summary>Seconds without mouse or keys after which the buttons and the title go.</summary>
	private const double Rest = 2.4;

	private RaceShow _show;
	private RaceView _view;
	private RaceOrder _order;
	private RunningOrder _strip;
	private TrackMap _map;
	private ClockBoard _clock;
	private OwnLabels _labels;
	private Label _call;
	private Button _pause, _camera;
	private readonly List<(double Speed, Button Button)> _speeds = [];
	private Control _running, _working, _title, _controls, _again, _result;
	private ParadeCard _parade;
	private List<Line> _lines;
	private double _idle, _time;
	private float _awake = 1;

	public static RaceHud Create(RaceView view, RaceShow show, RaceField field, RaceOrder order)
	{
		var hud = new RaceHud { _view = view, _show = show, _order = order, MouseFilter = MouseFilterEnum.Ignore };
		hud._lines = Caller.Call(show);
		hud._labels = OwnLabels.Create(show, field, order).Cover();
		hud._running = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover();
		hud.AddChild(hud._labels);
		hud.AddChild(hud._running);

		hud._running.AddChild(hud._title = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		hud._title.AddChild(Shade(0, 760, 250));
		hud._title.AddChild(Lay.Column(-2, Skin.Text(show.Title, Skin.Title, 32, Skin.Paper).OverPicture(), Skin.Text($"{show.Track}.  {show.Terms}", Skin.DataBold, 20, Skin.Paper).OverPicture()).Place(0, 0, 0, 0, 30, 16));

		hud._running.AddChild(hud._working = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		hud._working.AddChild(Shade(1, 620, 260));
		hud._clock = ClockBoard.Create(show).Place(1, 0, 1, 0, -30, 6, -30);
		hud._clock.GrowHorizontal = GrowDirection.Begin;
		hud._working.AddChild(hud._clock);
		hud._map = TrackMap.Create(show, new Vector2(232, 118)).Place(1, 0, 1, 0, -430, 6, -198, 124);
		hud._working.AddChild(hud._map);
		hud._strip = RunningOrder.Create(show, order).Place(0, 1, 1, 1, 0, -RunningOrder.Tall, 0, 0);
		hud._working.AddChild(hud._strip);

		hud._call = Skin.Text("", Skin.TitleItalic, 28, Skin.Paper, HorizontalAlignment.Center).OverPicture().Place(0, 1, 1, 1, 0, -106, 0, -62);
		hud._call.MouseFilter = MouseFilterEnum.Ignore;
		hud._running.AddChild(hud._call);

		hud._working.AddChild(hud._controls = hud.Controls());
		hud.AddChild(hud._again = Bars("The finish, once more", "Click to go on"));
		hud._again.Visible = false;
		if (field.Parade != null)
			hud._running.AddChild(hud._parade = ParadeCard.Create(show, field.Parade).Cover());
		return hud;
	}

	/// <summary>What stands over the finish when it is shown again, and over the winner's circle: two dark bars, as in a film, and what this is.</summary>
	public static Control Bars(string title, string hint)
	{
		var over = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover();
		over.AddChild(new ColorRect { Color = Skin.GreenDeep, MouseFilter = MouseFilterEnum.Ignore }.Place(0, 0, 1, 0, 0, 0, 0, 50));
		over.AddChild(new ColorRect { Color = Skin.GreenDeep, MouseFilter = MouseFilterEnum.Ignore }.Place(0, 1, 1, 1, 0, -50, 0, 0));
		over.AddChild(Skin.Text(title, Skin.TitleItalic, 27, Skin.Paper).Place(0, 0, 0, 0, 30, 4, 0, 46));
		over.AddChild(Skin.Text(hint, Skin.Data, 19, Skin.BrassLight, HorizontalAlignment.Right).Place(1, 1, 1, 1, -330, -46, -30, -4));
		return over;
	}

	/// <summary>A corner of the picture in shade, so that light letters stand out against a bright sky.</summary>
	public static TextureRect Shade(int right, float wide, float high)
	{
		var fade = new Gradient { Offsets = [0, 0.45f, 1], Colors = [new Color(Skin.GreenDeep, 0.70f), new Color(Skin.GreenDeep, 0.36f), new Color(Skin.GreenDeep, 0)] };
		var texture = new GradientTexture2D { Gradient = fade, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(right, 0), FillTo = new Vector2(right, 1), Width = 128, Height = 64 };
		var shade = new TextureRect { Texture = texture, MouseFilter = MouseFilterEnum.Ignore, StretchMode = TextureRect.StretchModeEnum.Scale, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
		return right == 0 ? shade.Place(0, 0, 0, 0, 0, 0, wide, high) : shade.Place(1, 0, 1, 0, -wide, 0, 0, high);
	}

	private Control Controls()
	{
		_pause = Buttons.Make("Pause", _view.TogglePause, Theming.Choice, hint: "Space");
		_pause.ToggleMode = true;
		var row = Lay.Row(4, _pause);
		foreach (var speed in new[] { 1, 2, 4 })
		{
			var button = Buttons.Make($"{speed}x", () => _view.Speed = speed, Theming.Choice, hint: $"Key {speed}");
			button.ToggleMode = true;
			_speeds.Add((speed, button));
			row.AddChild(button);
		}
		row.AddChild(Buttons.Make("To the end", _view.SkipToEnd, Theming.Choice, hint: "Tab"));
		row.AddChild(Buttons.Make("Replay", _view.Replay, Theming.Choice, hint: "R"));
		row.AddChild(_camera = Buttons.Make("", _view.NextCamera, Theming.Choice, hint: "C"));
		// The keys work everywhere, so no button takes the focus from them.
		foreach (var button in row.GetChildren().OfType<Button>())
			button.FocusMode = FocusModeEnum.None;
		row.Place(1, 1, 1, 1, -24, -148, -24, -114);
		row.GrowHorizontal = GrowDirection.Begin;
		return row;
	}

	public override void _Input(InputEvent happened)
	{
		if (happened is InputEventMouseMotion { Relative: var moved } && moved.LengthSquared() > 1 || happened is InputEventMouseButton or InputEventScreenTouch or InputEventKey { Pressed: true })
			_idle = 0;
	}

	public override void _Process(double delta)
	{
		_idle += delta;
		var awake = _idle < Rest || _view.Paused;
		_awake = Mathf.MoveToward(_awake, awake ? 1 : 0, (float)delta * (awake ? 7 : 1.8f));
		_controls.Modulate = new Color(Colors.White, _awake);
		// The title is read before the start. After that it comes back together with the buttons.
		_title.Modulate = new Color(Colors.White, Math.Max(_awake, 1 - (float)Mathf.SmoothStep(-1.0, 0.0, _time)));
	}

	public void ShowControls()
	{
		_pause.SetPressedNoSignal(_view.Paused);
		foreach (var (speed, button) in _speeds)
			button.SetPressedNoSignal(!_view.Paused && speed == _view.Speed);
		_camera.Text = _view.Camera switch { CameraChoice.MyHorse => "Camera: My horse", CameraChoice.Overhead => "Camera: Overhead", _ => "Camera: Broadcast" };
	}

	/// <param name="jump">The time did not run on from the last call: nothing slides into place.</param>
	public void Update(double time, Stance[] now, double delta, bool jump)
	{
		_time = time;
		_working.Modulate = new Color(Colors.White, (float)Mathf.SmoothStep(-Director.ToTheGate, -Director.ToTheGate + 0.6, time));
		_parade?.ShowAt(time);
		_strip.Update(delta, jump);
		_map.Update(now);
		_clock.Update(time, _order.Leader);
		_labels.QueueRedraw();
		var line = _lines.LastOrDefault(l => l.At <= time);
		if (line != null && _call.Text != line.Text)
			_call.Text = line.Text;
		_call.Modulate = new Color(Colors.White, line == null ? 0 : (float)(Mathf.SmoothStep(line.At, line.At + 0.2, time) * (1 - Mathf.SmoothStep(line.Until - 0.35, line.Until, time))));
	}

	/// <summary>The finish is being shown again: nothing but that is on the screen.</summary>
	public void ShowAgain(bool shown)
	{
		_again.Visible = shown;
		_labels.Visible = _running.Visible = !shown && !ResultShown;
	}

	public bool ResultShown => _result != null;

	public void ShowResult(bool shown)
	{
		if (shown == ResultShown)
			return;
		_labels.Visible = _running.Visible = !shown;
		if (shown)
		{
			_result = ResultCard.Create(_show, _view.Replay, _view.Leave, _view.GoToTheCircle).Place(1, 0.5f, 1, 0.5f, -40, 0, -40);
			_result.GrowHorizontal = GrowDirection.Begin;
			_result.GrowVertical = GrowDirection.Both;
			AddChild(_result);
			return;
		}
		_result.QueueFree();
		_result = null;
	}
}
