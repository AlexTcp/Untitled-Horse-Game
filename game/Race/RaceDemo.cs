using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Bots;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Nature;
using HorseGame.Ui;

namespace HorseGame.Race;

/// <summary>
/// Plays a season up to one of its races and shows that race. Arguments after <c>--</c>, as name=value:
/// <c>seed</c>, <c>race</c> (the first, second, ... race with a horse of the player's), <c>at</c> (seconds after the
/// start), <c>camera</c> (broadcast, myhorse, overhead) and <c>pause</c>. The same field can be sent over any course with
/// <c>track</c>, <c>surface</c>, <c>furlongs</c>, <c>going</c>, <c>sky</c>, <c>rain</c>, <c>year</c> and <c>occasion</c>. With <c>win</c> and a
/// number the winner is the player's: another number, another picture in the winner's circle.
/// </summary>
public partial class RaceDemo : Node
{
	private Dictionary<string, string> _options;
	private RaceView _view;
	private RaceShow _show;
	private SeasonEngine _engine;

	public override void _Ready()
	{
		_options = OS.GetCmdlineUserArgs().Select(a => a.TrimStart('-').Split('=', 2)).ToDictionary(p => p[0].ToLowerInvariant(), p => p.Length > 1 ? p[1] : "");
		var content = GameContent.Load(name => FileAccess.GetFileAsString($"res://data/{name}.json"));
		var seed = ulong.Parse(Option("seed", "7"));
		var engine = SeasonEngine.Start(content, new SeasonOptions { Seed = seed, Barn = "homebred", Class = 1 });
		var show = RaceShow.From(engine, Find(engine, seed, int.Parse(Option("race", "1"))));
		if (new[] { "track", "surface", "furlongs", "going" }.Any(_options.ContainsKey))
			Move(show, content, seed);
		show.Sky = Enum.Parse<Sky>(Option("sky", show.Sky.ToString()), true);
		show.Rain |= _options.ContainsKey("rain");
		show.Year = Enum.Parse<TimeOfYear>(Option("year", show.Year.ToString()), true);
		show.Occasion = int.Parse(Option("occasion", show.Occasion.ToString()));
		if (_options.TryGetValue("win", out var number))
			show.Win = Won(engine, show, ulong.Parse(number));
		(_engine, _show) = (engine, show);

		_view = RaceView.Create(show);
		_view.Theme = Theming.Make();
		_view.Done += () => GetTree().Quit();
		_view.Cue += name => GD.Print($"cue {name} at {_view.Time:0.00}");
		AddChild(_view);
		_view.Camera = Enum.Parse<CameraChoice>(Option("camera", "Broadcast"), true);
		_view.Paused = _options.ContainsKey("pause");
		if (_options.TryGetValue("at", out var at))
			Seek(double.Parse(at, CultureInfo.InvariantCulture));
		GD.Print($"{show.Track}. {show.Title}. {show.Terms}. {show.Runners.Count} runners, final time {Units.Time(show.Result.FinalTime)}, the gun is {show.Recording.ClockStart:0.00} before the clock");
	}

	private string Option(string name, string otherwise) => _options.GetValueOrDefault(name, otherwise);

	/// <summary>For captures: any moment, by seconds since the gate opened.</summary>
	public void Seek(double time) => _view.Seek(time);

	public void Look(string camera) => _view.Camera = Enum.Parse<CameraChoice>(camera, true);

	/// <summary>For captures: a camera of our own, to look at the scenery. Places count from the wire along the track, and from the front of the stand toward the infield.</summary>
	public void Visit(float x, float y, float off, float atX, float atY, float atOff, float fov)
	{
		_view.Paused = true;
		var track = _view.FindChildren("*", "", true, false).OfType<Scenery.Racetrack>().First();
		Vector3 Place(float along, float up, float before) => new(track.Wire + along, up, track.StandFront - before);
		var camera = new Camera3D { Fov = fov, Far = 3000 };
		track.AddChild(camera);
		camera.LookAtFromPosition(Place(x, y, off), Place(atX, atY, atOff));
		camera.MakeCurrent();
	}

	/// <summary>For captures: any moment in the winner's circle.</summary>
	public void Circle(double time) => _view.Circle(time);

	/// <summary>For captures: the same race won in another way, and the picture of it.</summary>
	public void Win(int number)
	{
		_show.Win = Won(_engine, _show, (ulong)number);
		_view.Free();
		AddChild(_view = RaceView.Create(_show));
		_view.Theme = Theming.Make();
		_view.Circle(WinnersCircle.Flash);
	}

	/// <summary>For captures: the same horses over another course.</summary>
	public void Over(string track, string surface, double furlongs)
	{
		(_options["track"], _options["surface"], _options["furlongs"]) = (track, surface, furlongs.ToString(CultureInfo.InvariantCulture));
		Move(_show, Game.Content, ulong.Parse(Option("seed", "7")));
		_view.Free();
		AddChild(_view = RaceView.Create(_show));
		_view.Theme = Theming.Make();
		_view.Paused = true;
	}

	/// <summary>The winner of this race as if it were the player's. With other numbers another picture is taken.</summary>
	private static WinScene Won(SeasonEngine engine, RaceShow show, ulong number)
	{
		var horse = engine.S.Horse(show.Result.Runners[0].Entrant.HorseId);
		return WinScene.Of(engine.S, horse, new RaceLine { Week = show.Week, Race = (int)number, Jockey = show.Runners[show.Result.Runners[0].Index].Jockey, Post = show.Runners[show.Result.Runners[0].Index].Number }, show);
	}

	/// <summary>Runs the season with a bot in charge until the race that was asked for.</summary>
	private static RaceOutcome Find(SeasonEngine engine, ulong seed, int number)
	{
		var trainer = new SeasonBot(engine, BotPlan.All[0], seed);
		while (engine.S.Phase != Phase.Over)
		{
			trainer.Step();
			if (engine.S.Phase != Phase.RaceDay)
				continue;
			foreach (var race in engine.S.ThisWeek)
				if (race.Entries.Any(e => engine.S.Horse(e.Horse).Stable == SeasonState.Mine) && --number == 0)
					return engine.Run(race.Id);
		}
		throw new InvalidOperationException("the season has no such race");
	}

	/// <summary>Runs the same horses again somewhere else.</summary>
	private void Move(RaceShow show, GameContent content, ulong seed)
	{
		var track = content.Tracks.Find(t => t.Id == Option("track", "") || t.Name == show.Track && !_options.ContainsKey("track"));
		var surface = Enum.Parse<Surface>(Option("surface", "Dirt"), true);
		var course = track.Courses.Find(c => c.Surface == surface).Build();
		var furlongs = double.Parse(Option("furlongs", show.Recording.Path.Furlongs.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
		show.Going = Enum.Parse<Going>(Option("going", surface == Surface.Turf ? "Firm" : "Fast"), true);
		(show.Result, show.Recording) = RaceSim.RunRecorded(new RaceSetup
		{
			Path = new RacePath(course, furlongs), Going = show.Going, Seed = seed, Entrants = [.. show.Result.Runners.OrderBy(r => r.Index).Select(r => r.Entrant)],
		});
		(show.Track, show.Courses) = (track.Name, [.. track.Courses.Select(c => c.Build())]);
		show.Year = Foliage.Of(content.Meets.Find(m => m.Track == track.Id)?.Id);
		show.Terms = RaceShow.TermsOf(furlongs, surface, show.Going, 60000);
	}
}
