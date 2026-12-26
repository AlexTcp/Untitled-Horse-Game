using Godot;

namespace HorseGame.Ui;

/// <summary>The game's Godot theme: how buttons, fields, sliders, tabs and tooltips look everywhere.</summary>
public static class Theming
{
	// Kinds of button, as theme type variations.
	public const string Primary = "PrimaryButton", Dark = "DarkButton", Quiet = "QuietButton", Tab = "TabButton", Choice = "ChoiceButton", Section = "SectionButton";

	public static Theme Make()
	{
		var theme = new Theme { DefaultFont = Skin.Body, DefaultFontSize = 17 };

		Button(theme, "Button", Skin.Paper, Skin.PaperEdge, Skin.Ink, Skin.BrassLight.Lerp(Skin.Paper, 0.55f), Skin.Brass);
		Variation(theme, Primary, Skin.Burgundy, Skin.Brass, Skin.Paper, Skin.BurgundyLight, Skin.BrassLight, size: 20, width: 2);
		Variation(theme, Dark, Skin.Green, Skin.GreenMid, Skin.Paper, Skin.GreenMid, Skin.BrassLight);
		Variation(theme, Quiet, new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Skin.Burgundy, new Color(Skin.Brass, 0.18f), new Color(0, 0, 0, 0), padX: 8, padY: 4);
		Variation(theme, Tab, new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Skin.PaperShade, new Color(1, 1, 1, 0.08f), new Color(0, 0, 0, 0), size: 19, padX: 18, padY: 8);
		Variation(theme, Choice, Skin.PaperShade.Lerp(Skin.Paper, 0.5f), Skin.PaperEdge, Skin.Ink, Skin.BrassLight.Lerp(Skin.Paper, 0.4f), Skin.Brass, size: 16, padX: 10, padY: 4);
		// The sections of a printed page: words over a line, the open one underlined.
		Variation(theme, Section, new Color(0, 0, 0, 0), new Color(0, 0, 0, 0), Skin.InkSoft, new Color(Skin.Brass, 0.14f), new Color(0, 0, 0, 0), size: 18, padX: 12, padY: 5);
		foreach (var state in new[] { "pressed", "hover_pressed" })
		{
			var under = Skin.Box(new Color(0, 0, 0, 0), 0, Skin.Burgundy);
			(under.BorderWidthLeft, under.BorderWidthTop, under.BorderWidthRight, under.BorderWidthBottom) = (0, 0, 0, 4);
			Margins(under, 12, 5);
			theme.SetStylebox(state, Section, under);
			theme.SetColor($"font_{state}_color", Section, Skin.Burgundy);
		}
		// A pressed tab is a paper tab; a pressed choice is filled in.
		foreach (var state in new[] { "pressed", "hover_pressed" })
		{
			var tab = Skin.Box(Skin.Paper, 6);
			tab.CornerRadiusBottomLeft = tab.CornerRadiusBottomRight = 0;
			Margins(tab, 18, 8);
			theme.SetStylebox(state, Tab, tab);
			theme.SetColor($"font_{state}_color", Tab, Skin.Burgundy);
			var choice = Skin.Box(Skin.Green, 4, Skin.GreenDeep);
			Margins(choice, 10, 4);
			theme.SetStylebox(state, Choice, choice);
			theme.SetColor($"font_{state}_color", Choice, Skin.Paper);
		}

		var tip = Skin.Box(Skin.Paper, 4, Skin.Brass, 1, 0, 8);
		Margins(tip, 12, 8);
		theme.SetStylebox("panel", "TooltipPanel", tip);
		theme.SetColor("font_color", "TooltipLabel", Skin.Ink);
		theme.SetFont("font", "TooltipLabel", Skin.Body);
		theme.SetFontSize("font_size", "TooltipLabel", 16);

		theme.SetStylebox("panel", "PanelContainer", new StyleBoxEmpty());

		var field = Skin.Box(Skin.Paper.Lightened(0.35f), 4, Skin.PaperEdge);
		Margins(field, 10, 6);
		var focused = (StyleBoxFlat)field.Duplicate();
		focused.BorderColor = Skin.Brass;
		focused.SetBorderWidthAll(2);
		theme.SetStylebox("normal", "LineEdit", field);
		theme.SetStylebox("focus", "LineEdit", focused);
		theme.SetColor("font_color", "LineEdit", Skin.Ink);
		theme.SetColor("font_placeholder_color", "LineEdit", Skin.InkSoft);
		theme.SetColor("caret_color", "LineEdit", Skin.Burgundy);
		theme.SetColor("selection_color", "LineEdit", new Color(Skin.Brass, 0.35f));
		theme.SetFontSize("font_size", "LineEdit", 18);

		// Where a list goes on, its edge fades into the paper.
		var fade = new Gradient { Offsets = [0, 0.35f, 1], Colors = [Skin.Paper, new Color(Skin.Paper, 0.8f), new Color(Skin.Paper, 0)] };
		theme.SetIcon("scroll_hint_vertical", "ScrollContainer", new GradientTexture2D { Gradient = fade, Width = 8, Height = 30, FillFrom = Vector2.Zero, FillTo = Vector2.Down });
		theme.SetColor("scroll_hint_vertical_color", "ScrollContainer", Colors.White);

		// Thin brass scroll bars.
		foreach (var bar in new[] { "VScrollBar", "HScrollBar" })
		{
			var groove = Skin.Box(new Color(0, 0, 0, 0.06f), 4);
			groove.SetContentMarginAll(4);
			theme.SetStylebox("scroll", bar, groove);
			theme.SetStylebox("scroll_focus", bar, groove);
			theme.SetStylebox("grabber", bar, Skin.Box(new Color(Skin.Brass, 0.65f), 4));
			theme.SetStylebox("grabber_highlight", bar, Skin.Box(Skin.Brass, 4));
			theme.SetStylebox("grabber_pressed", bar, Skin.Box(Skin.Burgundy, 4));
		}

		var rail = Skin.Box(Skin.PaperEdge, 3);
		rail.ContentMarginTop = rail.ContentMarginBottom = 3;
		var filled = Skin.Box(Skin.Brass, 3);
		filled.ContentMarginTop = filled.ContentMarginBottom = 3;
		theme.SetStylebox("slider", "HSlider", rail);
		theme.SetStylebox("grabber_area", "HSlider", filled);
		theme.SetStylebox("grabber_area_highlight", "HSlider", filled);
		var knob = Knob();
		theme.SetIcon("grabber", "HSlider", knob);
		theme.SetIcon("grabber_highlight", "HSlider", knob);
		theme.SetIcon("grabber_disabled", "HSlider", knob);
		return theme;
	}

	private static void Button(Theme theme, string type, Color fill, Color edge, Color text, Color over, Color overEdge, int size = 17, int width = 1, int padX = 14, int padY = 6)
	{
		StyleBoxFlat State(Color color, Color border)
		{
			var box = Skin.Box(color, 5, border.A > 0 ? border : null, width);
			Margins(box, padX, padY);
			return box;
		}
		theme.SetStylebox("normal", type, State(fill, edge));
		theme.SetStylebox("hover", type, State(over, overEdge));
		theme.SetStylebox("pressed", type, State(fill.A > 0 ? fill.Darkened(0.12f) : over, overEdge));
		theme.SetStylebox("hover_pressed", type, State(fill.A > 0 ? fill.Darkened(0.06f) : over, overEdge));
		theme.SetStylebox("disabled", type, State(new Color(fill, fill.A * 0.45f), new Color(edge, edge.A * 0.4f)));
		// Seen only when the keyboard or a pad is used to move about.
		var focus = Skin.Box(new Color(0, 0, 0, 0), 6, Skin.BrassLight, 2);
		focus.SetExpandMarginAll(2);
		theme.SetStylebox("focus", type, focus);
		theme.SetFont("font", type, Skin.DataBold);
		theme.SetFontSize("font_size", type, size);
		foreach (var state in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
			theme.SetColor(state, type, text);
		theme.SetColor("font_disabled_color", type, new Color(text, 0.42f));
		foreach (var state in new[] { "icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color", "icon_hover_pressed_color" })
			theme.SetColor(state, type, text);
		theme.SetColor("icon_disabled_color", type, new Color(text, 0.42f));
		theme.SetConstant("h_separation", type, 7);
		theme.SetConstant("icon_max_width", type, size + 3);
	}

	private static void Variation(Theme theme, string type, Color fill, Color edge, Color text, Color over, Color overEdge, int size = 17, int width = 1, int padX = 16, int padY = 7)
	{
		theme.SetTypeVariation(type, "Button");
		Button(theme, type, fill, edge, text, over, overEdge, size, width, padX, padY);
	}

	private static void Margins(StyleBox box, float x, float y)
	{
		box.ContentMarginLeft = box.ContentMarginRight = x;
		box.ContentMarginTop = box.ContentMarginBottom = y;
	}

	private static ImageTexture Knob()
	{
		var image = new Image();
		image.LoadSvgFromString("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"22\" height=\"22\"><circle cx=\"11\" cy=\"11\" r=\"9\" fill=\"#E3C27A\" stroke=\"#7A5233\" stroke-width=\"1.5\"/></svg>");
		return ImageTexture.CreateFromImage(image);
	}
}
