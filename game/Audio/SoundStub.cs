using Godot;

namespace HorseGame.Audio;

/// <summary>Silence until the sound branch is merged: the same calls, doing nothing.</summary>
public partial class Sound : Node
{
	public static float MasterVolume { get; set; } = 1;
	public static float EffectsVolume { get; set; } = 1;
	public static float MusicVolume { get; set; } = 1;
	public static float AmbienceVolume { get; set; } = 1;

	public static void Play(string name, float volume = 1, float pitchSpread = 0.04f)
	{
	}

	public static void Ambience(string name)
	{
	}

	public static void Music(string name)
	{
	}

	public static void Race(float hooves, float crowd, string ground)
	{
	}
}
