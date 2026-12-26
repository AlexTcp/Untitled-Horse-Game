using System;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>The official order of finish, at the side so that the horses can still be seen pulling up.</summary>
public partial class ResultCard : PanelContainer
{
	/// <param name="circle">To the winner's circle, where the player's horse goes when it has won.</param>
	public static ResultCard Create(RaceShow show, Action replay, Action leave, Action circle)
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
			rows.AddChild(Cloth.Of(runner.Number));
			rows.AddChild(Lay.Column(-5, Skin.Text(runner.Horse, Skin.Title, 18, ink), Skin.Text(runner.Mine ? $"{runner.Jockey}, for you" : runner.Jockey, Skin.Data, 14, Skin.InkSoft)).Sized(190));
			rows.AddChild(Skin.Text(result.Position == 1 ? "" : Units.ShortMargin(result.Behind), Skin.DataBold, 18, Skin.Ink, HorizontalAlignment.Right).Sized(50));
			rows.AddChild(Skin.Text(Units.Time(result.Time), Skin.Data, 17, Skin.InkSoft, HorizontalAlignment.Right).Sized(58));
		}
		card.AddChild(Lay.Column(8,
			Lay.Row(12, Badge.Of(show.Runners[show.Result.Runners[0].Index].Silks, 46), Skin.Text("Official Result", Skin.TitleHeavy, 28, Skin.Green), Lay.Push(), Skin.Text(Units.Time(show.Result.FinalTime), Skin.DataBold, 28, Skin.Burgundy)),
			new ColorRect { Color = Skin.Brass, CustomMinimumSize = new Vector2(0, 2) },
			rows,
			new ColorRect { Color = Skin.PaperEdge, CustomMinimumSize = new Vector2(0, 1) },
			show.Win == null
				? Lay.Row(10, Buttons.Make("Replay", replay).Wide(), Buttons.Primary("Continue", leave).Wide())
				: Lay.Column(8, Buttons.Primary("To the winner's circle", circle).Wide(), Lay.Row(10, Buttons.Make("Replay", replay).Wide(), Buttons.Make("Continue", leave).Wide()))));
		return card;
	}
}
