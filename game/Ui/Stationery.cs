using Godot;

namespace HorseGame.Ui;

/// <summary>A folder of brown card lying open on the desk, with what is in it written on its tab.</summary>
public partial class Folder : PanelContainer
{
	private const float Tab = 34;
	private static readonly Color Card = new("cfae78"), Light = new("e6cd9f"), Dark = new("8f7040");
	private float _tab;

	/// <param name="beside">To the right of the tab, on the desk.</param>
	public static Control Of(string title, Control child, Control beside = null)
	{
		var name = Say.Pencil(title, 26, Skin.Ink, HorizontalAlignment.Left);
		var folder = new Folder { _tab = Skin.Hand.GetStringSize(title, fontSize: 26).X + 44 };
		var box = new StyleBoxEmpty();
		box.SetContentMarginAll(12);
		folder.AddThemeStyleboxOverride("panel", box);
		folder.AddChild(child);
		var top = Lay.Row(8, Lay.Pad(name, 20, 3, 0, 0), Lay.Push(), beside);
		top.CustomMinimumSize = new Vector2(0, Tab);
		// What is written on the tab lies over the folder.
		top.ZIndex = 1;
		return Lay.Column(0, top, folder);
	}

	public override void _Draw()
	{
		var body = new Rect2(Vector2.Zero, Size);
		DrawStyleBox(Skin.Box(Dark, 7, null, 0, 0, 13), body.GrowIndividual(0, 3, 0, 0));
		// The tab, with its corners cut.
		Vector2[] tab = [new(0, 6), new(0, 8 - Tab), new(8, -Tab), new(_tab - 16, -Tab), new(_tab, 6)];
		DrawColoredPolygon(tab, Card);
		DrawPolyline([tab[1], tab[2], tab[3], tab[4]], Light, 1.5f, true);
		DrawStyleBox(Skin.Box(Card, 7), body);
		DrawTextureRect(Sheet.Grain, body.Grow(-2), true, new Color(1, 1, 1, 0.75f));
		DrawLine(new Vector2(_tab, 1), new Vector2(Size.X - 6, 1), Light, 1.5f);
		DrawRect(body.Grow(-6), new Color(Dark, 0.35f), false, 1);
	}
}

/// <summary>A leaf of a lined pad, with something written on it by hand.</summary>
public partial class PadLeaf : PanelContainer
{
	/// <summary>From one line to the next.</summary>
	public const float Pitch = 31;

	private const float Head = 15;

	public static PadLeaf Of(Control child)
	{
		var leaf = new PadLeaf();
		var box = new StyleBoxEmpty { ContentMarginLeft = 20, ContentMarginRight = 18, ContentMarginTop = Head + 3, ContentMarginBottom = 14 };
		leaf.AddThemeStyleboxOverride("panel", box);
		leaf.AddChild(child);
		return leaf;
	}

	public override void _Draw()
	{
		var all = new Rect2(Vector2.Zero, Size);
		DrawStyleBox(Skin.Box(new Color("f4ebbd"), 3, null, 0, 0, 13), all);
		DrawTextureRect(Sheet.Grain, all, true, new Color(1, 1, 1, 0.45f));
		for (var y = Head + 3 + Pitch; y < Size.Y - 6; y += Pitch)
			DrawLine(new Vector2(0, y), new Vector2(Size.X, y), new Color("7fa3b8", 0.42f), this.Thin());
		// The strip it was glued to, with the row of small holes it is torn off by.
		DrawStyleBox(Skin.Box(new Color("5d2a2c"), 3), new Rect2(0, 0, Size.X, Head - 3));
		DrawLine(new Vector2(3, 1.5f), new Vector2(Size.X - 3, 1.5f), new Color(1, 1, 1, 0.22f), 1);
		for (var x = 5f; x < Size.X - 3; x += 7)
			DrawLine(new Vector2(x, Head - 0.5f), new Vector2(x + 3, Head - 0.5f), new Color(Skin.InkSoft, 0.55f), 1);
	}
}
