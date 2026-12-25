using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Bots;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;

namespace HorseGame.Lab;

/// <summary>
/// Do the others run the way they are? The record of every rival's horse over whole seasons is set against its nature,
/// which no page of the game shows, and the races of every trainer against the taste written into the data.
/// </summary>
public static class CharacterLab
{
	private sealed record Run(Horse Horse, RaceLine Line, SeasonState Season)
	{
		/// <summary>Share of the field in front of it at the first call.</summary>
		public double Early => (Line.Places[0] - 1.0) / (Line.Field - 1);
		public bool Sprint => Line.Furlongs < 8;
	}

	public static void Character(Options options)
	{
		var seeds = options.Whole("seeds", 8);
		var seasons = Lab.Many(seeds, seed => SeasonBot.Play(SeasonLab.Content, BotPlan.All[0], seed).S);
		var runs = (from s in seasons from h in s.Horses where h.Stable != SeasonState.Mine from l in h.Lines where l.Field >= 5 && l.StableWas != SeasonState.Mine select new Run(h, l, s)).ToList();
		var horses = runs.GroupBy(r => r.Horse).Where(g => g.Count() >= 4).Select(g => g.ToList()).ToList();
		Console.WriteLine($"{seeds} seasons, {runs.Count} starts of rivals' horses; {horses.Count} horses with four or more");

		Console.WriteLine("\nRunning style by nature            horses  field in front at the first call   in the first third   in the last third");
		foreach (var style in Enum.GetValues<RunStyle>())
		{
			var group = runs.Where(r => Form.StyleOf(r.Horse.Early) == style).ToList();
			if (group.Count > 0)
				Console.WriteLine($"{Form.Name(style),-34} {group.Select(r => r.Horse).Distinct().Count(),6} {group.Average(r => r.Early),17:0%} {group.Count(r => r.Early < 0.34) / (double)group.Count,31:0%} {group.Count(r => r.Early > 0.66) / (double)group.Count,20:0%}");
		}
		Console.WriteLine($"Same horse, odd starts against even ones: correlation {Correlation(horses.Select(g => (Mean(g, 0, r => r.Early), Mean(g, 1, r => r.Early)))):0.00} in early position, {Correlation(horses.Select(g => (Mean(g, 0, r => r.Line.Figure), Mean(g, 1, r => r.Line.Figure)))):0.00} in figures");

		// What a player could have read off the program after three races, against the next start.
		var next = (from g in horses let past = g.Take(3).Average(r => r.Early) from r in g.Skip(3) select (Guess: Form.StyleOf(past), Real: Form.StyleOf(r.Early))).ToList();
		Console.WriteLine($"Style read from three races, against every later start: the same in {next.Count(n => n.Guess == n.Real) / (double)next.Count:0%}, the same or the next one in {next.Count(n => Math.Abs((int)n.Guess - (int)n.Real) <= 1) / (double)next.Count:0%} of {next.Count}");

		Console.WriteLine("\nFigures of the same horse in sprints against routes");
		foreach (var (name, fits) in new (string, Func<double, bool>)[] { ("best at 6 1/2 furlongs or less", t => t <= 6.5), ("best in between", t => t is > 6.5 and < 8.5), ("best at a mile and a sixteenth or more", t => t >= 8.5) })
		{
			var both = horses.Where(g => fits(Figures.BestTrip(g[0].Horse.Now)) && g.Any(r => r.Sprint) && g.Any(r => !r.Sprint)).Select(g => g.Where(r => r.Sprint).Average(r => r.Line.Figure) - g.Where(r => !r.Sprint).Average(r => r.Line.Figure)).ToList();
			var routes = runs.Where(r => fits(Figures.BestTrip(r.Horse.Now))).Average(r => r.Sprint ? 0.0 : 1);
			Console.WriteLine($"{name,-40} {(both.Count > 0 ? both.Average() : 0),5:+0.0;-0.0} points better in sprints ({both.Count} horses ran both); {routes:0%} of all starts in routes");
		}

		Console.WriteLine("\nFigures of the same horse on two surfaces, by what the first should be worth to it");
		foreach (var (low, high) in new[] { (1, 3), (3, 6), (6, 11) })
		{
			var gaps = (from g in horses from a in Enum.GetValues<Surface>() from b in Enum.GetValues<Surface>() let should = BookWriter.Liking(g[0].Horse, a) - BookWriter.Liking(g[0].Horse, b) where a != b && should >= low && should < high
				let here = g.Where(r => r.Line.Surface == a).ToList() let there = g.Where(r => r.Line.Surface == b).ToList() where here.Count > 0 && there.Count > 0
				select (Should: should, Was: here.Average(r => r.Line.Figure) - there.Average(r => r.Line.Figure))).ToList();
			if (gaps.Count > 0)
				Console.WriteLine($"{low} to {high} points: {gaps.Average(x => x.Should),4:0.0} by nature, {gaps.Average(x => x.Was),5:+0.0;-0.0} in the races ({gaps.Count} pairs)");
		}

		Console.WriteLine("\ntrainer                 starts  claiming  stakes  turf  synthetic  sprints  two and three  five and up  early in front  weeks between  first three  wins: all  turf  synthetic  spring  summer  fall  same horse, spring to fall");
		var byBarn = runs.Where(r => r.Line.Week >= 1).GroupBy(r => r.Season.Stables[r.Line.StableWas].Def).ToDictionary(g => g.Key ?? "", g => g.ToList());
		foreach (var def in SeasonLab.Content.Trainers.Where(t => !t.Small))
			Row(def.Trainer, byBarn.GetValueOrDefault(def.Id) ?? []);
		Row("everybody", [.. byBarn.Values.SelectMany(x => x)]);

		void Row(string name, List<Run> of)
		{
			double Share(Func<Run, bool> what) => of.Count(what) / (double)Math.Max(1, of.Count);
			string Wins(Func<Run, bool> where) => of.Where(where).ToList() is { Count: > 0 } some ? $"{some.Count(r => r.Line.Finish == 1) / (double)some.Count:0%}" : "-";
			var rests = of.GroupBy(r => r.Horse).SelectMany(g => g.Select(r => r.Line.Week).Order().Zip(g.Select(r => r.Line.Week).Order().Skip(1), (a, b) => b - a)).ToList();
			var gains = (from g in of.GroupBy(r => r.Horse) let first = g.Where(r => r.Line.Week <= 8).ToList() let last = g.Where(r => r.Line.Week >= 17).ToList() where first.Count > 0 && last.Count > 0 select last.Average(r => (double)r.Line.Figure) - first.Average(r => (double)r.Line.Figure)).ToList();
			Console.WriteLine($"{name,-22} {of.Count / (double)seeds,7:0} {Share(r => r.Line.Tag > 0),9:0%} {Share(r => r.Line.Stakes),7:0%} {Share(r => r.Line.Surface == Surface.Turf),5:0%} {Share(r => r.Line.Surface == Surface.Synthetic),10:0%} {Share(r => r.Sprint),8:0%} {Share(r => r.Horse.Age <= 3),14:0%} {Share(r => r.Horse.Age >= 5),12:0%} {(of.Count > 0 ? of.Average(r => r.Early) : 0),15:0%} {(rests.Count > 0 ? rests.Average() : 0),14:0.0} {Share(r => r.Line.Finish <= 3),12:0%} {Wins(_ => true),10} {Wins(r => r.Line.Surface == Surface.Turf),5} {Wins(r => r.Line.Surface == Surface.Synthetic),10} {Wins(r => r.Line.Week <= 8),7} {Wins(r => r.Line.Week is > 8 and <= 16),7} {Wins(r => r.Line.Week > 16),5} {(gains.Count > 0 ? gains.Average() : 0),12:+0.0;-0.0} points ({gains.Count})");
		}
	}

	private static double Mean(List<Run> runs, int odd, Func<Run, double> what) => runs.Where((_, i) => i % 2 == odd).Average(what);

	private static double Correlation(IEnumerable<(double X, double Y)> pairs)
	{
		var list = pairs.ToList();
		var (mx, my) = (list.Average(p => p.X), list.Average(p => p.Y));
		return list.Sum(p => (p.X - mx) * (p.Y - my)) / Math.Sqrt(list.Sum(p => (p.X - mx) * (p.X - mx)) * list.Sum(p => (p.Y - my) * (p.Y - my)));
	}
}
