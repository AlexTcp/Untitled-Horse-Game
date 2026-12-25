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
/// bot plays the weeks before. Nothing is saved, and the foreman keeps quiet unless `guide=1` is given. The harness goes
/// on from there with <see cref="Main.Stage"/>.
/// </summary>
public static class Demo
{
	/// <summary>The screen asked for on the command line, or null for an ordinary start.</summary>
	public static Control Start(string[] words = null)
	{
		var args = (words ?? OS.GetCmdlineUserArgs()).Select(a => a.Split('=', 2)).Where(a => a.Length == 2).ToDictionary(a => a[0], a => a[1]);
		if (!args.TryGetValue("demo", out var page))
			return null;
		if (page == "Title")
			return new TitleScreen();
		if (page == "New")
			return new NewSeasonScreen();
		page = page.Replace('_', ' ');
		Settings.Guide = args.ContainsKey("guide");
		int Number(string name, int other) => args.TryGetValue(name, out var text) ? int.Parse(text) : other;
		var seed = (ulong)Number("seed", 5);
		Game.Start(new SeasonOptions { Seed = seed, Barn = args.GetValueOrDefault("barn", "homebred"), Class = Number("class", 1), TrainerName = "Sam Ashdown" }, slot: 0);
		var bot = new SeasonBot(Game.Engine, BotPlan.All.First(p => p.Name == args.GetValueOrDefault("plan", "careful")), seed);
		var week = Number("week", 1);
		var phase = Enum.Parse<Phase>(args.GetValueOrDefault("phase", "Planning"));
		while (Game.S.Phase != Phase.Over && (Game.S.Week < week || Game.S.Phase != phase))
			bot.Step();
		if (Number("planned", 0) > 0)
			bot.PlanWeek();
		return Game.S.Phase == Phase.Over ? new EndScreen() : new SeasonFrame { Opening = page, Focus = Number("focus", 0) };
	}
}
