using Godot;
using HorseGame.Barn;
using HorseGame.Core.Horses;

namespace HorseGame.Ui;

/// <summary>A picture of a horse that fills whatever room it is given. Until the studio has it, a silhouette in the colour of its coat.</summary>
public partial class HorsePicture : Control
{
	private Horse _horse;
	private Shot _shot;
	private int _week;
	private Texture2D _picture;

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

	public override void _Ready() => _Process(0);

	public override void _Process(double delta)
	{
		_picture = Studio.Of(_horse, _shot, _week);
		if (_picture == null)
			return;
		SetProcess(false);
		QueueRedraw();
	}

	public override void _Draw()
	{
		if (_picture == null)
		{
			DrawRect(new Rect2(Vector2.Zero, Size), Skin.PaperShade);
			var side = Mathf.Min(Size.X, Size.Y) * 0.92f;
			DrawTextureRect(Icons.Get("horse"), new Rect2((Size.X - side) / 2, Size.Y - side * 0.96f, side, side), false, CoatColor(_horse.Look));
			return;
		}
		// Fill the frame and cut off what does not fit, as a photograph is trimmed.
		var picture = _picture.GetSize();
		var scale = Mathf.Max(Size.X / picture.X, Size.Y / picture.Y);
		var part = Size / scale;
		DrawTextureRectRegion(_picture, new Rect2(Vector2.Zero, Size), new Rect2((picture - part) / 2, part));
		DrawRect(new Rect2(Vector2.Zero, Size).Grow(-0.5f), new Color(Skin.Walnut, 0.5f), false, 1);
	}
}
