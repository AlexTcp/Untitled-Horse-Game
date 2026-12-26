using System;
using Godot;
using HorseGame.Figures;

namespace HorseGame.Ui;

/// <summary>
/// The drawn portraits of the people: every rider, trainer and possible member of the crew has one (`tools/prints/portraits.py`).
/// Whole it fades out into the paper it is printed on; where there is little room, a cameo shows only the head.
/// </summary>
public static partial class Portrait
{
	/// <summary>The player, who has a name but no face: a back, a hat and a tweed coat.</summary>
	public const string You = "You";

	/// <summary>Four wide to five high.</summary>
	private const float High = 1.25f;

	/// <summary>Head and shoulders, for paper.</summary>
	public static TextureRect Of(string person, float width) => new()
	{
		Texture = Prints.Of("faces/" + Faces.File(person)), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(width, width * High),
		SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore,
	};

	/// <summary>On a card of its own with a brass edge, for everything that is not paper.</summary>
	public static Control Card(string person, float width) => Lay.Panel(Skin.Box(Skin.Paper, 3, Skin.Brass, 1, 2, 4), Of(person, width)).Snug();

	/// <summary>Only the head, in a round frame.</summary>
	public static Control Cameo(string person, float size, Color? ring = null) => new Medal { Face = Prints.Of("faces/" + Faces.File(person)), Ring = ring ?? Skin.Brass, CustomMinimumSize = new Vector2(size, size), MouseFilter = Control.MouseFilterEnum.Ignore, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps }.Snug();

	private sealed partial class Medal : Control
	{
		public Texture2D Face;
		public Color Ring;

		/// <summary>The part of the portrait with the head in it, in shares of its size.</summary>
		private static readonly Rect2 Head = new(0.115f, 0.03f, 0.77f, 0.616f);

		public override void _Draw()
		{
			const int corners = 40;
			var (middle, radius) = (Size / 2, Math.Min(Size.X, Size.Y) / 2 - 1);
			var (rim, inside) = (new Vector2[corners], new Vector2[corners]);
			for (var i = 0; i < corners; i++)
			{
				var way = Vector2.FromAngle(i * Mathf.Tau / corners);
				rim[i] = middle + way * radius;
				inside[i] = Head.GetCenter() + way * Head.Size / 2;
			}
			DrawColoredPolygon(rim, Skin.PaperShade);
			if (Face != null)
				DrawColoredPolygon(rim, Colors.White, inside, Face);
			DrawArc(middle, radius, 0, Mathf.Tau, 48, Ring, radius > 22 ? 2 : 1.5f, true);
		}
	}
}
