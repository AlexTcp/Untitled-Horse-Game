using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Nature;

namespace HorseGame.Race;

public enum Sky { Morning, Afternoon, Overcast, Evening }

/// <summary>
/// Everything the race view needs to show one race. The race is already run: the view plays the recording back and
/// changes nothing about it.
/// </summary>
public sealed class RaceShow
{
	public RaceRecording Recording;
	public RaceResult Result;

	/// <summary>Like "Race 6, Allowance" and "Six furlongs, dirt (fast), purse $42,000".</summary>
	public string Title = "";
	public string Terms = "";

	/// <summary>"Cinder Creek": the name on the grandstand and the boards. Also picks the scenery.</summary>
	public string Track = "";

	/// <summary>All courses of the track, so that the ones not raced on today are there as well.</summary>
	public List<Course> Courses = [];
	public Going Going;
	public Sky Sky;

	/// <summary>It is raining now, not only wet underfoot.</summary>
	public bool Rain;

	/// <summary>Every meet has its season: blossom, deep green, or red and gold.</summary>
	public TimeOfYear Year = TimeOfYear.Summer;

	/// <summary>1 for an ordinary weekday card to 3 for Cup Day: how full the stands are and how loud.</summary>
	public int Occasion = 1;

	/// <summary>The time of day on the clock of the track when they go off: the card starts at half past twelve.</summary>
	public float Hour = 13;

	/// <summary>In post order, the same order as the recording's runners.</summary>
	public List<ShowRunner> Runners = [];

	/// <summary>Fills in the show for one of today's races that has been run and recorded.</summary>
	public static RaceShow From(SeasonEngine engine, RaceOutcome outcome)
	{
		var (race, season, content) = (outcome.Race, engine.S, engine.Content);
		var track = content.Track(race.Track);
		var show = new RaceShow
		{
			Recording = outcome.Recording, Result = outcome.Result, Title = $"Race {race.Number}, {Conditions.Title(race)}", Terms = TermsOf(race.Furlongs, race.Surface, outcome.Going, race.Purse),
			Track = track.Name, Courses = [.. track.Courses.Select(c => c.Build())], Going = outcome.Going, Sky = SkyOf(race, season.Wet), Rain = season.Wet >= 3, Occasion = SeasonEngine.Occasion(race), Year = Foliage.Of(content.Meet(season.Week).Id), Hour = 12.5f + (race.Number - 1) * 0.55f,
		};
		foreach (var entry in race.Entries.OrderBy(e => e.Post))
		{
			var horse = season.Horse(entry.Horse);
			// The line written at the finish knows whose horse it was then. A claimed horse belongs to somebody else by now.
			var line = outcome.Lines[outcome.Result.Runners.FindIndex(r => r.Entrant.HorseId == horse.Id)];
			var stable = season.Stables[line.StableWas];
			show.Runners.Add(new ShowRunner
			{
				Horse = horse.Name, Jockey = line.Jockey, Stable = stable.Name, Look = horse.Look, Silks = stable.Silks, Number = entry.Post, Mine = line.StableWas == SeasonState.Mine, Blinkers = line.Blinkers,
			});
		}
		return show;
	}

	public static string TermsOf(double furlongs, Surface surface, Going going, int purse) =>
		$"{Units.DistanceName(furlongs)}, {(surface == Surface.Synthetic ? "all weather" : surface.ToString().ToLowerInvariant())} ({going.ToString().ToLowerInvariant()}), purse ${purse:N0}";

	/// <summary>The card runs from late morning into the evening.</summary>
	private static Sky SkyOf(RaceCard race, int wet) => wet >= 2 ? Sky.Overcast : race.Number <= 2 ? Sky.Morning : race.Number >= 8 ? Sky.Evening : Sky.Afternoon;
}

public sealed class ShowRunner
{
	public string Horse;
	public string Jockey;
	public string Stable;
	public HorseLook Look;
	public Silks Silks;

	/// <summary>Saddlecloth number, 1 and up. The cloth colour follows from it.</summary>
	public int Number;
	public bool Mine;
	public bool Blinkers;
}
