using System.Text.Json;
using HorseGame.Core.Content;

namespace HorseGame.Core.Season;

/// <summary>Seasons as text. The caller decides where the text is kept.</summary>
public static class Saves
{
	public static string Write(SeasonState state) => JsonSerializer.Serialize(state, GameContent.Json);

	/// <summary>The season in a save, or null when it cannot be used: damaged, empty, or from a version this one does not know.</summary>
	public static SeasonState Read(string text)
	{
		try
		{
			var state = JsonSerializer.Deserialize<SeasonState>(text, GameContent.Json);
			return state is { Version: > 0 and <= SeasonState.Latest, Stables.Count: > 1, Horses.Count: > 0 } ? state : null;
		}
		catch (JsonException)
		{
			return null;
		}
	}
}
