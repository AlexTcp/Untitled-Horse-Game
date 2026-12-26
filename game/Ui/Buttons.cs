using System;
using Godot;
using HorseGame.Audio;

namespace HorseGame.Ui;

/// <summary>Buttons in the game's few kinds, each with its sound.</summary>
public static class Buttons
{
	public static Button Make(string text, Action pressed, string kind = "", string icon = null, string hint = "", string sound = "click")
	{
		var button = new Button { Text = text, ThemeTypeVariation = kind, TooltipText = hint, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseDefaultCursorShape = Control.CursorShape.PointingHand };
		if (icon != null)
			button.Icon = Icons.Get(icon);
		button.Pressed += () =>
		{
			Sound.Play(sound);
			pressed?.Invoke();
		};
		return button;
	}

	public static Button Primary(string text, Action pressed, string icon = null, string hint = "", string sound = "click") => Make(text, pressed, Theming.Primary, icon, hint, sound);

	public static Button Dark(string text, Action pressed, string icon = null, string hint = "") => Make(text, pressed, Theming.Dark, icon, hint);

	public static Button Quiet(string text, Action pressed, string icon = null, string hint = "") => Make(text, pressed, Theming.Quiet, icon, hint);

	/// <summary>
	/// A row of choices of which one is taken. Options are (text, tooltip); <paramref name="picked"/> is told the index.
	/// </summary>
	public static HBoxContainer Choices((string Text, string Hint)[] options, int chosen, Action<int> picked, int gap = 4, string kind = Theming.Choice)
	{
		var group = new ButtonGroup();
		var row = Lay.Row(gap);
		for (var i = 0; i < options.Length; i++)
		{
			var index = i;
			var button = Make(options[i].Text, null, kind, hint: options[i].Hint);
			button.ToggleMode = true;
			button.ButtonGroup = group;
			button.ButtonPressed = i == chosen;
			button.Pressed += () => picked(index);
			row.AddChild(button);
		}
		return row;
	}

	/// <summary>Disables a button and says why; a null reason turns it on again.</summary>
	public static Button Unless(this Button button, string reason)
	{
		button.Disabled = reason != null;
		if (reason != null)
			button.TooltipText = reason;
		return button;
	}
}
