using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HorseGame.Core;
using HorseGame.Core.Bots;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;

namespace HorseGame.Lab;

/// <summary>Experiments of the review of December 2026: what each suspected hole in the rules is worth.</summary>
public static class ReviewLab
{
	private static SeasonEngine Season(BotPlan plan, ulong seed, int level = 1) => SeasonEngine.Start(SeasonLab.Content, new SeasonOptions { Seed = seed, Barn = plan.Barn, Class = level });

	private static SeasonEngine Copy(SeasonEngine engine) => SeasonEngine.Resume(SeasonLab.Content, Saves.Read(Saves.Write(engine.S)));

	private static BotPlan Plan(Options options, string otherwise) => BotPlan.All.First(p => p.Name == options.Text("plan", otherwise));

	// ---- Debt ----

	/// <summary>How often a morning starts below zero, and how often a letter then stops the game.</summary>
	public static void Debt(Options options)
	{
		var seeds = options.Whole("seeds", 16);
		foreach (var plan in BotPlan.All)
		{
			var all = Lab.Many(seeds, seed =>
			{
				var engine = Season(plan, seed);
				var bot = new SeasonBot(engine, plan, seed);
				int below = 0, stopped = 0;
				while (engine.S.Phase != Phase.Over)
				{
					if (engine.S.Phase == Phase.Planning && engine.S.Money < 0)
					{
						below++;
						if (engine.EventNow != null && Enumerable.Range(0, engine.EventNow.Choices.Count).All(i => engine.WhyNotChoose(i) != null))
							stopped++;
					}
					bot.Step();
				}
				return (below, stopped);
			});
			Console.WriteLine($"{plan.Name,-10} {all.Count(x => x.below > 0),3} of {seeds} seasons have an overdrawn morning ({all.Sum(x => x.below)} mornings); {all.Sum(x => x.stopped)} of those mornings, in {all.Count(x => x.stopped > 0)} seasons, begin with a letter nobody can answer");
		}
	}

	// ---- Race day again ----

	/// <summary>
	/// Race day from the saved morning with every possible set of orders: what "save and go to the title page" after a
	/// lost race is worth.
	/// </summary>
	public static void Replay(Options options)
	{
		var seeds = options.Whole("seeds", 6);
		var plan = Plan(options, "careful");
		var orders = (from p in Enum.GetValues<PositionCall>() from w in Enum.GetValues<PathCall>() from m in Enum.GetValues<MoveCall>() select new Tactics { Position = p, Path = w, Move = m }).ToList();
		var rows = Lab.Many(seeds, seed =>
		{
			var engine = Season(plan, seed);
			var bot = new SeasonBot(engine, plan, seed);
			var dice = Rng.Stream(seed, "replay");
			var list = new List<(int Given, int[] Tried, bool Stakes)>();
			while (engine.S.Phase != Phase.Over)
			{
				if (engine.S.Phase == Phase.RaceDay && engine.S.Week % options.Whole("every", 2) == 0)
				{
					var morning = Saves.Write(engine.S);
					foreach (var race in engine.S.ThisWeek.ToList())
						foreach (var entry in race.Entries.Where(e => engine.S.Horse(e.Horse).Stable == SeasonState.Mine).ToList())
						{
							int Finish(Tactics tactics)
							{
								var day = SeasonEngine.Resume(SeasonLab.Content, Saves.Read(morning));
								if (tactics != null)
									day.SetTactics(entry.Horse, tactics);
								return day.Run(race.Id, record: false).Result.Runners.First(r => r.Entrant.HorseId == entry.Horse).Position;
							}
							var tries = orders.ToList();
							dice.Shuffle(tries);
							list.Add((Finish(null), [.. tries.Select(Finish)], race.Type == RaceType.Stakes));
						}
				}
				bot.Step();
			}
			return list;
		}).SelectMany(x => x).ToList();
		foreach (var (name, some) in new[] { ("all starts", rows), ("stakes", rows.Where(r => r.Stakes).ToList()) })
		{
			if (some.Count == 0)
				continue;
			Console.WriteLine($"{name}: {some.Count} starts. Won with the orders given: {Lab.Share(some.Count(r => r.Given == 1), some.Count)}");
			foreach (var more in new[] { 1, 3, 5, 10, 20, 60 })
				Console.WriteLine($"  won when the day may be run again up to {more,2} times with other orders: {Lab.Share(some.Count(r => r.Given == 1 || r.Tried.Take(more).Contains(1)), some.Count)}");
		}
	}

	// ---- Claim and sell ----

	/// <summary>Horses in for a tag that a private buyer would pay more for, as anyone can read off their pages.</summary>
	public static void Flip(Options options)
	{
		var seeds = options.Whole("seeds", 8);
		var plan = Plan(options, "careful");
		var rows = Lab.Many(seeds, seed =>
		{
			var engine = Season(plan, seed);
			var bot = new SeasonBot(engine, plan, seed);
			var list = new List<(int Week, int Tag, int Before, int After, bool Hurt)>();
			while (engine.S.Phase != Phase.Over)
			{
				var s = engine.S;
				var offered = new List<(RaceCard Race, Horse Horse, int Price)>();
				var racing = s.Phase == Phase.RaceDay;
				if (racing)
					offered.AddRange(from race in s.ThisWeek from e in race.Entries where (race.ForSale || e.ForTag) && s.Horse(e.Horse).Stable != SeasonState.Mine select (race, s.Horse(e.Horse), engine.SalePrice(s.Horse(e.Horse))));
				var week = s.Week;
				bot.Step();
				list.AddRange(offered.Select(o => (week, o.Race.Tag, o.Price, engine.SalePrice(o.Horse), o.Horse.Off)));
			}
			return list;
		}).SelectMany(x => x).ToList();
		var good = rows.Where(r => r.Before > r.Tag).ToList();
		Console.WriteLine($"{rows.Count / (double)seeds / 24:0.0} rivals' horses a week run for a tag. {Lab.Share(good.Count, rows.Count)} of them would sell privately, before the race, for more than the tag: {good.Count / (double)seeds / 24:0.0} a week, by {good.Average(r => r.Before - r.Tag):N0} on average, {good.Max(r => r.Before - r.Tag):N0} at most");
		Console.WriteLine($"Claimed at the tag and sold on Monday (hurt horses are not taken): {good.Where(r => !r.Hurt).Average(r => r.After - r.Tag):N0} each, {good.Count(r => !r.Hurt && r.After > r.Tag) / (double)good.Count(r => !r.Hurt):0%} at a profit");
		foreach (var g in rows.GroupBy(r => r.Week <= 8 ? "spring" : r.Week <= 16 ? "summer" : "fall"))
		{
			var best = g.GroupBy(r => r.Week).Select(w => w.Where(r => r.Before > r.Tag * 1.1 && !r.Hurt).Sum(r => r.After - r.Tag) / (double)seeds).ToList();
			Console.WriteLine($"  {g.Key}: every horse worth 10% more than its tag, taken each week: {best.Average():N0} a week");
		}

		// The same as a way to live: the claiming bot as it is, and with claims made only to run the horses for a month and sell them.
		foreach (var (name, buys, claims, flips) in new[] { ("neither buys nor claims", 0.0, 0.0, false), ("only claims to sell a month later", 0.0, 0.0, true), ("buys and claims as usual", 0.4, 1.0, false), ("buys as usual, and claims to sell a month later", 0.4, 0.0, true) })
		{
			var ways = new BotPlan { Name = "claiming", Barn = "claiming", Buys = buys, Claims = claims, Horses = flips ? 7 : 9, Reserve = 15000, Likes = { ["Claiming"] = 1.3 }, Themes = ["claiming", "big"], Staff = ["assistant", "agent", "nutritionist", "exercise_rider"] };
			var ends = Lab.Many(seeds * 2, seed =>
			{
				var engine = Season(ways, seed);
				var bot = new SeasonBot(engine, ways, seed);
				var s = engine.S;
				int bought = 0, made = 0;
				while (s.Phase != Phase.Over)
				{
					if (s.Phase != Phase.Planning || !flips)
					{
						bot.Step();
						continue;
					}
					foreach (var horse in s.MyHorses.Where(h => h.PaidFor > 0 && !engine.JustBought(h) && !h.Off).ToList())
						if (engine.SalePrice(horse) is var price && price > horse.PaidFor && engine.Sell(horse.Id) == null)
							made += price - horse.PaidFor;
					bot.PlanWeek();
					foreach (var (race, horse) in s.ThisWeek.SelectMany(r => r.Entries.Where(e => r.ForSale || e.ForTag).Select(e => (Race: r, Horse: s.Horse(e.Horse)))).Where(x => x.Horse.Stable != SeasonState.Mine)
						.OrderByDescending(x => engine.SalePrice(x.Horse) - x.Race.Tag).ToList())
						if (engine.SalePrice(horse) > race.Tag * 1.1 && s.Money - race.Tag > 5000 && engine.PlaceClaim(race.Id, horse.Id) == null)
							bought++;
					engine.GoRacing();
				}
				return (s.Money, Good: s.Ending >= Ending.LeadingTrainer, bought, made, s.Me.Earnings);
			});
			Console.WriteLine($"The claiming barn {name}: ends with {ends.Average(e => e.Money):N0}, purses {ends.Average(e => e.Earnings):N0}, success {ends.Average(e => e.Good ? 1.0 : 0):0%}{(flips ? $"; {ends.Average(e => e.bought):0.0} claims a season, {ends.Average(e => e.made):N0} made by selling on" : "")}");
		}
	}

	/// <summary>Which rivals' horses run for a tag far below what they would bring, and why their trainers do that.</summary>
	public static void Bargains(Options options)
	{
		var seeds = options.Whole("seeds", 12);
		var plan = Plan(options, "careful");
		var rows = Lab.Many(seeds, seed =>
		{
			var engine = Season(plan, seed);
			var bot = new SeasonBot(engine, plan, seed);
			var list = new List<(double Given, string Line)>();
			while (engine.S.Phase != Phase.Over)
			{
				var s = engine.S;
				if (s.Phase == Phase.RaceDay)
					foreach (var race in s.ThisWeek)
						foreach (var entry in race.Entries.Where(e => (race.ForSale || e.ForTag) && s.Horse(e.Horse).Stable != SeasonState.Mine))
						{
							var horse = s.Horse(entry.Horse);
							var brings = engine.SalePrice(horse);
							var trip = Figures.BestTrip(horse.Now);
							list.Add((brings / (double)race.Tag, $"week {s.Week,2} {horse.Name,-20} {horse.Age} brings {brings,8:N0}, tag {race.Tag,7:N0} at {race.Furlongs}f; figures {string.Join(" ", horse.Lines.TakeLast(3).Select(l => l.Figure)),-9} rating here {Figures.Rating(horse.Now, race.Furlongs) + BookWriter.Liking(horse, race.Surface):0}, best {Figures.Rating(horse.Now, trip):0} at {trip}f; {s.Stables[horse.Stable].Name}"));
						}
				bot.Step();
			}
			return list;
		}).SelectMany(x => x).ToList();
		Console.WriteLine($"{rows.Count / (double)seeds / 24:0.0} rivals' horses a week run for a tag. What they would bring, as a multiple of it:");
		foreach (var (low, high) in new[] { (0, 0.5), (0.5, 0.8), (0.8, 1.0), (1.0, 1.25), (1.25, 1.6), (1.6, 2.2), (2.2, 3.5), (3.5, 99) })
			Console.WriteLine($"  {low:0.0#} to {high:0.0#}: {Lab.Share(rows.Count(r => r.Given >= low && r.Given < high), rows.Count)}");
		foreach (var row in rows.OrderByDescending(r => r.Given).Take(14))
			Console.WriteLine($"  {row.Given,4:0.0}x {row.Line}");
	}

	// ---- Endless mornings ----

	private static readonly string[] Wanted = ["early_start", "extra_set", "clockers_notebook", "owners_breakfast", "watch_works"];

	/// <summary>
	/// Takes the cards that draw cards and nothing else, refines those first, and looks every Monday whether the hand can
	/// be made to last for ever.
	/// </summary>
	public static void Loops(Options options)
	{
		var seeds = options.Whole("seeds", 24);
		var plan = Plan(options, "star");
		var all = Lab.Many(seeds, seed =>
		{
			var engine = Season(plan, seed);
			var bot = new SeasonBot(engine, plan, seed);
			var s = engine.S;
			var weeks = new List<int>();
			var most = 0;
			while (s.Phase != Phase.Over)
			{
				if (s.Phase == Phase.Evening && s.Offer.Count > 0)
				{
					var pick = Wanted.FirstOrDefault(w => s.Offer.Contains(w) && engine.Deck.Count(c => c.Def == w) < (w == "early_start" ? 9 : w == "owners_breakfast" ? 1 : 2));
					if (pick != null)
						engine.TakeCard(pick);
					else
						engine.SkipCard();
				}
				if (s.Phase == Phase.Break)
				{
					foreach (var card in engine.Deck.Where(c => !c.Refined && Array.IndexOf(Wanted, c.Def) is >= 0 and < 3).OrderBy(c => Array.IndexOf(Wanted, c.Def)).ToList())
						if (s.Refinements > 0)
							engine.Refine(card.Id);
					foreach (var card in engine.Deck.Where(c => !Wanted.Contains(c.Def)).OrderBy(c => engine.Def(c).Sets > 0 ? 0 : 1).ToList())
						if (s.Removals > 0)
							engine.Remove(card.Id);
					s.Applicants.Clear(); // staff bring cards nobody wants here
				}
				if (s.Phase == Phase.Planning)
				{
					var plays = Endless(engine);
					most = Math.Max(most, plays);
					if (plays >= 200)
						weeks.Add(s.Week);
				}
				bot.Step();
			}
			return (Weeks: weeks, Deck: engine.Deck.Count(), Draws: engine.Deck.Count(c => Wanted.Contains(c.Def)), Last: s.Week);
		});
		var closed = all.Where(a => a.Weeks.Count > 0).ToList();
		Console.WriteLine($"{plan.Name} barn, {seeds} seasons, taking the drawing cards whenever they are offered: decks of {all.Average(a => a.Deck):0.0} with {all.Average(a => a.Draws):0.0} of them at the end");
		Console.WriteLine($"The hand can be made endless on at least one Monday in {Lab.Share(closed.Count, seeds)} of the seasons, first in week {(closed.Count > 0 ? closed.Average(a => a.Weeks[0]) : 0):0.0} on average, and on {closed.Select(a => a.Weeks.Count).DefaultIfEmpty(0).Average():0.0} Mondays of such a season");
		Console.WriteLine("By week: " + string.Join(" ", Enumerable.Range(1, 24).Select(w => $"{w}:{all.Count(a => a.Weeks.Contains(w))}")));
	}

	/// <summary>Plays a copy of the morning with a simple rule and says how many plays it lasted, 200 at most.</summary>
	private static int Endless(SeasonEngine morning)
	{
		var engine = Copy(morning);
		var s = engine.S;
		s.Event = null;
		var plays = 0;
		for (; plays < 200; plays++)
		{
			int Draws(Card c) => (int)engine.Def(c).Effects.Where(e => e.Kind == "draw").Sum(e => e.Amount);
			var free = s.Hand.Where(c => engine.WhyNot(c) == null && engine.Def(c).Target is CardTarget.Barn or CardTarget.All).ToList();
			var left = s.Draw.Count + s.Discard.Count;
			Card next = null;
			if (left > 0)
				next = free.Where(c => Draws(c) > 0).OrderBy(c => engine.Def(c).Sets).ThenByDescending(Draws).FirstOrDefault();
			// Everything is in the hand: spend a set on the breakfast, or get two more, as long as a card is left that brings them back.
			if (next == null && free.Any(c => Draws(c) >= 2 && engine.Def(c).Sets == 0))
				next = s.Sets < 2 ? free.Find(c => c.Def == "extra_set") ?? free.Find(c => c.Def == "early_start") : free.Find(c => c.Def == "owners_breakfast") ?? free.Find(c => c.Def == "extra_set") ?? free.Find(c => c.Def == "early_start");
			if (next == null || engine.Play(next.Id) != null)
				break;
		}
		return plays;
	}

	// ---- What the screen gives away ----

	/// <summary>How close the class of a race written on request comes to the horse's true rating, against what the barn believes.</summary>
	public static void Leaks(Options options)
	{
		var rows = Lab.Many(options.Whole("seeds", 8), seed =>
		{
			var plan = Plan(options, "young");
			var engine = Season(plan, seed);
			var bot = new SeasonBot(engine, plan, seed);
			var list = new List<(double Sigma, double Told, double Believed, bool Unknown)>();
			while (engine.S.Phase != Phase.Over)
			{
				if (engine.S.Phase == Phase.Planning && engine.S.Week < SeasonState.LastWeek)
				{
					var copy = Copy(engine);
					foreach (var h in copy.S.MyHorses.Where(h => !h.Off && h.Known.Now[0].Sigma > 4))
						if (BookWriter.ForHorse(copy.S, copy.Content, h, copy.S.Week + 1) is { } race)
						{
							var truth = Figures.Rating(h.Now, race.Furlongs) + BookWriter.Liking(h, race.Surface);
							list.Add((Advice.Doubt(h, race.Furlongs), Figures.ClassPar(race) - truth, Advice.Expected(h, race.Furlongs, race.Surface) - truth, h.Lines.Count == 0));
						}
				}
				bot.Step();
			}
			return list;
		}).SelectMany(x => x).ToList();
		foreach (var (name, some) in new[] { ("horses the barn is not sure of", rows), ("horses that have never run", rows.Where(r => r.Unknown).ToList()) })
			Console.WriteLine($"{name}: {some.Count} requests. The barn's own estimate is {some.Average(r => Math.Abs(r.Believed)):0.0} points off, the figure on the race written for the horse {some.Average(r => Math.Abs(r.Told)):0.0} points off the truth (within 2: {some.Average(r => Math.Abs(r.Told) <= 2 ? 1.0 : 0):0%})");
	}

	// ---- What the reviews say ----

	/// <summary>Reasons whose words do not fit the race: counted over bot seasons.</summary>
	public static void Texts(Options options)
	{
		var plans = (options.Text("plan") ?? "careful,claiming,young,turf").Split(',');
		var all = Lab.Many(options.Whole("seeds", 12), seed =>
		{
			var plan = BotPlan.All.First(p => p.Name == plans[(int)(seed % (ulong)plans.Length)]);
			var engine = Season(plan, seed);
			var bot = new SeasonBot(engine, plan, seed);
			var list = new List<(string What, double Lengths, string Text, bool Deep, bool Known, double Liking, bool New)>();
			while (engine.S.Phase != Phase.Over)
			{
				var s = engine.S;
				var seen = s.MyHorses.ToDictionary(h => h.Id, h => h.Seen.ToHashSet());
				var racing = s.Phase == Phase.RaceDay;
				bot.Step();
				if (!racing)
					continue;
				foreach (var outcome in engine.Outcomes.Values)
					foreach (var review in outcome.Reviews)
					{
						var horse = s.Horse(review.Horse);
						var liking = outcome.Race.Surface switch { Surface.Turf => horse.Turf, Surface.Synthetic => horse.Synthetic, _ => horse.Dirt };
						foreach (var reason in review.Reasons)
							list.Add((reason.What, reason.Lengths, reason.Text, engine.RailFor(outcome.Race) >= RaceTuning.DeepRail, true, liking, !seen[review.Horse].Contains(outcome.Race.Track) || !seen[review.Horse].Contains(outcome.Race.Surface.ToString())));
					}
			}
			return (list, Starts: engine.S.Me.Starts);
		});
		var starts = all.Sum(a => a.Starts);
		var reasons = all.SelectMany(a => a.list).ToList();
		Console.WriteLine($"{starts} starts, {reasons.Count} reasons");
		foreach (var g in reasons.GroupBy(r => (r.What, Sign: r.Lengths < 0 ? "cost" : "gave", r.Text.Length > 60 ? r.Text[..60] : r.Text)).Where(g => g.Key.What is "Condition" or "Path" or "Surface").Select(g => (g.Key, List: g.ToList())).OrderBy(g => g.Key.What).ThenByDescending(g => g.List.Count).Take(60))
			if (g.List.Count > 2)
				Console.WriteLine($"  {g.Key.What,-10}{g.Key.Sign,-5}{g.List.Count,5}  {g.List.Average(r => r.Lengths),5:0.0} lengths  {g.Key.Item3}");
		var deep = reasons.Where(r => r.Text.Contains("where the ground was deep") || r.Text.Contains("deep rail")).ToList();
		Console.WriteLine($"Reasons that speak of a deep rail: {deep.Count}, of which on a day when the rail was not deep: {Lab.Share(deep.Count(r => !r.Deep), deep.Count)}");
		var right = reasons.Where(r => r.What == "Condition" && r.Lengths < 0).ToList();
		Console.WriteLine($"Condition that cost lengths: {right.Count}, said to be \"exactly right\": {Lab.Share(right.Count(r => r.Text.StartsWith("Came to the race exactly right")), right.Count)}, \"fair, no more\": {Lab.Share(right.Count(r => r.Text.Contains("no more")), right.Count)}");
		var helped = reasons.Where(r => r.What == "Condition" && r.Lengths > 0).ToList();
		Console.WriteLine($"Condition that gave lengths: {helped.Count}, with words of blame: {helped.Count(r => !r.Text.StartsWith("Came to the race exactly right"))}");
		var hated = reasons.Where(r => r.What == "Surface" && r.Lengths < 0).ToList();
		Console.WriteLine($"\"Never looked happy on the ...\": {hated.Count}, of which the horse likes that surface: {Lab.Share(hated.Count(r => r.Liking >= 0), hated.Count)}, and was new to the track or surface: {Lab.Share(hated.Count(r => r.Liking >= 0 && r.New), hated.Count)}");
	}

	// ---- Orders ----

	/// <summary>Does each instruction change anything, and is the path to take the one the morning line points to?</summary>
	public static void Instructions(Options options)
	{
		var races = options.Whole("races", 600);
		foreach (var (rail, depth) in new[] { ("quick", RaceTuning.QuickRail), ("fair", RaceTuning.FairRail), ("deep", RaceTuning.DeepRail) })
			foreach (var post in new[] { 1, 5, 9 })
			{
				(double Behind, double Time)[] Try(Tactics tactics) => Lab.Many(races, seed =>
				{
					var rng = Rng.Stream(seed, "instructions");
					var field = new List<Entrant>();
					for (var i = 0; i < 9; i++)
					{
						var profile = RunnerProfile.FromAttributes(60, rng.Normal(60, 6), 60, rng.Normal(60, 6), rng.Normal(60, 6), i + 1 == post ? 0.45 : rng.Next());
						profile.Cost = rng.Normal(1, 0.009, 0.975, 1.03);
						field.Add(new Entrant { HorseId = i, Profile = profile, Jockey = new JockeySkill(0.6, 0.6, 0.6), Tactics = i + 1 == post ? tactics : new Tactics() });
					}
					var mine = RaceSim.Run(new RaceSetup { Path = new RacePath(RaceBasics.Mile, 8), Seed = rng.NextULong(), Entrants = field, RailDepth = depth }).Runners.First(r => r.Entrant.HorseId == post - 1);
					return (mine.Behind, mine.Time);
				});
				var plain = Try(new Tactics());
				string Against(Tactics tactics)
				{
					var other = Try(tactics);
					return $"{other.Average(x => x.Behind) - plain.Average(x => x.Behind),6:+0.00;-0.00} ({plain.Zip(other).Count(p => Math.Abs(p.First.Time - p.Second.Time) < 1e-9) / (double)races:0%} the same)";
				}
				Console.WriteLine($"{rail,-6} rail, post {post}: save ground {Against(new Tactics { Path = PathCall.SaveGround })}, stay clear {Against(new Tactics { Path = PathCall.StayClear })}, early {Against(new Tactics { Move = MoveCall.Early })}, on the turn {Against(new Tactics { Move = MoveCall.OnTheTurn })}, wait {Against(new Tactics { Move = MoveCall.Wait })}   lengths behind, less is better");
			}
	}

	/// <summary>
	/// Every path and move order against the jockey's call, over many different races: is there a situation in which the
	/// order is the right one? Differences are paired by seed. Better or worse means by more than two standard errors.
	/// --kind takes horses with one habit, --tries compares riding numbers, --calls path+move+place picks the orders,
	/// --pace slow leaves out rivals that want the lead, --pace fast brings three.
	/// </summary>
	public static void OrderScan(Options options)
	{
		var kinds = options.Text("kind", "plain").Split('+');
		foreach (var numbers in (options.Text("tries") ?? "").Split('+'))
		{
			if (numbers != "")
				Console.WriteLine($"##### {numbers}");
			Lab.Tune(numbers);
			foreach (var kind in kinds)
				OrderScan(kind, options.Whole("setups", 160), options.Whole("races", 90), options.Has("paths") ? "path" : options.Text("calls", "path+move+place"), options.Text("pace", "any"), brief: numbers != "" || options.Has("brief"));
		}
	}

	private sealed record Scanned(double Rail, Surface Surface, double Furlongs, double Stretch, int Runners, double Style, double Plain, double Left, double[] Usual, (double Mean, bool Sure, double Left, double[] Causes)[] Rows);

	private static readonly string[] Troubles = ["ground", "deep going", "kickback", "company", "held up"];

	/// <summary>Average lengths lost to each kind of trouble.</summary>
	private static double[] Lost(RunnerResult[] runs) =>
		[.. new Func<RunnerResult, double>[] { r => r.ExtraGround, r => r.DeepGoing, r => r.Kickback, r => r.Crowded, r => r.HeldUp }.Select(what => runs.Average(what) / Units.Length)];

	private static void OrderScan(string kind, int setups, int races, string groups, string pace, bool brief)
	{
		(string Name, Tactics Tactics)[] calls = [.. groups.Split('+').SelectMany(group => group switch
		{
			"path" => new (string, Tactics)[] { ("save ground", new Tactics { Path = PathCall.SaveGround }), ("stay clear", new Tactics { Path = PathCall.StayClear }) },
			"move" => [("move early", new Tactics { Move = MoveCall.Early }), ("move on the turn", new Tactics { Move = MoveCall.OnTheTurn }), ("wait", new Tactics { Move = MoveCall.Wait })],
			"none" => [],
			_ => [("go to the front", new Tactics { Position = PositionCall.Lead }), ("sit close", new Tactics { Position = PositionCall.Stalk }), ("settle", new Tactics { Position = PositionCall.Settle }), ("drop in", new Tactics { Position = PositionCall.DropIn })],
		})];
		var all = Lab.Many(setups, setup =>
		{
			var dice = Rng.Stream(setup, "orderscan");
			var course = dice.Pick(SeasonLab.Content.Tracks.Where(t => !t.Away).SelectMany(t => t.Courses).Where(c => c.Surface != Surface.Synthetic).ToList());
			var furlongs = dice.Pick(course.Distances.ToList());
			var rail = (setup % 3) switch { 0 => RaceTuning.QuickRail, 1 => RaceTuning.FairRail, _ => RaceTuning.DeepRail };
			var runners = 6 + (int)(dice.Next() * 7);
			var post = 1 + (int)(dice.Next() * runners);
			var style = dice.Range(0.05, 0.95);
			var better = dice.Normal(0, 3);
			var rider = dice.Range(0.35, 0.9);
			var path = new RacePath(course.Build(), furlongs);
			RunnerResult[] Ride(Tactics tactics) => [.. Enumerable.Range(1, races).Select(n =>
			{
				var rng = Rng.Stream(setup * 1000 + (ulong)n, "orderscan:race");
				var field = new List<Entrant>();
				for (var i = 1; i <= runners; i++)
				{
					var mine = i == post;
					var early = pace switch { "slow" => rng.Range(0.42, 1), "fast" => i == (post + 1) % runners + 1 || i == (post + 3) % runners + 1 || i == (post + 4) % runners + 1 ? rng.Range(0, 0.12) : rng.Range(0.2, 1), _ => rng.Next() };
					var profile = RunnerProfile.FromAttributes(60 + (mine ? better : 0), rng.Normal(60, 6), 60 + (mine ? better : 0), rng.Normal(60, 6), rng.Normal(60, 6), mine ? style : early);
					profile.Cost = rng.Normal(1, 0.009, 0.975, 1.03);
					if (mine)
						switch (kind) // as the habits in data/quirks.json
						{
							case "kickback": profile.Kickback = 0.9; break;
							case "crowd": profile.Bold = -0.8; break;
							case "rail": profile.RailShy = 0.8; break;
							case "bold": profile.Bold = 0.65; break;
							case "leader": (profile.NeedsLead, profile.Early) = (0.9, Math.Max(0, style - 0.25)); break;
							case "stayer": profile = RunnerProfile.FromAttributes(54 + better, 60, 66 + better, 60, 60, style); break;
							case var foot when foot.StartsWith("foot"): profile = RunnerProfile.FromAttributes(60 + better, double.Parse(kind[4..]) + 0.55 * better, 60 + better, 60, 60, style); break;
							case var run when run.StartsWith("run"): (profile.RunLength, profile.RunWorth) = (double.Parse(kind[3..]), 18 + (double.Parse(kind[3..]) - 360) * 0.0042); break;
							case "up3": profile = RunnerProfile.FromAttributes(63 + better, 60, 63 + better, 60, 60, style); break;
							case "same": profile = RunnerProfile.FromAttributes(60 + better, 60, 60 + better, 60, 60, style); break;
							case "gate40" or "gate80": profile = RunnerProfile.FromAttributes(60 + better, 60, 60 + better, double.Parse(kind[4..]), 60, style); break;
							case "sense40" or "sense80": profile = RunnerProfile.FromAttributes(60 + better, 60, 60 + better, 60, double.Parse(kind[5..]), style); break;
							case "kicker": profile = RunnerProfile.FromAttributes(66 + better, 60, 54 + better, 60, 60, style); break;
							case "hangs": (profile.Hangs, profile.RunLength) = (0.9, profile.RunLength * Preparation.StopsEarly); break;
						}
					field.Add(new Entrant { HorseId = i, Profile = profile, Jockey = mine ? new JockeySkill(rider, rider, rider) : new JockeySkill(0.6, 0.6, 0.6), Tactics = mine ? tactics : new Tactics() });
				}
				return RaceSim.Run(new RaceSetup { Path = path, Seed = rng.NextULong(), Entrants = field, RailDepth = rail }).Runners.First(r => r.Entrant.HorseId == post);
			})];
			var plain = Ride(new Tactics());
			var usual = Lost(plain);
			return new Scanned(rail, course.Surface, furlongs, path.Distance - path.StretchStart, runners, style, plain.Average(r => r.Behind), plain.Average(r => r.ReserveLeft), usual, [.. calls.Select(c =>
			{
				var ordered = Ride(c.Tactics);
				var gain = plain.Zip(ordered).Select(p => p.First.Behind - p.Second.Behind).ToList();
				var mean = gain.Average();
				var error = Math.Sqrt(gain.Sum(g => (g - mean) * (g - mean)) / (gain.Count - 1) / gain.Count);
				return (mean, Math.Abs(mean) > 2 * error, ordered.Average(r => r.ReserveLeft), usual.Zip(Lost(ordered)).Select(p => p.First - p.Second).ToArray());
			})]);
		});
		(string Name, Func<Scanned, bool> In)[] parts = [("all", _ => true), ("quick rail", a => a.Rail == RaceTuning.QuickRail), ("fair rail", a => a.Rail == RaceTuning.FairRail), ("deep rail", a => a.Rail == RaceTuning.DeepRail),
			("dirt", a => a.Surface == Surface.Dirt), ("turf", a => a.Surface == Surface.Turf), ("up to 7f", a => a.Furlongs < 7.6), ("from 9f", a => a.Furlongs > 8.9), ("short stretch", a => a.Stretch < 300), ("long stretch", a => a.Stretch > 380), ("6 to 8 run", a => a.Runners <= 8), ("10 to 12 run", a => a.Runners >= 10), ("from the front", a => a.Style < 0.35), ("from behind", a => a.Style > 0.6)];
		Console.WriteLine($"=== {kind}, pace {pace}: {setups} set-ups of {races} races. Lengths gained on the jockey's call (set-ups clearly better / clearly worse)");
		Console.WriteLine($"{"",-17}{"left alone: behind",19}{string.Join("", calls.Select(c => $"{c.Name,21}"))}");
		foreach (var (name, within) in brief ? parts.Where(p => p.Name is "all" or "dirt" or "turf" or "quick rail" or "fair rail" or "deep rail" or "from the front" or "from behind") : parts)
			if (all.Where(within).ToList() is { Count: > 0 } some)
				Console.WriteLine($"{name,-17}{some.Average(a => a.Plain),19:0.00}{string.Join("", calls.Select((_, i) => $"{$"{some.Average(a => a.Rows[i].Mean):+0.00;-0.00} ({some.Count(a => a.Rows[i].Sure && a.Rows[i].Mean > 0)}/{some.Count(a => a.Rows[i].Sure && a.Rows[i].Mean < 0)})",21}"))}   of {some.Count}");
		foreach (var (call, i) in calls.Select((c, i) => (c.Name, i)))
			Console.WriteLine($"   {call}: energy left at the wire {all.Average(a => a.Rows[i].Left):0.0%}, {string.Join(", ", Troubles.Select((what, t) => $"{what} {all.Average(a => a.Rows[i].Causes[t]):+0.00;-0.00}"))}");
		Console.WriteLine($"   lost when left alone: energy left at the wire {all.Average(a => a.Left):0.0%}, {string.Join(", ", Troubles.Select((what, t) => $"{what} {all.Average(a => a.Usual[t]):0.00}"))}");
	}

	// ---- The estimate in the condition book ----

	private sealed record Guess(double Expected, (double Low, double High) Doubt, double Truth, double Figure, double Freshness, double Fitness, double Edge, int Starts, int Place);

	/// <summary>What the book said a horse should run against what it then ran, over many bot seasons.</summary>
	public static void Estimates(Options options)
	{
		var all = new List<Guess>();
		foreach (var name in options.Text("plan", "careful,star,claiming,turf").Split(','))
			all.AddRange(Lab.Many(options.Whole("seeds", 24), seed =>
			{
				var plan = BotPlan.All.First(p => p.Name == name);
				var engine = Season(plan, seed);
				var bot = new SeasonBot(engine, plan, seed);
				var guesses = new List<Guess>();
				while (engine.S.Phase != Phase.Over)
				{
					var before = engine.S.Phase != Phase.RaceDay ? [] : engine.S.MyHorses.Select(h => (Horse: h, Race: engine.S.EnteredIn(h.Id))).Where(x => x.Race != null)
						.Select(x => (x.Horse, x.Race, Expected: Advice.Expected(x.Horse, x.Race.Furlongs, x.Race.Surface), Doubt: Shown(engine, x.Horse, x.Race), Truth: Truth(x.Horse, x.Race), x.Horse.Freshness, x.Horse.Fitness, x.Horse.Edge, Starts: x.Horse.Lines.Count)).ToList();
					bot.Step();
					foreach (var x in before)
						if (x.Horse.LastRace is { } line && x.Horse.Lines.Count > x.Starts)
							guesses.Add(new Guess(x.Expected, x.Doubt, x.Truth, line.Figure, x.Freshness, x.Fitness, x.Edge, x.Starts, line.Finish));
				}
				return guesses;
			}).SelectMany(g => g));

		static (double Low, double High) Shown(SeasonEngine engine, Horse horse, RaceCard race) => Advice.Likely(horse, race.Furlongs, race.Surface, new Outlook(horse.Fitness, horse.Freshness, horse.Edge, 0));
		static double Truth(Horse horse, RaceCard race)
		{
			var liking = race.Surface switch { Surface.Turf => horse.Turf, Surface.Synthetic => horse.Synthetic, _ => horse.Dirt };
			return Figures.Rating(horse.Now, race.Furlongs) + (liking >= 0 ? liking * 3.5 : liking * 7);
		}
		Console.WriteLine($"{all.Count} starts. Figure run minus figure expected (mean, spread), the same against the truth, and how often it came within the range the book shows (two in three would be right)");
		Console.WriteLine($"{"",-26}{"starts",7}{"range shown",13}{"mean",8}{"spread",8}{"within",8}{"below",8}{"truth mean",13}{"spread",8}");
		void Row(string label, Func<Guess, bool> which)
		{
			var some = all.Where(which).ToList();
			if (some.Count < 12)
				return;
			var (miss, off) = (some.Select(g => g.Figure - g.Expected).ToList(), some.Select(g => g.Figure - g.Truth).ToList());
			double Spread(List<double> x) => Math.Sqrt(x.Sum(v => (v - x.Average()) * (v - x.Average())) / (x.Count - 1));
			Console.WriteLine($"{label,-26}{some.Count,7}{$"{some.Average(g => g.Doubt.Low):0} to {some.Average(g => g.Doubt.High):0}",13}{miss.Average(),8:0.0}{Spread(miss),8:0.0}{some.Count(g => g.Figure >= g.Doubt.Low && g.Figure <= g.Doubt.High) / (double)some.Count,8:0%}{some.Count(g => g.Figure < g.Doubt.Low) / (double)some.Count,8:0%}{off.Average(),13:0.0}{Spread(off),8:0.0}");
		}
		Row("all", _ => true);
		foreach (var (low, high) in new[] { (0, 1), (1, 3), (3, 6), (6, 12), (12, 99) })
			Row($"{low} to {high - 1} starts", g => g.Starts >= low && g.Starts < high);
		foreach (var (low, high) in new[] { (0.0, 60.0), (60, 72), (72, 84), (84, 101) })
			Row($"freshness {low} to {high}", g => g.Freshness >= low && g.Freshness < high);
		foreach (var (low, high) in new[] { (0.0, 60.0), (60, 75), (75, 88), (88, 101) })
			Row($"fitness {low} to {high}", g => g.Fitness >= low && g.Fitness < high);
		foreach (var (low, high) in new[] { (0.0, 30.0), (30, 45), (45, 60), (60, 101) })
			Row($"edge {low} to {high}", g => g.Edge >= low && g.Edge < high);
		foreach (var (low, high) in new[] { (1, 1), (2, 3), (4, 6), (7, 14) })
			Row($"finished {low} to {high}", g => g.Place >= low && g.Place <= high);
	}

	// ---- Riders ----

	/// <summary>Lengths a rider's skill and a rider's weight are worth to an ordinary horse among nine equals.</summary>
	public static void Riders(Options options)
	{
		var races = options.Whole("races", 500);
		(string Name, JockeySkill Skill, double Pounds)[] riders =
		[
			("ordinary, no allowance", new(0.65, 0.65, 0.65), 0), ("tactics two pips better", new(0.91, 0.65, 0.65), 0), ("hands two pips better", new(0.65, 0.91, 0.65), 0), ("drive two pips better", new(0.65, 0.65, 0.91), 0),
			("all three two pips better", new(0.91, 0.91, 0.91), 0), ("all three two pips worse", new(0.39, 0.39, 0.39), 0), ("5 pounds off", new(0.65, 0.65, 0.65), 5), ("7 pounds off", new(0.65, 0.65, 0.65), 7),
			.. SeasonLab.Content.Jockeys.Select(j => (j.Name, new JockeySkill(j.Tactics, j.Hands, j.Drive), (double)j.Allowance)),
		];
		Console.WriteLine($"Lengths gained on an ordinary rider, {races} races each at 6 and 8.5 furlongs, by how keen the horse is");
		Console.WriteLine($"{"",-28}{"6f calm",10}{"6f keen",10}{"8.5f calm",11}{"8.5f keen",11}{"wins",8}");
		var table = Lab.Many(riders.Length, n =>
		{
			var (_, skill, pounds) = riders[(int)n - 1];
			var cells = new List<double>();
			var won = 0;
			foreach (var furlongs in new[] { 6, 8.5 })
				foreach (var keen in new[] { 0.15, 0.7 })
				{
					double behind = 0;
					for (var seed = 1; seed <= races; seed++)
					{
						var rng = Rng.Stream((ulong)seed, "riders");
						var setup = new RaceSetup { Path = new RacePath(new Course { Surface = Surface.Dirt, Furlongs = 8, TurnRadius = 128, Stretch = 320 }, furlongs), Seed = (ulong)seed, RailDepth = RaceTuning.FairRail };
						var post = rng.Int(0, 9);
						for (var i = 0; i < 9; i++)
						{
							var profile = RunnerProfile.FromAttributes(60, rng.Normal(60, 6), 60, rng.Normal(60, 6), rng.Normal(60, 6), rng.Next());
							profile.Cost = rng.Normal(1, 0.009, 0.975, 1.03) * (i == post ? 1 - 0.0007 * pounds : 1);
							profile.Keen = i == post ? keen : rng.Range(0.1, 0.45);
							setup.Entrants.Add(new Entrant { HorseId = i, Name = "", Profile = profile, Jockey = i == post ? skill : JockeySkill.Average });
						}
						var mine = RaceSim.Run(setup).Runners.First(r => r.Entrant.HorseId == post);
						behind += mine.Behind;
						won += mine.Position == 1 ? 1 : 0;
					}
					cells.Add(behind / races);
				}
			return (cells, won / (4.0 * races));
		});
		for (var i = 0; i < riders.Length; i++)
			Console.WriteLine($"{riders[i].Name,-28}{table[0].cells[0] - table[i].cells[0],10:+0.00;-0.00}{table[0].cells[1] - table[i].cells[1],10:+0.00;-0.00}{table[0].cells[2] - table[i].cells[2],11:+0.00;-0.00}{table[0].cells[3] - table[i].cells[3],11:+0.00;-0.00}{table[i].Item2,8:0.0%}");
	}

	// ---- A full barn ----

	/// <summary>Seasons with the most horses at once, to look at in the game: `demo=Barn plan=.. barn=.. seed=.. week=..`.</summary>
	public static void Crowd(Options options)
	{
		var name = options.Text("barn", "claiming");
		foreach (var plan in new[] { "bigbarn", "claiming" })
		{
			var most = Lab.Many(options.Whole("seeds", 40), seed =>
			{
				var engine = SeasonEngine.Start(SeasonLab.Content, new SeasonOptions { Seed = seed, Barn = name, Class = 1 });
				var bot = new SeasonBot(engine, BotPlan.All.First(p => p.Name == plan), seed);
				var best = (Horses: 0, Week: 0, Seed: seed, Stalls: 0, Debt: 0);
				while (engine.S.Phase != Phase.Over)
				{
					if (engine.S.Phase == Phase.Planning && engine.S.MyHorses.Count() > best.Horses)
						best = (engine.S.MyHorses.Count(), engine.S.Week, seed, engine.S.Stalls, engine.S.Money);
					bot.Step();
				}
				return best;
			}).OrderByDescending(b => b.Horses).Take(4);
			Console.WriteLine($"plan={plan} barn={name}: " + string.Join("; ", most.Select(b => $"seed={b.Seed} week={b.Week} has {b.Horses} horses in {b.Stalls} stalls")));
		}
	}

	/// <summary>Writes a season with a full barn and an overdrawn account, with a letter on the desk if wanted, to look at in the game.</summary>
	public static void FullBarn(Options options)
	{
		var engine = SeasonEngine.Start(SeasonLab.Content, new SeasonOptions { Seed = 10, Barn = "claiming", Class = 1 });
		var bot = new SeasonBot(engine, BotPlan.All.First(p => p.Name == "bigbarn"), 10);
		while (engine.S.Week < 18 || engine.S.Phase != Phase.Planning)
			bot.Step();
		var s = engine.S;
		(s.Event, s.Stalls, s.Money) = (null, options.Whole("horses", 12), 2_000_000);
		foreach (var horse in s.Market.ToList())
			if (s.MyHorses.Count() < s.Stalls)
				engine.Buy(horse.Horse);
		s.Money = -12_345;
		if (options.Text("letter") is { } letter)
			s.Event = new PendingEvent { Def = letter };
		var folder = options.Text("out");
		System.IO.Directory.CreateDirectory(System.IO.Path.Combine(folder, "saves"));
		System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "saves", "season_1.json"), Saves.Write(s));
		Console.WriteLine($"{s.MyHorses.Count()} horses in {s.Stalls} stalls, week {s.Week}");
	}

	// ---- Setbacks ----

	/// <summary>How long a horse is really away after race day, against what the vet said.</summary>
	public static void Away(Options options)
	{
		var rows = Lab.Many(options.Whole("seeds", 16), seed =>
		{
			var plan = Plan(options, "bigbarn");
			var engine = Season(plan, seed);
			var bot = new SeasonBot(engine, plan, seed);
			var list = new List<(int Said, int Missed)>();
			var open = new Dictionary<int, (int Said, int Week)>();
			while (engine.S.Phase != Phase.Over)
			{
				var s = engine.S;
				if (s.Phase == Phase.Planning)
					foreach (var (id, was) in open.ToList())
						if (s.Horse(id) is { Off: false } h)
						{
							if (h.Stable == SeasonState.Mine)
								list.Add((was.Said, s.Week - was.Week - 1));
							open.Remove(id);
						}
				var racing = s.Phase == Phase.RaceDay;
				bot.Step();
				if (racing)
					foreach (var h in s.MyHorses.Where(h => h.Off && h.LastRace?.Week == s.Week))
						open[h.Id] = (h.Setback.Weeks, s.Week);
			}
			return list;
		}).SelectMany(x => x).ToList();
		foreach (var g in rows.GroupBy(r => r.Said).OrderBy(g => g.Key))
			Console.WriteLine($"\"{g.Key} weeks off\" after a race: {g.Count()} times, {g.Average(r => r.Missed):0.00} weeks missed");
		Console.WriteLine($"Setbacks after a race that cost no week at all: {Lab.Share(rows.Count(r => r.Missed == 0), rows.Count)}");
	}

	// ---- The same seed on another machine ----

	/// <summary>
	/// A season played by fixed rules that use no arithmetic of their own, with a fingerprint of the state each Monday. Run
	/// it on two machines and compare: a seed that is shared should give both the same season.
	/// </summary>
	public static void Fingerprint(Options options)
	{
		for (var seed = 1; seed <= options.Whole("seeds", 6); seed++)
		{
			var engine = SeasonEngine.Start(SeasonLab.Content, new SeasonOptions { Seed = (ulong)seed, Barn = "claiming", Class = 1 });
			var s = engine.S;
			var prints = new List<string>();
			while (s.Phase != Phase.Over && s.Week <= SeasonState.LastWeek)
			{
				if (s.Phase == Phase.Planning)
				{
					prints.Add(Print(Saves.Write(s)));
					if (engine.EventNow != null)
						for (var i = 0; i < engine.EventNow.Choices.Count && s.Event is { Choice: < 0 }; i++)
							engine.Choose(i);
					if (s.Offer.Count > 0)
						engine.SkipCard();
					foreach (var horse in s.MyHorses.OrderBy(h => h.Id).ToList())
						if (s.ThisWeek.OrderBy(r => r.Id).FirstOrDefault(r => !r.Cup && engine.WhyNotEnter(horse, r) == null) is { } race && s.Money > 20000)
							engine.Enter(horse.Id, race.Id);
					engine.GoRacing();
				}
				else if (s.Phase == Phase.RaceDay)
					engine.EndRaceDay();
				else if (s.Phase == Phase.Evening)
				{
					if (s.Offer.Count > 0)
						engine.SkipCard();
					engine.NextWeek();
				}
				else
				{
					while (s.MyHorses.Count() > s.Stalls && engine.Sell(s.MyHorses.OrderBy(h => h.Id).Last().Id) == null) { }
					engine.LeaveBreak();
				}
			}
			Console.WriteLine($"seed {seed}: {string.Join(" ", prints)}");
		}
	}

	private static string Print(string text) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..6];

	// ---- The file ----

	public static void SaveCost(Options options)
	{
		var plan = Plan(options, "bigbarn");
		var engine = Season(plan, (ulong)options.Whole("seed", 1));
		var bot = new SeasonBot(engine, plan, 1);
		while (engine.S.Phase != Phase.Over)
		{
			if (engine.S.Phase == Phase.Planning && engine.S.Week is 1 or 8 or 16 or 24)
			{
				Saves.Write(engine.S);
				var clock = Stopwatch.StartNew();
				var text = "";
				for (var i = 0; i < 10; i++)
					text = Saves.Write(engine.S);
				var write = clock.Elapsed.TotalMilliseconds / 10;
				clock.Restart();
				for (var i = 0; i < 10; i++)
					Saves.Read(text);
				Console.WriteLine($"week {engine.S.Week}: {engine.S.Horses.Count} horses, {text.Length / 1024} KB, {write:0} ms to write after every click, {clock.Elapsed.TotalMilliseconds / 10:0} ms to read");
			}
			bot.Step();
		}
	}
}
