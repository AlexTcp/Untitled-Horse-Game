using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>Everything written over the race: title, clock, running order, map, the caller's words and the controls.</summary>
public partial class RaceHud : Control
{
	private RaceShow _show;
	private RaceView _view;
	private RaceOrder _order;
	private RunningOrder _strip;
	private TrackMap _map;
	private ClockBoard _clock;
	private OwnLabels _labels;
	private Label _call;
	private PanelContainer _callBox;
	private Button _pause, _camera;
	private readonly List<(double Speed, Button Button)> _speeds = [];
	private Control _running, _working, _result;
	private List<Line> _lines;

	public static RaceHud Create(RaceView view, RaceShow show, RaceField field, RaceOrder order)
	{
		var hud = new RaceHud { _view = view, _show = show, _order = order, MouseFilter = MouseFilterEnum.Ignore };
		hud._lines = Caller.Call(show);
		hud._labels = OwnLabels.Create(show, field, order).Cover();
		hud._running = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover();
		hud.AddChild(hud._labels);
		hud.AddChild(hud._running);

		var title = Lay.Panel(Skin.Box(Skin.Paper, 4, Skin.Brass, 2, 12, 8), Lay.Column(-2, Skin.Text(show.Title, Skin.Title, 24, Skin.Green), Skin.Text($"{show.Track}.  {show.Terms}", Skin.Data, 18, Skin.InkSoft)));
		hud._running.AddChild(title.Place(0, 0, 0, 0, 24, 20));
		hud._running.AddChild(hud._working = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
		hud._clock = ClockBoard.Create(show).Place(1, 0, 1, 0, -24, 20, -24);
		hud._clock.GrowHorizontal = GrowDirection.Begin;
		hud._working.AddChild(hud._clock);

		hud._strip = RunningOrder.Create(show, order).Place(0, 1, 1, 1, 24, -76, -24, -20);
		hud._working.AddChild(hud._strip);
		hud._map = TrackMap.Create(show, new Vector2(250, 138)).Place(0, 1, 0, 1, 24, -226, 274, -88);
		hud._working.AddChild(hud._map);

		hud._call = Skin.Text("", Skin.TitleItalic, 25, Skin.Paper, HorizontalAlignment.Center);
		hud._callBox = Lay.Panel(Skin.Box(new Color(Skin.GreenDeep, 0.82f), 4, null, 1, 10), hud._call).Place(0.5f, 1, 0.5f, 1, 0, -176, 0, -132);
		hud._callBox.GrowHorizontal = GrowDirection.Both;
		hud._callBox.MouseFilter = MouseFilterEnum.Ignore;
		hud._running.AddChild(hud._callBox);

		hud._working.AddChild(hud.Controls());
		return hud;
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
		row.Place(1, 1, 1, 1, -24, -122, -24, -88);
		row.GrowHorizontal = GrowDirection.Begin;
		return row;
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
		_working.Modulate = new Color(Colors.White, (float)Mathf.SmoothStep(-Director.ToTheGate, -Director.ToTheGate + 0.6, time));
		_strip.Update(delta, jump);
		_map.Update(now);
		_clock.Update(time, _order.Leader);
		_labels.QueueRedraw();
		var line = _lines.LastOrDefault(l => l.At <= time);
		_callBox.Visible = line != null && time < line.Until;
		if (line != null && _call.Text != line.Text)
			_call.Text = line.Text;
	}

	public bool ResultShown => _result != null;

	public void ShowResult(bool shown)
	{
		if (shown == ResultShown)
			return;
		_labels.Visible = _running.Visible = !shown;
		if (shown)
		{
			_result = ResultCard.Create(_show, _view.Replay, _view.Leave).Place(1, 0.5f, 1, 0.5f, -40, 0, -40);
			_result.GrowHorizontal = GrowDirection.Begin;
			_result.GrowVertical = GrowDirection.Both;
			AddChild(_result);
			return;
		}
		_result.QueueFree();
		_result = null;
	}
}
