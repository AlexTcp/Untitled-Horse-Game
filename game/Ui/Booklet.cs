using System;
using System.Collections.Generic;
using Godot;

namespace HorseGame.Ui;

/// <summary>
/// A printed booklet lying open: the condition book and the program. Two facing pages in a cloth cover, held by staples; or
/// only its right page, when the other one is folded behind it.
/// </summary>
public partial class Booklet : Control
{
	/// <summary>Paper left free at the edge of a page, and what the cover and the leaves take up around it.</summary>
	private const int Margin = 24;
	private int Round => _album ? 21 : 13;

	/// <summary>A booklet is not made any wider than this, however wide the desk is.</summary>
	private const float Widest = 1790;

	private Color _cover;
	private bool _single, _album;
	private ColorRect _paper;
	private int _foot;
	private readonly List<(Button Tab, bool Open)> _index = [];

	/// <summary>The two pages. What is put into one covers it.</summary>
	public Control Left { get; private set; }
	public Control Right { get; private set; }

	/// <param name="cover">The colour of its cloth.</param>
	/// <param name="page">The number at the foot of the left page, or of the only one. 0 for none.</param>
	public static Booklet Open(Color? cover = null, int page = 0) => new() { _cover = cover ?? Skin.Burgundy, _foot = page };

	public static Booklet Page(Color? cover = null, int page = 0) => new() { _cover = cover ?? Skin.Green, _single = true, _foot = page };

	/// <summary>An album for photos: a heavier cover with brass on its corners, and leaves of card.</summary>
	public static Booklet Album(Color cover) => new() { _cover = cover, _album = true };

	public Booklet() => MouseFilter = MouseFilterEnum.Ignore;

	public override void _Ready()
	{
		var under = Lay.Panel(Skin.Box(_cover, 6, null, 0, 0, 16), null).Cover();
		under.MouseFilter = MouseFilterEnum.Stop;
		AddChild(under);
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Ui/booklet.gdshader") };
		material.SetShaderParameter("cover", _cover);
		material.SetShaderParameter("grain", Sheet.Grain);
		material.SetShaderParameter("album", _album);
		material.SetShaderParameter("board", _album ? 15 : 7);
		AddChild(_paper = new ColorRect { Material = material, MouseFilter = MouseFilterEnum.Ignore }.Cover());
		if (!_single)
			AddChild(Left = new Control { Name = "Left", MouseFilter = MouseFilterEnum.Ignore }.Place(0, 0, 0.5f, 1, Round + Margin, Round + 11, -Margin - 4, -Round - 11));
		AddChild(Right = new Control { Name = "Right", MouseFilter = MouseFilterEnum.Ignore }.Place(_single ? 0 : 0.5f, 0, 1, 1, _single ? Margin - 2 : Margin + 6, Round + 11, -Round - Margin, -Round - 11));
		// Most tabs come out from between the leaves. The open one belongs to the leaf on top.
		for (var i = 0; i < _index.Count; i++)
		{
			var (tab, open) = _index[i];
			AddChild(tab.Place(1, 0, 1, 0, open ? -Round - 1 : -14, 40 + i * 44, open ? 34 : 29, 79 + i * 44));
			if (!open)
				MoveChild(tab, 1);
		}
		if (_foot > 0)
		{
			if (!_single)
				AddChild(Number(_foot).Place(0, 1, 0.5f, 1, Round, -34, 0, -14));
			AddChild(Number(_single ? _foot : _foot + 1).Place(_single ? 0 : 0.5f, 1, 1, 1, 0, -34, -Round, -14));
		}
		Resized += Fit;
		Fit();
	}

	private static Label Number(int page)
	{
		var number = Skin.Text($"– {page} –", Skin.TitleItalic, 14, Skin.InkSoft, HorizontalAlignment.Center);
		number.MouseFilter = MouseFilterEnum.Ignore;
		return number;
	}

	private void Fit()
	{
		var material = (ShaderMaterial)_paper.Material;
		material.SetShaderParameter("size", Size);
		material.SetShaderParameter("fold", _single ? 0 : Mathf.Round(Size.X / 2));
	}

	/// <summary>Gives it a thumb index at its right edge.</summary>
	/// <param name="fill">The colour of the tab while another page is open.</param>
	/// <param name="icon">Stands on it in the place of a number.</param>
	public Booklet Tab(string text, Color fill, bool open, string hint, Action pressed, string icon = null)
	{
		_index.Add((ThumbIndex.Tab(text, fill, open, hint, pressed, icon), open));
		return this;
	}

	/// <summary>Lies in the middle of a page of the game, with some of the desk to be seen round it.</summary>
	/// <param name="index">Room at its right side for the tabs of an index.</param>
	public Booklet OnTheDesk(float index = 0)
	{
		void Lie()
		{
			var wide = GetParentControl()?.Size.X ?? 0;
			var side = Math.Max(14, (wide - Widest) / 2);
			this.Place(0, 0, 1, 1, side, 12, -side - index, -12);
		}
		TreeEntered += () =>
		{
			GetParentControl().Resized += Lie;
			Lie();
		};
		TreeExiting += () => GetParentControl().Resized -= Lie;
		return this;
	}

	/// <summary>Whether its pages have less room than usual.</summary>
	public bool Low => GetViewportRect().Size.Y < 800;
}

/// <summary>Letters as an engraver cuts them: solid at the foot, opened toward the top by fine lines, with a shadow. For headings of printed pages.</summary>
public partial class Engraved : Control
{
	private static Shader _shader;
	private string _text;
	private int _size, _least;
	private HorizontalAlignment _align;

	/// <param name="least">When the line is too long for its room, it is set smaller down to this size.</param>
	public static Engraved Of(string text, int size, Color? ink = null, HorizontalAlignment align = HorizontalAlignment.Left, int least = 14)
	{
		_shader ??= GD.Load<Shader>("res://game/Ui/engraved.gdshader");
		var material = new ShaderMaterial { Shader = _shader };
		material.SetShaderParameter("ink", ink ?? Skin.Green);
		return new Engraved { _text = text, _size = size, _least = least, _align = align, Material = material, CustomMinimumSize = new Vector2(60, size * 1.28f), SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
	}

	private float Wide(int size) => Skin.TitleHeavy.GetStringSize(_text, HorizontalAlignment.Left, -1, size).X;

	public override void _Notification(int what)
	{
		if (what == NotificationResized)
			QueueRedraw();
	}

	public override void _Draw()
	{
		var (font, size) = (Skin.TitleHeavy, _size);
		while (size > _least && Wide(size) > Size.X - 4)
			size--;
		var tall = 0.71f * size;
		var foot = Mathf.Round(Size.Y / 2 + tall * 0.5f);
		var material = (ShaderMaterial)Material;
		material.SetShaderParameter("rows", new Vector2(foot - tall, foot));
		material.SetShaderParameter("pitch", Mathf.Clamp(size / 13f, 2, 3.4f));
		var (at, off) = (new Vector2(1, foot), Mathf.Max(1.6f, size * 0.062f));
		DrawString(font, at + new Vector2(off, off), _text, _align, Size.X - 4, size, Colors.Red);
		DrawStringOutline(font, at, _text, _align, Size.X - 4, size, Mathf.RoundToInt(off * 1.6f), Colors.Lime);
		DrawString(font, at, _text, _align, Size.X - 4, size, Colors.Blue);
	}
}

/// <summary>A number set like the first letter of a chapter: light on a block of vines.</summary>
public partial class Initial : Control
{
	private string _text;
	private Color _ink;

	public static Initial Of(string text, float size, Color? ink = null) => new() { _text = text, _ink = ink ?? Skin.Green, CustomMinimumSize = new Vector2(size, size), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, TextureFilter = TextureFilterEnum.LinearWithMipmaps };

	public override void _Draw()
	{
		var rect = new Rect2(Vector2.Zero, Size);
		DrawTextureRect(Ornament.Get("block"), rect, false, _ink);
		var size = (int)(Size.Y * (_text.Length > 1 ? 0.52f : 0.62f));
		var foot = Size.Y / 2 + 0.355f * size;
		DrawStringOutline(Skin.TitleHeavy, new Vector2(0, foot), _text, HorizontalAlignment.Center, Size.X, size, Mathf.CeilToInt(size * 0.16f), _ink);
		DrawString(Skin.TitleHeavy, new Vector2(0, foot), _text, HorizontalAlignment.Center, Size.X, size, Skin.Paper);
	}
}

/// <summary>The ornaments of the printer: `tools/prints/ornaments.py` draws them.</summary>
public partial class Ornament : TextureRect
{
	public static Texture2D Get(string name) => Prints.Of("ornaments/" + name);

	/// <summary>In the middle of the page: "head" over what begins, "tail" under what ends.</summary>
	public static Ornament Of(string name, float high, Color? ink = null)
	{
		var picture = Get(name);
		return new Ornament
		{
			Texture = picture, Modulate = ink ?? new Color(Skin.Ink, 0.85f), ExpandMode = ExpandModeEnum.IgnoreSize, StretchMode = StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(60, high), MouseFilter = MouseFilterEnum.Ignore,
			SizeFlagsHorizontal = SizeFlags.ExpandFill, TextureFilter = TextureFilterEnum.LinearWithMipmaps,
		};
	}
}

/// <summary>A line of a table of contents: a word, dots that lead the eye, and its figure at the end.</summary>
public partial class Leader : Control
{
	private string _what, _text;
	private Font _font, _bold;
	private int _size, _large;
	private Color _ink, _figure;

	/// <summary>"Purse ........ $17,000".</summary>
	public static Leader Of(string what, string text, Color? ink = null) => Line(what, text, Skin.Data, 17, Skin.InkSoft, ink ?? Skin.Ink, 18);

	/// <param name="large">Size of the figure at the end.</param>
	public static Leader Line(string what, string text, Font font, int size, Color ink, Color figure, int large) => new()
	{
		_what = what, _text = text, _font = font, _bold = Skin.DataBold, _size = size, _large = large, _ink = ink, _figure = figure, CustomMinimumSize = new Vector2(80, Mathf.Ceil(Math.Max(size, large) * 1.28f)), SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
	};

	public override void _Notification(int what)
	{
		if (what == NotificationResized)
			QueueRedraw();
	}

	public override void _Draw()
	{
		float Wide(Font font, string text, int size) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;
		var foot = Mathf.Round(Size.Y / 2 + 0.35f * Math.Max(_size, _large));
		// In a narrow column the figure is printed smaller before a word is cut.
		var large = _large;
		while (large > _large * 3 / 4 && Wide(_font, _what, _size) + Wide(_bold, _text, large) + 14 > Size.X)
			large--;
		var (end, what) = (Size.X - Wide(_bold, _text, large), _what);
		while (what.Length > 4 && Wide(_font, what, _size) > end - 8)
			what = what[..^2].TrimEnd() + "…";
		DrawString(_font, new Vector2(0, foot), what, HorizontalAlignment.Left, -1, _size, _ink);
		DrawString(_bold, new Vector2(end, foot), _text, HorizontalAlignment.Left, -1, large, _figure);
		var from = Wide(_font, what, _size) + 7;
		for (var x = end - 8; x > from; x -= 5.5f)
			DrawCircle(new Vector2(x, foot - 1.5f), 0.85f, new Color(Skin.InkSoft, 0.7f), antialiased: true);
	}
}

/// <summary>What the printer sets at the head of a page.</summary>
public static class Printed
{
	/// <summary>The name of the book with its ornament, and what it is about between two lines.</summary>
	/// <param name="low">There is little room: the ornament is left out and the name is smaller.</param>
	public static Control Masthead(string title, string under, bool low = false, int size = 42) => Lay.Column(0,
		low ? null : Ornament.Of("head", 36), Engraved.Of(title, low ? size * 3 / 4 : size, align: HorizontalAlignment.Center), Between.Of(under));

	/// <summary>The ornament that closes a page.</summary>
	public static Control End() => Lay.Pad(Ornament.Of("tail", 48, new Color(Skin.Ink, 0.7f)), 0, 14, 0, 6);

	/// <summary>"M. Etxeberria": people as a program names them where there is little room.</summary>
	public static string Short(string name) => name.IndexOf(' ') is > 1 and var space ? $"{name[0]}.{name[space..]}" : name;

	/// <summary>"Fifth": races are called by their place on the card.</summary>
	public static string Place(int number) => number is > 0 and <= 12 ? new[] { "First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh", "Eighth", "Ninth", "Tenth", "Eleventh", "Twelfth" }[number - 1] : number.ToString();
}

/// <summary>A few words in the middle of a line. When they need more than one, they stand alone.</summary>
public partial class Between : Label
{
	private Font _font;
	private int _size;

	public static Between Of(string text) => Of(text, Skin.TitleItalic, 17, Skin.InkSoft);

	public static Between Of(string text, Font font, int size, Color ink)
	{
		var line = new Between
		{
			Text = text, _font = font, _size = size, AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(60, 0),
			SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
		};
		line.AddThemeFontOverride("font", font);
		line.AddThemeFontSizeOverride("font_size", size);
		line.AddThemeColorOverride("font_color", ink);
		line.AddThemeConstantOverride("line_spacing", -4);
		return line;
	}

	public override void _Draw()
	{
		var free = (Size.X - _font.GetStringSize(Text, fontSize: _size).X) / 2 - 12;
		if (free < 8 || GetLineCount() > 1)
			return;
		var (y, ink) = (Mathf.Round(Size.Y / 2), new Color(Skin.InkSoft, 0.55f));
		DrawRect(new Rect2(0, y, free, this.Thin()), ink);
		DrawRect(new Rect2(Size.X - free, y, free, this.Thin()), ink);
	}
}

/// <summary>The picture of a stakes race: over the whole width of a page, or small beside its name in a list.</summary>
public partial class RacePrint : Control
{
	private static ulong _last;
	private string _race;
	private Texture2D _print;

	/// <summary>
	/// As wide as the page. Its height is settled here and never follows its width: on a page that is almost full a lower
	/// print would take the scroll bar away, the page would be wider, the print higher, the bar back, and so on for ever.
	/// </summary>
	/// <param name="page">How wide the page is.</param>
	public static RacePrint Wide(string race, float page) => new() { _race = race, _print = Prints.Of(Prints.Race(race)), CustomMinimumSize = new Vector2(60, Mathf.Round(page * Shape)), SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps };

	/// <summary>Beside its name. It is fetched when it is first seen, one in each frame: a season has many of them.</summary>
	public static RacePrint Small(string race, float wide) => new() { _race = race, CustomMinimumSize = new Vector2(wide, Mathf.Round(wide * Shape)), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter, TextureFilter = TextureFilterEnum.LinearWithMipmaps };

	/// <summary>Height of a print for its width.</summary>
	public const float Shape = 232 / 812f;

	public override void _Ready() => SetProcess(_print == null);

	public override void _Process(double delta)
	{
		var frame = Engine.GetProcessFrames();
		if (frame == _last || !IsVisibleInTree() || !GetGlobalRect().Intersects(GetViewportRect()))
			return;
		(_last, _print) = (frame, Prints.Of(Prints.Race(_race)));
		SetProcess(false);
		QueueRedraw();
	}

	public override void _Draw()
	{
		if (_print == null)
			return;
		// In a page that has grown since, a little is cut off above and below.
		var (full, all) = (Size.X * Shape, _print.GetSize());
		var high = Math.Min(Size.Y, full);
		var cut = all.Y * (1 - high / full);
		DrawTextureRectRegion(_print, new Rect2(0, 0, Size.X, high), new Rect2(0, cut / 2, all.X, all.Y - cut));
	}
}

/// <summary>The index along the edge of a booklet: tabs that stick out from between its leaves.</summary>
public static class ThumbIndex
{
	/// <summary>How far the tabs reach out of the booklet.</summary>
	public const float Wide = 34;

	/// <summary>One tab. The open one is of the paper of the page itself.</summary>
	public static Button Tab(string text, Color fill, bool open, string hint, Action pressed, string icon = null)
	{
		var tab = Buttons.Make(text, open ? null : pressed, icon: icon, hint: hint, sound: open ? "click" : "page");
		tab.AddThemeConstantOverride("icon_max_width", 17);
		var paper = open ? Skin.Paper : fill;
		foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed" })
		{
			var box = Skin.Box(state == "normal" || open ? paper : paper.Lightened(0.12f), 6, open ? Skin.PaperEdge : paper.Darkened(0.3f), 1, 0, 3);
			(box.CornerRadiusTopLeft, box.CornerRadiusBottomLeft, box.BorderWidthLeft) = (0, 0, 0);
			// The number stands in the middle of what is seen of it.
			box.ContentMarginLeft = open ? 8 : 15;
			tab.AddThemeStyleboxOverride(state, box);
		}
		tab.AddThemeFontOverride("font", Skin.TitleHeavy);
		tab.AddThemeFontSizeOverride("font_size", open ? 23 : 19);
		foreach (var state in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color", "font_hover_pressed_color" })
			tab.AddThemeColorOverride(state, open ? Skin.Burgundy : fill.Luminance > 0.4f ? Skin.InkSoft : Skin.Paper);
		foreach (var state in new[] { "icon_normal_color", "icon_hover_color", "icon_focus_color", "icon_pressed_color", "icon_hover_pressed_color" })
			tab.AddThemeColorOverride(state, open ? Skin.Burgundy : Skin.Paper);
		return tab;
	}
}
