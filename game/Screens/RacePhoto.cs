using System;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Barn;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Race;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// The photo of one race of a horse, with a white edge. Four paper corners hold a small one. It is asked for when it is first
/// seen, and comes up out of the dark as soon as somebody has taken it.
/// </summary>
public sealed partial class RacePhoto : Control
{
	/// <summary>Seconds in which it comes up.</summary>
	private const float Developing = 0.45f;

	/// <summary>Seconds before anybody is sent for it. Setting up a whole track takes a moment, and the album is just being opened.</summary>
	private const float Patience = 0.7f;

	private Horse _horse;
	private RaceLine _line;
	private bool _large, _near;
	private Texture2D _picture, _small;
	private float _shown, _waited;
	private ScrollContainer _window;
	private Action _pressed;

	private float Edge => _large ? 8 : 5;

	/// <param name="wide">The height follows from it.</param>
	/// <param name="large">To be looked at alone.</param>
	public static RacePhoto Of(Horse horse, RaceLine line, float wide, bool large = false, Action pressed = null) => new()
	{
		Name = "RacePhoto", _horse = horse, _line = line, _large = large, _pressed = pressed, CustomMinimumSize = new Vector2(wide, Mathf.Round(wide / PressPhoto.Shape)), MouseFilter = pressed != null ? MouseFilterEnum.Pass : MouseFilterEnum.Ignore,
		MouseDefaultCursorShape = pressed != null ? CursorShape.PointingHand : CursorShape.Arrow, SizeFlagsHorizontal = SizeFlags.ShrinkBegin, SizeFlagsVertical = SizeFlags.ShrinkBegin, TextureFilter = TextureFilterEnum.LinearWithMipmaps,
	};

	public override void _Ready()
	{
		for (var node = GetParent(); node != null && _window == null; node = node.GetParent())
			_window = node as ScrollContainer;
		MouseEntered += () => Near(true);
		MouseExited += () => Near(false);
	}

	private void Near(bool near)
	{
		_near = near && _pressed != null;
		QueueRedraw();
	}

	public override void _GuiInput(InputEvent input)
	{
		if (_pressed == null || input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
			return;
		AcceptEvent();
		Sound.Play("page", 0.8f);
		_pressed();
	}

	public override void _Process(double delta)
	{
		if (_picture == null)
		{
			if (!IsVisibleInTree() || !GetGlobalRect().Intersects(_window?.GetGlobalRect() ?? GetViewportRect()))
				return;
			_waited += (float)delta;
			// Until the large print is ready the small one does.
			if (_large && _small == null && (_small = Studio.Race(_horse, _line, false, take: false)) != null)
				QueueRedraw();
			if ((_picture = Studio.Race(_horse, _line, _large, take: _large || _waited > Patience)) == null)
				return;
			// What was ready before anybody asked is simply there.
			_shown = _waited < Patience && !_large ? 1 : 0;
		}
		_shown = Mathf.Min(1, _shown + (float)delta / Developing);
		SetProcess(_shown < 1);
		QueueRedraw();
	}

	public override void _Draw()
	{
		var all = new Rect2(Vector2.Zero, Size);
		var inside = all.Grow(-Edge);
		DrawStyleBox(Skin.Box(_near ? new Color("fff8e8") : new Color("f8f1e1"), 1, _near ? Skin.Brass : new Color("c2ad84"), _near ? 2 : 1, 0, _near ? 7 : 4), all);
		// What was taken before this season is an old print.
		var tone = _line.Week > 0 ? Colors.White : new Color("fbeccd");
		DrawRect(inside, new Color("4a4536"));
		if (_small != null)
			DrawTextureRect(_small, inside, false, tone);
		else if (_shown < 1)
		{
			var high = inside.Size.Y * 0.8f;
			DrawTextureRect(Icons.Get("gallop"), new Rect2(inside.GetCenter() - new Vector2(high, high) / 2, high, high), false, new Color(HorsePicture.CoatColor(_horse.Look), 0.45f));
		}
		if (_picture != null)
			DrawTextureRect(_picture, inside, false, new Color(tone, Mathf.SmoothStep(0, 1, _shown)));
		DrawRect(inside.Grow(0.5f), new Color(0, 0, 0, 0.35f), false, 1);
		if (!_large)
			Corners.Hold(this, all, 17);
	}
}

/// <summary>The paper corners that hold a photo on the page of an album.</summary>
public static class Corners
{
	/// <param name="on">Draws them, over whatever it has drawn already.</param>
	/// <param name="long_">Length of the sides that lie along the photo.</param>
	public static void Hold(CanvasItem on, Rect2 photo, float long_)
	{
		var over = photo.Grow(3);
		var (paper, light) = (new Color("26382c"), new Color("47614f"));
		foreach (var (at, x, y) in new[] { (over.Position, 1, 1), (new Vector2(over.End.X, over.Position.Y), -1, 1), (new Vector2(over.Position.X, over.End.Y), 1, -1), (over.End, -1, -1) })
		{
			Vector2 In(float a, float b) => at + new Vector2(x * a, y * b);
			on.DrawColoredPolygon([In(0, 0), In(long_ + 2, 1.5f), In(1.5f, long_ + 2)], new Color(0, 0, 0, 0.28f));
			on.DrawColoredPolygon([In(0, 0), In(long_, 0), In(0, long_)], paper);
			on.DrawLine(In(long_, 0), In(0, long_), light, 1.6f, true);
			// The fold down the middle, where both flaps meet behind the photo.
			on.DrawLine(In(1, 1), In(long_ * 0.5f, long_ * 0.5f), new Color(light, 0.55f), 1, true);
		}
	}
}

/// <summary>Holds any picture on the page with paper corners.</summary>
public sealed partial class Mounted : Control
{
	private float _long;

	public static Mounted Of(Control photo, float corner = 28)
	{
		var mount = new Mounted { _long = corner, CustomMinimumSize = photo.CustomMinimumSize, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ShrinkBegin, SizeFlagsVertical = SizeFlags.ShrinkBegin };
		mount.AddChild(photo.Cover());
		var corners = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover();
		corners.Draw += () => Corners.Hold(corners, new Rect2(Vector2.Zero, corners.Size), mount._long);
		mount.AddChild(corners);
		return mount;
	}
}
