using System;
using System.Linq;
using Godot;

namespace HorseGame.Ui;

/// <summary>The racing paper of a Saturday night as it lies on the desk. What is printed on it is put into it as its one child.</summary>
public partial class Newspaper : PanelContainer
{
	/// <summary>Drawn round the page, for its shadow.</summary>
	private const float Margin = 18;

	/// <summary>The name over the front page.</summary>
	public const string Title = "The Evening Furlong";

	/// <param name="edge">Paper left free round the type.</param>
	/// <param name="least">How high it is at least.</param>
	/// <param name="crease">Where it was folded across, from the top.</param>
	public static Newspaper Of(Control content, float width, int edge, float least, float crease)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Ui/newsprint.gdshader") };
		material.SetShaderParameter("margin", Margin);
		material.SetShaderParameter("grain", Sheet.Grain);
		material.SetShaderParameter("crease", crease);
		var paper = new Newspaper { Material = material, CustomMinimumSize = new Vector2(width, least), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
		var box = new StyleBoxEmpty();
		box.SetContentMarginAll(edge);
		(box.ContentMarginTop, box.ContentMarginBottom) = (edge * 0.55f, edge);
		paper.AddThemeStyleboxOverride("panel", box);
		paper.AddChild(content);
		return paper;
	}

	public override void _Notification(int what)
	{
		if (what == NotificationResized)
			QueueRedraw();
	}

	public override void _Draw()
	{
		var material = (ShaderMaterial)Material;
		material.SetShaderParameter("size", Size);
		material.SetShaderParameter("cup", new Vector3(Size.X - 96, Size.Y - 104, 58));
		DrawRect(new Rect2(Vector2.Zero, Size).Grow(Margin), Colors.White);
	}

	/// <summary>
	/// A line in the middle of the page. When it is too long it is set a little smaller, and then in two lines of much the
	/// same length, never with one word alone in the second.
	/// </summary>
	/// <param name="least">How small one line may be. Above <paramref name="size"/>: always two.</param>
	public static Label Balanced(string text, Font font, float room, int size, int least)
	{
		float Wide(string line, int size) => font.GetStringSize(line, fontSize: size).X;
		var (one, large) = (size, size);
		while (one >= least && Wide(text, one) > room - 4)
			one--;
		if (one >= least)
			size = one;
		else if (text.Contains(' '))
		{
			var at = Enumerable.Range(1, text.Length - 2).Where(i => text[i] == ' ').MinBy(i => Mathf.Max(Wide(text[..i], 60), Wide(text[(i + 1)..], 60)));
			text = text[..at] + "\n" + text[(at + 1)..];
			while (size > large / 2 && text.Split('\n').Max(l => Wide(l, size)) > room - 4)
				size--;
		}
		var line = Skin.Text(text, font, size, Ink, HorizontalAlignment.Center);
		line.AddThemeConstantOverride("line_spacing", -size / 3);
		return line;
	}

	// ---- What it is set in ----

	public static readonly Color Ink = new("26211d"), Grey = new("5e564c");

	/// <summary>A paragraph.</summary>
	public static Label Text(string text, int size = 15, Color? ink = null, bool bold = false, HorizontalAlignment align = HorizontalAlignment.Left)
	{
		var label = Say.Para(text, size, ink ?? Ink, bold ? Skin.NewsBold : Skin.News);
		label.HorizontalAlignment = align;
		label.AddThemeConstantOverride("line_spacing", 2);
		return label;
	}

	/// <summary>One line of small type, cut off where its room ends.</summary>
	public static Label Line(string text, int size = 14, Color? ink = null, bool bold = false, HorizontalAlignment align = HorizontalAlignment.Left)
	{
		var label = Skin.Text(text, bold ? Skin.NewsBold : Skin.News, size, ink ?? Ink, align);
		(label.ClipText, label.TextOverrunBehavior, label.CustomMinimumSize) = (true, TextServer.OverrunBehavior.TrimEllipsis, new Vector2(20, 0));
		return label.Wide();
	}

	/// <summary>The heading of a part of the page, between a thick line and a thin one.</summary>
	public static Control Head(string text) => Lay.Column(3, Rule(3), Skin.Text(text, Skin.Title, 20, Ink), Rule(1));

	public static Control Rule(int thick, float strength = 0.85f) => new ColorRect { Color = new Color(Ink, strength), CustomMinimumSize = new Vector2(0, thick), MouseFilter = MouseFilterEnum.Ignore };

	/// <summary>The line between two columns.</summary>
	public static Control Column() => new ColorRect { Color = new Color(Ink, 0.45f), CustomMinimumSize = new Vector2(1, 0), MouseFilter = MouseFilterEnum.Ignore };

	/// <summary>A small box in the page.</summary>
	public static PanelContainer Boxed(Control child, int padding = 10, int thick = 1) => Lay.Panel(Skin.Box(new Color(1, 1, 1, 0.10f), 0, new Color(Ink, 0.85f), thick, padding), child);
}

/// <summary>A picture in the paper, in black ink. There is a grey field until somebody has the picture.</summary>
public partial class NewsPhoto : Control
{
	/// <summary>Seconds until a picture that has just come in is all there.</summary>
	private const float Developing = 0.5f;

	private Func<Texture2D> _from;
	private Texture2D _picture;
	private bool _coloured;
	private float _shown, _above;

	/// <param name="from">Asked in every frame until it has a picture.</param>
	/// <param name="above">Which part of a picture that is too high is cut off at its upper end: 0 none of it, 1 all.</param>
	/// <param name="coloured">For a day that will not come again.</param>
	public static NewsPhoto Of(Func<Texture2D> from, float width, float height, float above = 0.5f, float pitch = 2.7f, bool coloured = false)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Ui/newsphoto.gdshader") };
		material.SetShaderParameter("size", new Vector2(width, height));
		material.SetShaderParameter("pitch", pitch);
		material.SetShaderParameter("coloured", coloured);
		return new NewsPhoto { _from = from, _above = above, _coloured = coloured, Material = material, CustomMinimumSize = new Vector2(width, height), SizeFlagsHorizontal = SizeFlags.ShrinkBegin, SizeFlagsVertical = SizeFlags.ShrinkBegin, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
	}

	public override void _Ready()
	{
		Take();
		_shown = _picture != null ? 1 : 0;
		SetProcess(_picture == null);
		((ShaderMaterial)Material).SetShaderParameter("shown", _shown);
	}

	/// <summary>Takes the picture if there is one by now. The printer uses all he has got between white paper and black ink.</summary>
	private void Take()
	{
		_picture = _from();
		if (_picture is not ImageTexture || _coloured)
			return;
		var small = _picture.GetImage();
		small.Resize(48, 32, Image.Interpolation.Trilinear);
		var tones = Enumerable.Range(0, 48 * 32).Select(i => small.GetPixel(i % 48, i / 48).Luminance).Order().ToArray();
		var (dark, light) = (tones[tones.Length / 33], tones[^(tones.Length / 33)]);
		((ShaderMaterial)Material).SetShaderParameter("levels", new Vector2(Mathf.Min(dark - 0.03f, 0.25f), Mathf.Max(light + 0.02f, dark + 0.35f)));
	}

	public override void _Process(double delta)
	{
		if (_picture == null)
			Take();
		if (_picture == null)
			return;
		QueueRedraw();
		_shown = Mathf.Min(1, _shown + (float)delta / Developing);
		((ShaderMaterial)Material).SetShaderParameter("shown", Mathf.SmoothStep(0, 1, _shown));
		SetProcess(_shown < 1);
	}

	public override void _Draw()
	{
		if (_picture == null)
		{
			DrawRect(new Rect2(Vector2.Zero, Size), Colors.White);
			return;
		}
		var all = _picture.GetSize();
		var part = Size / Mathf.Max(Size.X / all.X, Size.Y / all.Y);
		DrawTextureRectRegion(_picture, new Rect2(Vector2.Zero, Size), new Rect2((all - part) * new Vector2(0.5f, _above), part));
	}
}

/// <summary>Drawn round something with a pencil, once and a bit.</summary>
public partial class PencilRing : Control
{
	private Control _round;
	private float _own;

	/// <param name="own">Two are never alike.</param>
	public static Control Round(Control what, float own)
	{
		var ring = new PencilRing { _round = what, _own = own, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = what.CustomMinimumSize };
		ring.AddChild(what.Cover());
		return ring;
	}

	public override void _Draw()
	{
		var middle = Size / 2;
		var reach = Size / 2 + new Vector2(5, 2);
		var line = new Vector2[44];
		for (var i = 0; i < line.Length; i++)
		{
			var t = i / (line.Length - 1f);
			var turn = -2.2f + _own * 0.9f + t * (Mathf.Tau + 0.7f);
			line[i] = middle + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * reach * (0.94f + 0.13f * t + 0.03f * Mathf.Sin(turn * 2 + _own * 5));
		}
		DrawPolyline(line, new Color(Skin.Navy, 0.85f), 1.7f, antialiased: true);
	}
}
