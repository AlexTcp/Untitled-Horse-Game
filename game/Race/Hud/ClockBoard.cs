using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>The clock with the fractions as they are run, and how far there is to go.</summary>
public partial class ClockBoard : VBoxContainer
{
	private RaceShow _show;
	private Label _time, _toGo;
	private readonly List<(double At, Control Shown)> _calls = [];
	private double _final, _finish;

	public static ClockBoard Create(RaceShow show)
	{
		var recording = show.Recording;
		var board = new ClockBoard { _show = show, MouseFilter = MouseFilterEnum.Ignore };
		board.AddThemeConstantOverride("separation", -4);
		board._time = Skin.Text("0:00.0", Skin.DataBold, 50, Skin.Paper, HorizontalAlignment.Right).OverPicture();
		board._toGo = Skin.Text("", Skin.DataBold, 21, Skin.Paper, HorizontalAlignment.Right).OverPicture();
		var fractions = Lay.Row(12);
		fractions.Alignment = AlignmentMode.End;
		foreach (var call in recording.Events)
		{
			if (call.Kind != RaceEventKind.Call)
				continue;
			// Calls come at every quarter mile and at the eighth pole.
			var quarters = recording.At(call.Value + recording.ClockStart, call.Runner).S / (2 * Units.Furlong);
			var whole = (int)Math.Round(quarters);
			var name = Math.Abs(quarters - whole) > 0.1 ? "Stretch" : whole % 4 == 0 ? "Mile" : new[] { "", "1/4", "1/2", "3/4" }[whole % 4];
			var shown = Lay.Row(4, Skin.Text(name, Skin.Data, 16, Skin.BrassLight).OverPicture(), Skin.Text(Units.Time(call.Value), Skin.DataBold, 17, Skin.Paper).OverPicture());
			fractions.AddChild(shown);
			board._calls.Add((call.Value + recording.ClockStart, shown));
		}
		board._final = show.Result.FinalTime;
		board._finish = show.Result.FinalTime + recording.ClockStart;
		foreach (var part in new Control[] { board._time, board._toGo, fractions })
			board.AddChild(part);
		return board;
	}

	/// <param name="leader">Metres the leader has run.</param>
	public void Update(double time, double leader)
	{
		var official = Math.Clamp(time - _show.Recording.ClockStart, 0, _final);
		_time.Text = time >= _finish ? Units.Time(_final) : $"{(int)official / 60}:{official % 60:00.0}";
		// The last two are enough: more would run into the map, and the caller has read out the others.
		var called = _calls.FindAll(c => time >= c.At).Count;
		for (var i = 0; i < _calls.Count; i++)
			_calls[i].Shown.Visible = i < called && i >= called - 2;
		var path = _show.Recording.Path;
		var left = (path.Distance - leader) / Units.Furlong;
		// A race of eight and a half begins with that, then whole furlongs count down.
		var poles = Math.Ceiling(left) <= path.Furlongs ? $"{Math.Ceiling(left)}" : path.Furlongs % 1 > 0 ? $"{(int)path.Furlongs}½" : $"{path.Furlongs}";
		_toGo.Text = time < 0 ? "In the gate" : left <= 0 ? "Final time" : left <= 1 ? "Final furlong" : $"{poles} furlongs to go";
	}
}
