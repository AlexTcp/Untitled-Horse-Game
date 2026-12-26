using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Bots;
using HorseGame.Core.Season;
using HorseGame.Screens;

namespace HorseGame.Dev;

/// <summary>
/// Opens the game in the middle of a season, for pictures and tests: `-- demo=Barn seed=5 week=6 barn=star`. A season
/// bot plays the weeks before. Nothing is saved, unless `slot=1` gives the season that place on the desk, and the foreman keeps quiet unless
/// `guide=1` is given; `calm=1` sets calm motion. The harness goes on from there with <see cref="Main.Stage"/>. With `until=letter` (or runner, win, full, cheap, winner, cup) the bot plays on, into
/// the next season number if need be, until there is such a moment. `demo=Race` goes straight to the gate with the first race
/// one of the barn's horses runs in from that week on, with `until=won` (or wonstakes, woncup) with the first one it wins. `hand=walk_the_course,blowout` puts these cards in hand, `until=letter letter=lost_goat` brings this letter.
/// `demo=Horse` opens the album of `focus=ID` or of `lot=1` in the sale, with `scouted=1` as a clocker has seen it.
/// `demo=Prints to=C:/dir` poses the scenes for the pictures on the cards.
/// `demo=Cards percent=64` hangs up all training cards.
/// `demo=Gallery` shows the studio's pictures of many horses, `demo=Press` the paper's photos of many races,
/// `demo=Morning card=steady_gallop at=1.6` the scene of a training card.
/// </summary>
public static class Demo
{
	/// <summary>The screen asked for on the command line, or null for an ordinary start.</summary>
	public static Control Start(string[] words = null)
	{
		var args = (words ?? OS.GetCmdlineUserArgs()).Select(a => a.Split('=', 2)).Where(a => a.Length == 2).ToDictionary(a => a[0], a => a[1]);
		if (!args.TryGetValue("demo", out var page))
			return null;
		Settings.CalmMotion = args.ContainsKey("calm");
		if (page == "Title")
			return new TitleScreen();
		if (page == "New")
			return new NewSeasonScreen();
		page = page.Replace('_', ' ');
		Settings.Guide = args.ContainsKey("guide");
		int Number(string name, int other) => args.TryGetValue(name, out var text) ? int.Parse(text) : other;
		var week = Number("week", 1);
		var phase = Enum.Parse<Phase>(args.GetValueOrDefault("phase", "Planning"));
		var moment = args.GetValueOrDefault("until", page == "Race" ? "runner" : "");
		_won = null;
		var focus = Number("focus", 0);
		SeasonBot bot = null;
		for (var seed = (ulong)Number("seed", 5); bot == null || moment != "" && Game.S.Phase == Phase.Over; seed++)
		{
			Game.Start(new SeasonOptions { Seed = seed, Barn = args.GetValueOrDefault("barn", "homebred"), Class = Number("class", 1), TrainerName = "Sam Ashdown" }, Number("slot", 0));
			bot = new SeasonBot(Game.Engine, BotPlan.All.First(p => p.Name == args.GetValueOrDefault("plan", "careful")), seed);
			while (Game.S.Phase != Phase.Over && (Game.S.Week < week || !(moment != "" ? Come(moment, ref focus) : Game.S.Phase == phase)))
			{
				// Somebody watched the races, or there would be no photo in the evening's paper.
				if (page == "Evening" && Game.S.Phase == Phase.RaceDay && Game.S.Week >= week)
					foreach (var race in Game.S.ThisWeek.Where(r => Mine(r) && !r.Run).ToList())
						Game.Engine.Run(race.Id);
				bot.Step();
			}
		}
		if (Number("planned", 0) > 0)
			bot.PlanWeek();
		if (args.TryGetValue("hand", out var hand))
		{
			// Certain cards to look at, in place of the ones that were drawn.
			Game.S.Hand.Clear();
			Game.S.Hand.AddRange(hand.Split(',').Select(card => new Card { Id = Game.S.NextCard++, Def = card }));
		}
		if (args.TryGetValue("letter", out var letter))
			Game.S.Event.Def = letter;
		// Between two meets: fewer stalls than horses, and nobody who asks for work.
		if (Number("stalls", 0) is > 0 and var stalls)
			Game.S.Stalls = stalls;
		if (args.ContainsKey("nobody"))
			Game.S.Applicants.Clear();
		Game.Save();
		if (Game.S.Phase == Phase.Over)
			return new EndScreen();
		if (page == "Morning")
			return MorningDemo.Of(args.GetValueOrDefault("card", "steady_gallop"), double.Parse(args.GetValueOrDefault("at", "1.6"), System.Globalization.CultureInfo.InvariantCulture));
		if (page == "Prints")
			return PrintRoom.Of(args.GetValueOrDefault("to", "user://prints"), args.GetValueOrDefault("only", ""), args.ContainsKey("proofs"));
		if (page == "Cards")
			return CardWall.Of(Number("percent", 64) / 100f, args.ContainsKey("refined"), Number("showing", 0), Number("from", 0));
		if (page == "Press")
			return PressWall.Of(bot, Number("count", 12), Number("again", 0) > 0);
		if (page == "Gallery")
			return Gallery.Of(Enum.Parse<Barn.Shot>(args.GetValueOrDefault("shot", "Head")), Number("wide", 300), Number("high", 375), Number("from", 0));
		if (Number("lot", 0) is > 0 and var lot)
			focus = Game.S.Market[lot - 1].Horse;
		if (args.ContainsKey("scouted"))
			Game.S.Scouted[focus] = 2;
		var frame = new SeasonFrame { Opening = page, Focus = focus };
		if (page == "Race")
			frame.Ready += () => Callable.From(() => frame.Watch(_won ?? Game.Engine.Run(Game.S.ThisWeek.First(Mine).Id))).CallDeferred();
		return frame;
	}

	/// <summary>The race that was looked for, already run.</summary>
	private static RaceOutcome _won;

	private static bool Mine(RaceCard race) => race.Entries.Any(e => Game.S.Horse(e.Horse).Stable == SeasonState.Mine);

	/// <summary>Moments that come when they come. The horse they are about is put in focus.</summary>
	private static bool Come(string moment, ref int focus)
	{
		var s = Game.S;
		if (moment == "cup")
			return s.Phase == Phase.Evening && Game.Engine.Outcomes.Values.Any(o => o.Race.Cup && s.Horse(o.Result.Runners[0].Entrant.HorseId).Stable == SeasonState.Mine);
		if (moment == "runner")
			return s.Phase == Phase.RaceDay && s.ThisWeek.Any(Mine);
		if (moment == "rain")
			return s.Phase == Phase.RaceDay && s.Wet >= 2 && s.ThisWeek.Any(Mine);
		if (moment.StartsWith("won"))
			return s.Phase == Phase.RaceDay && s.ThisWeek.Where(r => Mine(r) && !Game.Engine.Outcomes.ContainsKey(r.Id) && (moment == "won" || r.Type == RaceType.Stakes && (moment != "woncup" || r.Cup))).Select(r => Game.Engine.Run(r.Id))
				.FirstOrDefault(o => s.Horse(o.Result.Runners[0].Entrant.HorseId).Stable == SeasonState.Mine) is { } won && (_won = won) != null;
		if (moment == "win")
			return s.Phase == Phase.Evening && s.Pictures.Any(p => p.Week == s.Week);
		// A letter lies on top of everything else.
		if (s.Phase != Phase.Planning || s.Event is { Choice: < 0 } != (moment == "letter"))
			return false;
		switch (moment)
		{
			case "letter":
				return true;
			case "full":
				return s.MyHorses.Count() >= 9;
			case "winner":
				var best = s.MyHorses.MaxBy(h => h.Career().Wins);
				focus = best.Id;
				return s.Pictures.Count(p => p.Horse == best.Id) >= 4;
			case "cheap":
				// A horse that would win a claiming race, and be gone for much less than it is worth.
				foreach (var race in s.ThisWeek.Where(r => r.ForSale))
					foreach (var horse in s.MyHorses.Where(h => Game.Engine.WhyNotEnter(h, race) == null && BookPage.Cheap(h, race) && Advice.FitFor(h, race) >= Fit.FitsWell))
					{
						BookPage.Remember(race.Id, horse.Id);
						return true;
					}
				return false;
			default:
				throw new ArgumentException($"until={moment}");
		}
	}
}
