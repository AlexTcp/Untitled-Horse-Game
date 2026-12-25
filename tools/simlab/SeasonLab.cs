using System.Globalization;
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
				Console.WriteLine($"Week {week}: ${s.Money:N0}, {s.Me.MeetWins} wins, {s.Me.Points} pts (rank {engine.Rank}), {s.MyHorses.Count()} horses. Cards {string.Join(", ", played)}");
				foreach (var h in s.MyHorses)
					Console.WriteLine($"    {h.BarnName,-10} F{h.Fitness,3:0} R{h.Freshness,3:0} E{h.Edge,3:0} {(h.Off ? h.Setback.Name : h.Routine),-8} {(s.EnteredIn(h.Id) is { } r ? $"in {Conditions.Title(r)} {Units.ShortDistance(r.Furlongs)} {r.Surface}, {r.Entries.Count} run, {engine.Content.Jockeys[r.Entries.Find(e => e.Horse == h.Id).Jockey].Name}" : "")}");
			}
			if (phase == Phase.Planning && options.Has("market"))
				foreach (var m in s.Market)
					if (s.Horse(m.Horse) is { } h)
						Console.WriteLine($"    for sale {h.Name}, {h.Age}yo, ${m.Price:N0} (value {Figures.Value(h):N0}), now {h.Now[0]:0}/{h.Now[2]:0} top {h.Ceiling[0]:0}/{h.Ceiling[2]:0}, thought {h.Known.Now[0].Mean:0}/{h.Known.Now[2].Mean:0} ±{h.Known.Now[0].Sigma:0}, lines {string.Join(" ", h.Lines.TakeLast(4).Select(l => l.Figure))}");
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
			Console.WriteLine($"   {stable.MeetWins,3} wins {stable.Points,4} pts {stable.Trainer,-24} {stable.Starts}: {stable.Wins}-{stable.Seconds}-{stable.Thirds} stakes {stable.StakesWins} ${stable.Earnings:N0}");
		// Who makes the leading rival what it is.
		var top = s.Standings().First(x => x.Id != 0);
		foreach (var h in s.Horses.Where(h => h.Lines.Any(l => l.Week >= 1 && l.StableWas == top.Id)).OrderByDescending(h => h.Lines.Where(l => l.Week >= 1).Sum(l => l.Earned)).Take(options.Whole("top", 0)))
			Console.WriteLine($"     {h.Name,-20} {h.Age}yo now {h.Now[0]:0}/{h.Now[2]:0} top {h.Ceiling[0]:0}/{h.Ceiling[2]:0}: {string.Join(" ", h.Lines.Where(l => l.Week >= 1).Select(l => $"{l.Class}:{l.Finish}({l.Figure})"))}");
		Console.WriteLine($"[{clock.ElapsedMilliseconds} ms]");
	}

	private sealed record Season(Ending Ending, int Week, int Money, int Points, int Rank, Stable Me, int Stakes, int Best, int Horses, int At8, int At16, int Titles, int FallBest, int FallMine, int LowMoney, int Setbacks);

	private static Season Play(BotPlan plan, ulong seed, int level, string barn = null)
	{
		var engine = SeasonEngine.Start(Content, new SeasonOptions { Seed = seed, Barn = barn ?? plan.Barn, Class = level });
		var s = engine.S;
		var bot = new SeasonBot(engine, plan, seed);
		int at8 = 0, at16 = 0, low = int.MaxValue;
		for (var steps = 0; s.Phase != Phase.Over; steps++)
		{
			if (steps > SeasonState.LastWeek * 8)
				throw new InvalidOperationException($"{plan.Name}, seed {seed}, class {level}: stuck in the {s.Phase} of week {s.Week}");
			bot.Step();
			low = Math.Min(low, s.Money);
			if (s.Phase == Phase.Evening && s.Week == 8)
				at8 = s.Me.Points;
			if (s.Phase == Phase.Evening && s.Week == 16)
				at16 = s.Me.Points;
		}
		return new Season(s.Ending, s.Week, s.Money, s.Me.Reputation, engine.Rank, s.Me, s.Me.StakesWins, s.Stables.Where(x => x.Id != 0).Max(x => x.Reputation), s.MyHorses.Count(), at8, at16, s.Meets.Count(m => m.Mine && m.Week < 24), s.Week == 24 ? s.Stables.Where(x => x.Id != 0).Max(x => x.MeetWins) : 0, s.Week == 24 ? s.Me.MeetWins : 0, low, s.News.Count(n => n.Kind == "vet"));
	}

	public static void Plans(Options options)
	{
		var seasons = options.Whole("seeds", 24);
		var level = options.Whole("class", 1);
		var only = options.Text("plan");
		var barn = options.Text("barn");
		// What if: the same plan with another habit, or the same barn with another start.
		BotPlan If(BotPlan plan) => plan with
		{
			Likes = options.Text("likes") is { } likes ? likes.Split(',', StringSplitOptions.RemoveEmptyEntries).ToDictionary(x => x.Split('=')[0], x => double.Parse(x.Split('=')[1], CultureInfo.InvariantCulture)) : plan.Likes,
			Themes = options.Text("themes")?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? plan.Themes, Staff = options.Text("staff")?.Split(',') ?? plan.Staff,
			Rhythm = options.Whole("rhythm", plan.Rhythm), Horses = options.Whole("horses", plan.Horses), Reserve = options.Whole("reserve", plan.Reserve),
			Buys = options.Number("buys", plan.Buys), Claims = options.Number("claims", plan.Claims), Fresh = options.Number("fresh", plan.Fresh),
		};
		Condition.RaceCost = options.Number("racecost", Condition.RaceCost);
		foreach (var def in Content.Barns)
		{
			def.Money = options.Whole("money", def.Money);
			def.Stalls = options.Whole("stalls", def.Stalls);
			def.Horses.ForEach(h => h.Level += options.Number("better", 0));
		}
		Console.WriteLine($"{seasons} seasons each at class {level}{(barn != null ? $", all from the {barn} barn" : "")}");
		Console.WriteLine($"{"plan",-10}{"success",9}{"fall",6}{"cup",6}{"earlier",8}{"lost wk8",10}{"wk16",6}{"broke",7} | {"points",7}{"rank",6}{"best rival",11}{"spring",8}{"summer",7}{"wins",6}{"best",6} | {"starts",7}{"win%",6}{"money%",8}{"stakes",8}{"earned",10}{"money",10}{"horses",8}{"vet",5}");
		foreach (var plan in BotPlan.All.Where(p => only == null || only.Split(',').Contains(p.Name)))
		{
			var all = Lab.Many(seasons, seed => Play(If(plan), seed, level, barn));
			double Of(Func<Season, bool> test) => all.Count(test) / (double)all.Length;
			var starts = all.Sum(x => x.Me.Starts);
			Console.WriteLine($"{plan.Name,-10}{Of(x => x.Ending >= Ending.LeadingTrainer),9:0%}{Of(x => x.Ending is Ending.LeadingTrainer or Ending.GrandSeason),6:0%}{Of(x => x.Ending is Ending.CupWinner or Ending.GrandSeason),6:0%}{all.Average(x => x.Titles),8:0.00}{Of(x => x.Ending == Ending.NoStalls && x.Week == 8),10:0%}{Of(x => x.Ending == Ending.NoStalls && x.Week == 16),6:0%}{Of(x => x.Ending == Ending.Broke),7:0%} | "
				+ $"{all.Average(x => x.Points),7:0}{all.Average(x => x.Rank),6:0.0}{all.Average(x => x.Best),11:0}{all.Average(x => x.At8),8:0}{all.Where(x => x.At16 > 0).Select(x => (double)x.At16).DefaultIfEmpty(0).Average(),7:0}{all.Where(x => x.FallBest > 0).Select(x => (double)x.FallMine).DefaultIfEmpty(0).Average(),6:0.0}{all.Where(x => x.FallBest > 0).Select(x => (double)x.FallBest).DefaultIfEmpty(0).Average(),6:0.0} | "
				+ $"{starts / (double)all.Length,7:0}{all.Sum(x => x.Me.Wins) / (double)starts,6:0%}{all.Sum(x => x.Me.Wins + x.Me.Seconds + x.Me.Thirds) / (double)starts,8:0%}{all.Average(x => x.Stakes),8:0.0}{all.Average(x => x.Me.Earnings),10:N0}{all.Average(x => x.Money),10:N0}{all.Average(x => x.Horses),8:0.0}{all.Average(x => x.Setbacks),5:0.0}");
		}
	}

	/// <summary>Can the player find races? For each horse and week, how many it may enter and how well the best one suits.</summary>
	public static void Chances(Options options)
	{
		var plan = BotPlan.All.First(p => p.Name == options.Text("plan", "careful"));
		var rows = Lab.Many(options.Whole("seeds", 8), seed =>
		{
			var engine = SeasonEngine.Start(Content, new SeasonOptions { Seed = seed, Barn = plan.Barn });
			var s = engine.S;
			var bot = new SeasonBot(engine, plan, seed);
			var list = new List<(int Open, int Fair, double Margin, bool Fit, bool Entered, int Age, bool Maiden)>();
			while (s.Phase != Phase.Over)
			{
				if (s.Phase == Phase.Planning)
				{
					foreach (var h in s.MyHorses.Where(h => !h.Off && !h.Watch))
					{
						var open = s.ThisWeek.Where(r => Conditions.Bar(h, r, Conditions.NeedsTag(h, r)) == null).ToList();
						var margins = open.Select(r => Figures.Rating(h.Now, r.Furlongs) + BookWriter.Liking(h, r.Surface) - Figures.ClassPar(r)).ToList();
						list.Add((open.Count, margins.Count(m => m is > -5 and < 5), margins.DefaultIfEmpty(-99).Max(), h.Freshness > 60 && (h.LastRace == null || s.Week - h.LastRace.Week >= 2), false, h.Age, h.Career().Wins == 0));
					}
					bot.Step();
					var i = list.Count - s.MyHorses.Count(h => !h.Off && !h.Watch);
					continue;
				}
				bot.Step();
			}
			return list;
		}).SelectMany(x => x).ToList();
		foreach (var (name, pick) in new (string, Func<(int Open, int Fair, double Margin, bool Fit, bool Entered, int Age, bool Maiden), bool>)[] { ("all", _ => true), ("2yo", r => r.Age == 2), ("3yo maiden", r => r.Age == 3 && r.Maiden), ("3yo winner", r => r.Age == 3 && !r.Maiden), ("older", r => r.Age > 3) })
		{
			var some = rows.Where(pick).ToList();
			if (some.Count > 0)
				Console.WriteLine($"{name,-12} horse-weeks {some.Count,5}, ready {some.Average(r => r.Fit ? 1.0 : 0):0%}; may enter {some.Average(r => r.Open):0.0} races, none {some.Average(r => r.Open == 0 ? 1.0 : 0):0%}; with a fair chance {some.Average(r => r.Fair):0.0}, none {some.Average(r => r.Fair == 0 ? 1.0 : 0):0%}; best margin {some.Where(r => r.Open > 0).Select(r => r.Margin).DefaultIfEmpty(0).Average():0.0}");
		}
	}

	/// <summary>Where a season's time goes, step by step, once everything is warm.</summary>
	/// <summary>How long the player waits for a new season, in processor time, which a busy machine does not stretch.</summary>
	public static void Opening(Options options)
	{
		foreach (var barn in Content.Barns)
		{
			var process = Process.GetCurrentProcess();
			var (before, clock) = (process.TotalProcessorTime, Stopwatch.StartNew());
			var engine = SeasonEngine.Start(Content, new SeasonOptions { Seed = (ulong)options.Whole("seed", 5), Barn = barn.Id });
			process.Refresh();
			Console.WriteLine($"{barn.Id,-10} {(process.TotalProcessorTime - before).TotalMilliseconds,6:0} ms of processor time, {clock.Elapsed.TotalMilliseconds,6:0} ms on the clock, {engine.S.Horses.Count} horses, {engine.S.Horses.Sum(h => h.Lines.Count)} past races");
		}
	}

	public static void Cost(Options options)
	{
		var plan = BotPlan.All[0];
		SeasonBot.Play(Content, plan, 99);
		var spent = new Dictionary<string, (double Ms, int Count, double Most)>();
		void Time(string what, Action act)
		{
			var clock = Stopwatch.StartNew();
			act();
			var ms = clock.Elapsed.TotalMilliseconds;
			var had = spent.GetValueOrDefault(what);
			spent[what] = (had.Ms + ms, had.Count + 1, Math.Max(had.Most, ms));
		}
		for (ulong seed = 1; seed <= (ulong)options.Whole("seeds", 3); seed++)
		{
			SeasonEngine engine = null;
			Time("start (world and winter)", () => engine = SeasonEngine.Start(Content, new SeasonOptions { Seed = seed, Barn = plan.Barn }));
			var s = engine.S;
			var bot = new SeasonBot(engine, plan, seed);
			while (s.Phase != Phase.Over)
			{
				var phase = s.Phase;
				if (phase == Phase.RaceDay)
					foreach (var race in s.ThisWeek.ToList())
						Time(race.Entries.Any(e => s.Horse(e.Horse).Stable == 0) ? "race with my horse, recorded" : "race of others", () => engine.Run(race.Id, record: race.Entries.Any(e => s.Horse(e.Horse).Stable == 0)));
				Time("step " + phase, bot.Step);
			}
		}
		foreach (var (what, (ms, count, most)) in spent.OrderByDescending(x => x.Value.Ms))
			Console.WriteLine($"{what,-32} {ms,8:0} ms in {count,4} times, {ms / count,7:0.0} each, worst {most:0.0}");
	}
}
