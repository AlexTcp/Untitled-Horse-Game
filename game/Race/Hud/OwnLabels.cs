using Godot;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>A small tag over each of the player's horses, so that they are found in any crowd.</summary>
public partial class OwnLabels : Control
{
	private RaceShow _show;
	private RaceField _field;
	private RaceOrder _order;

	public static OwnLabels Create(RaceShow show, RaceField field, RaceOrder order) => new() { _show = show, _field = field, _order = order, MouseFilter = MouseFilterEnum.Ignore };

	public override void _Draw()
	{
		var camera = GetViewport().GetCamera3D();
		// In the gate the numbers over the stalls tell them apart.
		if (camera == null || !_order.Started)
			return;
		for (var i = 0; i < _show.Runners.Count; i++)
		{
			var runner = _show.Runners[i];
			if (!runner.Mine)
				continue;
			var head = _field.Rider(i);
			if (camera.IsPositionBehind(head))
				continue;
			var at = camera.UnprojectPosition(head) - new Vector2(0, 10);
			if (at.X < -60 || at.X > Size.X + 60 || at.Y < 0 || at.Y > Size.Y)
				continue;
			var wide = Skin.DataBold.GetStringSize(runner.Horse, fontSize: 17).X + 16;
			var box = new Rect2(at.X - wide / 2, at.Y - 42, wide, 24);
			DrawPolygon([at - new Vector2(6, 19), at - new Vector2(-6, 19), at - new Vector2(0, 10)], [Skin.Burgundy]);
			DrawStyleBox(Skin.Box(Skin.Burgundy, 4, Skin.BrassLight, 1, 0, 4), box);
			DrawString(Skin.DataBold, box.Position + new Vector2(8, 18), runner.Horse, HorizontalAlignment.Left, -1, 17, Skin.Paper);
		}
	}
}
