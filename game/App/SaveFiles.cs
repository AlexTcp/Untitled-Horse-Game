using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using HorseGame.Core.Season;

namespace HorseGame.App;

/// <summary>Seasons on disk, and the Hall of Fame, which is only a record: it gives no advantage.</summary>
public static class SaveFiles
{
	public const int Slots = 3;

	/// <summary>Where everything is kept. Tests put it somewhere else, so they never touch a real season.</summary>
	public static string Root = "user://";

	private static string Folder => Root.PathJoin("saves");
	private static string Fame => Root.PathJoin("hall_of_fame.json");
	private static string Path(int slot) => $"{Folder}/season_{slot}.json";

	public static bool Exists(int slot) => FileAccess.FileExists(Path(slot));

	/// <summary>When a slot was last written, 0 for an empty one.</summary>
	public static ulong Modified(int slot) => Exists(slot) ? FileAccess.GetModifiedTime(Path(slot)) : 0;

	/// <summary>Written beside the old save first and then moved over it, so a crash never leaves half a file.</summary>
	public static void Write(int slot, SeasonState state)
	{
		DirAccess.MakeDirRecursiveAbsolute(Folder);
		var draft = Path(slot) + ".new";
		using (var file = FileAccess.Open(draft, FileAccess.ModeFlags.Write))
		{
			if (file == null)
			{
				GD.PushError($"Could not save the season: {FileAccess.GetOpenError()}");
				return;
			}
			file.StoreString(Saves.Write(state));
		}
		DirAccess.RenameAbsolute(draft, Path(slot));
	}

	/// <summary>The season in a slot, or null when it is empty or cannot be read.</summary>
	public static SeasonState Read(int slot) => Exists(slot) ? Saves.Read(FileAccess.GetFileAsString(Path(slot))) : null;

	public static void Delete(int slot)
	{
		if (Exists(slot))
			DirAccess.RemoveAbsolute(Path(slot));
	}

	// ---- Hall of Fame ----

	/// <summary>One finished season, as the wall of plaques remembers it.</summary>
	public sealed class Plaque
	{
		public string Stable { get; set; } = "";
		public string Trainer { get; set; } = "";
		public string Barn { get; set; } = "";
		public int Class { get; set; }
		public ulong Seed { get; set; }
		public Ending Ending { get; set; }
		public int Week { get; set; }
		public int Wins { get; set; }
		public int StakesWins { get; set; }
		public int Earnings { get; set; }
		public string BestHorse { get; set; } = "";
		public string BestRecord { get; set; } = "";
		public string Date { get; set; } = "";
	}

	public static List<Plaque> HallOfFame()
	{
		if (!FileAccess.FileExists(Fame))
			return [];
		try
		{
			return JsonSerializer.Deserialize<List<Plaque>>(FileAccess.GetFileAsString(Fame)) ?? [];
		}
		catch (JsonException)
		{
			return [];
		}
	}

	public static void ForgetFame()
	{
		if (FileAccess.FileExists(Fame))
			DirAccess.RemoveAbsolute(Fame);
	}

	public static void Remember(SeasonState state)
	{
		var plaques = HallOfFame();
		var best = state.Horses.Where(h => h.Lines.Any(l => l.Week >= 1 && l.StableWas == SeasonState.Mine)).MaxBy(h => h.Lines.Where(l => l.Week >= 1 && l.StableWas == SeasonState.Mine).Sum(l => l.Earned));
		var lines = best?.Lines.Where(l => l.Week >= 1 && l.StableWas == SeasonState.Mine).ToList() ?? [];
		plaques.Add(new Plaque
		{
			Stable = state.Me.Name, Trainer = state.Me.Trainer, Barn = state.Barn, Class = state.Class, Seed = state.Seed, Ending = state.Ending, Week = state.Week,
			Wins = state.Me.Wins, StakesWins = state.Me.StakesWins, Earnings = state.Me.Earnings, BestHorse = best?.Name ?? "",
			BestRecord = best == null ? "" : $"{lines.Count}: {lines.Count(l => l.Finish == 1)}-{lines.Count(l => l.Finish == 2)}-{lines.Count(l => l.Finish == 3)}, ${lines.Sum(l => l.Earned):N0}",
			Date = Time.GetDateStringFromSystem(),
		});
		using var file = FileAccess.Open(Fame, FileAccess.ModeFlags.Write);
		file?.StoreString(JsonSerializer.Serialize(plaques, new JsonSerializerOptions { WriteIndented = true }));
	}

	/// <summary>The highest class a season has been won in, for the title page. 0 for none.</summary>
	public static int BestClass() => HallOfFame().Where(p => p.Ending >= Ending.LeadingTrainer).Select(p => p.Class).DefaultIfEmpty(0).Max();
}
