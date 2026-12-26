using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using HorseGame.Core.Bots;
using HorseGame.Core.Season;

namespace HorseGame.Tests;

/// <summary>The racing paper of a Saturday night: does it fit, is it true, and does it have everybody in it?</summary>
public static class PaperTests
{
	private sealed record Evening(string Where, FrontPage Page, FrontPage Again, bool Untouched, List<string> Mine, List<string> Winners, bool BigWin, List<Paper.Result> Results, int Races);

	private static readonly Lazy<List<Evening>> Evenings = new(() =>
	{
		string[] plans = ["careful", "star", "claiming", "young", "turf", "sprint", "bigbarn", "careless"];
		var all = new List<Evening>[plans.Length];
		Parallel.For(0, plans.Length, i =>
		{
			var (plan, seed) = (Shared.Plan(plans[i]), (ulong)(601 + i));
			var engine = SeasonEngine.Start(Shared.Content, new SeasonOptions { Seed = seed, Barn = plan.Barn, TrainerName = i % 2 == 0 ? "Robin Hartley" : "" });
			var bot = new SeasonBot(engine, plan, seed);
			var s = engine.S;
			var list = all[i] = [];
			while (s.Phase != Phase.Over)
			{
				var before = s.Phase;
				bot.Step();
				if (s.Phase != Phase.Evening || before == Phase.Evening)
					continue;
				var track = Shared.Content.Track(Shared.Content.Meet(s.Week).Track).Name;
				var saved = Saves.Write(s);
				var page = Paper.Of(s, track);
				var ran = s.Horses.Where(h => h.LastRace is { } l && l.Week == s.Week && l.StableWas == SeasonState.Mine).ToList();
				list.Add(new Evening($"{plans[i]} {seed}, week {s.Week}", page, Paper.Of(s, track), Saves.Write(s) == saved, [.. ran.Select(h => h.Name)], [.. ran.Where(h => h.LastRace.Finish == 1).Select(h => h.Name)],
					ran.Exists(h => h.LastRace is { Finish: 1, Stakes: true }), Paper.Results(s), s.Results.Count(r => r.Week == s.Week)));
			}
		});
		return [.. all.SelectMany(l => l)];
	});

	[Test]
	public static void HeadlinesFit()
	{
		Check.That(Evenings.Value.Count > 150, $"{Evenings.Value.Count} evenings");
		foreach (var (where, page) in Evenings.Value.Select(e => (e.Where, e.Page)))
		{
			Check.That(page.Headline.Length is > 8 and <= Paper.Longest, $"{where}: \"{page.Headline}\" has {page.Headline.Length} letters");
			Check.That(page.Deck.Length is > 8 and <= 150, $"{where}: \"{page.Deck}\" has {page.Deck.Length} letters");
			Check.That(page.Story.Count >= 2 && page.Story.Sum(p => p.Length) is > 120 and < 800, $"{where}: a story of {page.Story.Sum(p => p.Length)} letters");
		}
		// The same lines again and again would not be read.
		var often = Evenings.Value.GroupBy(e => Regex.Replace(e.Page.Headline, @"^.*?(?= [A-Z][a-z]+ [A-Z]?[a-z]*$)", "")).Max(g => g.Count());
		Check.That(often < Evenings.Value.Count / 5, $"the most frequent headline comes {often} times in {Evenings.Value.Count}");
	}

	[Test]
	public static void NoticesAreSmall()
	{
		var all = Shared.Content.Notices;
		foreach (var notice in all)
			Check.That(notice.Head.Length is > 2 and <= 16 && notice.Text.Length is > 20 and <= 110, $"\"{notice.Head}: {notice.Text}\" has {notice.Text.Length} letters");
		Check.Equal(all.Count, all.Select(n => n.Text).Distinct().Count(), "no notice is in the list twice");
		var s = SeasonEngine.Start(Shared.Content, new SeasonOptions { Seed = 5 }).S;
		var seen = new List<string>();
		for (s.Week = 1; s.Week <= all.Count / 3; s.Week++)
			seen.AddRange(Paper.Notices(Shared.Content, s, 3).Select(n => n.Text));
		Check.Equal(seen.Count, seen.Distinct().Count(), "a notice does not come back before the others have been in");
	}

	[Test]
	public static void ThePaperIsWellWritten()
	{
		foreach (var e in Evenings.Value)
			foreach (var text in e.Page.Story.Concat([e.Page.Headline + ".", e.Page.Deck + ".", e.Page.AtTheWire, e.Page.Caption]).Concat(e.Results.Select(r => r.Text)).Concat(e.Page.Others.Select(o => $"{o.Horse.Name} {o.Text}.")))
			{
				Check.That(!Regex.IsMatch(text, @"  | [,.;]|\.\.|\.”\.|,,|—| - |\{|\}"), $"{e.Where}: spacing or signs in \"{text}\"");
				Check.That(char.IsUpper(text[0]) || text[0] == '“', $"{e.Where}: \"{text}\" begins small");
				Check.That(!Regex.IsMatch(text, @"\ba (?:8|11\b|18\b|\$8|\$11,|\$18,|a\b|an\b|the\b|[aeiou](?!ne|n?i))", RegexOptions.IgnoreCase), $"{e.Where}: an article in \"{text}\"");
				Check.That(!Regex.IsMatch(text, @"\b(whips?|bets?|betting|odds|wager)\b", RegexOptions.IgnoreCase), $"{e.Where}: not in this game: \"{text}\"");
			}
	}

	/// <summary>Two noses on the wire together come once in many seasons. Here everybody does it.</summary>
	[Test]
	public static void ADeadHeatReadsWell()
	{
		var engine = SeasonEngine.Start(Shared.Content, new SeasonOptions { Seed = 611, Barn = "star" });
		var bot = new SeasonBot(engine, Shared.Plan("star"), 611);
		var hairs = 0;
		while (engine.S.Phase != Phase.Over)
		{
			bot.Step();
			if (engine.S.Phase != Phase.Evening)
				continue;
			var s = Saves.Read(Saves.Write(engine.S));
			foreach (var race in s.Results.Where(r => r.Week == s.Week && r.Behind.Count > 1))
				race.Behind[1] = 0;
			foreach (var line in s.Horses.SelectMany(h => h.Lines).Where(l => l.Week == s.Week && l.Finish == 2))
				line.Behind = 0;
			var page = Paper.Of(s, Shared.Content.Track(Shared.Content.Meet(s.Week).Track).Name);
			Check.That(page.Headline.Length <= Paper.Longest, $"\"{page.Headline}\" has {page.Headline.Length} letters");
			foreach (var text in page.Story.Concat([page.Headline, page.Deck, page.AtTheWire, page.Caption]).Concat(Paper.Results(s).Select(r => r.Text)).Concat(page.Others.Select(o => o.Text)))
			{
				Check.That(!text.Contains("dead heat", StringComparison.OrdinalIgnoreCase), $"week {s.Week}: \"{text}\"");
				hairs += text.Contains("width of a hair", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
			}
		}
		Check.That(hairs > 40, $"{hairs} margins of a hair");
	}

	[Test]
	public static void ThePaperIsTrue()
	{
		foreach (var e in Evenings.Value)
		{
			var (page, race) = (e.Page, e.Page.Race);
			Check.Equal(e.Mine.Count, page.Horse == null ? 0 : 1 + page.Others.Count, $"{e.Where}: everybody who ran is in the paper");
			Check.Equal(e.Races, e.Results.Count, $"{e.Where}: and every race");
			if (page.Horse != null)
			{
				Check.That(e.Mine.Contains(page.Horse.Name) && race.Names.Contains(page.Horse.Name), $"{e.Where}: {page.Horse.Name} ran in race {race?.Number}");
				Check.That((page.Headline + page.Deck + page.Story[0]).Contains(page.Horse.Name), $"{e.Where}: the story is about {page.Horse.Name}");
				Check.Equal(page.Horse.Name == race.Names[0], page.Line.Finish == 1, $"{e.Where}: who won");
				Check.That(!e.BigWin || page.Line is { Finish: 1, Stakes: true }, $"{e.Where}: a stakes win goes on the front page, not \"{page.Headline}\"");
				Check.That(e.Winners.Count == 0 || page.Line.Finish == 1 || page.Line.Stakes, $"{e.Where}: a winner goes before a loser, not \"{page.Headline}\"");
			}
			else if (race != null)
				Check.That(page.Headline.Contains(race.Names[0]), $"{e.Where}: \"{page.Headline}\", but {race.Names[0]} won");
			Check.That(e.Untouched, $"{e.Where}: reading the paper changes nothing");
			Check.Equal(string.Join("|", page.Story) + page.Headline + page.Deck, string.Join("|", e.Again.Story) + e.Again.Headline + e.Again.Deck, $"{e.Where}: one evening has one paper");
		}
		Check.That(Evenings.Value.Exists(e => e.Page.Horse == null) && Evenings.Value.Exists(e => e.BigWin) && Evenings.Value.Exists(e => e.Winners.Count > 1), "days of every kind were among them");
	}
}
