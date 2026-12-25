using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>The clock with the fractions as they are run, and how far there is to go.</summary>
public partial class ClockBoard : PanelContainer
{
	private RaceShow _show;
	private Label _time, _toGo;
	private readonly List<(double At, Label Label)> _calls = [];
	private double _final, _finish;

	public static ClockBoard Create(RaceShow show)
	{
		var recording = show.Recording;
		var board = new ClockBoard { _show = show, MouseFilter = MouseFilterEnum.Ignore };
		board.AddThemeStyleboxOverride("panel", Skin.Box(Skin.GreenDeep, 4, Skin.Brass, 2, 12, 8));
		board._time = Skin.Text("0:00.0", Skin.DataBold, 46, Skin.Paper, HorizontalAlignment.Right).Sized(150);
		board._toGo = Skin.Text("", Skin.Data, 19, Skin.BrassLight, HorizontalAlignment.Left).Sized(150);
		var fractions = Lay.Row(16);
		foreach (var call in recording.Events)
		{
			if (call.Kind != RaceEventKind.Call)
				continue;
			// Calls come at every quarter mile and at the eighth pole.
			var quarters = recording.At(call.Value + recording.ClockStart, call.Runner).S / (2 * Units.Furlong);
			var whole = (int)Math.Round(quarters);
			var name = Math.Abs(quarters - whole) > 0.1 ? "STRETCH" : whole % 4 == 0 ? "MILE" : new[] { "", "1/4", "1/2", "3/4" }[whole % 4];
			var figure = Skin.Text(Units.Time(call.Value), Skin.DataBold, 19, Skin.Paper);
			var column = Lay.Column(-4, Skin.Text(name, Skin.Data, 14, Skin.BrassLight), figure);
			fractions.AddChild(column);
			board._calls.Add((call.Value + recording.ClockStart, figure));
		}
		board._final = show.Result.FinalTime;
		board._finish = show.Result.FinalTime + recording.ClockStart;
		board.AddChild(Lay.Column(2, Lay.Row(14, board._toGo, Lay.Push(), board._time), fractions));
		return board;
	}

	/// <param name="leader">Metres the leader has run.</param>
	public void Update(double time, double leader)
	{
		var official = Math.Clamp(time - _show.Recording.ClockStart, 0, _final);
		_time.Text = time >= _finish ? Units.Time(_final) : $"{(int)official / 60}:{official % 60:00.0}";
		foreach (var (at, label) in _calls)
			label.Modulate = new Color(1, 1, 1, time >= at ? 1 : 0.0f);
		var path = _show.Recording.Path;
		var left = (path.Distance - leader) / Units.Furlong;
		// A race of eight and a half begins with that, then whole furlongs count down.
		var poles = Math.Ceiling(left) <= path.Furlongs ? $"{Math.Ceiling(left)}" : path.Furlongs % 1 > 0 ? $"{(int)path.Furlongs}½" : $"{path.Furlongs}";
		_toGo.Text = time < 0 ? "In the gate" : left <= 0 ? "Final time" : left <= 1 ? "Final furlong" : $"{poles} furlongs to go";
	}
}
