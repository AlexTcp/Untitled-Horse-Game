using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HorseGame.Core;
using HorseGame.Core.Bots;
using HorseGame.Core.Content;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;

namespace HorseGame.Tests;

/// <summary>What the tests share: the real game content, courses, and ways to set up a race.</summary>
public static class Shared
{
	private static readonly Lazy<GameContent> Loaded = new(() => GameContent.Load(name => File.ReadAllText(Path.Combine(Root, "data", name + ".json"))));

	public static GameContent Content => Loaded.Value;

	public static string Root { get; } = FindRoot();

	private static string FindRoot()
	{
		var at = new DirectoryInfo(AppContext.BaseDirectory);
		while (at != null && !File.Exists(Path.Combine(at.FullName, "project.godot")))
			at = at.Parent;
		return at?.FullName ?? throw new DirectoryNotFoundException("project.godot");
	}

	public static readonly Course Mile = new() { Surface = Surface.Dirt, Furlongs = 8, TurnRadius = 128, Stretch = 320 };

	public static Entrant Horse(double speed = 60, double stamina = 60, double early = 0.5, int id = 0, Tactics tactics = null) => new()
	{
		HorseId = id, Name = $"Horse {id}", Profile = RunnerProfile.FromAttributes(speed, 60, stamina, early: early), Tactics = tactics ?? new Tactics(),
	};

	public static RaceSetup Race(double furlongs, ulong seed, params Entrant[] entrants) => new() { Path = new RacePath(Mile, furlongs), Seed = seed, Entrants = [.. entrants] };

	/// <summary>The same with a little of the day in it, as in a real field.</summary>
	public static Entrant OnTheDay(Rng rng, double speed, double stamina, double early, int id)
	{
		var profile = RunnerProfile.FromAttributes(speed, rng.Normal(60, 6), stamina, rng.Normal(60, 6), rng.Normal(60, 6), early);
		profile.Cost = rng.Normal(1, 0.009, 0.975, 1.03);
		profile.Keen = rng.Range(0.1, 0.45);
		return new Entrant { HorseId = id, Name = $"Horse {id}", Profile = profile, Jockey = new JockeySkill(rng.Range(0.35, 0.75), rng.Range(0.35, 0.75), rng.Range(0.35, 0.75)) };
	}

	/// <summary>A field made on the day, in the gate in random order.</summary>
	public static RaceSetup Drawn(double furlongs, ulong seed, Func<Rng, IEnumerable<Entrant>> field)
	{
		var rng = Rng.Stream(seed, "test field");
		var entrants = field(rng).ToList();
		rng.Shuffle(entrants);
		return Race(furlongs, seed, [.. entrants]);
	}

	/// <summary>An ordinary field with every running style in it.</summary>
	public static RaceSetup Field(double furlongs, ulong seed, int runners = 8) =>
		Race(furlongs, seed, [.. Enumerable.Range(0, runners).Select(i => Horse(60 + i % 3, 60 - i % 3, i / (runners - 1.0), i))]);

	public static SeasonEngine NewSeason(ulong seed = 1, string barn = "homebred", int level = 1) => SeasonEngine.Start(Content, new SeasonOptions { Seed = seed, Barn = barn, Class = level });

	private static readonly System.Collections.Concurrent.ConcurrentDictionary<(ulong, string), string> Prepared = new();

	/// <summary>The first morning of a season, as often as needed: making the world once and loading it after that is much quicker.</summary>
	public static SeasonEngine FirstMorning(ulong seed, string barn = "homebred") =>
		SeasonEngine.Resume(Content, Saves.Read(Prepared.GetOrAdd((seed, barn), key => Saves.Write(NewSeason(key.Item1, key.Item2).S))));

	public static BotPlan Plan(string name) => BotPlan.All.First(p => p.Name == name);

	public static double Share(this IEnumerable<bool> values)
	{
		var list = values.ToList();
		return list.Count(v => v) / (double)list.Count;
	}
}
