using System;
using System.Linq;
using Godot;
using HorseGame.Audio;

namespace HorseGame.Ui;

/// <summary>A row in a list that can be chosen by clicking anywhere on it.</summary>
public static class Pick
{
	/// <param name="slim">With less paper round it, for small things side by side.</param>
	/// <param name="printed">On the page itself, without a box round it: only the chosen one is marked.</param>
	public static Control Row(Control content, bool chosen, Action pressed, bool slim = false, bool printed = false)
	{
		var box = Skin.Box(chosen ? Skin.BrassLight.Lerp(Skin.Paper, 0.45f) : new Color(Skin.PaperShade, printed ? 0 : 0.35f), 4, chosen ? Skin.Brass : new Color(Skin.PaperEdge, printed ? 0 : 0.5f), 1);
		box.ContentMarginLeft = box.ContentMarginRight = slim ? 6 : 9;
		box.ContentMarginTop = box.ContentMarginBottom = slim ? 2 : 5;
		var panel = Lay.Panel(box, content);
		if (pressed == null)
			return panel;
		content.MouseFilter = Control.MouseFilterEnum.Ignore;
		foreach (var part in content.FindChildren("*", "Control", true, false).OfType<Control>())
			part.MouseFilter = Control.MouseFilterEnum.Ignore;
		panel.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
		if (!chosen)
		{
			var fill = box.BgColor;
			panel.MouseEntered += () => box.BgColor = new Color(Skin.BrassLight, 0.34f);
			panel.MouseExited += () => box.BgColor = fill;
		}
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
