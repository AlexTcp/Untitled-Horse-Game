using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Race;

/// <summary>
/// Letters the names board: flat pictures of its paint, of what is chalked on it, and of the names and numbers that hang on it.
/// They are drawn once, when the board is set up; the shaders of the board lay them on wood, slate and enamel.
/// </summary>
internal sealed partial class BoardPaint : Node
{
	/// <summary>The parts of <see cref="Signs"/> that belong to one name: left, top, width and height in shares of the picture.</summary>
	public readonly record struct Parts(Vector4 Name, Vector4 Place, Vector4 PlaceThen, Vector4 Wins, Vector4 WinsThen);

	/// <summary>The colours of one track's board.</summary>
	private readonly record struct Colours(Color Ground, Color Letters, Color Shade, Color Small);

	/// <summary>Metres between the parts of the picture with the signs.</summary>
	private const float Gap = 0.012f;

	private static readonly Color White = new("f4f1e6"), Yellow = new("ffdf86"), Up = new("c8e6a6"), Down = new("f2b8a2");

	private List<BoardName> _regulars, _visitors;
	private Colours _colours;
	private string _meet, _week, _left;
	private float _fine;

	/// <summary>The painted face, the chalk on it, and everything that hangs on hooks.</summary>
	public Texture2D Lettering { get; private set; }
	public Texture2D Chalk { get; private set; }
	public Texture2D Signs { get; private set; }

	public static BoardPaint Create(List<BoardName> names, string meet, string week, string left, Setting setting, float fine)
	{
		var paint = new BoardPaint { Name = "Paint", _regulars = [.. names.Where(n => !n.Stable.Small)], _visitors = [.. names.Where(n => n.Stable.Small)], _meet = meet, _week = week, _left = left, _fine = fine };
		paint._colours = setting switch
		{
			Setting.Town => new Colours(new Color("1a3324"), new Color("ecc878"), new Color("0a140e"), new Color("e9dcb8")),
			Setting.Lake => new Colours(new Color("24406f"), new Color("f6ecd2"), new Color("a5323c"), new Color("dfe6ea")),
			_ => new Colours(new Color("571a27"), new Color("ecc878"), new Color("21070c"), new Color("ecdcc0")),
		};
		paint.Lettering = paint.Picture(NamesBoard.Face.Size, paint._colours.Ground, paint.Letter);
		paint.Chalk = paint.Picture(NamesBoard.Face.Size, Colors.Black, d => paint.Write(d, then: false));
		paint.Signs = paint.Picture(paint.Sheet, new Color("6b4c33"), paint.Hang);
		return paint;
	}

	/// <summary>The chalk as it was before the last day of racing.</summary>
	public Texture2D Before() => Picture(NamesBoard.Face.Size, Colors.Black, d => Write(d, then: true));

	private Texture2D Picture(Vector2 metres, Color ground, Action<Drawing> draws)
	{
		var size = (Vector2I)(metres * _fine).Ceil();
		var port = new SubViewport { Size = size, Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
		port.AddChild(new ColorRect { Color = ground, Size = size });
		port.AddChild(new Drawing { Draws = draws, Size = size });
		AddChild(port);
		return port.GetTexture();
	}

	// ---- The face ----

	/// <summary>A place on the face, in points of its picture. Heights count upward.</summary>
	private Vector2 On(float x, float y) => new((x - NamesBoard.Face.Position.X) * _fine, (NamesBoard.Face.End.Y - y) * _fine);

	private void Letter(Drawing d)
	{
		var c = _colours;
		var horseshoe = Ornament.Get("tail");
		var wide = 0.56f * _fine;
		d.DrawTextureRect(horseshoe, new Rect2(On(0, 2.757f) - new Vector2(wide, wide * horseshoe.GetHeight() / horseshoe.GetWidth()) / 2, new Vector2(wide, wide * horseshoe.GetHeight() / horseshoe.GetWidth())), false, c.Letters);
		d.Arch("LEADING TRAINERS", Skin.TitleHeavy, 0.158f * _fine, On(0, 2.628f), 2.9f * _fine, 0.010f * _fine, c.Letters, c.Shade, c.Ground);
		d.Word(_meet, Skin.TitleItalic, 0.084f * _fine, On(0, 2.480f), c.Small, 0.5f, 1.1f * _fine);
		foreach (var (text, x, anchor) in new[] { ("TRAINER", NamesBoard.Names - NamesBoard.Plank.X / 2 + 0.012f, 0f), ("WINS", NamesBoard.Wins, 0.5f), ("2ND", NamesBoard.Seconds, 0.5f), ("3RD", NamesBoard.Thirds, 0.5f), ("POINTS", NamesBoard.Points, 0.5f), ("PURSES", NamesBoard.Purses, 1f) })
			d.Word(text, Skin.DataBold, 0.050f * _fine, On(x, 2.318f), c.Letters, anchor);
		d.DrawRect(new Rect2(On(-1.095f, 2.289f), new Vector2(2.19f * _fine, 0.0045f * _fine)), c.Letters with { A = 0.7f });
	}

	/// <summary>What changes from week to week is chalked.</summary>
	/// <param name="then">As it was before the last day of racing.</param>
	private void Write(Drawing d, bool then)
	{
		d.Word(_week, Skin.Hand, 0.100f * _fine, On(-1.095f, 2.400f), White);
		d.Word(_left, Skin.Hand, 0.100f * _fine, On(NamesBoard.Purses, 2.400f), White, 1);
		var hang = then ? _regulars.OrderBy(n => n.Before).ToList() : _regulars;
		for (var row = 0; row < hang.Count; row++)
		{
			var (name, y) = (hang[row], NamesBoard.Middle(row, hang.Count));
			var tally = then ? name.Then : name.Now;
			var ink = name.Stable.Id == SeasonState.Mine ? Yellow : White;
			d.Word(tally.Seconds.ToString(), Skin.Hand, 0.104f * _fine, On(NamesBoard.Seconds, y), ink, 0.5f);
			d.Word(tally.Thirds.ToString(), Skin.Hand, 0.104f * _fine, On(NamesBoard.Thirds, y), ink, 0.5f);
			d.Word(name.Stable.Points.ToString(), Skin.Hand, 0.104f * _fine, On(NamesBoard.Points, y), ink, 0.5f);
			d.Word(Words.Money(name.Stable.Earnings), Skin.Hand, 0.082f * _fine, On(NamesBoard.Purses, y), ink with { A = 0.88f }, 1, 0.27f * _fine);
			if (!then && name.Moved != 0)
				Mark(d, name.Moved, On(NamesBoard.Marks, y));
		}
		Visitors(d, then);
	}

	/// <summary>An arrow for the places won or lost.</summary>
	private void Mark(Drawing d, int moved, Vector2 at)
	{
		var (ink, way, u) = (moved > 0 ? Up : Down, moved > 0 ? -1 : 1, _fine);
		var stem = at + new Vector2(-0.022f, 0) * u;
		Vector2 P(float x, float y) => stem + new Vector2(x, y * way) * u;
		d.DrawPolyline([P(0.001f, -0.028f), P(0, 0.030f)], ink, 0.0085f * u, true);
		d.DrawPolyline([P(-0.019f, 0.010f), P(0, 0.034f), P(0.018f, 0.008f)], ink, 0.0085f * u, true);
		d.Word(Math.Abs(moved).ToString(), Skin.Hand, 0.080f * u, at + new Vector2(0.020f, 0) * u, ink, 0.5f);
	}

	/// <summary>Columns and rows of the slate for so many names.</summary>
	private static (int Columns, int Rows) Table(int count) => count switch { <= 3 => (3, 1), <= 6 => (3, 2), <= 9 => (3, 3), <= 12 => (4, 3), _ => (4, (count + 3) / 4) };

	/// <summary>Where on the board the name of a visitor is written: down one column, then down the next.</summary>
	public static Rect2 Slot(int number, int count)
	{
		var (columns, rows) = Table(count);
		var all = new Rect2(-0.655f, NamesBoard.Slate.Position.Y + 0.018f, 1.725f, NamesBoard.Slate.Size.Y - 0.036f);
		var each = new Vector2(all.Size.X / columns, all.Size.Y / rows);
		return new Rect2(all.Position.X + number / rows * each.X, all.End.Y - (number % rows + 1) * each.Y, each);
	}

	private void Visitors(Drawing d, bool then)
	{
		var here = then ? _visitors.Where(v => v.Then.Wins > 0).OrderByDescending(v => v.Then.Wins).ThenBy(v => v.Before).ToList() : _visitors;
		var middle = NamesBoard.Slate.GetCenter().Y;
		if (here.Count == 0)
		{
			d.Word("No visitor has won here yet.", Skin.Hand, 0.125f * _fine, On(0.12f, middle), White with { A = 0.85f }, 0.5f);
			Pony(d, On(-0.86f, middle), 0.27f * _fine);
			return;
		}
		d.Word("Visitors", Skin.Hand, 0.118f * _fine, On(-1.045f, middle + 0.048f), White);
		d.Word("who have won", Skin.Hand, 0.076f * _fine, On(-1.045f, middle - 0.052f), White with { A = 0.8f }, 0, 0.32f * _fine);
		d.DrawPolyline([On(-0.692f, middle + 0.13f), On(-0.688f, middle + 0.02f), On(-0.694f, middle - 0.13f)], White with { A = 0.7f }, 0.006f * _fine, true);
		for (var i = 0; i < here.Count; i++)
		{
			var slot = Slot(i, here.Count);
			var size = Math.Min(0.108f, slot.Size.Y * 0.98f) * _fine;
			var at = On(slot.Position.X + 0.012f, slot.GetCenter().Y);
			var wins = (then ? here[i].Then : here[i].Now).Wins.ToString();
			var name = here[i].Stable.Trainer;
			var wide = d.Word(name[(name.LastIndexOf(' ') + 1)..], Skin.Hand, size, at, White, 0, slot.Size.X * _fine - size * 1.25f);
			d.Word(wins, Skin.Hand, size * 1.05f, at + new Vector2(wide + size * 0.30f, 0), Yellow);
		}
	}

	/// <summary>Somebody had time and a piece of chalk: a horse in one line.</summary>
	private static void Pony(Drawing d, Vector2 middle, float high)
	{
		(float X, float Y)[] line =
		[
			(-0.62f, 0.10f), (-0.70f, -0.06f), (-0.62f, -0.22f), (-0.44f, -0.26f), (-0.16f, -0.20f), (0.14f, -0.24f), (0.30f, -0.40f), (0.42f, -0.66f), (0.50f, -0.80f), (0.55f, -0.70f), (0.72f, -0.52f), (0.88f, -0.40f), (0.84f, -0.30f), (0.70f, -0.33f),
			(0.58f, -0.40f), (0.52f, -0.20f), (0.50f, 0.00f), (0.46f, 0.12f), (0.50f, 0.36f), (0.46f, 0.70f), (0.40f, 0.70f), (0.38f, 0.38f), (0.30f, 0.16f), (0.00f, 0.18f), (-0.24f, 0.14f), (-0.34f, 0.36f), (-0.44f, 0.52f), (-0.42f, 0.72f), (-0.50f, 0.72f), (-0.54f, 0.48f), (-0.52f, 0.22f), (-0.56f, 0.04f),
		];
		var smooth = new Curve2D();
		foreach (var (i, (x, y)) in line.Index())
		{
			var (before, after) = (line[Math.Max(0, i - 1)], line[Math.Min(line.Length - 1, i + 1)]);
			var along = new Vector2(after.X - before.X, after.Y - before.Y) * high * 0.10f;
			smooth.AddPoint(middle + new Vector2(x, y) * high * 0.62f, -along, along);
		}
		d.DrawPolyline(smooth.Tessellate(4), White with { A = 0.85f }, high * 0.032f, true);
	}

	// ---- What hangs on hooks ----

	private Vector2 Sheet => new(NamesBoard.Plank.X + 4 * NamesBoard.Tile.X + 6 * Gap, _regulars.Count * (NamesBoard.Plank.Y + Gap) + Gap);

	/// <summary>Left and top of a part of one name: 0 its plank, 1 to 4 its numbers.</summary>
	private static Vector2 Lies(int row, int part) => new(part == 0 ? Gap : NamesBoard.Plank.X + 2 * Gap + (part - 1) * (NamesBoard.Tile.X + Gap), Gap + row * (NamesBoard.Plank.Y + Gap));

	public Parts Of(BoardName name)
	{
		var row = _regulars.IndexOf(name);
		Vector4 Part(int part, Vector2 size)
		{
			var (at, all) = (Lies(row, part), Sheet);
			return new Vector4(at.X / all.X, at.Y / all.Y, size.X / all.X, size.Y / all.Y);
		}
		return new Parts(Part(0, NamesBoard.Plank), Part(1, NamesBoard.Tile), Part(2, NamesBoard.Tile), Part(3, NamesBoard.Tile), Part(4, NamesBoard.Tile));
	}

	private void Hang(Drawing d)
	{
		for (var row = 0; row < _regulars.Count; row++)
		{
			var name = _regulars[row];
			var mine = name.Stable.Id == SeasonState.Mine;
			Plank(d, name.Stable, mine, new Rect2(Lies(row, 0) * _fine, NamesBoard.Plank * _fine));
			var (ground, ink) = mine ? (new Color("d9ab52"), new Color("2a1a10")) : (_colours.Ground.Darkened(0.35f), new Color("f3e9d2"));
			Figure(d, name.Place, row, 1, ground, ink, 0.62f);
			Figure(d, Math.Max(1, name.Before), row, 2, ground, ink, 0.62f);
			Figure(d, name.Now.Wins, row, 3, new Color("f5eedb"), new Color("231a14"), 0.86f);
			Figure(d, name.Then.Wins, row, 4, new Color("f5eedb"), new Color("231a14"), 0.86f);
		}
	}

	private void Figure(Drawing d, int number, int row, int part, Color ground, Color ink, float high)
	{
		var plate = new Rect2(Lies(row, part) * _fine, NamesBoard.Tile * _fine);
		d.DrawRect(plate.Grow(0.004f * _fine), ground);
		d.DrawRect(plate.Grow(-0.0085f * _fine), ink with { A = 0.55f }, false, 0.0028f * _fine);
		d.Word(number.ToString(), Skin.TitleHeavy, plate.Size.Y * high, plate.GetCenter() + new Vector2(0, plate.Size.Y * 0.015f), ink, 0.5f, plate.Size.X * 0.82f);
	}

	/// <summary>A name in the colours of its stable, with the face of who trains it and the silks.</summary>
	private void Plank(Drawing d, Stable stable, bool mine, Rect2 all)
	{
		var (main, second) = (Color.FromHtml(stable.Silks.Main), Color.FromHtml(stable.Silks.Second));
		// House paint is a little duller than silk.
		var ground = main.Lerp(new Color("6d5a45"), 0.10f);
		var light = ground.Luminance > 0.40f;
		// The letters are in the second colour, made darker or lighter until they can be read from the rail.
		var ink = second;
		for (var i = 0; i < 12 && Apart(ink, ground) < (light ? 7 : 4.6f); i++)
			ink = ink.Lerp(light ? new Color("17100c") : new Color("fff8e6"), 0.16f);
		var shade = ground.Darkened(light ? 0.24f : 0.60f);
		var u = _fine;
		d.DrawRect(all.Grow(0.005f * u), ground);
		// A line with hollow corners, like the sign itself.
		var (box, r) = (all.Grow(-0.0125f * u), 0.017f * u);
		var line = new List<Vector2>();
		foreach (var (corner, from) in new[] { (box.Position, 90f), (new Vector2(box.End.X, box.Position.Y), 180f), (box.End, 270f), (new Vector2(box.Position.X, box.End.Y), 360f) })
			for (var i = 0; i <= 6; i++)
				line.Add(corner + Vector2.FromAngle(Mathf.DegToRad(from - 15 * i)) * r);
		line.Add(line[0]);
		d.DrawPolyline([.. line], ink with { A = 0.8f }, 0.0032f * u, true);

		var middle = all.GetCenter().Y;
		var medal = 0.124f * u;
		var face = Portrait.Cameo(mine ? Portrait.You : stable.Trainer, medal, Skin.Brass);
		(face.Position, face.Size) = (new Vector2(all.Position.X + 0.022f * u, middle - medal / 2), new Vector2(medal, medal));
		d.AddChild(face);
		// The silks, on a light round of their own: their colours are those of the sign.
		var round = new Vector2(all.Position.X + 0.206f * u, middle);
		d.DrawCircle(round, 0.056f * u, new Color("efe4ca"), true, -1, true);
		d.DrawArc(round, 0.056f * u, 0, Mathf.Tau, 48, Skin.Brass, 0.004f * u, true);
		var jacket = Badge.Of(stable.Silks, 0.092f * u);
		(jacket.Position, jacket.Size) = (round - jacket.CustomMinimumSize / 2, jacket.CustomMinimumSize);
		d.AddChild(jacket);

		var (x, room) = (all.Position.X + 0.286f * u, all.Size.X - 0.316f * u);
		d.Sign(stable.Trainer, Skin.TitleHeavy, 0.090f * u, new Vector2(x, middle - 0.020f * u), ink, shade, ground, 0, room);
		d.Word(stable.Name.ToUpperInvariant(), Skin.DataBold, 0.047f * u, new Vector2(x + 0.002f * u, middle + 0.046f * u), ink with { A = 0.90f }, 0, room);
	}

	/// <summary>How well one colour can be told from the other: 1 not at all, 21 like black from white.</summary>
	private static float Apart(Color a, Color b)
	{
		var (x, y) = (a.SrgbToLinear().Luminance + 0.05f, b.SrgbToLinear().Luminance + 0.05f);
		return x > y ? x / y : y / x;
	}

	/// <summary>What the letterer draws on.</summary>
	private sealed partial class Drawing : Control
	{
		public Action<Drawing> Draws;

		public override void _Draw() => Draws(this);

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
}
