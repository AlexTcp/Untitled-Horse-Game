using System.Collections.Generic;
using Godot;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>A small tag over each of the player's horses, so that they are found in any crowd.</summary>
public partial class OwnLabels : Control
{
	private RaceShow _show;
	private RaceField _field;
	private RaceOrder _order;
	private readonly List<Rect2> _taken = [];

	public static OwnLabels Create(RaceShow show, RaceField field, RaceOrder order) => new() { _show = show, _field = field, _order = order, MouseFilter = MouseFilterEnum.Ignore };

	public override void _Draw()
	{
		var camera = GetViewport().GetCamera3D();
		// In the gate the numbers over the stalls tell them apart.
		if (camera == null || !_order.Started)
			return;
		_taken.Clear();
		foreach (var i in _order.Runners)
		{
			var runner = _show.Runners[i];
			if (!runner.Mine)
				continue;
			var head = _field.Rider(i);
			if (camera.IsPositionBehind(head))
				continue;
			var at = camera.UnprojectPosition(head) - new Vector2(0, 10);
			if (at.X < 0 || at.X > Size.X || at.Y < 0 || at.Y > Size.Y)
				continue;
			var wide = Skin.DataBold.GetStringSize(runner.Horse, fontSize: 17).X + 16;
			var box = new Rect2(Mathf.Clamp(at.X - wide / 2, 4, Size.X - wide - 4), at.Y - 42, wide, 24);
			// Two of them side by side: the tag of the one behind goes over the other, on a longer stem.
			while (_taken.Exists(t => t.Grow(2).Intersects(box)))
				box.Position -= new Vector2(0, 27);
			_taken.Add(box);
			var foot = box.End.Y - 1;
			if (at.Y - foot > 20)
				DrawLine(new Vector2(at.X, foot), at - new Vector2(0, 12), Skin.Burgundy, 2);
			DrawPolygon([new Vector2(at.X - 6, foot), new Vector2(at.X + 6, foot), new Vector2(at.X, foot + 9)], [Skin.Burgundy]);
			DrawStyleBox(Skin.Box(Skin.Burgundy, 4, Skin.BrassLight, 1, 0, 4), box);
			DrawString(Skin.DataBold, box.Position + new Vector2(8, 18), runner.Horse, HorizontalAlignment.Left, -1, 17, Skin.Paper);
		}
	}
}
