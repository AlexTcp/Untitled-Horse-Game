using Godot;

namespace HorseGame.Ui;

/// <summary>Text in the few styles the game uses.</summary>
public static class Say
{
	/// <summary>Headlines and horses' names.</summary>
	public static Label Title(string text, int size = 30, Color? color = null) => Skin.Text(text, Skin.Title, size, color ?? Skin.Ink);

	/// <summary>A small heading over a block, set like the headings of a racing program.</summary>
	public static Label Head(string text, Color? color = null, int size = 16) => Skin.Text(text.ToUpperInvariant(), Skin.Heading, size, color ?? Skin.Burgundy);

	/// <summary>Figures and tables.</summary>
	public static Label Data(string text, int size = 18, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left) => Skin.Text(text, Skin.Data, size, color ?? Skin.Ink, align);

	public static Label Bold(string text, int size = 18, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left) => Skin.Text(text, Skin.DataBold, size, color ?? Skin.Ink, align);

	/// <summary>The chart caller's note in a table, on a second line when it needs one.</summary>
	public static Label Note(string text)
	{
		var label = Data(text, 15, Skin.InkSoft);
		label.CustomMinimumSize = new Vector2(60, 0);
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		label.AddThemeConstantOverride("line_spacing", -4);
		return label;
	}

	/// <summary>A table cell of a fixed width; text that is too long ends in dots.</summary>
	public static Label Cell(string text, float width, int size = 17, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left, bool bold = false)
	{
		var label = bold ? Bold(text, size, color, align) : Data(text, size, color, align);
		label.CustomMinimumSize = new Vector2(width, 0);
		label.ClipText = true;
		label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		return label;
	}

	/// <summary>Sets a line a little smaller, down to a limit, when it is too long for the room it has.</summary>
	public static void Fit(Label label, float room, int size, int least)
	{
		while (size > least && label.GetThemeFont("font").GetStringSize(label.Text, HorizontalAlignment.Left, -1, size).X > room)
			size--;
		label.AddThemeFontSizeOverride("font_size", size);
	}

	/// <summary>One line of a sentence.</summary>
	public static Label Line(string text, int size = 17, Color? color = null) => Skin.Text(text, Skin.Body, size, color ?? Skin.Ink);

	/// <summary>A paragraph that wraps in the width it is given.</summary>
	public static Label Para(string text, int size = 17, Color? color = null, Font font = null)
	{
		var label = Skin.Text(text, font ?? Skin.Body, size, color ?? Skin.Ink);
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		label.CustomMinimumSize = new Vector2(40, 0);
		label.AddThemeConstantOverride("line_spacing", 1);
		return label;
	}

	/// <summary>A note written into the margin with a pencil.</summary>
	public static Label Pencil(string text, int size = 21, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Right) => Skin.Text(text, Skin.Hand, size, color ?? Skin.Navy, align);

	/// <summary>Something somebody said.</summary>
	public static Label Quote(string text, int size = 17, Color? color = null) => Para(text, size, color ?? Skin.InkSoft, Skin.BodyItalic);
}
