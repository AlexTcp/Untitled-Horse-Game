using Godot;
using HorseGame.Core.Content;
using HorseGame.Core.Season;

namespace HorseGame.App;

/// <summary>The season being played, and what every screen needs to show it.</summary>
public static class Game
{
	private static GameContent _content;

	public static GameContent Content => _content ??= GameContent.Load(name => FileAccess.GetFileAsString($"res://data/{name}.json"));

	public static SeasonEngine Engine { get; private set; }
	public static SeasonState S => Engine.S;

	/// <summary>The save slot of the season being played, 1 to <see cref="SaveFiles.Slots"/>. 0 is never written: tests and demos.</summary>
	public static int Slot { get; private set; }

	public static void Start(SeasonOptions options, int slot)
	{
		Slot = slot;
		Engine = SeasonEngine.Start(Content, options);
		Save();
	}

	public static bool Load(int slot)
	{
		if (SaveFiles.Read(slot) is not { } state)
			return false;
		Slot = slot;
		Engine = SeasonEngine.Resume(Content, state);
		return true;
	}

	/// <summary>
	/// Writes the season down. Not in the middle of race day: a day that is broken off is run again from the morning, with
	/// the same results.
	/// </summary>
	public static void Save()
	{
		if (Slot > 0 && Engine != null && !(S.Phase == Phase.RaceDay && Engine.Outcomes.Count > 0))
			SaveFiles.Write(Slot, S);
	}

	public static void Leave()
	{
		Save();
		Engine = null;
	}
}
