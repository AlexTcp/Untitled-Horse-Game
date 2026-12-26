using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Content;
using HorseGame.Core.Season;
using HorseGame.Core.Training;

namespace HorseGame.Ui;

/// <summary>The face of a training card. Drawn by hand so that a hand of them, a deck of them and a drag preview are all the same thing.</summary>
public partial class CardView : Control
{
	public static readonly Vector2 Face = new(178, 270);

	/// <summary>Where its print is.</summary>
	public static readonly Rect2 Plate = new(3, 3, 172, 112);

	public Card Card { get; private set; }
	public CardDef Def { get; private set; }

	/// <summary>Why it cannot be played now, or null.</summary>
	public string Barred;
	public bool Picked;

	/// <summary>Called when it is pressed. Without it the card is only a picture.</summary>
	public Action Pressed;

	/// <summary>Printed on something else: it throws no shadow of its own.</summary>
	public bool Flat;

	/// <summary>May be dragged onto a horse.</summary>
	public bool Draggable;

	/// <summary>How much of its width shows when the next card of a hand lies over it. Its text stays inside that.</summary>
	public float Showing
	{
		get => _showing;
		set
		{
			_showing = value;
			QueueRedraw();
		}
	}

	private float _showing = Face.X;
	private float _scale = 1;

	public static CardView Of(Card card, float scale = 1) => Of(Core.Training.Effects.Resolve(Game.Content.Card(card.Def), card.Refined), card, scale);

	public static CardView Of(CardDef def, Card card = null, float scale = 1)
	{
		var view = new CardView { Card = card, Def = def, _scale = scale, TextureFilter = TextureFilterEnum.LinearWithMipmaps, CustomMinimumSize = Face * scale, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, SizeFlagsVertical = SizeFlags.ShrinkCenter };
		view.TooltipText = def.About;
		return view;
	}

	public override void _Ready()
	{
		if (Pressed != null)
			MouseDefaultCursorShape = CursorShape.PointingHand;
		Modulate = Barred == null ? Colors.White : new Color(0.72f, 0.70f, 0.68f);
	}

	public override void _GuiInput(InputEvent input)
	{
		// On release, so that a drag does not count as a press as well.
		if (Pressed != null && input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } click && new Rect2(Vector2.Zero, Size).HasPoint(click.Position))
		{
			AcceptEvent();
			Pressed();
		}
	}

	public override Variant _GetDragData(Vector2 at)
	{
		if (!Draggable || Barred != null || Card == null)
			return default;
		var held = Of(Card, 0.8f);
		held.Position = -Face * 0.4f;
		held.RotationDegrees = 3;
		var preview = new Control();
		preview.AddChild(held);
		SetDragPreview(preview);
		return Card.Id;
	}

	private readonly TextParagraph _text = new();

	public override void _Draw()
	{
		DrawSetTransform(Vector2.Zero, 0, new Vector2(_scale, _scale));
		var family = Words.FamilyColor(Def.Family);
		var refined = Card?.Refined ?? false;
		var all = new Rect2(Vector2.Zero, Face);

		// Stock: cream inside a coloured frame, brass round a refined one.
		DrawStyleBox(Skin.Box(Skin.Paper, 9, null, 0, 0, Flat ? 0 : Picked ? 16 : 8), all);
		DrawTextureRect(Sheet.Grain, all.Grow(-3), true, new Color(1, 1, 1, 0.5f));
		var names = Def.Name.Split(", ", 2);
		var lines = CardText.Lines(Def, withCondition: false);
		var (size, text, foot) = (14, Plate.End.Y + 23 + (names.Length > 1 ? 13 : 0) + (Conditions() > 0 ? 36 : 3), Face.Y - 9);
		while (size > 12 && Effects(lines, size, text, false) > foot - 14)
			size--;
		// The few that say very much take a little off the top of their print.
		Spare = foot - 14 - Effects(lines, size, text, false);
		var less = _showing < Face.X ? 0 : Mathf.Max(0, -Spare);
		Picture(less);
		var rim = Skin.Box(new Color(0, 0, 0, 0), 9, Picked ? Skin.BrassLight : refined ? Skin.Brass : family.Darkened(0.25f), Picked ? 4 : 3);
		DrawStyleBox(rim, all);

		// Two tabs over the corners of the print: what it costs in sets, and what kind of work it is.
		Tab(family, true, Def.Sets == 0 ? 43 : 13 + Def.Sets * 18);
		Cost(new Vector2(9, 14));
		var kind = Def.Family.ToString().ToUpperInvariant();
		var wide = Skin.Heading.GetStringSize(kind, HorizontalAlignment.Left, -1, 12).X;
		Tab(family, false, _showing < 140 ? 25 : wide + 33);
		DrawTextureRect(Icons.Get(Words.FamilyIcon(Def.Family)), new Rect2(_showing - 22, 5, 16, 16), false, Skin.Paper);
		if (_showing >= 140)
			DrawString(Skin.Heading, new Vector2(_showing - 27 - wide, 18), kind, HorizontalAlignment.Left, -1, 12, new Color(Skin.Paper, 0.94f));

		// The name on one line. What has been refined about it stands below.
		Line(names[0], Skin.Title, 16, Plate.End.Y - less + 17, Skin.Ink);
		if (names.Length > 1)
			Line(names[1], Skin.TitleItalic, 13, Plate.End.Y - less + 32, Skin.Brass.Darkened(0.28f));
		if (Conditions() > 0)
			Condition(text - less - 36);
		// The other effects, one paragraph each. Set a little smaller when there are many.
		Effects(lines, size, text - less, true);

		// Foot: whom it is for.
		DrawLine(new Vector2(16, foot - 15), new Vector2(Face.X - 16, foot - 15), new Color(Skin.PaperEdge, 0.9f), this.Thin());
		DrawString(Skin.DataBold, new Vector2(10, foot), Target(), HorizontalAlignment.Left, 110, 13, Skin.InkSoft);
		if (Def.Rarity != Rarity.Starter && _showing == Face.X)
			DrawString(Skin.DataBold, new Vector2(Face.X - 80, foot), Def.Rarity.ToString(), HorizontalAlignment.Right, 70, 13, Def.Rarity switch { Rarity.Rare => Skin.Burgundy, Rarity.Uncommon => Skin.Brass.Darkened(0.2f), _ => Skin.InkSoft });
	}

	/// <summary>A line in the middle of what shows, smaller when it would be too wide.</summary>
	private void Line(string text, Font font, int size, float y, Color ink)
	{
		while (size > 10 && font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X > _showing - 12)
			size--;
		DrawString(font, new Vector2(4, y), text, HorizontalAlignment.Center, _showing - 8, size, ink);
	}

	/// <summary>Writes the effects, or only finds out how far down they would come.</summary>
	private float Effects(List<string> lines, int size, float y, bool write)
	{
		foreach (var line in lines)
		{
			_text.Clear();
			_text.Width = _showing - 16;
			_text.Alignment = HorizontalAlignment.Center;
			_text.LineSpacing = -2;
			_text.AddString(line, Skin.Data, size);
			if (write)
				_text.Draw(GetCanvasItem(), new Vector2(8, y), Skin.Ink);
			y += _text.GetSize().Y + (size > 13 ? 2.5f : 1);
		}
		return y;
	}

	/// <summary>One horseshoe for each set of the crew's time. On the left, where a hand of cards still shows it.</summary>
	private void Cost(Vector2 left)
	{
		if (Def.Sets == 0)
		{
			DrawString(Skin.DataBold, new Vector2(left.X, left.Y + 5), "FREE", HorizontalAlignment.Left, 60, 14, Skin.BrassLight);
			return;
		}
		for (var i = 0; i < Def.Sets; i++)
			DrawTextureRect(Icons.Get("gallop"), new Rect2(left.X - 1 + i * 18, left.Y - 8, 16, 16), false, Skin.BrassLight);
	}

	/// <summary>Room left between the text and the foot. Less than nothing when there is so much of it that the print gives way.</summary>
	public float Spare { get; private set; }

	/// <summary>The print. When the next card lies over this one, its middle is what shows.</summary>
	/// <param name="less">How much lower it is than usual.</param>
	private void Picture(float less)
	{
		if (Prints.Of(Def.Id) is not { } print)
			return;
		var (size, part, cut) = (print.GetSize(), Mathf.Min(1, (_showing - Plate.Position.X) / Plate.Size.X), less / Plate.Size.Y);
		DrawTextureRectRegion(print, new Rect2(Plate.Position, new Vector2(Plate.Size.X * part, Plate.Size.Y - less)), new Rect2(size.X * (1 - part) / 2, size.Y * cut, size.X * part, size.Y * (1 - cut)));
	}

	/// <summary>A tab in the colour of the family, in the upper left or right corner of what shows.</summary>
	private void Tab(Color family, bool left, float wide)
	{
		var box = Skin.Box(family, 0);
		(box.CornerRadiusTopLeft, box.CornerRadiusBottomRight, box.CornerRadiusTopRight, box.CornerRadiusBottomLeft) = left ? (6, 8, 0, 0) : (0, 0, _showing < Face.X ? 0 : 6, 8);
		DrawStyleBox(box, new Rect2(left ? 2 : _showing - 2 - wide, 2, wide, 22));
	}

	/// <summary>How many of the three it changes.</summary>
	private int Conditions()
	{
		var (fitness, freshness, edge) = CardText.Condition(Def);
		return new[] { fitness, freshness, edge }.Count(amount => Math.Abs(amount) > 0.4);
	}

	/// <summary>What it does to condition, as up to three numbers in the colours of the bars.</summary>
	private void Condition(float y)
	{
		var (fitness, freshness, edge) = CardText.Condition(Def);
		(string Name, double Amount, Color Color)[] parts = [("Fitness", fitness, Skin.Fitness), ("Freshness", freshness, Skin.Freshness.Darkened(0.12f)), ("Edge", edge, Skin.Edge)];
		var shown = parts.Where(p => Math.Abs(p.Amount) > 0.4).ToArray();
		var small = _showing < shown.Length * 50 + 12;
		var wide = small ? (_showing - 6) / shown.Length : 50;
		var x = _showing / 2 - shown.Length * wide / 2;
		foreach (var (name, amount, color) in shown)
		{
			DrawString(Skin.DataBold, new Vector2(x, y + 19), amount > 0 ? $"+{amount:0}" : $"−{-amount:0}", HorizontalAlignment.Center, wide, small ? 20 : 22, color);
			DrawString(Skin.Data, new Vector2(x, y + 31), name, HorizontalAlignment.Center, wide, small ? 10 : 12, Skin.InkSoft);
			x += wide;
		}
	}

	private string Target() => Def.Target switch
	{
		CardTarget.Several => $"Up to {Def.Count} horses",
		CardTarget.All => "Every horse",
		CardTarget.Barn => "The barn",
		_ => Def.Needs == "young" ? "One young horse" : "One horse",
	};
}
