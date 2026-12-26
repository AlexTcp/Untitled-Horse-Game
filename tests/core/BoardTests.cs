using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HorseGame.Core.Bots;
using HorseGame.Core.Season;

namespace HorseGame.Tests;

/// <summary>The board of the leading trainers: does it still know how it hung a week ago?</summary>
public static class BoardTests
{
	[Test]
	public static void RemembersLastWeek()
	{
		string[] plans = ["careful", "claiming", "bigbarn", "star"];
		var wrong = new List<string>[plans.Length];
		var (weeks, moved) = (new int[plans.Length], new int[plans.Length]);
		Parallel.For(0, plans.Length, i =>
		{
			var (plan, seed) = (Shared.Plan(plans[i]), (ulong)(701 + i));
			var engine = SeasonEngine.Start(Shared.Content, new SeasonOptions { Seed = seed, Barn = plan.Barn });
			var bot = new SeasonBot(engine, plan, seed);
			var s = engine.S;
			wrong[i] = [];
			List<(int Id, Tally Has)> hung = null;
			var meet = 0;
			while (s.Phase != Phase.Over)
			{
				var before = s.Phase;
				bot.Step();
				if (s.Phase != Phase.Evening || before == Phase.Evening)
					continue;
				var first = Shared.Content.Meet(s.Week).FirstWeek;
				var board = NameBoard.Of(s, first);
				void Say(string what) => wrong[i].Add($"{plans[i]} {seed}, week {s.Week}: {what}");
				if (!board.Select(b => b.Stable).SequenceEqual(s.Standings()) || board.Select(b => b.Place).Where((p, n) => p != n + 1).Any())
					Say("hangs in another order than the standings");
				if (meet != first)
				{
					if (board.Exists(b => b.Before != 0 || b.Then != default))
						Say("somebody had a place before the first race of the meet");
				}
				else
				{
					weeks[i]++;
					moved[i] += board.Count(b => b.Moved != 0);
					foreach (var name in board)
					{
						var old = hung.FindIndex(h => h.Id == name.Stable.Id);
						if (name.Before == 0 != old < 0)
							Say($"{name.Stable.Trainer} was {(old < 0 ? "not " : "")}on the board");
						else if (old >= 0 && hung[old].Has != name.Then)
							Say($"{name.Stable.Trainer} had {hung[old].Has}, not {name.Then}");
						else if (old >= 0 && hung[old].Has != hung[name.Before - 1].Has)
							Say($"{name.Stable.Trainer} was {old + 1}, not {name.Before}");
					}
				}
				(meet, hung) = (first, [.. s.Standings().Select(x => (x.Id, new Tally(x.MeetWins, x.MeetSeconds, x.MeetThirds)))]);
			}
		});
		var all = wrong.SelectMany(w => w).ToList();
		Check.That(all.Count == 0, $"{all.Count} mistakes, first: {string.Join("; ", all.Take(4))}");
		Check.That(weeks.Sum() > 50 && moved.Sum() > weeks.Sum(), $"{moved.Sum()} names moved in {weeks.Sum()} weeks");
	}
}
