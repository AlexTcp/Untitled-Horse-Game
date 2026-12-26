using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Figures;

namespace HorseGame.Race;

/// <summary>
/// One win of the player's, as the winner's circle shows it. What the season remembers of the race is enough to build it, so
/// the picture in the yearbook is the one that was taken on the day.
/// </summary>
public sealed class WinScene
{
	/// <summary>The name of its picture. No other win has the same.</summary>
	public string Key { get; private init; }

	public ShowRunner Winner { get; private init; }

	/// <summary>Numbers of its own for this win, and those of the barn, whose people come every time.</summary>
	public ulong Seed { get; private init; }
	public ulong Barn { get; private init; }

	/// <summary>Where and when.</summary>
	public RaceShow Day { get; private init; }

	/// <summary>The looks belong to the key: another barn may start from the same seed with other horses.</summary>
	public static string KeyOf(SeasonState season, Horse horse, RaceLine line) => $"{season.Seed}:{horse.Id}:{Coats.Own(horse.Look)}:won:{line.Week}:{line.Race}";

	/// <param name="line">What stands in the horse's past performances about it.</param>
	public static WinScene Of(SeasonState season, Horse horse, RaceLine line, RaceShow day) => new()
	{
		Key = KeyOf(season, horse, line), Day = day, Barn = Rng.Derive(season.Seed, "people"), Seed = Rng.Derive(season.Seed, $"win:{line.Week}:{line.Race}"),
		Winner = new ShowRunner { Horse = horse.Name, Jockey = line.Jockey, Stable = season.Me.Name, Look = horse.Look, Silks = season.Me.Silks, Number = line.Post, Mine = true, Blinkers = line.Blinkers },
	};
}
