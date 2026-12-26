using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Nature;

namespace HorseGame.Race;

public enum Sky { Morning, Afternoon, Overcast, Evening, Dawn }

/// <summary>
/// Everything the race view needs to show one race. The race is already run: the view plays the recording back and
/// changes nothing about it.
/// </summary>
public sealed class RaceShow
{
	public RaceRecording Recording;
	public RaceResult Result;
	private RacePath _path;

	/// <summary>The way they ran.</summary>
	public RacePath Path => Recording?.Path ?? _path;

	/// <summary>What happens in the winner's circle, if the player has won.</summary>
	public WinScene Win;

	/// <summary>Like "Race 6, Allowance" and "Six furlongs, dirt (fast), purse $42,000".</summary>
	public string Title = "";
	public string Terms = "";

	/// <summary>"Cinder Creek": the name on the grandstand and the boards. Also picks the scenery.</summary>
	public string Track = "";

	public int Week;

	/// <summary>All courses of the track, so that the ones not raced on today are there as well.</summary>
	public List<Course> Courses = [];
	public Going Going;
	public Sky Sky;

	/// <summary>It is raining now, not only wet underfoot.</summary>
	public bool Rain;

	/// <summary>Every meet has its season: blossom, deep green, or red and gold.</summary>
	public TimeOfYear Year = TimeOfYear.Summer;

	/// <summary>1 for an ordinary weekday card to 3 for Cup Day: how full the stands are and how loud. 0 before the gates open to the public: nobody is there.</summary>
	public int Occasion = 1;

	/// <summary>The time of day on the clock of the track when they go off: the card starts at half past twelve.</summary>
	public float Hour = 13;

	/// <summary>In post order, the same order as the recording's runners.</summary>
	public List<ShowRunner> Runners = [];

	/// <summary>One of today's races, without anybody in it.</summary>
	private static RaceShow Of(SeasonEngine engine, RaceCard race, Going going)
	{
		var (season, content) = (engine.S, engine.Content);
		var track = content.Track(race.Track);
		return new RaceShow
		{
			Title = $"Race {race.Number}, {Conditions.Title(race)}", Terms = TermsOf(race.Furlongs, race.Surface, going, race.Purse),
			Track = track.Name, Courses = [.. track.Courses.Select(c => c.Build())], Going = going, Sky = SkyOf(race.Number, season.Wet), Rain = season.Wet >= 3, Occasion = SeasonEngine.Occasion(race), Year = Foliage.Of(content.Meet(season.Week).Id), Hour = HourOf(race.Number), Week = season.Week,
		};
	}

	/// <summary>One of today's races before it is run, with everybody who is in it: for the paddock.</summary>
	public static RaceShow Before(SeasonEngine engine, RaceCard race)
	{
		var show = Of(engine, race, engine.GoingFor(race));
		foreach (var entry in race.Entries.OrderBy(e => e.Post))
		{
			var horse = engine.S.Horse(entry.Horse);
			var stable = engine.S.Stables[horse.Stable];
			show.Runners.Add(new ShowRunner
			{
				Id = horse.Id, Horse = horse.Name, Jockey = engine.Content.Jockeys[entry.Jockey].Name, Stable = stable.Name, Trainer = stable.Trainer, Look = horse.Look, Silks = stable.Silks, Number = entry.Post, Mine = horse.Stable == SeasonState.Mine, Blinkers = horse.Blinkers,
			});
		}
		return show;
	}

	/// <summary>Fills in the show for one of today's races that has been run and recorded.</summary>
	public static RaceShow From(SeasonEngine engine, RaceOutcome outcome)
	{
		var (race, season) = (outcome.Race, engine.S);
		var show = Of(engine, race, outcome.Going);
		(show.Recording, show.Result) = (outcome.Recording, outcome.Result);
		foreach (var entry in race.Entries.OrderBy(e => e.Post))
		{
			var horse = season.Horse(entry.Horse);
			// The line written at the finish knows whose horse it was then. A claimed horse belongs to somebody else by now.
			var line = outcome.Lines[outcome.Result.Runners.FindIndex(r => r.Entrant.HorseId == horse.Id)];
			var stable = season.Stables[line.StableWas];
			show.Runners.Add(new ShowRunner
			{
				Id = horse.Id, Horse = horse.Name, Jockey = line.Jockey, Stable = stable.Name, Trainer = stable.Trainer, Look = horse.Look, Silks = stable.Silks, Number = entry.Post, Mine = line.StableWas == SeasonState.Mine, Blinkers = line.Blinkers,
			});
		}
		if (show.Runners[show.Result.Runners[0].Index].Mine)
			show.Win = WinScene.Of(season, season.Horse(show.Result.Runners[0].Entrant.HorseId), outcome.Lines[0], show);
		return show;
	}

	/// <summary>The track early in the morning, when the horses are trained: empty stands, and mist over the infield. Nobody runs yet.</summary>
	/// <param name="furlongs">The race the course is laid out for: it decides where the chute is.</param>
	public static RaceShow Morning(TrackDef track, TimeOfYear year, double furlongs)
	{
		var courses = track.Courses.Select(c => c.Build()).ToList();
		// There is ground of every kind to train on. What is not raced on here lies farther in.
		foreach (var surface in Enum.GetValues<Surface>().Where(s => courses.All(c => c.Surface != s)).ToList())
			courses.Add(new Course { Surface = surface, Furlongs = courses.Min(c => c.Furlongs) - 1, TurnRadius = courses.Min(c => c.TurnRadius) - 22, Width = 15 });
		return new RaceShow { _path = new RacePath(courses.Find(c => c.Surface == Surface.Dirt), furlongs), Track = track.Name, Courses = courses, Going = Going.Fast, Sky = Sky.Dawn, Occasion = 0, Year = year, Hour = 6.4f };
	}

	/// <summary>The track on a fine day before the first race, for a view of all of it.</summary>
	public static RaceShow Empty(TrackDef track, TimeOfYear year)
	{
		var dirt = track.Courses.First(c => c.Surface == Surface.Dirt);
		var path = dirt.Distances.Select(d => new RacePath(dirt.Build(), d)).First(p => p.Chute > 60 && p.Place(0, 0).Z < 0);
		return new RaceShow { _path = path, Track = track.Name, Courses = [.. track.Courses.Select(c => c.Build())], Going = Going.Fast, Sky = Sky.Morning, Year = year, Hour = 11 };
	}

	/// <summary>The track on the day of a race that was run some time ago, for a picture. Nobody runs.</summary>
	public static RaceShow Before(SeasonState season, GameContent content, RaceLine line)
	{
		var track = content.Tracks.Find(t => t.Code == line.Track);
		var courses = track.Courses.Select(c => c.Build()).ToList();
		// An all weather track is never wet. Somebody who ran on another one that day knows more.
		var going = line.Surface != Surface.Synthetic ? line.Going : season.Horses.SelectMany(h => h.Lines).FirstOrDefault(l => l.Week == line.Week && l.Track == line.Track && l.Surface != Surface.Synthetic)?.Going ?? line.Going;
		var wet = going switch { Going.Good => 1, Going.Muddy or Going.Yielding => 2, Going.Sloppy or Going.Soft => 3, _ => 0 };
		var past = season.Results.Find(r => r.Week == line.Week && r.Number == line.Race);
		return new RaceShow
		{
			_path = new RacePath(courses.Find(c => c.Surface == line.Surface), line.Furlongs), Title = $"Race {line.Race}, {(line.RaceName == "" ? line.Class : line.RaceName)}", Track = track.Name, Courses = courses, Going = line.Going,
			Sky = SkyOf(line.Race, wet), Rain = wet >= 3, Occasion = !line.Stakes ? 1 : past?.Cup == true ? 3 : 2, Year = Foliage.Of(content.Meet(line.Week).Id), Hour = HourOf(line.Race), Week = line.Week,
			Runners = [.. (past?.Stables ?? [SeasonState.Mine]).Select(s => new ShowRunner { Silks = season.Stables[s].Silks, Stable = season.Stables[s].Name })],
		};
	}

	public static string TermsOf(double furlongs, Surface surface, Going going, int purse) =>
		$"{Units.DistanceName(furlongs)}, {(surface == Surface.Synthetic ? "all weather" : surface.ToString().ToLowerInvariant())} ({going.ToString().ToLowerInvariant()}), purse ${purse:N0}";

	/// <summary>The card runs from late morning into the evening.</summary>
	private static Sky SkyOf(int race, int wet) => wet >= 2 ? Sky.Overcast : race <= 2 ? Sky.Morning : race >= 8 ? Sky.Evening : Sky.Afternoon;

	private static float HourOf(int race) => 12.5f + (race - 1) * 0.55f;
}

public sealed class ShowRunner
{
	/// <summary>The horse's number in the season.</summary>
	public int Id;
	public string Horse;
	public string Jockey;
	public string Stable;
	public string Trainer;
	public HorseLook Look;
	public Silks Silks;

	/// <summary>Saddlecloth number, 1 and up. The cloth colour follows from it.</summary>
	public int Number;
	public bool Mine;
	public bool Blinkers;
}
