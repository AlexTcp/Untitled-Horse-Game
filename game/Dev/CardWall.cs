using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Dev;

/// <summary>
/// All training cards side by side, to judge their prints and to find texts that are too long: `demo=Cards percent=64
/// [refined=1] [showing=120] [from=0]`. Cards whose text does not fit are named in the log.
/// </summary>
public partial class CardWall : Control
{
	public static CardWall Of(float scale, bool refined, int showing, int from)
	{
		var wall = new CardWall { Name = "CardWall" };
		wall.Cover().AddChild(new ColorRect { Color = Skin.Walnut }.Cover());
		var rows = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore }.Cover();
		foreach (var def in Game.Content.Cards.OrderBy(c => c.Family).Skip(from))
		{
			var card = CardView.Of(new Card { Id = 1, Def = def.Id, Refined = refined }, scale);
			if (showing > 0)
				card.Showing = showing;
			rows.AddChild(card);
		}
		wall.AddChild(rows);
		return wall;
	}

	public override async void _Ready()
	{
		for (var i = 0; i < 3; i++)
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		var cards = FindChildren("*", nameof(Control), true, false).OfType<CardView>().ToList();
		GD.Print($"CARDS {cards.Count}, tightest: {string.Join(", ", cards.OrderBy(c => c.Spare).Take(16).Select(c => $"{c.Def.Id} {c.Spare:0}"))}");
	}
}
