using System;
using Godot;
using HorseGame.Audio;

namespace HorseGame.App;

/// <summary>What the player has set, kept between sessions.</summary>
public static class Settings
{
	private const string File = "user://settings.cfg";

	public static float Master = 0.8f, Effects = 0.9f, Music = 0.6f, Ambience = 0.7f;
	public static bool Fullscreen;

	/// <summary>Everything on the screen, 1 to 1.3 times its size.</summary>
	public static float TextSize = 1;

	/// <summary>Less camera movement and no sliding panels.</summary>
	public static bool CalmMotion;

	/// <summary>The foreman explains things during the first weeks.</summary>
	public static bool Guide = true;

	/// <summary>A card that is played cuts to the horse doing it.</summary>
	public static bool ShowTraining = true;

	/// <summary>How fast a race starts out: 1, 2 or 4.</summary>
	public static int RaceSpeed = 1;

	public static event Action Changed;

	public static void Load()
	{
		var config = new ConfigFile();
		if (config.Load(File) == Error.Ok)
		{
			Master = (float)config.GetValue("sound", "master", Master);
			Effects = (float)config.GetValue("sound", "effects", Effects);
			Music = (float)config.GetValue("sound", "music", Music);
			Ambience = (float)config.GetValue("sound", "ambience", Ambience);
			Fullscreen = (bool)config.GetValue("screen", "fullscreen", Fullscreen);
			TextSize = (float)config.GetValue("screen", "text_size", TextSize);
			CalmMotion = (bool)config.GetValue("screen", "calm_motion", CalmMotion);
			Guide = (bool)config.GetValue("game", "guide", Guide);
			ShowTraining = (bool)config.GetValue("game", "show_training", ShowTraining);
			RaceSpeed = (int)config.GetValue("game", "race_speed", RaceSpeed);
		}
		Apply();
	}

	/// <summary>Puts the settings to work and writes them down.</summary>
	public static void Save()
	{
		var config = new ConfigFile();
		config.SetValue("sound", "master", Master);
		config.SetValue("sound", "effects", Effects);
		config.SetValue("sound", "music", Music);
		config.SetValue("sound", "ambience", Ambience);
		config.SetValue("screen", "fullscreen", Fullscreen);
		config.SetValue("screen", "text_size", TextSize);
		config.SetValue("screen", "calm_motion", CalmMotion);
		config.SetValue("game", "guide", Guide);
		config.SetValue("game", "show_training", ShowTraining);
		config.SetValue("game", "race_speed", RaceSpeed);
		config.Save(File);
		Apply();
	}

	private static void Apply()
	{
		Sound.MasterVolume = Master;
		Sound.EffectsVolume = Effects;
		Sound.MusicVolume = Music;
		Sound.AmbienceVolume = Ambience;
		if (Engine.GetMainLoop() is SceneTree tree && DisplayServer.GetName() != "headless")
		{
			tree.Root.ContentScaleFactor = TextSize;
			var full = DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
			if (full != Fullscreen)
				DisplayServer.WindowSetMode(Fullscreen ? DisplayServer.WindowMode.Fullscreen : DisplayServer.WindowMode.Windowed);
		}
		Changed?.Invoke();
	}
}
