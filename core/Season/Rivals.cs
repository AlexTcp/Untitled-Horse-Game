using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;

namespace HorseGame.Core.Season;

/// <summary>
/// Everyone else's barns. Rival trainers condition their horses with the same rules as the player, read the same book,
/// and pick races by the horse's chance, the money and their own taste. They judge their horses well, not perfectly.
/// </summary>
public static class Rivals
{
	/// <summary>Points a trainer may misjudge a horse by.</summary>
	private const double Misjudged = 2.5;

	public static TrainerDef Def(SeasonState state, GameContent content, int stable) =>
		stable == SeasonState.Mine ? null : content.Trainers.Find(t => t.Id == state.Stables[stable].Def);

	/// <summary>One week of training for a rival's horse, on its way to a race or away from one.</summary>
	public static void Train(Horse horse, TrainerDef def, int week, bool racing, Rng rng, GameContent content)
	{
		if (horse.Off || horse.Watch || horse.Freshness < 48)
			horse.Routine = Routine.Rest;
		else if (racing || horse.Freshness < 62 || horse.Fitness > 87 || horse.LastRace?.Week == week - 1)
			horse.Routine = Routine.Easy;
		else
			horse.Routine = Routine.Gallops;
		if (!horse.Off && !horse.Watch)
		{
			// The week's card, much as the player might play it. Nobody gets round to every horse every week.
			if (rng.Chance(def == null ? 0.5 : def.Small ? 0.38 : 0.55))
				Card();
		}
		Condition.Apply(horse, Condition.For(horse, Condition.Of(horse.Routine), content));

		void Card()
		{
			var change = racing ? new Condition.Change(1, -3, 13)
				: horse.Freshness > 64 ? horse.Fitness < 72 ? new Condition.Change(9, -6, 6) : new Condition.Change(4, -10, 20)
				: new Condition.Change(1, 8, 2);
			Condition.Apply(horse, Condition.For(horse, change, content));
			if (horse.Routine == Routine.Gallops)
			{
				var young = horse.Age <= 3 ? 1 + 0.4 * ((def?.Likes.GetValueOrDefault("young", 1) ?? 1) - 1) : 1;
				Development.Train(horse, rng.Pick([Attr.Speed, Attr.Stamina, Attr.Foot, Attr.Gate, Attr.Sense]), 0.9, young);
				Development.Train(horse, horse.Now[0] >= horse.Now[2] ? Attr.Speed : Attr.Stamina, 0.5, young);
				if (rng.Chance(Condition.Risk(horse, 0.8, content)))
					horse.Setback = Condition.Problem(rng);
			}
		}
	}

	/// <summary>Is the horse due a run this week?</summary>
	private static bool Ready(Horse horse, TrainerDef def, int week, Rng rng)
	{
		if (horse.Off || horse.Watch || horse.Freshness < 58 || horse.Fitness < 52)
			return false;
		if (horse.Age == 2 && week < BookWriter.BabyRaces)
			return false;
		if (horse.LastRace is not { } last)
			return rng.Chance(0.45);
		var weeks = week - last.Week;
		// Nobody with a real Cup horse runs it in the two weeks before.
		if (week is SeasonState.LastWeek - 2 or SeasonState.LastWeek - 1 && Figures.Rating(horse.Now, Figures.BestTrip(horse.Now)) > (horse.Age == 2 ? 62 : 73))
			return false;
		// Good horses are not run every other week: their races are picked, and prepared for.
		var due = (def?.Rhythm ?? 3) + (horse.Age >= 6 ? -0.3 : 0) + Num.Share(Figures.Rating(horse.Now, 8), 68, 80) * 1.8;
		return weeks >= 2 && rng.Chance(Num.Share(weeks, due - 1.6, due + 0.9));
	}

	/// <summary>How much a trainer likes a race for a horse: the chance, the money and taste. 0 is no.</summary>
	public static double Want(Horse horse, RaceCard race, TrainerDef def, ulong seed)
	{
		var forTag = Conditions.NeedsTag(horse, race);
		if (Conditions.Bar(horse, race, forTag) != null)
			return 0;
		// The trainer's opinion of the horse is a fixed, slightly wrong number.
		var opinion = Rng.Stream(seed, $"opinion:{horse.Id}").Normal(0, Misjudged);
		var margin = Figures.Rating(horse.Now, race.Furlongs) + BookWriter.Liking(horse, race.Surface) + opinion - Figures.ClassPar(race);
		if (margin < (race.Type == RaceType.Stakes ? -13 : -11))
			return 0;
		var chance = Form.WinChance(margin + 4, 8);
		// The best horses do not chase small stakes: they are kept for the big ones.
		if (race.Type == RaceType.Stakes && race.Grade == 0 && margin > 4)
			chance *= 0.4;
		var worth = chance * race.Purse * 0.75 + 600 - race.Fee * 0.7;
		if (worth <= 0)
			return 0;
		var boldness = def?.Boldness ?? 0.5;
		if (race.ForSale || forTag)
		{
			// Would somebody take it for less than it is worth, at its best trip or to a buyer who reads its record? Bold
			// trainers mind less, and count the tag as a sale.
			var value = Figures.PriceOf(Figures.Rating(horse.Now, Figures.BestTrip(horse.Now)) + opinion);
			if (horse.Lines.Count > 0)
				value = Math.Max(value, 0.82 * Figures.Value(horse));
			var given = value / race.Tag;
			if (given > 1.1)
				worth *= Math.Max(0, 1 - (given - 1.1) * (3.2 - 2.2 * boldness));
		}
		double Taste(string what) => def?.Likes.GetValueOrDefault(what, 1) ?? 1;
		worth *= Taste(race.Type.ToString()) * Taste(race.Surface.ToString()) * Taste(race.Sprint ? "sprint" : "route");
		return worth;
	}

	/// <summary>
	/// May a rival's hand enter this horse? In the winter before the season yours run too, but one that has never raced is
	/// kept for you to bring out.
	/// </summary>
	private static bool InPlay(Horse horse, bool everyone) => horse.Stable != SeasonState.Mine || everyone && horse.Career().Starts > 0;

	/// <summary>Every rival horse that is due looks for a race this week, and waits if a better one is coming.</summary>
	public static void Enter(SeasonState state, GameContent content, int week, Rng rng, bool everyone = false)
	{
		var races = state.Book.Where(r => r.Week == week).ToList();
		var soon = state.Book.Where(r => r.Week > week && r.Week <= week + 2).ToList();
		var wishes = new List<(Horse Horse, RaceCard Race, double Want)>();
		foreach (var race in races.Where(r => r.Cup).OrderByDescending(r => r.Purse))
			FillCup(state, content, race);
		foreach (var horse in state.Horses)
		{
			if (!InPlay(horse, everyone) || state.Market.Exists(m => m.Horse == horse.Id) || state.EnteredIn(horse.Id) != null)
				continue;
			var def = Def(state, content, horse.Stable);
			if (!Ready(horse, def, week, rng))
				continue;
			RaceCard best = null, second = null;
			double most = 0, next = 0;
			foreach (var race in races)
			{
				var want = Want(horse, race, def, state.Seed) * rng.Range(0.85, 1.15);
				if (want > most)
				{
					(second, next) = (best, most);
					(best, most) = (race, want);
				}
				else if (want > next)
					(second, next) = (race, want);
			}
			if (best == null)
				continue;
			// Patient trainers wait for a clearly better spot, unless this one is a stakes race they aimed at.
			var patience = 1.25 + 0.6 * (def?.Boldness ?? 0.5);
			if (best.Type != RaceType.Stakes && soon.Any(r => Want(horse, r, def, state.Seed) > most * patience) && rng.Chance(0.7))
				continue;
			wishes.Add((horse, best, most));
			if (second != null)
				wishes.Add((horse, second, next * 0.5));
		}
		Settle(state, content, wishes);
		Hustle(state, content, week, races, rng, everyone);
	}

	/// <summary>Cup Day: the best horses there are, each in the race that suits it most. One place is left for you.</summary>
	private static void FillCup(SeasonState state, GameContent content, RaceCard race)
	{
		double Fit(Horse horse, RaceCard r) => Figures.Rating(horse.Now, r.Furlongs) + BookWriter.Liking(horse, r.Surface) - Figures.ClassPar(r);
		var others = state.Book.Where(r => r.Week == race.Week && r.Cup && r != race).ToList();
		var field = state.Horses.Where(h => h.Stable != SeasonState.Mine && Conditions.Bar(h, race) == null && h.Freshness >= 60 && h.Fitness >= 55 && state.EnteredIn(h.Id) == null
				&& !state.Market.Exists(m => m.Horse == h.Id) && Fit(h, race) > -15
				&& !others.Any(r => Conditions.Bar(h, r) == null && Fit(h, r) > Fit(h, race) + 1))
			.OrderByDescending(h => 0.6 * Public(h, race) + 0.4 * Figures.Rating(h.Now, race.Furlongs)).Take(9);
		foreach (var horse in field.ToList())
			race.Entries.Add(new Entry { Horse = horse.Id, Weight = Conditions.Weight(horse, race), Tactics = Riding(horse, race, Def(state, content, horse.Stable)) });
	}

	/// <summary>
	/// A short race sends the racing secretary round the barns: horses that were not due yet, but are fit to run, are
	/// talked into it.
	/// </summary>
	private static void Hustle(SeasonState state, GameContent content, int week, List<RaceCard> races, Rng rng, bool everyone)
	{
		foreach (var race in races.Where(r => r.Entries.Count < 7).OrderByDescending(r => r.Entries.Count))
		{
			var willing = state.Horses.Where(h => InPlay(h, everyone) && !h.Off && !h.Watch && h.Freshness >= 64 && h.Fitness >= 55 && (h.Age > 2 || week >= BookWriter.BabyRaces)
					&& week - (h.LastRace?.Week ?? -99) >= 2 && state.EnteredIn(h.Id) == null && !state.Market.Exists(m => m.Horse == h.Id))
				.Select(h => (Horse: h, Def: Def(state, content, h.Stable)))
				.Select(h => (h.Horse, h.Def, Want: Want(h.Horse, race, h.Def, state.Seed)))
				.Where(h => h.Want > 0 && rng.Chance(0.7)).OrderByDescending(h => h.Want).Take(7 - race.Entries.Count).ToList();
			foreach (var (horse, def, _) in willing)
				race.Entries.Add(new Entry { Horse = horse.Id, Weight = Conditions.Weight(horse, race), ForTag = Conditions.NeedsTag(horse, race), Tactics = Riding(horse, race, def) });
		}
	}

	private static void Settle(SeasonState state, GameContent content, List<(Horse Horse, RaceCard Race, double Want)> wishes)
	{
		// Races fill in order of how good the horses are: the best records get into stakes, the keenest into the rest.
		var used = new HashSet<int>();
		foreach (var (horse, race, _) in wishes.OrderByDescending(w => w.Race.Type == RaceType.Stakes ? 1e6 + w.Horse.Career().Earnings + 20000 * w.Horse.LastRace?.Figure ?? 0 : w.Want))
		{
			var room = race.Cup ? RaceCard.MostRunners - 1 : race.Type == RaceType.Stakes ? 10 : 9;
			if (used.Contains(horse.Id) || race.Entries.Count >= room)
				continue;
			used.Add(horse.Id);
			race.Entries.Add(new Entry { Horse = horse.Id, Weight = Conditions.Weight(horse, race), ForTag = Conditions.NeedsTag(horse, race), Tactics = Riding(horse, race, Def(state, content, horse.Stable)) });
		}
	}

	/// <summary>Some rivals have a way of doing things. The others let a horse be itself, and after a few races they know what it needs.</summary>
	private static Tactics Riding(Horse horse, RaceCard race, TrainerDef def)
	{
		if (def?.Riding == "send" && horse.Early < 0.4)
			return new Tactics { Position = PositionCall.Lead };
		if (horse.Lines.Count < 3)
			return new Tactics();
		var room = horse.Quirks.Contains("claustrophobic") || race.Surface == Surface.Dirt && horse.Quirks.Contains("kickback");
		var run = Physiology.RunLength(Physiology.Sharpness(horse[Attr.Foot], horse[Attr.Speed], horse[Attr.Stamina])) * (horse.Quirks.Contains("hangs") ? Preparation.StopsEarly : 1);
		var move = Tactics.MoveFor(run);
		// The patient ones never go early, and come through on the inside with whatever has not run yet.
		if (def?.Riding == "patient" && horse.Early > 0.3 && !room)
			return new Tactics { Move = move == MoveCall.Early ? MoveCall.OnTheTurn : move, Path = PathCall.SaveGround };
		return new Tactics { Move = move, Path = room ? PathCall.StayClear : PathCall.JockeysCall };
	}

	/// <summary>Gives every rival runner a jockey: the stable's first call if free, otherwise whoever is left and best.</summary>
	public static void NameRiders(SeasonState state, GameContent content, RaceCard race, Rng rng)
	{
		var taken = race.Entries.Where(e => e.Jockey >= 0).Select(e => e.Jockey).ToHashSet();
		foreach (var entry in race.Entries.Where(e => e.Jockey < 0).OrderByDescending(e => Public(state.Horse(e.Horse), race)))
		{
			var def = Def(state, content, state.Horse(entry.Horse).Stable);
			var first = content.Jockeys.FindIndex(j => j.Name == def?.Jockey);
			if (first < 0 || taken.Contains(first))
			{
				var free = Enumerable.Range(0, content.Jockeys.Count).Where(i => !taken.Contains(i)).ToList();
				if (free.Count == 0)
					free = [.. Enumerable.Range(0, content.Jockeys.Count)];
				first = rng.Pick(free, i => 0.15 + Math.Pow(content.Jockeys[i].Tactics + content.Jockeys[i].Drive, race.Type == RaceType.Stakes ? 5 : 2));
			}
			taken.Add(first);
			entry.Jockey = first;
		}
	}

	public static double Public(Horse horse, RaceCard race) => Form.Public(horse, race.Furlongs, race.Surface) ?? (horse.Age == 2 ? 50 : 52);

	/// <summary>Rivals' claims for a race. A horse worth clearly more than its tag draws them.</summary>
	public static void Claims(SeasonState state, GameContent content, RaceCard race, Rng rng)
	{
		foreach (var entry in race.Entries)
		{
			if (!race.ForSale && !entry.ForTag)
				continue;
			var horse = state.Horse(entry.Horse);
			foreach (var stable in state.Stables)
			{
				if (stable.Id == SeasonState.Mine || stable.Id == horse.Stable)
					continue;
				if (rng.Chance(ClaimChance(state, content, horse, race, stable)))
					race.Claims.Add(new Claim { Horse = horse.Id, Stable = stable.Id, Price = race.Tag });
			}
		}
	}

	private static double ClaimChance(SeasonState state, GameContent content, Horse horse, RaceCard race, Stable stable)
	{
		var def = Def(state, content, stable.Id);
		if (state.Horses.Count(h => h.Stable == stable.Id) >= def.Horses + 2)
			return 0;
		var bargain = Figures.Value(horse) / (double)race.Tag;
		// On a better circuit more people have a chequebook with them, and know what they see.
		return Math.Clamp((bargain - 0.85) * 0.16, 0, 0.14) * def.Boldness * def.Likes.GetValueOrDefault("claims", stable.Small ? 0.35 : 0.8) * (1 + (state.Class - 1) * 0.35);
	}

	/// <summary>Chance that somebody claims this horse out of this race.</summary>
	public static double ClaimRisk(SeasonState state, GameContent content, Horse horse, RaceCard race)
	{
		var safe = 1.0;
		foreach (var stable in state.Stables)
			if (stable.Id != SeasonState.Mine && stable.Id != horse.Stable)
				safe *= 1 - ClaimChance(state, content, horse, race, stable);
		return 1 - safe;
	}
}
