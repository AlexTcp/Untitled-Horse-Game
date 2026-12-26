using System;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>
/// The slim strip along the bottom edge: every runner in the order they run, in its silks, with its number and how many
/// lengths it is behind. Places change by sliding, and whoever moves up passes over the others.
/// </summary>
public partial class RunningOrder : Control
{
	public const float Tall = 46;

	private RaceOrder _order;
	private Entry[] _entries;
	private float[] _at;        // where each runner's entry is now, counted in places

	public static RunningOrder Create(RaceShow show, RaceOrder order)
	{
		var count = show.Runners.Count;
		var strip = new RunningOrder { _order = order, _at = new float[count], _entries = new Entry[count], MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, Tall) };
		for (var i = 0; i < count; i++)
			strip.AddChild(strip._entries[i] = Entry.Of(show.Runners[i]));
		return strip;
	}

	/// <summary>Entries slide to their new places unless told to jump.</summary>
	public void Update(double delta, bool jump)
	{
		var slot = Math.Min(172, (Size.X - 24) / _at.Length);
		var left = (Size.X - slot * _at.Length) / 2;
		for (var i = 0; i < _at.Length; i++)
		{
			var place = _order.Place[i];
			_at[i] = jump ? place : Mathf.MoveToward(_at[i], Mathf.Lerp(_at[i], place, 1 - Mathf.Exp(-7 * (float)delta)), 6 * (float)delta);
			var climbs = Mathf.Clamp((_at[i] - place) * 2, 0, 1);
			_entries[i].Show(!_order.Started ? "" : place == 0 ? "leads" : Units.ShortMargin(_order.Behind[i]), climbs, slot);
			_entries[i].Position = new Vector2(left + _at[i] * slot, -5 * climbs);
		}
	}

	public override void _Draw()
	{
		// The picture darkens toward the strip, so that its edge does not cut through it.
		var (none, some) = (new Color(Skin.GreenDeep, 0), new Color(Skin.GreenDeep, 0.42f));
		DrawPolygon([new Vector2(0, -34), new Vector2(Size.X, -34), new Vector2(Size.X, 0), Vector2.Zero], [none, none, some, some]);
		DrawRect(new Rect2(Vector2.Zero, Size), new Color(Skin.GreenDeep, 0.86f));
		DrawRect(new Rect2(0, 0, Size.X, 1.5f), new Color(Skin.Brass, 0.75f));
	}

	/// <summary>One runner on the strip.</summary>
	private partial class Entry : Control
	{
		private const float Beside = 44;

		private ShowRunner _runner;
		private string _gap;
		private float _lift = -1;

		public static Entry Of(ShowRunner runner)
		{
			var entry = new Entry { _runner = runner, MouseFilter = MouseFilterEnum.Ignore };
			var badge = Badge.Of(runner.Silks, 38);
			badge.Position = new Vector2(5, 4);
			badge.Size = badge.CustomMinimumSize;
			entry.AddChild(badge);
			return entry;
		}

		public void Show(string gap, float lift, float wide)
		{
			if (gap == _gap && lift == _lift && wide == Size.X)
				return;
			(_gap, _lift, Size) = (gap, lift, new Vector2(wide, Tall));
			ZIndex = lift > 0.02f ? 1 : 0;
			QueueRedraw();
		}

		public override void _Draw()
		{
			var card = new Rect2(1, 2, Size.X - 2, Size.Y - 2);
			if (_lift > 0.02f)
				DrawStyleBox(Skin.Box(Skin.Green, 4, null, 1, 0, 6), card);
			if (_runner.Mine)
			{
				DrawStyleBox(Skin.Box(new Color(Skin.Burgundy, 0.94f), 4), card);
				DrawRect(new Rect2(card.Position + new Vector2(3, 0), new Vector2(card.Size.X - 6, 2)), Skin.BrassLight);
			}
			Chip.Draw(this, new Rect2(Beside, 6, 24, 17), _runner.Number, 15);
			DrawString(Skin.Data, new Vector2(Beside + 30, 20), _gap, HorizontalAlignment.Left, -1, 16, Skin.BrassLight);
			var room = Size.X - Beside - 5;
			var size = 17;
			while (size > 13 && Skin.DataBold.GetStringSize(_runner.Horse, fontSize: size).X > room)
				size--;
			DrawString(Skin.DataBold, new Vector2(Beside, 39), _runner.Horse, HorizontalAlignment.Left, room, size, Skin.Paper);
		}
	}
}

/// <summary>A runner's number on the colour of its saddlecloth, with an edge that shows a black one on the dark strip.</summary>
public static class Chip
{
	public static void Draw(CanvasItem on, Rect2 box, int number, int size)
	{
		var (cloth, figure) = Skin.Cloth(number);
		on.DrawStyleBox(Skin.Box(cloth, 3, new Color(Skin.Paper, 0.30f)), box);
		var baseline = box.Position.Y + box.Size.Y / 2 + size * 0.36f;
		on.DrawString(Skin.DataBold, new Vector2(box.Position.X, baseline), number.ToString(), HorizontalAlignment.Center, box.Size.X, size, figure);
	}
}
