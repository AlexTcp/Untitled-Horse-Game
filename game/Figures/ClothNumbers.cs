using System;
using Godot;

namespace HorseGame.Figures;

/// <summary>The saddlecloth numbers 1 to 16 on one sheet of four by four, drawn once from the game's own type.</summary>
public static class ClothNumbers
{
	private const int Across = 4, Cell = 256, Height = 236;

	private static readonly Lazy<Texture2D> Drawn = new(Draw);

	public static Texture2D Sheet => Drawn.Value;

	private static Texture2D Draw()
	{
		var font = GD.Load<FontFile>("res://assets/fonts/BarlowCondensed-SemiBold.ttf");
		var sheet = Image.CreateEmpty(Across * Cell, Across * Cell, false, Image.Format.Rgba8);
		sheet.Fill(new Color(1, 1, 1, 0));
		for (var number = 1; number <= Across * Across; number++)
		{
			// Each figure twice: itself, and a line round it that makes it heavy enough to read from the stands.
			var digits = number.ToString();
			var wide = 0f;
			foreach (var digit in digits)
				wide += font.GetGlyphAdvance(0, Height, Glyph(font, digit)).X;
			var pen = new Vector2((number - 1) % Across + 0.5f, (number - 1) / Across + 0.5f) * Cell + new Vector2(-wide / 2, Height * 0.35f);
			foreach (var digit in digits)
			{
				Print(sheet, font, digit, 0, pen);
				Print(sheet, font, digit, 8, pen);
				pen.X += font.GetGlyphAdvance(0, Height, Glyph(font, digit)).X;
			}
		}
		sheet.GenerateMipmaps();
		return ImageTexture.CreateFromImage(sheet);
	}

	private static int Glyph(FontFile font, char digit) => (int)font.GetGlyphIndex(Height, digit, 0);

	private static void Print(Image sheet, FontFile font, char digit, int outline, Vector2 pen)
	{
		var size = new Vector2I(Height, outline);
		var glyph = Glyph(font, digit);
		font.RenderGlyph(0, size, glyph);
		var page = font.GetTextureImage(0, size, (int)font.GetGlyphTextureIdx(0, size, glyph));
		page.Convert(Image.Format.Rgba8);
		var mark = font.GetGlyphUVRect(0, size, glyph);
		sheet.BlendRect(page, new Rect2I((Vector2I)mark.Position, (Vector2I)mark.Size), (Vector2I)(pen + font.GetGlyphOffset(0, size, glyph)));
	}
}
