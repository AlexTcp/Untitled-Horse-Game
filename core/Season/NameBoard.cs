using System.Collections.Generic;
using System.Linq;

namespace HorseGame.Core.Season;

/// <summary>Finishes at one meet, as the board of the leading trainers counts them.</summary>
public readonly record struct Tally(int Wins, int Seconds, int Thirds);

/// <summary>One name on the board.</summary>
/// <param name="Place">By wins, then seconds, thirds and points.</param>
/// <param name="Then">What it had before the last day of racing.</param>
/// <param name="Before">Its place then, or 0 when there was none: no race had been run at the meet, or a visitor had not won yet.</param>
public sealed record BoardName(Stable Stable, int Place, Tally Now, Tally Then, int Before)
{
	/// <summary>Places won since then, below 0 when they were lost.</summary>
	public int Moved => Before == 0 ? 0 : Before - Place;
}

/// <summary>The board with the leading trainers of a meet, and how it hung before the last day of racing.</summary>
public static class NameBoard
{
	/// <summary>Races smaller than this count neither for the title nor with the racing office.</summary>
	public const int FullField = 4;

	/// <summary>Everybody who is in the running, the first one first.</summary>
	public static List<BoardName> Of(SeasonState s, int firstWeek)
	{
		var now = s.Standings();
		var counted = s.Results.Where(r => r.Week >= firstWeek && r.Stables.Count >= FullField).ToList();
		// Nothing has been run yet: every place is as good as any other.
		var last = counted.Count > 0 ? counted.Max(r => r.Week) : 0;
		var fresh = counted.Where(r => r.Week == last).ToList();
		Tally Then(Stable stable)
		{
			int New(int position) => fresh.Count(r => r.Stables[position] == stable.Id);
			return new Tally(stable.MeetWins - New(0), stable.MeetSeconds - New(1), stable.MeetThirds - New(2));
		}
		var then = now.ToDictionary(stable => stable.Id, Then);
		// Who was level then hung in the order of today: nobody is said to have moved without having won or lost a place.
		var before = counted.Exists(r => r.Week < last)
			? now.Where(stable => !stable.Small || then[stable.Id].Wins > 0).OrderByDescending(stable => then[stable.Id].Wins).ThenByDescending(stable => then[stable.Id].Seconds).ThenByDescending(stable => then[stable.Id].Thirds).ToList()
			: [];
		return [.. now.Select((stable, i) => new BoardName(stable, i + 1, new Tally(stable.MeetWins, stable.MeetSeconds, stable.MeetThirds), then[stable.Id], before.IndexOf(stable) + 1))];
	}
}
