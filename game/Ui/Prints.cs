using System.Collections.Generic;
using System.Linq;
using Godot;

namespace HorseGame.Ui;

/// <summary>
/// The coloured prints of training cards, letters, stakes races and tracks. Each is made from a scene of the game itself: the
/// print room (`demo=Prints`) poses it and `tools/prints/press.py` prints it.
/// </summary>
public static class Prints
{
	private static readonly Dictionary<string, Texture2D> _kept = [];

	/// <summary>The print of a card or letter, or null when it has none yet.</summary>
	public static Texture2D Of(string name)
	{
		if (_kept.TryGetValue(name, out var print))
			return print;
		var path = $"res://assets/prints/{name}.webp";
		if (!ResourceLoader.Exists(path))
			GD.PushError($"\"{name}\" has no print. See docs/ART.md, \"The prints\"");
		else
			print = GD.Load<Texture2D>(path);
		return _kept[name] = print;
	}

	/// <summary>What the picture of a stakes race is called: "races/wrens_nest_stakes".</summary>
	public static string Race(string name) => "races/" + string.Concat(name.ToLowerInvariant().Where(c => char.IsLetter(c) || c == ' ')).Replace(' ', '_');

	/// <summary>The wide print at the head of a letter. It takes what room there is and gives way at its sky and ground.</summary>
	public static Control Letter(string id, float least = 150) => new TextureRect
	{
		Texture = Of("letters/" + id), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(least * 620 / 232, least),
		SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = 100, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore,
	};
}
