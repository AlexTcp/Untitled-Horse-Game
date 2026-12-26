using Godot;
using HorseGame.Barn;
using HorseGame.Core.Horses;

namespace HorseGame.Ui;

/// <summary>
/// A picture of a horse: a portrait in a gilt frame, or the photo of a win on its mount. It fills whatever room it is given.
/// Until the studio has it, there is a silhouette in the colour of its coat.
/// </summary>
public partial class HorsePicture : Control
{
	/// <summary>Seconds in which a new picture comes up out of the dark.</summary>
	private const float Drying = 0.35f;

	private Horse _horse;
	private Shot _shot;
	private int _week;
	private Texture2D _picture;
	private float _shown;

	/// <param name="week">For a win picture: the week of that win, or 0 for the latest.</param>
	public static HorsePicture Of(Horse horse, float width = 0, float height = 0, Shot shot = Shot.Head, int week = 0) =>
		new() { _horse = horse, _shot = shot, _week = week, CustomMinimumSize = new Vector2(width, height), MouseFilter = MouseFilterEnum.Ignore, ClipContents = true, TextureFilter = TextureFilterEnum.LinearWithMipmaps };

	public static Color CoatColor(HorseLook look) => (look.Coat switch
	{
		Coat.Bay => Color.FromHtml("#7A4A2B"),
		Coat.DarkBay => Color.FromHtml("#46301F"),
		Coat.Chestnut => Color.FromHtml("#9C5A2E"),
		Coat.Grey => Color.FromHtml("#A9A8A4"),
		Coat.Black => Color.FromHtml("#26221F"),
		_ => Color.FromHtml("#8D7468"),
	}).Darkened((float)look.Shade * 0.25f);

	public override void _Ready()
	{
		_picture = Studio.Of(_horse, _shot, _week);
		if (_picture == null)
			return;
		// It has hung here before.
		_shown = 1;
		SetProcess(false);
	}

	public override void _Process(double delta)
	{
		_picture ??= Studio.Of(_horse, _shot, _week);
		if (_picture == null)
			return;
		_shown = Mathf.Min(1, _shown + (float)delta / Drying);
		if (_shown >= 1)
			SetProcess(false);
		QueueRedraw();
	}

	public override void _Draw()
	{
		// How broad the frame is.
		var photo = _shot == Shot.Win;
		var gilt = Mathf.Round(photo ? Mathf.Clamp(Mathf.Min(Size.X, Size.Y) * 0.040f, 3, 14) : Mathf.Clamp(Mathf.Min(Size.X, Size.Y) * 0.045f, 2, 9));
		var inside = new Rect2(Vector2.Zero, Size).Grow(-gilt);
		if (_shown < 1)
		{
			DrawRect(inside, new Color(photo ? "4a4536" : "1b1914"));
			var side = Mathf.Min(inside.Size.X, inside.Size.Y) * 0.92f;
			DrawTextureRect(Icons.Get("horse"), new Rect2(inside.GetCenter().X - side / 2, inside.End.Y - side * 0.96f, side, side), false, new Color(CoatColor(_horse.Look), 0.55f));
		}
		if (_picture != null)
		{
			// Fill the frame and cut off what does not fit. The lower end goes first: heads stay in.
			var picture = _picture.GetSize();
			var scale = Mathf.Max(inside.Size.X / picture.X, inside.Size.Y / picture.Y);
			var part = inside.Size / scale;
			// A small one hangs in better light, or its shadows swallow it.
			var light = _shot == Shot.Head ? 1 + 0.34f * (1 - Mathf.SmoothStep(70, 190, Mathf.Min(Size.X, Size.Y))) : 1;
			DrawTextureRectRegion(_picture, inside, new Rect2((picture - part) * new Vector2(0.5f, _shot == Shot.Head ? 0.22f : 0.12f), part), new Color(light, light, light, _shown));
		}
		if (photo)
			Mount(gilt);
		else
			Frame(gilt);
	}

	/// <summary>Cream card with a thin line cut round the photo.</summary>
	private void Mount(float wide)
	{
		var all = new Rect2(Vector2.Zero, Size);
		DrawRect(all.Grow(-wide / 2), new Color("f6eedc"), false, wide);
		DrawRect(all.Grow(-0.5f), new Color("b9a680"), false, 1);
		if (wide >= 6)
			DrawRect(all.Grow(-wide + 3), new Color("b08d4c"), false, 1);
		DrawRect(all.Grow(-wide), new Color(0, 0, 0, 0.30f), false, 1);
	}

	/// <summary>A moulding that takes the light from above.</summary>
	private void Frame(float gilt)
	{
		var (gold, bright, deep) = (new Color("b98f45"), new Color("ecd08c"), new Color("6b4a1e"));
		var all = new Rect2(Vector2.Zero, Size);
		for (var i = 0; i < gilt; i++)
		{
			var ring = all.Grow(-i - 0.5f);
			// Up to a ridge, down to the picture.
			var rise = Mathf.Sin((i + 0.5f) / gilt * Mathf.Pi);
			var (lit, shaded) = (deep.Lerp(bright, 0.35f + 0.65f * rise), deep.Lerp(gold, 0.15f + 0.75f * rise));
			DrawLine(ring.Position, new Vector2(ring.End.X, ring.Position.Y), lit);
			DrawLine(ring.Position, new Vector2(ring.Position.X, ring.End.Y), lit.Lerp(shaded, 0.35f));
			DrawLine(new Vector2(ring.Position.X, ring.End.Y), ring.End, shaded);
			DrawLine(new Vector2(ring.End.X, ring.Position.Y), ring.End, shaded.Lerp(lit, 0.2f));
		}
		DrawRect(all.Grow(-0.5f), new Color("3a2713"), false, 1);
		if (gilt >= 4)
			DrawRect(all.Grow(-gilt - 0.5f), new Color(0, 0, 0, 0.55f), false, 1);
	}
}
