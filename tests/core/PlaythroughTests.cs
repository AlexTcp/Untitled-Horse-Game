using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HorseGame.Core.Bots;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;

namespace HorseGame.Tests;

/// <summary>Whole seasons played by bots, with the books and the barns checked every step.</summary>
public static class PlaythroughTests
{
	[Test] public static void CarefulSeasons() => Seasons("careful", 1);
	[Test] public static void StarSeasons() => Seasons("star", 2);
	[Test] public static void ClaimingSeasons() => Seasons("claiming", 3);
	[Test] public static void YoungSeasons() => Seasons("young", 1);
	[Test] public static void TurfSeasons() => Seasons("turf", 4);
	[Test] public static void SprintSeasons() => Seasons("sprint", 5);
	[Test] public static void BigBarnSeasons() => Seasons("bigbarn", 1);
	[Test] public static void CarelessSeasons() => Seasons("careless", 1);
	[Test] public static void OverworkedSeasons() => Seasons("overwork", 1);

	private static void Seasons(string name, int level)
	{
		var plan = Shared.Plan(name);
		for (ulong seed = 101; seed <= 103; seed++)
		{
			var engine = Shared.NewSeason(seed, plan.Barn, level);
			var bot = new SeasonBot(engine, plan, seed);
			var steps = 0;
			var money = engine.S.Money - Booked(engine.S);
			while (engine.S.Phase != Phase.Over)
			{
				bot.Step();
				Check.That(++steps < 200, $"{name} {seed}: the season comes to an end (stuck in {engine.S.Phase}, week {engine.S.Week})");
				Sound(engine, $"{name}, seed {seed}, week {engine.S.Week}, {engine.S.Phase}");
				Check.Equal(engine.S.Money, money + Booked(engine.S), $"{name} {seed}, week {engine.S.Week}: every dollar is in the books");
			}
			Check.That(engine.S.Ending != Ending.None, "with an ending");
			Check.That(engine.S.MyHorses.All(h => engine.Epilogue(h).Length > 20), "and a word about every horse");
			var odd = engine.S.Horses.Find(h => h.Name.Split(' ').Any((h.Sex == Sex.Female ? Shared.Content.Names.His : Shared.Content.Names.Hers).Contains));
			Check.Equal(null, odd?.Name, $"{name} {seed}: names suit the horses ({odd?.SexName})");
		}
	}

	private static int Booked(SeasonState s) => s.Books.Sum(b => b.Items.Sum(i => i.Amount));

	private static void Sound(SeasonEngine engine, string where)
	{
		var s = engine.S;
		Check.Equal(s.Horses.Count, s.Horses.Select(h => h.Id).Distinct().Count(), where + ": horse ids are unique");
		Check.Equal(s.Horses.Count, s.Horses.Select(h => h.Name).Distinct().Count(), where + ": horse names are unique");
		Check.That(s.Phase != Phase.Planning || s.MyHorses.Any() || s.Market.Exists(m => m.Price <= s.Money) || s.ThisWeek.Any(r => r.ForSale && r.Tag <= s.Money), where + ": there is a horse in the barn, or the price of one");
		Check.That(s.Phase != Phase.Planning || s.MyHorses.Count() <= s.Stalls, where + $": {s.MyHorses.Count()} horses in {s.Stalls} stalls");
		var crew = s.Staff.Concat(s.Applicants).Select(m => m.Name.Split(' ')[0]).ToList();
		Check.Equal(crew.Count, crew.Distinct().Count(), where + ": nobody in the crew has another's first name, and with it their face");
		foreach (var horse in s.Horses)
		{
			Check.That(horse.Stable >= 0 && horse.Stable < s.Stables.Count, where + ": every horse lives somewhere");
			Check.That(horse.Fitness is >= 0 and <= 100 && horse.Freshness is >= 0 and <= 100 && horse.Edge is >= 0 and <= 100, where + $": {horse.Name}'s condition is in its scale");
			Check.That(horse.Before.Starts >= horse.Before.Wins + horse.Before.Seconds + horse.Before.Thirds, where + $": the record of {horse.Name} adds up ({horse.Before})");
			for (var i = 0; i < 5; i++)
				Check.That(horse.Now[i] <= horse.Ceiling[i] + 1e-9 && horse.Now[i] >= 0, where + $": {horse.Name} is not past its ceiling");
		}
		foreach (var race in s.Book)
		{
			Check.Equal(race.Entries.Count, race.Entries.Select(e => e.Horse).Distinct().Count(), where + ": nobody is entered twice in a race");
			if (race.Week != s.Week || race.Run)
				continue;
			Check.That(race.Entries.Count <= RaceCard.MostRunners, where + $": {race.Entries.Count} runners fit in the gate");
			if (s.Phase == Phase.RaceDay)
			{
				Check.That(race.Entries.Count >= 2, where + ": it is a race");
				foreach (var entry in race.Entries)
					Check.Equal(null, Conditions.Bar(s.Horse(entry.Horse), race, entry.ForTag), where + $": {s.Horse(entry.Horse).Name} belongs in {Conditions.Title(race)}");
				Check.Equal(race.Entries.Count, race.Entries.Select(e => e.Jockey).Distinct().Count(), where + ": every horse has its own rider");
			}
		}
		var once = s.Book.Where(r => r.Week == s.Week).SelectMany(r => r.Entries).GroupBy(e => e.Horse).Count(g => g.Count() > 1);
		Check.Equal(0, once, where + ": no horse runs twice in a week");
	}

	/// <summary>The same choices from the same seed are the same season, to the dollar.</summary>
	[Test]
	public static void SameSeedSameSeason()
	{
		var a = SeasonBot.Play(Shared.Content, Shared.Plan("careful"), 77);
		var b = SeasonBot.Play(Shared.Content, Shared.Plan("careful"), 77);
		Check.Equal(Saves.Write(a.S), Saves.Write(b.S), "two plays of season 77");
	}

	/// <summary>Good training must beat no training, and that must beat not caring. Small numbers, so the margins are generous.</summary>
	[Test]
	public static void PreparationIsWorthIt()
	{
		double Points(string plan)
		{
			var seasons = new int[10];
			Parallel.For(0, seasons.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => seasons[i] = SeasonBot.Play(Shared.Content, Shared.Plan(plan), (ulong)(300 + i)).S.Me.Reputation);
			return seasons.Average();
		}
		var (careful, none, careless) = (Points("careful"), Points("nocards"), Points("careless"));
		Check.That(careful > none * 1.15, $"training pays: {careful:0} points with cards, {none:0} without");
		Check.That(none > careless * 1.3, $"so does thinking: {none:0} against {careless:0} played at random");
	}

	/// <summary>
	/// The others can be known: a horse runs its next race the way it ran the last ones, and a trainer's runners show the
	/// taste the game describes. `lab character` prints all of it.
	/// </summary>
	[Test]
	public static void RivalsRunInCharacter()
	{
		var seasons = new SeasonState[3];
		Parallel.For(0, seasons.Length, i => seasons[i] = SeasonBot.Play(Shared.Content, Shared.Plan("careful"), (ulong)(501 + i)).S);
		var runs = (from s in seasons from h in s.Horses where h.Stable != SeasonState.Mine from l in h.Lines where l.Field >= 5 && l.StableWas != SeasonState.Mine
			select (Horse: h, Line: l, Barn: s.Stables[l.StableWas].Def, Early: (l.Places[0] - 1.0) / (l.Field - 1))).ToList();

		double Ahead(RunStyle style) => runs.Where(r => Form.StyleOf(r.Horse.Early) == style).Average(r => r.Early);
		Check.That(Ahead(RunStyle.FrontRunner) < 0.25 && Ahead(RunStyle.Closer) > 0.65, $"at the first call front-runners have {Ahead(RunStyle.FrontRunner):0%} of the field in front of them, closers {Ahead(RunStyle.Closer):0%}");
		var pairs = runs.GroupBy(r => r.Horse).Where(g => g.Count() >= 4).Select(g => (Odd: g.Where((_, i) => i % 2 == 1).ToList(), Even: g.Where((_, i) => i % 2 == 0).ToList())).ToList();
		var place = Correlation(pairs.Select(p => (p.Odd.Average(r => r.Early), p.Even.Average(r => r.Early))).ToList());
		var figure = Correlation(pairs.Select(p => (p.Odd.Average(r => r.Line.Figure), p.Even.Average(r => r.Line.Figure))).ToList());
		Check.That(place > 0.6 && figure > 0.8, $"the same horse's odd and even starts agree: {place:0.00} in early position, {figure:0.00} in figures");

		void Taste(string trainer, string what, double more, Func<(Horse Horse, RaceLine Line, string Barn, double Early), bool> kind)
		{
			var (theirs, all) = (runs.Where(r => r.Barn == trainer).Select(kind).Share(), runs.Select(kind).Share());
			Check.That(theirs > all * more, $"{Shared.Content.Trainers.Find(t => t.Id == trainer).Trainer}: {theirs:0%} {what}, everybody {all:0%}");
		}
		Taste("treadaway", "for a tag", 1.35, r => r.Line.Tag > 0);
		Taste("solvang", "on turf", 1.35, r => r.Line.Surface == Surface.Turf);
		Taste("okafor", "in stakes", 1.6, r => r.Line.Stakes);
		Taste("tarrant", "in sprints", 1.3, r => r.Line.Furlongs < 8);
		Taste("tarrant", "in the first third early", 1.4, r => r.Early < 0.34);
		Taste("whitlock", "with horses of five and up", 1.1, r => r.Horse.Age >= 5);
		Taste("villasenor", "with two- and three-year-olds", 1.05, r => r.Horse.Age <= 3);
	}

	private static double Correlation(List<(double X, double Y)> list)
	{
		var (mx, my) = (list.Average(p => p.X), list.Average(p => p.Y));
		return list.Sum(p => (p.X - mx) * (p.Y - my)) / Math.Sqrt(list.Sum(p => (p.X - mx) * (p.X - mx)) * list.Sum(p => (p.Y - my) * (p.Y - my)));
	}

	/// <summary>What the barn believes about its horses gets closer to the truth, and says honestly how unsure it is.</summary>
	[Test]
	public static void KnowledgeGrowsAndIsHonest()
	{
		double early = 0, late = 0, inside = 0, count = 0, lateCount = 0;
		for (ulong seed = 401; seed <= 406; seed++)
		{
			var engine = Shared.NewSeason(seed);
			var mine = engine.S.MyHorses.ToList();
			foreach (var h in mine)
			{
				early += Math.Abs(h.Known.Now[0].Mean - h.Now[0]);
				count++;
				Check.That(h.Known.Now[0].Sigma > 1.5, "a new season starts with questions");
			}
			var bot = new SeasonBot(engine, Shared.Plan("careful"), seed);
			for (var i = 0; i < 30 && engine.S.Phase != Phase.Over; i++)
				bot.Step();
			foreach (var h in engine.S.MyHorses.Where(h => h.WeeksHere > 8))
			{
				late += Math.Abs(h.Known.Now[0].Mean - h.Now[0]);
				lateCount++;
				if (Math.Abs(h.Known.Now[0].Mean - h.Now[0]) < 2 * h.Known.Now[0].Sigma)
					inside++;
			}
		}
		Check.That(late / lateCount < early / count, $"off by {early / count:0.0} points at first, {late / lateCount:0.0} after ten weeks");
		Check.That(inside / lateCount > 0.7, $"the truth is within the stated doubt for {inside / lateCount:0%} of the horses");
	}
}
