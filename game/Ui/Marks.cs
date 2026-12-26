using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;

namespace HorseGame.Ui;

/// <summary>A saddlecloth number in its standard colour.</summary>
public partial class Cloth : Control
{
	private int _number;

	public static Cloth Of(int number, float size = 26) => new() { _number = number, CustomMinimumSize = new Vector2(size * 1.12f, size), SizeFlagsVertical = SizeFlags.ShrinkCenter, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };

	public override void _Draw()
	{
		var (cloth, ink) = Skin.Cloth(_number);
		DrawStyleBox(Skin.Box(cloth, 3, new Color(0, 0, 0, 0.35f)), new Rect2(Vector2.Zero, Size));
		var size = (int)(Size.Y * 0.74f);
		var baseline = Size.Y / 2 + (Skin.DataBold.GetAscent(size) - Skin.DataBold.GetDescent(size)) / 2;
		DrawString(Skin.DataBold, new Vector2(0, baseline), _number.ToString(), HorizontalAlignment.Center, Size.X, size, ink);
	}
}

/// <summary>One of the three condition bars: where it stands now, and where the week will leave it.</summary>
public partial class Meter : Control
{
	private string _label = "";
	private Color _color;
	private double _now, _after, _ready;
	private bool _slim;

	/// <summary>With its name and number, for a page. <paramref name="ready"/> marks what a horse fit to race should show.</summary>
	public static Meter Full(string label, Color color, double now, double after, double ready) => new()
	{
		_label = label, _color = color, _now = now, _after = after, _ready = ready, CustomMinimumSize = new Vector2(190, 24), SizeFlagsHorizontal = SizeFlags.ExpandFill,
	};

	/// <summary>Only the bar, for lists.</summary>
	public static Meter Slim(Color color, double now, double after, double ready) => new() { _color = color, _now = now, _after = after, _ready = ready, _slim = true, CustomMinimumSize = new Vector2(60, 8), SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass };

	public void Set(double now, double after)
	{
		(_now, _after) = (now, after);
		QueueRedraw();
	}

	/// <summary>Goes to its value from another one while you look at it. Without one it stands still.</summary>
	public Meter From(double? before)
	{
		var (start, goal) = (before ?? _after, _after);
		if (Settings.CalmMotion || Math.Abs(start - goal) < 0.05)
			return this;
		_after = start;
		TreeEntered += () =>
		{
			var tween = CreateTween();
			tween.TweenInterval(0.45);
			tween.TweenMethod(Callable.From<double>(value => Set(_now, value)), start, goal, 1.1).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.InOut);
		};
		return this;
	}

	public override void _Draw()
	{
		var left = _slim ? 0f : 78f;
		var bar = new Rect2(left, _slim ? 0 : Size.Y / 2 - 5, Size.X - left - (_slim ? 0 : 38), _slim ? Size.Y : 10);
		float At(double value) => bar.Position.X + bar.Size.X * (float)(Math.Clamp(value, 0, 100) / 100);
		DrawStyleBox(Skin.Box(Skin.PaperShade.Darkened(0.10f), 3), bar);
		var (kept, more) = (Math.Min(_now, _after), Math.Max(_now, _after));
		if (kept > 0.5)
			DrawStyleBox(Skin.Box(_color, 3), new Rect2(bar.Position, new Vector2(At(kept) - bar.Position.X, bar.Size.Y)));
		if (more - kept > 0.5)
		{
			var part = new Rect2(At(kept), bar.Position.Y, At(more) - At(kept), bar.Size.Y);
			if (_after > _now)
				DrawRect(part, new Color(_color, 0.50f));
			else
				DrawRect(part.Grow(-0.5f), new Color(_color, 0.55f), false, 1);
		}
		var mark = At(_ready);
		DrawLine(new Vector2(mark, bar.Position.Y - (_slim ? 0 : 3)), new Vector2(mark, bar.End.Y + (_slim ? 0 : 3)), new Color(Skin.Ink, 0.65f), 1.5f);
		if (_slim)
			return;
		var baseline = Size.Y / 2 + 5.5f;
		DrawString(Skin.DataBold, new Vector2(0, baseline), _label, HorizontalAlignment.Left, left, 16, Skin.InkSoft);
		DrawString(Skin.DataBold, new Vector2(Size.X - 34, baseline), $"{_after:0}", HorizontalAlignment.Right, 34, 17, Skin.Ink);
	}
}

/// <summary>What the barn believes about an ability: a band for today and a paler one for how far it may still go.</summary>
public partial class Band : Control
{
	private Estimate _now, _ceiling;
	private const double Low = 30, High = 100;

	public static Band Of(Estimate now, Estimate ceiling, float height = 16) => new() { _now = now, _ceiling = ceiling, CustomMinimumSize = new Vector2(120, height), SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Pass };

	public override void _Draw()
	{
		float At(double value) => Size.X * (float)Num01((value - Low) / (High - Low));
		var middle = Size.Y / 2;
		DrawStyleBox(Skin.Box(Skin.PaperShade.Darkened(0.08f), 3), new Rect2(0, middle - 4, Size.X, 8));
		for (var tick = 40; tick < 100; tick += 10)
			DrawLine(new Vector2(At(tick), middle - 4), new Vector2(At(tick), middle + 4), new Color(Skin.Paper, 0.75f), 1);
		if (_ceiling != null)
			Smear(At(_ceiling.Band.Low), At(_ceiling.Band.High), middle, 4, new Color(Skin.Brass, 0.62f));
		Smear(At(_now.Band.Low), At(_now.Band.High), middle, Size.Y / 2, Skin.GreenMid);
		DrawLine(new Vector2(At(_now.Mean), middle - Size.Y / 2), new Vector2(At(_now.Mean), middle + Size.Y / 2), Skin.GreenDeep, 2);
	}

	/// <summary>Solid in the middle and fading at both ends: nobody knows where it stops.</summary>
	private void Smear(float from, float to, float middle, float half, Color color)
	{
		var fade = Math.Min(10, (to - from) * 0.35f);
		var clear = new Color(color, 0);
		Vector2 P(float x, float y) => new(x, middle + y * half);
		DrawPolygon([P(from - fade * 0.4f, -1), P(from + fade, -1), P(from + fade, 1), P(from - fade * 0.4f, 1)], [clear, color, color, clear]);
		DrawRect(new Rect2(from + fade, middle - half, Math.Max(0, to - from - 2 * fade), 2 * half), color);
		DrawPolygon([P(to - fade, -1), P(to + fade * 0.4f, -1), P(to + fade * 0.4f, 1), P(to - fade, 1)], [color, clear, clear, color]);
	}

	private static double Num01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
}

/// <summary>How a horse should do from five furlongs to a mile and a half, as far as the barn can tell.</summary>
public partial class TripCurve : Control
{
	private List<(double Furlongs, double Points)> _curve;
	private double _mark;

	public static TripCurve Of(Horse horse, double mark = 0) => new() { _curve = Advice.TripCurve(horse), _mark = mark, CustomMinimumSize = new Vector2(220, 84), SizeFlagsHorizontal = SizeFlags.ExpandFill };

	public override void _Draw()
	{
		var floor = Size.Y - 18;
		float X(double f) => 8 + (Size.X - 16) * (float)((f - 5) / 7);
		float Y(double points) => floor - (floor - 6) * (float)Math.Exp(points / 5.5);
		var line = new List<Vector2>();
		for (var i = 0; i <= 56; i++)
		{
			var f = 5 + i / 8.0;
			var after = Math.Max(1, _curve.FindIndex(c => c.Furlongs >= f - 1e-6));
			var (a, b) = (_curve[after - 1], _curve[after]);
			line.Add(new Vector2(X(f), Y(a.Points + (b.Points - a.Points) * (f - a.Furlongs) / (b.Furlongs - a.Furlongs))));
		}
		DrawColoredPolygon([new Vector2(X(5), floor), .. line, new Vector2(X(12), floor)], new Color(Skin.GreenMid, 0.28f));
		DrawPolyline([.. line], Skin.Green, 2.2f, true);
		DrawLine(new Vector2(X(5), floor), new Vector2(X(12), floor), new Color(Skin.Ink, 0.5f), 1);
		foreach (var f in new[] { 5, 6, 7, 8, 9, 10, 12 })
		{
			DrawLine(new Vector2(X(f), floor), new Vector2(X(f), floor + 3), new Color(Skin.Ink, 0.5f), 1);
			DrawString(Skin.Data, new Vector2(X(f) - 20, Size.Y - 2), Units.ShortDistance(f), HorizontalAlignment.Center, 40, 14, Skin.InkSoft);
		}
		if (_mark > 0)
			DrawDashedLine(new Vector2(X(_mark), 2), new Vector2(X(_mark), floor), Skin.Burgundy, 2, 4);
	}
}

/// <summary>The course from above, grandstand at the bottom, with the way the race runs.</summary>
public partial class TrackMap : Control
{
	private Course _course;
	private double _furlongs;

	public static TrackMap Of(Course course, double furlongs, float width = 260) => new() { _course = course, _furlongs = furlongs, CustomMinimumSize = new Vector2(width, width * 0.50f) };

	public override void _Draw()
	{
		var path = new RacePath(_course, _furlongs);
		var (r, half) = (_course.TurnRadius, _course.Straight / 2);
		var wide = _course.Width;
		// A chute may stick out past the oval on either side.
		var gate = path.Place(-RacePath.RunUp, wide / 2);
		var (minX, maxX) = (Math.Min(-half - r - wide, gate.X), Math.Max(half + r + wide, gate.X));
		var scale = (float)Math.Min((Size.X - 12) / (maxX - minX), (Size.Y - 26) / (2 * (r + wide)));
		var centre = new Vector2(Size.X / 2 - (float)(minX + maxX) / 2 * scale, (Size.Y - 12) / 2);
		Vector2 At(double x, double z) => centre + new Vector2((float)x, (float)z) * scale;

		Vector2[] Oval(double off)
		{
			var points = new List<Vector2>();
			for (var i = 0; i <= 20; i++)
			{
				var a = Math.PI / 2 - Math.PI * i / 20;
				points.Add(At(half + (r + off) * Math.Cos(a), (r + off) * Math.Sin(a)));
			}
			for (var i = 0; i <= 20; i++)
			{
				var a = -Math.PI / 2 - Math.PI * i / 20;
				points.Add(At(-half + (r + off) * Math.Cos(a), (r + off) * Math.Sin(a)));
			}
			return [.. points];
		}
		var ground = Ground(_course.Surface);
		DrawColoredPolygon(Oval(wide), new Color(ground, 0.55f));
		if (path.Chute > 0)
		{
			var a = path.Place(-RacePath.RunUp - 8, 0);
			var b = path.Place(path.Chute, 0);
			var c = path.Place(path.Chute, wide);
			var d = path.Place(-RacePath.RunUp - 8, wide);
			DrawColoredPolygon([At(a.X, a.Z), At(b.X, b.Z), At(c.X, c.Z), At(d.X, d.Z)], new Color(ground, 0.55f));
		}
		DrawColoredPolygon(Oval(0), new Color(Skin.GreenMid, 0.28f));

		var way = new List<Vector2>();
		for (double s = 0; s < path.Distance; s += 12)
			Step(s);
		Step(path.Distance);
		void Step(double s)
		{
			var p = path.Place(s, wide * 0.5);
			way.Add(At(p.X, p.Z));
		}
		DrawPolyline([.. way], Skin.Burgundy, 3, true);
		// The gate, the way it points, and the wire.
		var start = way[0];
		DrawCircle(start, 5, Skin.Burgundy);
		DrawCircle(start, 2.2f, Skin.Paper);
		var on = way[Math.Min(way.Count - 1, 9)];
		var dir = (on - way[Math.Max(0, Math.Min(way.Count - 2, 8))]).Normalized();
		var side = new Vector2(-dir.Y, dir.X);
		DrawColoredPolygon([on + dir * 9, on - dir * 3 + side * 6, on - dir * 3 - side * 6], Skin.Burgundy);
		var inner = path.Place(path.Distance, -wide * 0.35);
		var outer = path.Place(path.Distance, wide * 1.35);
		DrawLine(At(inner.X, inner.Z), At(outer.X, outer.Z), Skin.Ink, 2.5f);
		DrawString(Skin.DataBold, At(outer.X, outer.Z) + new Vector2(-30, 12), "FINISH", HorizontalAlignment.Center, 60, 13, Skin.Ink);
	}

	public static Color Ground(Surface surface) => surface switch
	{
		Surface.Turf => Color.FromHtml("#6E9A4E"),
		Surface.Synthetic => Color.FromHtml("#8C8577"),
		_ => Color.FromHtml("#A87B52"),
	};
}

/// <summary>A brass plate with a name cut into it.</summary>
public partial class Plate : Control
{
	private string _text = "";
	private int _size;

	public static Plate Of(string text, int size = 18, float width = 0)
	{
		var wide = Skin.Title.GetStringSize(text, HorizontalAlignment.Left, -1, size).X + 44;
		return new Plate { _text = text, _size = size, CustomMinimumSize = new Vector2(Math.Max(width, wide), size * 1.75f), SizeFlagsHorizontal = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
	}

	public override void _Draw()
	{
		var rect = new Rect2(Vector2.Zero, Size);
		DrawStyleBox(Skin.Box(Skin.Walnut.Darkened(0.35f), 5, null, 0, 0, 5), rect);
		var brass = rect.Grow(-2);
		var (top, low) = (Color.FromHtml("#EFD596"), Color.FromHtml("#B98B3E"));
		DrawPolygon([brass.Position, new Vector2(brass.End.X, brass.Position.Y), brass.End, new Vector2(brass.Position.X, brass.End.Y)], [top, top.Lerp(low, 0.25f), low, low.Lerp(top, 0.2f)]);
		DrawRect(brass.Grow(-3), new Color(Skin.Walnut, 0.45f), false, 1);
		foreach (var x in new[] { brass.Position.X + 9, brass.End.X - 9 })
		{
			DrawCircle(new Vector2(x, Size.Y / 2), 2.6f, Skin.Oak);
			DrawLine(new Vector2(x - 1.6f, Size.Y / 2 - 1), new Vector2(x + 1.6f, Size.Y / 2 + 1), Skin.BrassLight, 1);
		}
		var baseline = Size.Y / 2 + (Skin.Title.GetAscent(_size) - Skin.Title.GetDescent(_size)) / 2;
		DrawString(Skin.Title, new Vector2(16, baseline + 1), _text, HorizontalAlignment.Center, Size.X - 32, _size, new Color(1, 1, 1, 0.45f));
		DrawString(Skin.Title, new Vector2(16, baseline), _text, HorizontalAlignment.Center, Size.X - 32, _size, Skin.Walnut.Darkened(0.25f));
	}
}

/// <summary>An ink stamp, a little crooked.</summary>
public partial class Stamp : Control
{
	private string _text = "";
	private Color _ink;
	private int _size;

	public static Stamp Of(string text, Color? ink = null, int size = 20)
	{
		var wide = Skin.Heading.GetStringSize(text, HorizontalAlignment.Left, -1, size).X + 22;
		return new Stamp { _text = text, _ink = new Color(ink ?? Skin.Burgundy, 0.86f), _size = size, CustomMinimumSize = new Vector2(wide, size * 1.7f), RotationDegrees = -4, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
	}

	public override void _Ready() => PivotOffset = CustomMinimumSize / 2;

	public override void _Draw()
	{
		var rect = new Rect2(Vector2.Zero, CustomMinimumSize);
		DrawStyleBox(Skin.Box(new Color(0, 0, 0, 0), 4, _ink, 2), rect);
		var baseline = rect.Size.Y / 2 + (Skin.Heading.GetAscent(_size) - Skin.Heading.GetDescent(_size)) / 2;
		DrawString(Skin.Heading, new Vector2(0, baseline), _text, HorizontalAlignment.Center, rect.Size.X, _size, _ink);
	}
}
