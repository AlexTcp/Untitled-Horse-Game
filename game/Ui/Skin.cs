using Godot;

namespace HorseGame.Ui;

/// <summary>
/// Colours, type and boxes shared by every screen, the race included. The look is an old racing program: cream paper,
/// deep green, burgundy, brass and stained wood. See docs/ART.md.
/// </summary>
public static class Skin
{
	public static readonly Color Paper = Color.FromHtml("#F3E9D2");
	public static readonly Color PaperShade = Color.FromHtml("#E4D5B4");
	public static readonly Color PaperEdge = Color.FromHtml("#C9B68C");
	public static readonly Color Ink = Color.FromHtml("#2A211A");
	public static readonly Color InkSoft = Color.FromHtml("#6B5B48");
	public static readonly Color GreenDeep = Color.FromHtml("#12261B");
	public static readonly Color Green = Color.FromHtml("#1F3D2B");
	public static readonly Color GreenMid = Color.FromHtml("#3E6B47");
	public static readonly Color Burgundy = Color.FromHtml("#6E1F2B");
	public static readonly Color BurgundyLight = Color.FromHtml("#9A3A44");
	public static readonly Color Brass = Color.FromHtml("#B8893B");
	public static readonly Color BrassLight = Color.FromHtml("#E3C27A");
	public static readonly Color Walnut = Color.FromHtml("#4A2E1E");
	public static readonly Color Oak = Color.FromHtml("#7A5233");
	public static readonly Color Navy = Color.FromHtml("#24375A");
	public static readonly Color Plum = Color.FromHtml("#573A5C");

	// Condition bars take the colour of the cards that fill them.
	public static readonly Color Fitness = GreenMid;
	public static readonly Color Freshness = Brass;
	public static readonly Color Edge = BurgundyLight;

	private static readonly FontFile Playfair = GD.Load<FontFile>("res://assets/fonts/PlayfairDisplay.ttf");
	private static readonly FontFile PlayfairItalic = GD.Load<FontFile>("res://assets/fonts/PlayfairDisplay-Italic.ttf");

	/// <summary>Titles and horses' names.</summary>
	public static readonly Font Title = Weight(Playfair, 700);
	public static readonly Font TitleHeavy = Weight(Playfair, 850);
	public static readonly Font TitleItalic = Weight(PlayfairItalic, 500);

	/// <summary>Figures, tables and small headings, set narrow like past performances.</summary>
	public static readonly Font Data = GD.Load<FontFile>("res://assets/fonts/BarlowCondensed-Medium.ttf");
	public static readonly Font DataBold = GD.Load<FontFile>("res://assets/fonts/BarlowCondensed-SemiBold.ttf");

	/// <summary>The same in capitals with air between them, for small headings.</summary>
	public static readonly Font Heading = new FontVariation { BaseFont = DataBold, SpacingGlyph = 1 };

	/// <summary>Sentences.</summary>
	public static readonly Font Body = GD.Load<FontFile>("res://assets/fonts/Barlow-Regular.ttf");
	public static readonly Font BodyMedium = GD.Load<FontFile>("res://assets/fonts/Barlow-Medium.ttf");
	public static readonly Font BodyItalic = GD.Load<FontFile>("res://assets/fonts/Barlow-Italic.ttf");

	/// <summary>The name of the racing paper, and what is set in its columns.</summary>
	public static readonly Font Nameplate = GD.Load<FontFile>("res://assets/fonts/UnifrakturCook.ttf");
	private static readonly FontFile Domine = GD.Load<FontFile>("res://assets/fonts/Domine.ttf");
	public static readonly Font News = Weight(Domine, 430);
	public static readonly Font NewsBold = Weight(Domine, 700);

	/// <summary>What the trainer has written into the program.</summary>
	public static readonly Font Hand = Weight(GD.Load<FontFile>("res://assets/fonts/Caveat.ttf"), 700);

	/// <summary>Saddlecloth colours by number: cloth, then the number on it.</summary>
	private static readonly (Color Cloth, Color Number)[] Cloths =
	[
		(Color.FromHtml("#C2272D"), Colors.White),
		(Color.FromHtml("#F7F4EC"), Color.FromHtml("#1A1A1A")),
		(Color.FromHtml("#1F4E9E"), Colors.White),
		(Color.FromHtml("#F2C230"), Color.FromHtml("#1A1A1A")),
		(Color.FromHtml("#1E7A3C"), Colors.White),
		(Color.FromHtml("#1C1C1E"), Color.FromHtml("#F2C230")),
		(Color.FromHtml("#E8772B"), Color.FromHtml("#1A1A1A")),
		(Color.FromHtml("#EE9DB6"), Color.FromHtml("#1A1A1A")),
		(Color.FromHtml("#3FB6B4"), Color.FromHtml("#1A1A1A")),
		(Color.FromHtml("#5B2F82"), Colors.White),
		(Color.FromHtml("#8E9196"), Color.FromHtml("#8C1C22")),
		(Color.FromHtml("#A9CF46"), Color.FromHtml("#1A1A1A")),
	];

	public static (Color Cloth, Color Number) Cloth(int number) => Cloths[(number - 1 + Cloths.Length) % Cloths.Length];

	private static Font Weight(FontFile font, int weight)
	{
		var tag = TextServerManager.GetPrimaryInterface().NameToTag("wght");
		return new FontVariation { BaseFont = font, VariationOpentype = new Godot.Collections.Dictionary { [tag] = weight } };
	}

	public static Label Text(string text, Font font, int size, Color color, HorizontalAlignment align = HorizontalAlignment.Left)
	{
		var label = new Label { Text = text, HorizontalAlignment = align, VerticalAlignment = VerticalAlignment.Center };
		label.AddThemeFontOverride("font", font);
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}

	/// <summary>For letters that stand on a picture instead of on paper: a soft dark edge holds them against anything.</summary>
	public static Label OverPicture(this Label label)
	{
		label.AddThemeConstantOverride("outline_size", 7);
		label.AddThemeColorOverride("font_outline_color", new Color(GreenDeep, 0.55f));
		return label;
	}

	/// <summary>A flat box with rounded corners, an optional edge and an optional soft shadow.</summary>
	public static StyleBoxFlat Box(Color fill, int radius = 4, Color? edge = null, int edgeWidth = 1, int padding = 0, int shadow = 0)
	{
		var box = new StyleBoxFlat { BgColor = fill, AntiAliasing = true };
		box.SetCornerRadiusAll(radius);
		if (edge is { } color)
		{
			box.BorderColor = color;
			box.SetBorderWidthAll(edgeWidth);
		}
		box.SetContentMarginAll(padding);
		if (shadow > 0)
		{
			box.ShadowSize = shadow;
			box.ShadowColor = new Color(0, 0, 0, 0.28f);
			box.ShadowOffset = new Vector2(0, shadow * 0.35f);
		}
		return box;
	}
}
