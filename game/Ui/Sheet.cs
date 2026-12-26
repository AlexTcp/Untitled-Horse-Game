using System;
using Godot;

namespace HorseGame.Ui;

/// <summary>A sheet of paper: cream stock with a little grain, a soft shadow and, if wanted, a printed rule round it.</summary>
public partial class Sheet : PanelContainer
{
	private static ImageTexture _grain;
	private bool _ruled;
	private int _radius;

	public static Sheet Of(Control child, int padding = 18, bool ruled = false, Color? fill = null, int shadow = 14, int radius = 3)
	{
		var sheet = new Sheet { _ruled = ruled, _radius = radius };
		sheet.AddThemeStyleboxOverride("panel", Skin.Box(fill ?? Skin.Paper, radius, null, 0, padding, shadow));
		if (child != null)
			sheet.AddChild(child);
		return sheet;
	}

	public override void _Draw()
	{
		var rect = new Rect2(Vector2.Zero, Size);
		DrawTextureRect(Grain, rect, true, new Color(1, 1, 1, 0.55f));
		DrawRect(rect.Grow(-0.5f), new Color(Skin.PaperEdge, 0.7f), false, 1);
		if (!_ruled)
			return;
		DrawRect(rect.Grow(-7), new Color(Skin.Green, 0.85f), false, 2);
		DrawRect(rect.Grow(-11), new Color(Skin.Green, 0.55f), false, 1);
	}

	/// <summary>Fine fibres and specks, made once and tiled.</summary>
	public static Texture2D Grain
	{
		get
		{
			if (_grain != null)
				return _grain;
			const int size = 256;
			var fine = new FastNoiseLite { Seed = 5, NoiseType = FastNoiseLite.NoiseTypeEnum.Value, Frequency = 0.55f, FractalOctaves = 2 }.GetSeamlessImage(size, size);
			var broad = new FastNoiseLite { Seed = 9, NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Frequency = 0.018f, FractalOctaves = 3 }.GetSeamlessImage(size, size);
			fine.Convert(Image.Format.L8);
			broad.Convert(Image.Format.L8);
			var (a, b) = (fine.GetData(), broad.GetData());
			var pixels = new byte[size * size * 4];
			for (var i = 0; i < size * size; i++)
			{
				var tone = (a[i] - 128) * 0.35 + (b[i] - 128) * 0.45;
				var dark = tone < 0;
				(pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2]) = dark ? ((byte)120, (byte)88, (byte)48) : ((byte)255, (byte)250, (byte)236);
				pixels[i * 4 + 3] = (byte)Math.Clamp(Math.Abs(tone) * 0.62, 0, 70);
			}
			return _grain = ImageTexture.CreateFromImage(Image.CreateFromData(size, size, false, Image.Format.Rgba8, pixels));
		}
	}

	/// <summary>The desk under the papers, to fill a screen.</summary>
	public static ColorRect Desk()
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Ui/desk.gdshader") };
		var desk = new ColorRect { Material = material, MouseFilter = MouseFilterEnum.Ignore }.Cover();
		desk.Resized += () => material.SetShaderParameter("size", desk.Size);
		return desk;
	}

	/// <summary>Two printed lines, thick over thin, the full width.</summary>
	public static Control Rule(Color? color = null) => new Ruler { Ink = color ?? Skin.Green, CustomMinimumSize = new Vector2(0, 7), MouseFilter = MouseFilterEnum.Ignore };

	/// <summary>One hair line, the full width.</summary>
	public static Control Hair(Color? color = null) => new Thread { Ink = color ?? new Color(Skin.PaperEdge, 0.8f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore };

	private partial class Thread : Control
	{
		public Color Ink;

		public override void _Draw() => DrawRect(new Rect2(0, 0, Size.X, Math.Max(Size.Y, this.Thin())), Ink);
	}

	private partial class Ruler : Control
	{
		public Color Ink;

		public override void _Draw()
		{
			DrawRect(new Rect2(0, 0, Size.X, 3), Ink);
			DrawRect(new Rect2(0, 5, Size.X, this.Thin()), Ink);
		}
	}
}
