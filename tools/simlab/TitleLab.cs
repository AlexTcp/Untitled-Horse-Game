using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Bots;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;

namespace HorseGame.Lab;

/// <summary>What it takes to be leading trainer: who scores the points of each meet, and with what.</summary>
public static class TitleLab
{
	private sealed record Row(int Meet, int Points, int Starts, int Wins, int Horses, double Class, string Best, int BestPoints, int BestStarts, int BestWins, int BestHorses, double BestClass, bool Lead);

	public static void Title(Options options)
	{
		var level = options.Whole("class", 1);
		foreach (var name in options.Text("plan", "careful,claiming,bigbarn").Split(','))
		{
			var plan = BotPlan.All.First(p => p.Name == name);
			var rows = Lab.Many(options.Whole("seeds", 12), seed => Play(plan, seed, level)).SelectMany(x => x).ToList();
			for (var meet = 0; meet < 3; meet++)
			{
				var some = rows.Where(r => r.Meet == meet).ToList();
				if (some.Count > 0)
					Console.WriteLine($"{name,-9}{new[] { "spring", "summer", "fall" }[meet],-7} leads {some.Average(r => r.Lead ? 1.0 : 0),4:0%}: wins {some.Average(r => r.Wins),4:0.0} of {some.Average(r => r.Starts),4:0.0} with {some.Average(r => r.Horses):0.0} horses, class {some.Average(r => r.Class):0}, points {some.Average(r => r.Points),3:0}"
						+ $" | best rival wins {some.Average(r => r.BestWins),4:0.0} of {some.Average(r => r.BestStarts),4:0.0} with {some.Average(r => r.BestHorses):0.0}, class {some.Average(r => r.BestClass):0}, points {some.Average(r => r.BestPoints),3:0}: {string.Join(", ", some.GroupBy(r => r.Best).OrderByDescending(g => g.Count()).Take(4).Select(g => $"{g.Key} {g.Count()}"))}");
			}
		}
	}

	private static List<Row> Play(BotPlan plan, ulong seed, int level)
	{
		var engine = SeasonEngine.Start(SeasonLab.Content, new SeasonOptions { Seed = seed, Barn = plan.Barn, Class = level });
		var s = engine.S;
		var bot = new SeasonBot(engine, plan, seed);
		var scores = new List<(int Meet, int Stable, int Horse, int Points, bool Win, double Class)>();
		while (s.Phase != Phase.Over)
		{
			bot.Step();
			if (s.Phase != Phase.RaceDay)
				continue;
			foreach (var race in s.ThisWeek)
			{
				var outcome = engine.Run(race.Id, record: false);
				foreach (var (runner, line) in outcome.Result.Runners.Zip(outcome.Lines))
				{
					scores.Add(((s.Week - 1) / 8, line.StableWas, runner.Entrant.HorseId, SeasonEngine.Points(race, runner.Position), runner.Position == 1, Figures.ClassPar(race)));
				}
			}
		}
		var rows = new List<Row>();
		foreach (var meet in scores.GroupBy(x => x.Meet))
		{
			var stables = meet.GroupBy(x => x.Stable).Select(g => (g.Key, Wins: g.Count(x => x.Win), Points: g.Sum(x => x.Points), Starts: g.Count(), Horses: g.Select(x => x.Horse).Distinct().Count(), Class: g.Average(x => x.Class))).ToList();
			var mine = stables.Find(x => x.Key == 0);
			var best = stables.Where(x => x.Key != 0).OrderByDescending(x => x.Wins).ThenByDescending(x => x.Points).First();
			rows.Add(new Row(meet.Key, mine.Points, mine.Starts, mine.Wins, mine.Horses, mine.Class, s.Stables[best.Key].Trainer.Split(' ')[^1], best.Points, best.Starts, best.Wins, best.Horses, best.Class, mine.Wins > best.Wins || mine.Wins == best.Wins && mine.Points > best.Points));
		}
		return rows;
	}
}
