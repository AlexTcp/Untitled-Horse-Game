using Godot;

namespace HorseGame.Ui;

/// <summary>Short ways to build containers in code, so that a screen reads like its layout.</summary>
public static class Lay
{
	/// <summary>Whether a page has less width than usual, because everything is shown larger. Pages then leave out what matters least.</summary>
	public static bool Narrow(Control page) => page.GetViewportRect().Size.X < 1500;

	/// <summary>How thick a hair line is drawn here: one unit, but never less than a pixel of the screen. In a small window it would fall between two of them.</summary>
	public static float Thin(this CanvasItem item) => Mathf.Max(1, 1 / Mathf.Max(0.1f, item.GetViewportTransform().Scale.Y * item.GetGlobalTransform().Scale.Y));

	public static HBoxContainer Row(int gap, params Control[] children) => Stack(new HBoxContainer(), gap, children);

	public static VBoxContainer Column(int gap, params Control[] children) => Stack(new VBoxContainer(), gap, children);

	/// <summary>Items side by side that wrap onto new lines.</summary>
	public static HFlowContainer Flow(int gap, params Control[] children)
	{
		var flow = new HFlowContainer();
		flow.AddThemeConstantOverride("h_separation", gap);
		flow.AddThemeConstantOverride("v_separation", gap);
		return Fill(flow, children);
	}

	public static GridContainer Grid(int columns, int gapX, int gapY, params Control[] children)
	{
		var grid = new GridContainer { Columns = columns };
		grid.AddThemeConstantOverride("h_separation", gapX);
		grid.AddThemeConstantOverride("v_separation", gapY);
		return Fill(grid, children);
	}

	public static MarginContainer Pad(Control child, int left, int top, int right, int bottom)
	{
		var pad = new MarginContainer();
		pad.AddThemeConstantOverride("margin_left", left);
		pad.AddThemeConstantOverride("margin_top", top);
		pad.AddThemeConstantOverride("margin_right", right);
		pad.AddThemeConstantOverride("margin_bottom", bottom);
		return Fill(pad, child);
	}

	public static MarginContainer Pad(Control child, int all) => Pad(child, all, all, all, all);

	public static PanelContainer Panel(StyleBox box, Control child)
	{
		var panel = new PanelContainer();
		panel.AddThemeStyleboxOverride("panel", box);
		return Fill(panel, child);
	}

	/// <summary>
	/// Scrolls up and down when the child is taller than the space. A child that has no margin of its own is given one
	/// beside the bar for as long as there is a bar.
	/// </summary>
	public static ScrollContainer Scroll(Control child)
	{
		var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, ScrollHintMode = ScrollContainer.ScrollHintModeEnum.TopAndBottom };
		if (child is not MarginContainer)
		{
			var pad = Pad(child, 0);
			var bar = scroll.GetVScrollBar();
			bar.VisibilityChanged += () => pad.AddThemeConstantOverride("margin_right", bar.Visible ? 8 : 0);
			child = pad;
		}
		child.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		return Fill(scroll, child);
	}

	public static Control Gap(float width, float height = 0) => new() { CustomMinimumSize = new Vector2(width, height), MouseFilter = Control.MouseFilterEnum.Ignore };

	/// <summary>Takes up whatever room is left, and pushes its neighbours apart.</summary>
	public static Control Push() => new() { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };

	public static CenterContainer Middle(Control child) => Fill(new CenterContainer(), child);

	private static T Stack<T>(T box, int gap, Control[] children) where T : BoxContainer
	{
		box.AddThemeConstantOverride("separation", gap);
		return Fill(box, children);
	}

	private static T Fill<T>(T box, params Control[] children) where T : Control
	{
		foreach (var child in children)
			if (child != null)
				box.AddChild(child);
		return box;
	}

	// ---- Said about a control while it is being placed ----

	public static T Wide<T>(this T control, float share = 1) where T : Control
	{
		control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		control.SizeFlagsStretchRatio = share;
		return control;
	}

	public static T Tall<T>(this T control, float share = 1) where T : Control
	{
		control.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
		control.SizeFlagsStretchRatio = share;
		return control;
	}

	public static T Sized<T>(this T control, float width, float height = 0) where T : Control
	{
		control.CustomMinimumSize = new Vector2(width, height);
		return control;
	}

	/// <summary>Keeps its own size, in the middle of the space it is given.</summary>
	public static T Snug<T>(this T control) where T : Control
	{
		control.SizeFlagsHorizontal = control.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		return control;
	}

	/// <summary>As high as it needs to be, halfway between the top and the bottom of its row.</summary>
	public static T Level<T>(this T control) where T : Control
	{
		control.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
		return control;
	}

	public static T Top<T>(this T control) where T : Control
	{
		control.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
		return control;
	}

	/// <summary>Covers its whole parent.</summary>
	public static T Cover<T>(this T control) where T : Control
	{
		control.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		return control;
	}

	/// <summary>Anchored to a part of the parent, each side with its own share and offset in pixels.</summary>
	public static T Place<T>(this T control, float left, float top, float right, float bottom, float x0 = 0, float y0 = 0, float x1 = 0, float y1 = 0) where T : Control
	{
		(control.AnchorLeft, control.AnchorTop, control.AnchorRight, control.AnchorBottom) = (left, top, right, bottom);
		(control.OffsetLeft, control.OffsetTop, control.OffsetRight, control.OffsetBottom) = (x0, y0, x1, y1);
		return control;
	}

	/// <summary>Says something when the pointer rests on it.</summary>
	public static T Hint<T>(this T control, string text) where T : Control
	{
		control.TooltipText = text;
		if (control.MouseFilter == Control.MouseFilterEnum.Ignore)
			control.MouseFilter = Control.MouseFilterEnum.Pass;
		return control;
	}

	public static void Clear(this Node node)
	{
		foreach (var child in node.GetChildren())
		{
			node.RemoveChild(child);
			child.QueueFree();
		}
	}
}
