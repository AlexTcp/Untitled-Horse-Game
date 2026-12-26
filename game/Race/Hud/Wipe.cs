using System;
using Godot;
using HorseGame.App;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>A broad band of green and brass that sweeps across the screen. While it covers everything the picture behind it changes.</summary>
public partial class Wipe : Control
{
	/// <summary>Seconds from one side to the other.</summary>
	private const double Lasts = 0.62;

	private double _on = -1;
	private Action _behind;

	public bool Busy => _on >= 0;

	public static Wipe Create() => new Wipe { MouseFilter = MouseFilterEnum.Ignore, Visible = false }.Cover();

	/// <param name="behind">Done at the moment when nothing of the picture can be seen.</param>
	public void Run(Action behind)
	{
		(_on, _behind, Visible) = (0, behind, true);
		QueueRedraw();
	}

	public void Stop() => (_on, _behind, Visible) = (-1, null, false);

	public void Step(double delta)
	{
		if (_on < 0)
			return;
		_on += delta / Lasts;
		if (_on >= 0.5 && _behind != null)
		{
			var behind = _behind;
			_behind = null;
			behind();
		}
		if (_on >= 1)
			Stop();
		QueueRedraw();
	}

	public override void _Draw()
	{
		if (_on < 0)
			return;
		if (Settings.CalmMotion)
		{
			DrawRect(new Rect2(Vector2.Zero, Size), new Color(Skin.GreenDeep, (float)Math.Min(1, 2.6 - 5.2 * Math.Abs(_on - 0.5))));
			return;
		}
		// Edges lean like italics. The band is as wide as the screen and a little more, so for a moment it covers all of it.
		var lean = Size.Y * 0.36f;
		var wide = Size.X + lean + 150;
		var front = Mathf.Lerp(-150, 2 * wide + 100, (float)Mathf.SmoothStep(-0.25, 1.25, _on));
		void Band(float from, float to, Color colour) => DrawColoredPolygon([new Vector2(from + lean, 0), new Vector2(to + lean, 0), new Vector2(to, Size.Y), new Vector2(from, Size.Y)], colour);
		var back = front - wide;
		Band(back - lean, front - lean, Skin.GreenDeep);
		foreach (var edge in new[] { front - lean - 74, back - lean })
		{
			Band(edge, edge + 74, Skin.Burgundy);
			Band(edge + 10, edge + 15, Skin.Brass);
			Band(edge + 59, edge + 64, Skin.Brass);
		}
	}
}
