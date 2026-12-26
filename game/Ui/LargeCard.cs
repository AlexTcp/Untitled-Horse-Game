using Godot;
using HorseGame.App;
using HorseGame.Core.Season;

namespace HorseGame.Ui;

/// <summary>A card so large that everything on it can be read, laid over the small one under the mouse, and under it what the work is.</summary>
public static class LargeCard
{
	/// <param name="layer">Covers the page and holds nothing else.</param>
	/// <param name="spot">Where the small card is on the screen.</param>
	public static void Show(Control layer, Card card, Rect2 spot)
	{
		layer.Clear();
		var size = layer.GetViewportRect().Size;
		var view = CardView.Of(card, 1.35f);
		var face = CardView.Face * 1.35f;
		view.MouseFilter = Control.MouseFilterEnum.Ignore;
		var about = Game.Content.Card(card.Def).About;
		var under = Skin.BodyItalic.GetMultilineStringSize(about, HorizontalAlignment.Left, face.X - 22, 17).Y + 18;
		var at = spot.GetCenter() - face / 2;
		at = new Vector2(Mathf.Clamp(at.X, 12, size.X - face.X - 12), Mathf.Clamp(at.Y, 70, size.Y - face.Y - under - 18)) - layer.GlobalPosition;
		(view.Position, view.Size) = (at, face);
		layer.AddChild(view);
		var note = Lay.Panel(Skin.Box(Skin.Paper, 3, null, 0, 9, 9), Say.Quote(about));
		(note.Position, note.Size, note.MouseFilter) = (at + new Vector2(0, face.Y + 6), new Vector2(face.X, under), Control.MouseFilterEnum.Ignore);
		layer.AddChild(note);
	}
}
