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

	public static void Start(SeasonOptions options, int slot) => Begin(SeasonEngine.Start(Content, options), slot);

	/// <summary>The first morning of a season that has just been made.</summary>
	public static void Begin(SeasonEngine made, int slot)
	{
		Slot = slot;
		Engine = made;
		Engine.KeepsMorning = true;
		Save();
	}

	public static bool Load(int slot)
	{
		if (SaveFiles.Read(slot) is not { } state)
			return false;
		Slot = slot;
		Engine = SeasonEngine.Resume(Content, state);
		Engine.KeepsMorning = true;
		return true;
	}

	/// <summary>Writes the season down. After every race too, before anybody has seen it: a race that was run stays run.</summary>
	public static void Save()
	{
		if (Slot > 0 && Engine != null)
			SaveFiles.Write(Slot, Engine.Document());
	}
}
