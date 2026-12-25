using System;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>The official order of finish, at the side so that the horses can still be seen pulling up.</summary>
public partial class ResultCard : PanelContainer
{
	public static ResultCard Create(RaceShow show, Action replay, Action leave)
	{
		var card = new ResultCard();
		card.AddThemeStyleboxOverride("panel", Skin.Box(Skin.Paper, 5, Skin.Brass, 2, 18, 14));
		var rows = new GridContainer { Columns = 5 };
		rows.AddThemeConstantOverride("h_separation", 10);
		rows.AddThemeConstantOverride("v_separation", show.Runners.Count > 9 ? 3 : 6);
		foreach (var result in show.Result.Runners)
		{
			var runner = show.Runners[result.Index];
			var ink = runner.Mine ? Skin.Burgundy : Skin.Ink;
			rows.AddChild(Skin.Text(result.Position.ToString(), Skin.TitleHeavy, result.Position <= 3 ? 24 : 19, result.Position == 1 ? Skin.Brass : Skin.InkSoft, HorizontalAlignment.Right).Sized(26));
			rows.AddChild(new NumberChip { Number = runner.Number }.Sized(32, 25).Snug());
			rows.AddChild(Lay.Column(-5, Skin.Text(runner.Horse, Skin.Title, 18, ink), Skin.Text(runner.Mine ? $"{runner.Jockey}, for you" : runner.Jockey, Skin.Data, 14, Skin.InkSoft)).Sized(190));
			rows.AddChild(Skin.Text(result.Position == 1 ? "" : Units.ShortMargin(result.Behind), Skin.DataBold, 18, Skin.Ink, HorizontalAlignment.Right).Sized(50));
			rows.AddChild(Skin.Text(Units.Time(result.Time), Skin.Data, 17, Skin.InkSoft, HorizontalAlignment.Right).Sized(58));
		}
		card.AddChild(Lay.Column(8,
			Lay.Row(8, Skin.Text("Official Result", Skin.TitleHeavy, 28, Skin.Green), Lay.Push(), Skin.Text(Units.Time(show.Result.FinalTime), Skin.DataBold, 28, Skin.Burgundy)),
			new ColorRect { Color = Skin.Brass, CustomMinimumSize = new Vector2(0, 2) },
			rows,
			new ColorRect { Color = Skin.PaperEdge, CustomMinimumSize = new Vector2(0, 1) },
			Lay.Row(10, Buttons.Make("Replay", replay).Wide(), Buttons.Primary("Continue", leave).Wide())));
		return card;
	}
}

/// <summary><see cref="Chip"/> as a control of its own.</summary>
public partial class NumberChip : Control
{
	public int Number;

	public override void _Draw() => Chip.Draw(this, new Rect2(Vector2.Zero, Size), Number, 19);
}
