using System;
using System.Linq;
using Godot;
using HorseGame.Audio;

namespace HorseGame.Ui;

/// <summary>A row in a list that can be chosen by clicking anywhere on it.</summary>
public static class Pick
{
	public static Control Row(Control content, bool chosen, Action pressed)
	{
		var box = Skin.Box(chosen ? Skin.BrassLight.Lerp(Skin.Paper, 0.45f) : new Color(Skin.PaperShade, 0.35f), 4, chosen ? Skin.Brass : new Color(Skin.PaperEdge, 0.5f), 1);
		box.ContentMarginLeft = box.ContentMarginRight = 9;
		box.ContentMarginTop = box.ContentMarginBottom = 5;
		var panel = Lay.Panel(box, content);
		if (pressed == null)
			return panel;
		content.MouseFilter = Control.MouseFilterEnum.Ignore;
		foreach (var part in content.FindChildren("*", "Control", true, false).OfType<Control>())
			part.MouseFilter = Control.MouseFilterEnum.Ignore;
		panel.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
		panel.GuiInput += input =>
		{
			if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
				return;
			Sound.Play("click");
			pressed();
		};
		return panel;
	}
}
