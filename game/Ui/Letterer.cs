using System;
using System.Linq;
using Godot;

namespace HorseGame.Ui;

/// <summary>
/// A letterer at work: a flat picture of signs and chalk, made once. The shaders of what it belongs to lay it on wood,
/// slate or enamel.
/// </summary>
internal sealed partial class Letterer : Control
{
	private Action<Letterer> _draws;

	/// <summary>Draws a picture as soon as its owner is in the tree. It lives as long as the owner.</summary>
	/// <param name="size">In points.</param>
	public static Texture2D Picture(Node owner, Vector2 size, Color ground, Action<Letterer> draws)
	{
		var port = Still.Of(size, ground);
		port.AddChild(new Letterer { _draws = draws, Size = port.Size });
		owner.AddChild(port);
		return port.GetTexture();
	}

	public override void _Draw() => _draws(this);

	/// <summary>Writes round a height. Returns how wide it came out.</summary>
	/// <param name="anchor">0 begins at the place, 0.5 has it in the middle, 1 ends there.</param>
	/// <param name="most">If it would be wider, it is written smaller.</param>
	public float Word(string text, Font font, float size, Vector2 at, Color ink, float anchor = 0, float most = 0)
	{
		var (points, wide) = Fit(text, font, size, most);
		DrawString(font, Foot(font, points, at, wide * anchor), text, HorizontalAlignment.Left, -1, points, ink);
		return wide;
	}

	/// <summary>Writes with a shade to the lower right and a line of the ground between, as sign painters do.</summary>
	public void Sign(string text, Font font, float size, Vector2 at, Color ink, Color shade, Color ground, float anchor = 0, float most = 0)
	{
		var (points, wide) = Fit(text, font, size, most);
		var foot = Foot(font, points, at, wide * anchor);
		Shaded(text, font, points, foot, Vector2.One, ink, shade, ground);
	}

	private void Shaded(string text, Font font, int points, Vector2 foot, Vector2 fall, Color ink, Color shade, Color ground)
	{
		const int deep = 5;
		for (var i = deep; i > 0; i--)
			DrawString(font, foot + fall * (points * 0.017f * i), text, HorizontalAlignment.Left, -1, points, shade);
		DrawStringOutline(font, foot, text, HorizontalAlignment.Left, -1, points, Math.Max(2, Mathf.RoundToInt(points * 0.055f)), ground);
		DrawString(font, foot, text, HorizontalAlignment.Left, -1, points, ink);
	}

	/// <summary>Writes on an arch, letter for letter, with its middle at the place.</summary>
	public void Arch(string text, Font font, float size, Vector2 at, float radius, float spread, Color ink, Color shade, Color ground)
	{
		var points = Mathf.RoundToInt(size);
		var wide = text.Select(c => font.GetStringSize(c.ToString(), HorizontalAlignment.Left, -1, points).X + spread).ToArray();
		var x = -(wide.Sum() - spread) / 2;
		for (var i = 0; i < text.Length; i++)
		{
			var turn = (x + (wide[i] - spread) / 2) / radius;
			x += wide[i];
			DrawSetTransform(at + new Vector2(Mathf.Sin(turn), 1 - Mathf.Cos(turn)) * radius, turn);
			// The shade falls the same way for every letter, however it is turned.
			Shaded(text[i].ToString(), font, points, Foot(font, points, Vector2.Zero, (wide[i] - spread) / 2), Vector2.One.Rotated(-turn), ink, shade, ground);
		}
		DrawSetTransform(Vector2.Zero);
	}

	private static (int Points, float Wide) Fit(string text, Font font, float size, float most)
	{
		var points = Math.Max(6, Mathf.RoundToInt(size));
		var wide = font.GetStringSize(text, HorizontalAlignment.Left, -1, points).X;
		while (most > 0 && wide > most && points > 6)
			wide = font.GetStringSize(text, HorizontalAlignment.Left, -1, --points).X;
		return (points, wide);
	}

	/// <summary>Where the line begins on which capitals and figures stand in the middle of a height.</summary>
	private static Vector2 Foot(Font font, int points, Vector2 at, float back) => new(at.X - back, at.Y + points * (font == Skin.Hand ? 0.30f : 0.352f));
}
