using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;

namespace HorseGame.Core.Season;

/// <summary>
/// The racing secretary. Writes each week's races three weeks ahead: the season's stakes, and overnight races chosen the
/// way a real one is, by which horses on the grounds need a race.
/// </summary>
public static class BookWriter
{
	/// <summary>How far ahead the book is firm.</summary>
	public const int Ahead = 2;

	public static void Write(SeasonState state, GameContent content, int week)
	{
		if (week > SeasonState.LastWeek || state.Book.Exists(r => r.Week == week && !r.ByRequest))
			return;
		var meet = content.Meet(week);
		var track = content.Track(meet.Track);
		var rng = Rng.Stream(state.Seed, $"book:{week}");
		var races = new List<RaceCard>();
		foreach (var stakes in content.Stakes.Where(s => s.Week == week))
			races.Add(Stakes(state, stakes, track));

		// Horses likely to be looking for a race that week.
		var horses = state.Horses.Where(h => h.Age > 2 || week >= 9).ToList();
		var served = new HashSet<int>();
		var overnights = Math.Max(3, meet.RacesAWeek - races.Count);
		for (var i = 0; i < overnights; i++)
		{
			RaceCard best = null;
			var most = double.MinValue;
			var bestTakers = new List<Horse>();
			for (var tries = 0; tries < 16; tries++)
			{
				var race = Draft(rng, meet, track, week);
				var takers = horses.Where(h => Suits(h, race)).ToList();
				var fresh = takers.Sum(h => served.Contains(h.Id) ? 0.25 : h.Stable == SeasonState.Mine ? 3.0 : 1);
				// A race with about a dozen horses to choose from fills; more than that is no better.
				var score = Math.Min(fresh, 16) + rng.Range(0, 3.5) - races.Count(r => r.Type == race.Type && Math.Abs(r.Furlongs - race.Furlongs) < 1) * 2.5;
				if (score <= most)
					continue;
				(best, most, bestTakers) = (race, score, takers);
			}
			foreach (var horse in bestTakers.OrderBy(h => Math.Abs(Figures.Rating(h.Now, best.Furlongs) - Figures.ClassPar(best) + 2)).Take(9))
				served.Add(horse.Id);
			best.Id = state.NextRace++;
			races.Add(best);
		}
		Number(races);
		state.Book.AddRange(races);
	}

	/// <summary>The stakes go last on the card, the biggest at the end.</summary>
	private static void Number(List<RaceCard> races)
	{
		races.Sort((a, b) => a.Type == RaceType.Stakes || b.Type == RaceType.Stakes
			? (a.Type == RaceType.Stakes ? a.Purse : 0).CompareTo(b.Type == RaceType.Stakes ? b.Purse : 0)
			: a.Purse != b.Purse ? a.Purse.CompareTo(b.Purse) : a.Id.CompareTo(b.Id));
		for (var i = 0; i < races.Count; i++)
			races[i].Number = i + 1;
	}

	public static RaceCard Stakes(SeasonState state, StakesDef def, TrackDef track) => new()
	{
		Id = state.NextRace++, Week = def.Week, Track = track.Id, Type = RaceType.Stakes, Grade = def.Grade, Name = def.Name, Surface = def.Surface, Furlongs = def.Furlongs,
		Ages = def.Ages, Fillies = def.Fillies, Purse = def.Purse, Fee = def.Purse / 100, Cup = def.Cup, Berth = def.Berth,
	};

	private static RaceCard Draft(Rng rng, MeetDef meet, TrackDef track, int week)
	{
		var types = meet.Mix.Keys.ToList();
		var type = Enum.Parse<RaceType>(rng.Pick(types, t => meet.Mix[t]));
		var surfaces = meet.Surfaces.Keys.ToList();
		var surface = Enum.Parse<Surface>(rng.Pick(surfaces, s => meet.Surfaces[s]));
		var course = track.Courses.First(c => c.Surface == surface);
		var race = new RaceCard { Week = week, Track = track.Id, Type = type, Surface = surface, Furlongs = rng.Pick(course.Distances) };
		if (type is RaceType.Claiming)
			race.Tag = rng.Pick(meet.Tags, t => t == meet.Tags[^1] ? 0.6 : 1);
		else if (type == RaceType.MaidenClaiming)
			race.Tag = rng.Pick(meet.Tags.Skip(1).Take(3).ToArray());
		else if (type == RaceType.OptionalClaiming)
			race.Tag = meet.Tags[^1];
		race.Ages = race.Maiden
			? week >= 9 && rng.Chance(0.42) ? "2yo" : week <= 16 && rng.Chance(0.4) ? "3yo" : "3up"
			: rng.Chance(week <= 12 ? 0.28 : 0.12) ? "3yo" : rng.Chance(0.18) ? "4up" : "3up";
		if (race.Ages == "2yo" && race.Furlongs > 8.5)
			race.Furlongs = course.Distances.Where(f => f <= 8.5).Last();
		race.Fillies = rng.Chance(0.24);
		var purse = meet.Purses[type.ToString()];
		if (type is RaceType.Claiming or RaceType.MaidenClaiming)
			purse = (int)(purse * Num.Remap(race.Tag, meet.Tags[0], meet.Tags[^1], 0.8, type == RaceType.Claiming ? 2.1 : 1.5));
		race.Purse = (int)Math.Round(purse / 500.0) * 500;
		return race;
	}

	/// <summary>Would a trainer look at this race for this horse?</summary>
	private static bool Suits(Horse horse, RaceCard race)
	{
		if (Conditions.Bar(horse, race, Conditions.NeedsTag(horse, race)) != null && !horse.Off && !horse.Watch)
			return false;
		var margin = Figures.Rating(horse.Now, race.Furlongs) + Liking(horse, race.Surface) - Figures.ClassPar(race);
		return margin is > -8 and < 6;
	}

	/// <summary>A surface's worth in figure points.</summary>
	public static double Liking(Horse horse, Surface surface)
	{
		var liking = surface switch { Surface.Turf => horse.Turf, Surface.Synthetic => horse.Synthetic, _ => horse.Dirt };
		return liking >= 0 ? liking * 3.5 : liking * 7;
	}

	/// <summary>A race made to measure: the class and trip where this horse has a real chance.</summary>
	public static RaceCard ForHorse(SeasonState state, GameContent content, Horse horse, int week)
	{
		var meet = content.Meet(week);
		var track = content.Track(meet.Track);
		var rng = Rng.Stream(state.Seed, $"request:{week}:{horse.Id}");
		RaceCard best = null;
		var most = double.MinValue;
		for (var tries = 0; tries < 120; tries++)
		{
			var race = Draft(rng, meet, track, week);
			race.Fillies &= horse.Sex == Sex.Female;
			if (Conditions.Bar(horse, race) is not null && !horse.Off && !horse.Watch)
				continue;
			var margin = Figures.Rating(horse.Now, race.Furlongs) + Liking(horse, race.Surface) - Figures.ClassPar(race);
			var score = -Math.Abs(margin) + race.Purse / 20000.0 - (race.ForSale ? 1.5 : 0);
			if (score > most)
				(best, most) = (race, score);
		}
		if (best == null)
			return null;
		best.Id = state.NextRace++;
		best.ByRequest = true;
		best.Number = state.Book.Where(r => r.Week == week).Select(r => r.Number).DefaultIfEmpty(0).Max() + 1;
		return best;
	}
}
