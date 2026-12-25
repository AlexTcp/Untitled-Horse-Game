using System;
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
	public static readonly Vector2 Face = new(178, 246);

	public Card Card { get; private set; }
	public CardDef Def { get; private set; }

	/// <summary>Why it cannot be played now, or null.</summary>
	public string Barred;
	public bool Picked;

	/// <summary>Called when it is pressed. Without it the card is only a picture.</summary>
	public Action Pressed;

	/// <summary>May be dragged onto a horse.</summary>
	public bool Draggable;
	private float _scale = 1;

	public static CardView Of(Card card, float scale = 1) => Of(Effects.Resolve(Game.Content.Card(card.Def), card.Refined), card, scale);

	public static CardView Of(CardDef def, Card card = null, float scale = 1)
	{
		var view = new CardView { Card = card, Def = def, _scale = scale, CustomMinimumSize = Face * scale, SizeFlagsHorizontal = SizeFlags.ShrinkCenter, SizeFlagsVertical = SizeFlags.ShrinkCenter };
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
		DrawStyleBox(Skin.Box(Skin.Paper, 9, null, 0, 0, Picked ? 16 : 8), all);
		DrawTextureRect(Sheet.Grain, all.Grow(-3), true, new Color(1, 1, 1, 0.5f));
		var rim = Skin.Box(new Color(0, 0, 0, 0), 9, Picked ? Skin.BrassLight : refined ? Skin.Brass : family.Darkened(0.25f), Picked ? 4 : 3);
		DrawStyleBox(rim, all);

		// Head: what kind of work it is, and what it costs in sets.
		var head = Skin.Box(family, 6);
		head.CornerRadiusBottomLeft = head.CornerRadiusBottomRight = 0;
		DrawStyleBox(head, new Rect2(3, 3, Face.X - 6, 26));
		DrawTextureRect(Icons.Get(Words.FamilyIcon(Def.Family)), new Rect2(9, 7, 18, 18), false, Skin.Paper);
		DrawString(Skin.Heading, new Vector2(32, 21), Def.Family.ToString().ToUpperInvariant(), HorizontalAlignment.Left, 90, 13, new Color(Skin.Paper, 0.92f));
		Cost(new Vector2(Face.X - 10, 16));

		// Name, on one line or two.
		var y = 34f;
		_text.Clear();
		_text.Width = Face.X - 22;
		_text.Alignment = HorizontalAlignment.Center;
		_text.LineSpacing = -5;
		_text.AddString(Def.Name, Skin.Title, Def.Name.Length > 30 ? 14 : 16);
		_text.Draw(GetCanvasItem(), new Vector2(11, y), Skin.Ink);
		y += _text.GetSize().Y + 3;

		y = Condition(y);

		// The other effects, one paragraph each. Set a little smaller when there are many.
		var lines = CardText.Lines(Def, withCondition: false);
		var size = lines.Sum(l => 1 + l.Length / 31) > 7 ? 13 : 14;
		foreach (var line in lines)
		{
			_text.Clear();
			_text.Width = Face.X - 24;
			_text.Alignment = HorizontalAlignment.Center;
			_text.LineSpacing = -2;
			_text.AddString(line, Skin.Data, size);
			_text.Draw(GetCanvasItem(), new Vector2(12, y), Skin.Ink);
			y += _text.GetSize().Y + 2.5f;
		}

		// Foot: whom it is for.
		var foot = Face.Y - 9;
		DrawLine(new Vector2(16, foot - 15), new Vector2(Face.X - 16, foot - 15), new Color(Skin.PaperEdge, 0.9f), 1);
		DrawString(Skin.DataBold, new Vector2(10, foot), Target(), HorizontalAlignment.Left, 110, 13, Skin.InkSoft);
		if (Def.Rarity != Rarity.Starter)
			DrawString(Skin.DataBold, new Vector2(Face.X - 80, foot), Def.Rarity.ToString(), HorizontalAlignment.Right, 70, 13, Def.Rarity switch { Rarity.Rare => Skin.Burgundy, Rarity.Uncommon => Skin.Brass.Darkened(0.2f), _ => Skin.InkSoft });
	}

	/// <summary>One horseshoe for each set of the crew's time.</summary>
	private void Cost(Vector2 right)
	{
		if (Def.Sets == 0)
		{
			DrawString(Skin.DataBold, new Vector2(right.X - 60, right.Y + 5), "FREE", HorizontalAlignment.Right, 60, 14, Skin.BrassLight);
			return;
		}
		for (var i = 0; i < Def.Sets; i++)
			DrawTextureRect(Icons.Get("gallop"), new Rect2(right.X - 17 - i * 18, right.Y - 8, 16, 16), false, Skin.BrassLight);
	}

	/// <summary>What it does to condition, as up to three numbers in the colours of the bars.</summary>
	private float Condition(float y)
	{
		var (fitness, freshness, edge) = CardText.Condition(Def);
		(string Name, double Amount, Color Color)[] parts = [("Fitness", fitness, Skin.Fitness), ("Freshness", freshness, Skin.Freshness.Darkened(0.12f)), ("Edge", edge, Skin.Edge)];
		var shown = parts.Where(p => Math.Abs(p.Amount) > 0.4).ToArray();
		if (shown.Length == 0)
			return y + 2;
		const float wide = 50;
		var x = Face.X / 2 - shown.Length * wide / 2;
		foreach (var (name, amount, color) in shown)
		{
			DrawString(Skin.DataBold, new Vector2(x, y + 19), amount > 0 ? $"+{amount:0}" : $"−{-amount:0}", HorizontalAlignment.Center, wide, 22, color);
			DrawString(Skin.Data, new Vector2(x, y + 31), name, HorizontalAlignment.Center, wide, 12, Skin.InkSoft);
			x += wide;
		}
		return y + 37;
	}

	private string Target() => Def.Target switch
	{
		CardTarget.Several => $"Up to {Def.Count} horses",
		CardTarget.All => "Every horse",
		CardTarget.Barn => "The barn",
		_ => Def.Needs == "young" ? "One young horse" : "One horse",
	};
}
