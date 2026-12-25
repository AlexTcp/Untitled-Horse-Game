using System;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>The strip along the bottom: every runner in the order they run, its number on its cloth colour. Places change by sliding.</summary>
public partial class RunningOrder : Control
{
	private const float Tall = 56;

	private RaceShow _show;
	private float[] _at;        // where each runner's card is now, counted in places
	private RaceOrder _order;
	private string[][] _names;

	public static RunningOrder Create(RaceShow show, RaceOrder order)
	{
		var count = show.Runners.Count;
		var strip = new RunningOrder { _show = show, _order = order, _at = new float[count], _names = new string[count][], MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, Tall) };
		for (var i = 0; i < count; i++)
			strip._names[i] = [show.Runners[i].Horse];
		return strip;
	}

	/// <summary>Cards slide to their new places unless told to jump.</summary>
	public void Update(double delta, bool jump)
	{
		for (var i = 0; i < _at.Length; i++)
		{
			var place = _order.Place[i];
			_at[i] = jump ? place : Mathf.MoveToward(_at[i], Mathf.Lerp(_at[i], place, 1 - Mathf.Exp(-7 * (float)delta)), 6 * (float)delta);
		}
		QueueRedraw();
	}

	public override void _Notification(int what)
	{
		if (what == NotificationResized && _show != null)
			for (var i = 0; i < _names.Length; i++)
				_names[i] = Fit(_show.Runners[i].Horse, Slot - 50);
	}

	private float Slot => Math.Min(168, Size.X / _show.Runners.Count);

	/// <summary>A name on one line, or on two when it is too long for its card.</summary>
	private static string[] Fit(string name, float width)
	{
		if (Skin.DataBold.GetStringSize(name, fontSize: 17).X <= width || !name.Contains(' '))
			return [name];
		var best = 0;
		for (var i = name.IndexOf(' '); i > 0; i = name.IndexOf(' ', i + 1))
			if (best == 0 || Math.Abs(i - name.Length / 2) < Math.Abs(best - name.Length / 2))
				best = i;
		return [name[..best], name[(best + 1)..]];
	}

	public override void _Draw()
	{
		var left = (Size.X - Slot * _at.Length) / 2;
		DrawStyleBox(Skin.Box(Skin.Paper, 4, Skin.PaperEdge, 1, 0, 8), new Rect2(left - 8, 0, Slot * _at.Length + 16, Tall));
		// The one that moves up is lifted off the strip and passes over the others.
		for (var pass = 0; pass < 2; pass++)
			for (var i = 0; i < _at.Length; i++)
			{
				var climbs = _at[i] - _order.Place[i];
				if (climbs > 0.02f == (pass == 1))
					Card(i, new Vector2(left + _at[i] * Slot, 0), Mathf.Clamp(climbs * 2, 0, 1));
			}
	}

	private void Card(int i, Vector2 at, float lift)
	{
		var runner = _show.Runners[i];
		if (lift > 0)
		{
			at.Y -= 7 * lift;
			DrawStyleBox(Skin.Box(Skin.Paper, 4, Skin.PaperEdge, 1, 0, 6), new Rect2(at + new Vector2(1, 1), new Vector2(Slot - 2, Tall - 2)));
		}
		if (runner.Mine)
		{
			DrawRect(new Rect2(at + new Vector2(1, 3), new Vector2(Slot - 2, Tall - 6)), new Color(Skin.BrassLight, 0.55f));
			DrawRect(new Rect2(at + new Vector2(1, Tall - 6), new Vector2(Slot - 2, 3)), Skin.Burgundy);
		}
		Chip.Draw(this, new Rect2(at + new Vector2(8, 8), new Vector2(30, 24)), runner.Number, 19);
		var gap = !_order.Started || _order.Place[i] == 0 ? "" : Units.ShortMargin(_order.Behind[i]);
		DrawString(Skin.Data, at + new Vector2(6, 48), gap, HorizontalAlignment.Center, 34, 14, Skin.InkSoft);
		var lines = _names[i];
		for (var k = 0; k < lines.Length; k++)
			DrawString(Skin.DataBold, at + new Vector2(44, (lines.Length == 1 ? 34 : 25) + k * 18), lines[k], HorizontalAlignment.Left, Slot - 46, 17, runner.Mine ? Skin.Burgundy : Skin.Ink);
	}
}

/// <summary>A runner's number on the colour of its saddlecloth.</summary>
public static class Chip
{
	public static void Draw(CanvasItem on, Rect2 box, int number, int size)
	{
		var (cloth, figure) = Skin.Cloth(number);
		on.DrawStyleBox(Skin.Box(cloth, 3, new Color(0, 0, 0, 0.35f)), box);
		var baseline = box.Position.Y + box.Size.Y / 2 + size * 0.36f;
		on.DrawString(Skin.DataBold, new Vector2(box.Position.X, baseline), number.ToString(), HorizontalAlignment.Center, box.Size.X, size, figure);
	}
}
