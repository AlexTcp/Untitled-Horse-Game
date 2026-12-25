using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core;
using HorseGame.Core.Bots;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;

namespace HorseGame.Lab;

/// <summary>Is the racing world in balance? Field sizes, class levels, favourites, form, condition and claims.</summary>
public static class WorldLab
{
	private sealed class Tally
	{
		public readonly List<(string Kind, int Field, double Win, double Par, double Mean, bool Turf, double Furlongs)> Races = [];
		public readonly List<(double Fit, double Fresh, double Edge, bool Mine)> Condition = [];
		public readonly List<(int Rank, int Field, int Finish)> Public = [];
		public readonly List<(int Rank, int Field, int Finish)> True = [];
		public readonly List<(double Value, int Tag, bool Claimed)> Tags = [];
		public readonly List<double> Margins = [];
		public readonly List<double> Improve = [];
		public readonly List<(int Post, int Field, int Finish, bool TwoTurns, int First, int Fronts, double Early, bool Turf)> Trips = [];
		public int Setbacks, Starts, Horses, Shippers;
		public List<(string Name, int Horses, int Starts, int Wins, int Stakes, int Points)> Stables = [];
	}

	public static void World(Options options)
	{
		var seasons = options.Whole("seeds", 8);
		var plan = BotPlan.All.First(p => p.Name == options.Text("plan", "careful"));
		var level = options.Whole("class", 1);
		var tallies = Lab.Many(seasons, seed => One(plan, seed, level));

		Console.WriteLine($"{seasons} seasons\n{"class",-22}{"races",6}{"field",7}{"win fig",9}{"par",6}{"diff",6}{"field mean",12}");
		foreach (var g in tallies.SelectMany(t => t.Races).GroupBy(r => r.Kind).OrderBy(g => g.Average(r => r.Win)))
			Console.WriteLine($"{g.Key,-22}{g.Count() / (double)seasons,6:0.0}{g.Average(r => r.Field),7:0.0}{g.Average(r => r.Win),9:0.0}{g.Average(r => r.Par),6:0.0}{g.Average(r => r.Win - r.Par),6:0.0}{g.Average(r => r.Mean),12:0.0}");

		foreach (var mine in new[] { false, true })
		{
			var c = tallies.SelectMany(t => t.Condition).Where(x => x.Mine == mine).ToList();
			if (c.Count > 0)
				Console.WriteLine($"{(mine ? "Your runners" : "Rival runners")}: fitness {c.Average(x => x.Fit):0} (10% below {At(c.Select(x => x.Fit), .1):0}), freshness {c.Average(x => x.Fresh):0} ({At(c.Select(x => x.Fresh), .1):0}), edge {c.Average(x => x.Edge):0} ({At(c.Select(x => x.Edge), .1):0} to {At(c.Select(x => x.Edge), .9):0})");
		}
		foreach (var (name, list) in new[] { ("public form", tallies.SelectMany(t => t.Public).ToList()), ("true ability", tallies.SelectMany(t => t.True).ToList()) })
			Console.WriteLine($"Favourite by {name}: wins {list.Where(x => x.Rank == 1).Average(x => x.Finish == 1 ? 1.0 : 0):0%}, in the money {list.Where(x => x.Rank == 1).Average(x => x.Finish <= 3 ? 1.0 : 0):0%}; second choice {list.Where(x => x.Rank == 2).Average(x => x.Finish == 1 ? 1.0 : 0):0%}, third {list.Where(x => x.Rank == 3).Average(x => x.Finish == 1 ? 1.0 : 0):0%}, last {list.Where(x => x.Rank == x.Field).Average(x => x.Finish == 1 ? 1.0 : 0):0%}");
		var trips = tallies.SelectMany(t => t.Trips).ToList();
		foreach (var two in new[] { false, true })
		{
			var some = trips.Where(t => t.TwoTurns == two && t.Field >= 7).ToList();
			Console.WriteLine($"{(two ? "Two turns" : "One turn "),-10} wins against a fair share by post: " + string.Join(" ", Enumerable.Range(1, 11).Select(p => some.Where(t => t.Post == p).ToList()).Where(l => l.Count > 20).Select(l => $"{l.Count(t => t.Finish == 1) / l.Sum(t => 1.0 / t.Field),5:0.00}"))
				+ $"   first at the first call wins {Part(some.Where(t => t.First == 1), t => t.Finish == 1)} ({Part(some.Where(t => t.First == 1 && t.Fronts <= 1), t => t.Finish == 1)} alone, {Part(some.Where(t => t.First == 1 && t.Fronts >= 3), t => t.Finish == 1)} against two or more), is out of the money {Part(some.Where(t => t.First == 1), t => t.Finish > 3)}");
			Console.WriteLine($"{"",-10} wins against a fair share by style: " + string.Join("  ", new[] { ("front", 0.0, 0.2), ("stalk", 0.2, 0.45), ("mid", 0.45, 0.75), ("close", 0.75, 1.01) }.Select(b => (b.Item1, some.Where(t => t.Early >= b.Item2 && t.Early < b.Item3).ToList())).Select(b => $"{b.Item1} {b.Item2.Count(t => t.Finish == 1) / b.Item2.Sum(t => 1.0 / t.Field):0.00}")));
		}
		var tags = tallies.SelectMany(t => t.Tags).ToList();
		Console.WriteLine($"Claiming: {tags.Average(t => t.Claimed ? 1.0 : 0):0.0%} of runners claimed; value over tag averages {tags.Average(t => t.Value / t.Tag):0.00} (middle half {At(tags.Select(t => t.Value / t.Tag), .25):0.00} to {At(tags.Select(t => t.Value / t.Tag), .75):0.00})");
		Console.WriteLine($"Setbacks {tallies.Average(t => t.Setbacks):0.0} a season over {tallies.Average(t => t.Starts):0} starts by {tallies.Average(t => t.Horses):0} horses; shipped in {tallies.Average(t => t.Shippers):0.0}. Winning margin middle {At(tallies.SelectMany(t => t.Margins), .5):0.0}, one in ten over {At(tallies.SelectMany(t => t.Margins), .9):0.0} lengths. Last horse back: see races.");
		Console.WriteLine($"{"stable",-26}{"horses",7}{"starts",7}{"wins",6}{"stakes",7}{"points",8}");
		foreach (var g in tallies.SelectMany(t => t.Stables).GroupBy(s => s.Name).OrderByDescending(g => g.Average(s => s.Points)).Take(options.Whole("stables", 14)))
			Console.WriteLine($"{g.Key,-26}{g.Average(s => s.Horses),7:0.0}{g.Average(s => s.Starts),7:0}{g.Average(s => s.Wins),6:0.0}{g.Average(s => s.Stakes),7:0.0}{g.Average(s => s.Points),8:0}");
		var tops = tallies.Select(t => t.Stables.Where(s => s.Name != "YOU").Max(s => s.Points)).OrderBy(x => x).ToList();
		Console.WriteLine($"Best rival's points: {string.Join(" ", tops)}");
	}

	private static string Part<T>(IEnumerable<T> all, Func<T, bool> which)
	{
		var list = all.ToList();
		return list.Count == 0 ? "-" : $"{list.Count(which) / (double)list.Count:0%}";
	}

	private static double At(IEnumerable<double> values, double share)
	{
		var list = values.OrderBy(v => v).ToList();
		return list.Count == 0 ? 0 : list[(int)(share * (list.Count - 1))];
	}

	private static Tally One(BotPlan plan, ulong seed, int level)
	{
		var t = new Tally();
		var engine = SeasonEngine.Start(SeasonLab.Content, new SeasonOptions { Seed = seed, Barn = plan.Barn, Class = level });
		var s = engine.S;
		var bot = new SeasonBot(engine, plan, seed);
		var known = s.Horses.Select(h => h.Id).ToHashSet();
		var hurt = new HashSet<int>();
		while (s.Phase != Phase.Over)
		{
			var racing = s.Phase == Phase.Planning;
			bot.Step();
			if (racing && s.Phase == Phase.RaceDay)
			{
				foreach (var race in s.ThisWeek)
				{
					var field = race.Entries.Select(e => s.Horse(e.Horse)).ToList();
					foreach (var horse in field)
						t.Condition.Add((horse.Fitness, horse.Freshness, horse.Edge, horse.Stable == SeasonState.Mine));
					var byForm = field.OrderByDescending(h => Rivals.Public(h, race)).Select(h => h.Id).ToList();
					var byTruth = field.OrderByDescending(h => Figures.Rating(h.Now, race.Furlongs) + BookWriter.Liking(h, race.Surface)).Select(h => h.Id).ToList();
					var values = field.ToDictionary(h => h.Id, h => Figures.Value(h));
					var claims = race.Claims.Select(c => c.Horse).ToHashSet();
					var outcome = engine.Run(race.Id, record: false);
					foreach (var (list, into) in new[] { (byForm, t.Public), (byTruth, t.True) })
						for (var i = 0; i < list.Count; i++)
							into.Add((i + 1, list.Count, outcome.Result.Runners.First(r => r.Entrant.HorseId == list[i]).Position));
					var kind = race.Type == RaceType.Stakes ? $"Stakes {race.Ages}{(race.Fillies ? " F" : "")} G{race.Grade}" : race.Type == RaceType.Claiming ? $"Claiming {race.Tag / 1000.0:00.0}k" : race.Type == RaceType.MaidenSpecial ? $"MaidenSpecial {race.Ages}" : race.Type.ToString();
					t.Races.Add((kind, field.Count, outcome.Lines[0].Figure, Figures.ClassPar(race), field.Average(h => Figures.Rating(h.Now, race.Furlongs)), race.Surface == Surface.Turf, race.Furlongs));
					var fronts = field.Count(h => h.Early < 0.2);
					foreach (var r in outcome.Result.Runners)
						t.Trips.Add((r.Index + 1, field.Count, r.Position, race.Furlongs >= 8, r.Calls[0].Position, fronts, s.Horse(r.Entrant.HorseId).Early, race.Surface == Surface.Turf));
					t.Margins.Add(outcome.Result.Runners.Count > 1 ? outcome.Result.Runners[1].Behind : 0);
					t.Starts += field.Count;
					if (race.ForSale)
						foreach (var horse in field)
							t.Tags.Add((values[horse.Id], race.Tag, claims.Contains(horse.Id)));
				}
			}
			foreach (var horse in s.Horses)
				if (horse.Off ? hurt.Add(horse.Id) : hurt.Remove(horse.Id) && false)
					t.Setbacks++;
		}
		t.Horses = s.Horses.Count;
		t.Shippers = s.Horses.Count(h => !known.Contains(h.Id));
		foreach (var stable in s.Stables)
			t.Stables.Add((stable.Id == 0 ? "YOU" : stable.Trainer, s.Horses.Count(h => h.Stable == stable.Id), stable.Starts, stable.Wins, stable.StakesWins, stable.Reputation));
		return t;
	}
}
