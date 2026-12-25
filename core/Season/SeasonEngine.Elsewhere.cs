using System;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Training;

namespace HorseGame.Core.Season;

/// <summary>Past performances of horses that raced where this season could not see them.</summary>
public sealed partial class SeasonEngine
{
	/// <summary>The rider's weight and everything else is ordinary at a track across the state line.</summary>
	private const int PlainWeight = 120;

	private static readonly int[] PlainTags = [8000, 10000, 12500, 16000, 20000, 25000, 32000, 40000, 50000];

	/// <summary>
	/// Every horse with a career behind it has past performances to read. Most ran theirs here during the winter. One that
	/// was shipped in, or found no race to suit it, ran elsewhere: its last races are run now, in the same simulator and
	/// against company of its class, so that the figures and the running style are its own. They are part of the career it
	/// already has, not on top of it.
	/// </summary>
	private void RunElsewhere(Horse horse)
	{
		if (horse.Lines.Count > 0 || horse.Before.Starts == 0)
			return;
		var rng = Stream($"elsewhere:{horse.Id}");
		var track = Content.Tracks.Find(t => t.Away);
		var course = track.Courses.MaxBy(c => BookWriter.Liking(horse, c.Surface));
		var best = Figures.BestTrip(horse.Now);
		var starts = Math.Min(3, horse.Before.Starts);
		horse.Seen.UnionWith([track.Id, course.Surface.ToString()]);
		for (var i = starts; i >= 1; i--)
		{
			var trip = course.Distances.MinBy(f => Math.Abs(f - best) + rng.Range(0, 1.5));
			var race = PlainRace(horse, track, course.Surface, trip);
			race.Week = S.Week - 1 - 3 * i + rng.Int(0, 2);
			race.Number = rng.Int(1, 10);
			// What it is eligible for rests on the wins it already has, so a race it won is not one of these. It is one
			// that was a bit too good for it.
			for (var harder = 0; harder <= 24; harder += 3)
				if (RunAway(horse, race, course, harder, rng) is { } line)
				{
					horse.Lines.Add(line);
					horse.Raced += Math.Pow(Condition.RacedKept, S.Week - line.Week);
					TakeOut(horse.Before, line);
					break;
				}
		}
	}

	/// <summary>
	/// A race that is written out is one of the starts already counted, if there is one like it among them. Otherwise it
	/// is one more: a horse that was placed every time cannot also have been eighth.
	/// </summary>
	private static void TakeOut(CareerTotals before, RaceLine line)
	{
		if (line.Finish == 2 && before.Seconds > 0)
			before.Seconds--;
		else if (line.Finish == 3 && before.Thirds > 0)
			before.Thirds--;
		else if (before.Starts <= before.Wins + before.Seconds + before.Thirds)
			return;
		before.Starts--;
		before.Earnings = Math.Max(0, before.Earnings - line.Earned);
	}

	/// <summary>A race such a horse would have been in.</summary>
	private static RaceCard PlainRace(Horse horse, TrackDef track, Surface surface, double trip)
	{
		var level = Figures.Rating(horse.Now, trip) + BookWriter.Liking(horse, surface);
		var price = Figures.PriceOf(level);
		var race = new RaceCard { Track = track.Id, Surface = surface, Furlongs = trip, Ages = horse.Age == 2 ? "2yo" : horse.Age == 3 ? "3yo" : "3up", Tag = PlainTags.MinBy(t => Math.Abs(t - price)) };
		var (wins, open) = (horse.Before.Wins, horse.Before.OpenWins);
		race.Type = wins == 0 ? level >= 58 ? RaceType.MaidenSpecial : RaceType.MaidenClaiming
			: horse.Before.StakesWins > 0 || level >= 76 ? RaceType.Stakes
			: level < 61 || open >= 2 ? RaceType.Claiming
			: open == 0 ? RaceType.Allowance1 : RaceType.Allowance2;
		if (race.Type == RaceType.Stakes)
			race.Name = $"{track.Name} Handicap";
		race.Purse = race.Type switch { RaceType.Stakes => 75000, RaceType.Allowance1 or RaceType.Allowance2 => 38000, RaceType.MaidenSpecial => 32000, _ => 6000 + race.Tag / 2 };
		race.Tag = race.ForSale ? race.Tag : 0;
		return race;
	}

	/// <summary>Runs it and writes the horse's line, or nothing if the horse won.</summary>
	private RaceLine RunAway(Horse horse, RaceCard race, CourseDef course, double harder, Rng rng)
	{
		var going = Ground.Of(race.Surface, rng.Chance(0.25) ? rng.Int(1, 4) : 0);
		var setup = new RaceSetup { Path = new RacePath(course.Build(), race.Furlongs), Going = going, Seed = (ulong)rng.Int(1, int.MaxValue), RailDepth = RaceTuning.FairRail };
		var par = Figures.ClassPar(race) - 3 + harder;
		var runners = rng.Int(6, 11);
		var post = rng.Int(1, runners + 1);
		var riders = Enumerable.Range(0, Content.Jockeys.Count).ToList();
		rng.Shuffle(riders);
		for (var i = 1; i <= runners; i++)
		{
			var jockey = Content.Jockeys[riders[i % riders.Count]];
			var skill = new JockeySkill(jockey.Tactics, jockey.Hands, jockey.Drive);
			if (i == post)
			{
				var day = Preparation.Day(rng, horse);
				setup.Entrants.Add(new Entrant { HorseId = horse.Id, Name = horse.Name, Jockey = skill, Profile = Preparation.Profile(Content, horse, race, going, PlainWeight, day, Occasion(race)) });
				continue;
			}
			var (level, tilt) = (Math.Clamp(rng.Normal(par, 3.5), 35, 94), rng.Normal(0, 4));
			var profile = RunnerProfile.FromAttributes(level + tilt, rng.Normal(level, 6), level - tilt, rng.Normal(58, 7), rng.Normal(58, 7), rng.Next());
			profile.Cost = rng.Normal(1.004, 0.009, 0.98, 1.03) * Ground.Cost(race.Surface, going);
			setup.Entrants.Add(new Entrant { HorseId = -i, Name = _maker.NameElsewhere(rng), Jockey = skill, Profile = profile });
		}
		var result = RaceSim.Run(setup);
		var mine = result.Runners.First(r => r.Entrant.HorseId == horse.Id);
		if (mine.Position == 1)
			return null;
		var line = LineOf(race, going, RaceTuning.FairRail, result, mine, post, PlainWeight, Content.Jockeys[riders[post % riders.Count]].Name);
		line.Tag = race.Tag;
		line.StableWas = horse.Stable;
		line.Earned = mine.Position <= Shares.Length ? (int)Math.Round(race.Purse * Shares[mine.Position - 1]) : 0;
		ReadFigure(horse.Known, Figures.SpeedShare(race.Furlongs), line.Figure + 1.0, 6.5);
		horse.Known.Early.Read((line.Places[0] - 1.0) / (line.Field - 1), 0.20);
		for (var i = 0; i < 5; i++)
			Effects.Order(horse.Known, i);
		return line;
	}

	/// <summary>What the chart of a race says about one runner.</summary>
	private RaceLine LineOf(RaceCard race, Going going, double rail, RaceResult result, RunnerResult runner, int post, int weight, string jockey) => new()
	{
		Week = race.Week, Track = Content.Track(race.Track).Code, Race = race.Number, Class = Conditions.Short(race), RaceName = race.Name, Stakes = race.Type == RaceType.Stakes,
		Surface = race.Surface, Going = going, Furlongs = race.Furlongs, Field = result.Runners.Count, Post = post, Finish = runner.Position, Behind = Math.Round(runner.Behind, 2),
		Places = [.. runner.Calls.Select(c => c.Position)], Margins = [.. runner.Calls.Select(c => Math.Round(c.Behind, 1))], Time = Math.Round(runner.Time, 2), WinningTime = Math.Round(result.FinalTime, 2),
		Figure = (int)Math.Clamp(Math.Round(Figures.Of(runner.Time, result.Path, going, rail)), 1, 120), Jockey = jockey, Weight = weight,
		Winner = result.Runners[0].Entrant.Name, Second = result.Runners.Count > 1 ? result.Runners[1].Entrant.Name : "", Note = Reviews.Note(runner, result),
	};
}
