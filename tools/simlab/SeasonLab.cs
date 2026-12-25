using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using HorseGame.Core;
using HorseGame.Core.Bots;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;

namespace HorseGame.Lab;

/// <summary>Whole seasons played by bots: does the game hold together, and which plans win?</summary>
public static class SeasonLab
{
	private static GameContent _content;

	public static GameContent Content => _content ??= GameContent.Load(name => File.ReadAllText(Path.Combine(Root(), "data", name + ".json")));

	/// <summary>The project folder, found by walking up from the program.</summary>
	private static string Root()
	{
		var at = new DirectoryInfo(AppContext.BaseDirectory);
		while (at != null && !File.Exists(Path.Combine(at.FullName, "project.godot")))
			at = at.Parent;
		return at?.FullName ?? throw new DirectoryNotFoundException("project.godot");
	}

	/// <summary>One season told week by week: the first thing to read when something looks odd.</summary>
	public static void Diary(Options options)
	{
		var plan = BotPlan.All.First(p => p.Name == options.Text("plan", "careful"));
		var seed = (ulong)options.Whole("seed", 1);
		var clock = Stopwatch.StartNew();
		var engine = SeasonEngine.Start(Content, new SeasonOptions { Seed = seed, Barn = options.Text("barn", plan.Barn), Class = options.Whole("class", 1) });
		var s = engine.S;
		Console.WriteLine($"World and winter: {clock.ElapsedMilliseconds} ms. {s.Horses.Count} horses.");
		foreach (var h in s.MyHorses)
			Console.WriteLine($"  {h.Name} ({h.BarnName}), {h.Age}yo {h.CoatName} {h.SexName} by {h.Sire}, {h.Temperament}, {h.Growth}, now {string.Join("/", h.Now.Select(x => x.ToString("0")))} top {string.Join("/", h.Ceiling.Select(x => x.ToString("0")))}, early {h.Early:0.0}, quirks {string.Join(",", h.Quirks)}, before {h.Before}, winter {string.Join(" ", h.Lines.Select(l => $"{l.Finish}/{l.Field}({l.Figure})"))}, value {Figures.Value(h):N0}");
		var bot = new SeasonBot(engine, plan, seed);
		while (s.Phase != Phase.Over)
		{
			var (week, phase, money) = (s.Week, s.Phase, s.Money);
			var played = new List<string>();
			bot.Step();
			if (phase == Phase.Planning)
			{
				foreach (var p in s.Log)
					played.Add($"{p.Card}{(p.Horses.Count > 0 ? ":" + string.Join("+", p.Horses.Select(id => s.Horse(id).BarnName)) : "")}");
				Console.WriteLine($"Week {week}: ${s.Money:N0}, {s.Me.Points} pts (rank {engine.Rank}), {s.MyHorses.Count()} horses. Cards {string.Join(", ", played)}");
				foreach (var h in s.MyHorses)
					Console.WriteLine($"    {h.BarnName,-10} F{h.Fitness,3:0} R{h.Freshness,3:0} E{h.Edge,3:0} {(h.Off ? h.Setback.Name : h.Routine),-8} {(s.EnteredIn(h.Id) is { } r ? $"in {Conditions.Title(r)} {Units.ShortDistance(r.Furlongs)} {r.Surface}, {r.Entries.Count} run, {engine.Content.Jockeys[r.Entries.Find(e => e.Horse == h.Id).Jockey].Name}" : "")}");
			}
			if (phase == Phase.RaceDay)
			{
				foreach (var outcome in engine.Outcomes.Values.Where(o => o.Reviews.Count > 0))
					foreach (var review in outcome.Reviews)
					{
						var h = s.Horse(review.Horse);
						var line = outcome.Lines.Find(l => outcome.Result.Runners[outcome.Lines.IndexOf(l)].Entrant.HorseId == h.Id);
						Console.WriteLine($"    >> {h.Name} {SeasonEngine.Ordinal(line.Finish)} of {line.Field}, {line.Behind:0.0} back, fig {line.Figure}, ${line.Earned:N0} [{line.Note}] {review.Headline} | {string.Join("; ", review.Reasons.Select(x => $"{x.What} {x.Lengths:+0.0;-0.0}"))}");
					}
			}
			if (phase == Phase.Break)
				Console.WriteLine($"  Break: {s.Stalls} stalls, staff {string.Join(", ", s.Staff.Select(x => x.Def))}");
		}
		foreach (var news in s.News.TakeLast(options.Whole("news", 0)))
			Console.WriteLine($"  [{news.Week}] {news.Text}");
		Console.WriteLine($"End: {s.Ending} in week {s.Week}, ${s.Money:N0}, {s.Me.Points} pts, rank {engine.Rank}. {s.Me.Starts}: {s.Me.Wins}-{s.Me.Seconds}-{s.Me.Thirds}, stakes {s.Me.StakesWins}");
		foreach (var stable in s.Standings().Take(10))
			Console.WriteLine($"   {stable.Points,4} {stable.Trainer,-24} {stable.Starts}: {stable.Wins}-{stable.Seconds}-{stable.Thirds} stakes {stable.StakesWins} ${stable.Earnings:N0}");
		Console.WriteLine($"[{clock.ElapsedMilliseconds} ms]");
	}

	private sealed record Season(Ending Ending, int Week, int Money, int Points, int Rank, Stable Me, int Stakes, int Best, int Horses, int At8, int At16, int LowMoney, int Setbacks);

	private static Season Play(BotPlan plan, ulong seed, int level)
	{
		var engine = SeasonEngine.Start(Content, new SeasonOptions { Seed = seed, Barn = plan.Barn, Class = level });
		var s = engine.S;
		var bot = new SeasonBot(engine, plan, seed);
		int at8 = 0, at16 = 0, low = int.MaxValue;
		while (s.Phase != Phase.Over)
		{
			bot.Step();
			low = Math.Min(low, s.Money);
			if (s.Phase == Phase.Evening && s.Week == 8)
				at8 = s.Me.Points;
			if (s.Phase == Phase.Evening && s.Week == 16)
				at16 = s.Me.Points;
		}
		return new Season(s.Ending, s.Week, s.Money, s.Me.Points, engine.Rank, s.Me, s.Me.StakesWins, s.Stables.Where(x => x.Id != 0).Max(x => x.Points), s.MyHorses.Count(), at8, at16, low, s.News.Count(n => n.Kind == "vet"));
	}

	public static void Plans(Options options)
	{
		var seasons = options.Whole("seeds", 24);
		var level = options.Whole("class", 1);
		var only = options.Text("plan");
		Console.WriteLine($"{seasons} seasons each at class {level}");
		Console.WriteLine($"{"plan",-10}{"success",9}{"leading",9}{"cup",6}{"lost wk8",10}{"wk16",6}{"broke",7} | {"points",7}{"rank",6}{"best rival",11}{"at wk8",8}{"wk16",6} | {"starts",7}{"win%",6}{"money%",8}{"stakes",8}{"earned",10}{"money",10}{"horses",8}{"vet",5}");
		foreach (var plan in BotPlan.All.Where(p => only == null || only.Split(',').Contains(p.Name)))
		{
			var all = Lab.Many(seasons, seed => Play(plan, seed, level));
			double Of(Func<Season, bool> test) => all.Count(test) / (double)all.Length;
			var starts = all.Sum(x => x.Me.Starts);
			Console.WriteLine($"{plan.Name,-10}{Of(x => x.Ending >= Ending.LeadingTrainer),9:0%}{Of(x => x.Ending is Ending.LeadingTrainer or Ending.GrandSeason),9:0%}{Of(x => x.Ending is Ending.CupWinner or Ending.GrandSeason),6:0%}{Of(x => x.Ending == Ending.NoStalls && x.Week == 8),10:0%}{Of(x => x.Ending == Ending.NoStalls && x.Week == 16),6:0%}{Of(x => x.Ending == Ending.Broke),7:0%} | "
				+ $"{all.Average(x => x.Points),7:0}{all.Average(x => x.Rank),6:0.0}{all.Average(x => x.Best),11:0}{all.Average(x => x.At8),8:0}{all.Where(x => x.At16 > 0).Select(x => (double)x.At16).DefaultIfEmpty(0).Average(),6:0} | "
				+ $"{starts / (double)all.Length,7:0}{all.Sum(x => x.Me.Wins) / (double)starts,6:0%}{all.Sum(x => x.Me.Wins + x.Me.Seconds + x.Me.Thirds) / (double)starts,8:0%}{all.Average(x => x.Stakes),8:0.0}{all.Average(x => x.Me.Earnings),10:N0}{all.Average(x => x.Money),10:N0}{all.Average(x => x.Horses),8:0.0}{all.Average(x => x.Setbacks),5:0.0}");
		}
	}
}
