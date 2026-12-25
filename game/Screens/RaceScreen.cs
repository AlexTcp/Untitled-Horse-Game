using System;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Core.Racing;
using HorseGame.Race;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>One race from the gate to the result board, with its sounds. The pages of the season wait out of sight.</summary>
public partial class RaceScreen : Control
{
	private RaceShow _show;
	private Action _done;
	private RaceView _view;
	private string _ground;

	public static RaceScreen Of(RaceShow show, Surface surface, Action done) =>
		new RaceScreen { _show = show, _ground = show.Going is Going.Muddy or Going.Sloppy ? "wet" : surface == Surface.Turf ? "turf" : "dirt", _done = done }.Cover();

	public override void _Ready()
	{
		Sound.Ambience(_show.Rain ? "rain" : "track");
		Sound.Music("");
		_view = RaceView.Create(_show);
		_view.Cue += Hear;
		_view.Done += _done;
		AddChild(_view);
		_view.Speed = Settings.RaceSpeed;
		Sound.Play("call_to_post", 0.7f, 0);
	}

	private void Hear(string cue)
	{
		switch (cue)
		{
			case "bell": Sound.Play("gate_bell", 1, 0); break;
			case "roar": Sound.Play("crowd_cheer"); break;
			case "photo": Sound.Play("shutter"); break;
			case "result": Sound.Play(_show.Runners[_show.Result.Runners[0].Index].Mine ? "gold" : "bell_small"); break;
		}
	}

	public override void _Process(double delta) => Sound.Race(_view.HoofLevel, _view.CrowdLevel, _ground);

	public override void _ExitTree() => Sound.Race(0, 0, _ground);
}
