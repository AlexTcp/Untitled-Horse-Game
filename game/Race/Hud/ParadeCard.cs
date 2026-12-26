using System;
using Godot;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>Who is walking past in the parade: silks, number, name, rider and stable. One card, filled anew for each.</summary>
public partial class ParadeCard : Control
{
	private RaceShow _show;
	private Parade _parade;
	private Control _card;
	private Badge _badge;
	private Label _name, _with;
	private int _shown = -1;

	public static ParadeCard Create(RaceShow show, Parade parade)
	{
		var over = new ParadeCard { _show = show, _parade = parade, MouseFilter = MouseFilterEnum.Ignore };
		var card = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover();
		var shade = RaceHud.Shade(0, 900, 330);
		// The same shade as in the upper corners, turned over.
		shade.FlipV = true;
		card.AddChild(shade.Place(0, 1, 0, 1, 0, -330, 900, 0));
		over._badge = Badge.Of(show.Runners[0].Silks, 124);
		card.AddChild(over._badge.Place(0, 1, 0, 1, 38, -158, 152, -34));
		card.AddChild(over._name = Skin.Text("", Skin.TitleHeavy, 46, Skin.Paper).OverPicture().Place(0, 1, 0, 1, 224, -144, 0, -86));
		card.AddChild(over._with = Skin.Text("", Skin.DataBold, 24, Skin.Paper).OverPicture().Place(0, 1, 0, 1, 170, -82, 0, -50));
		card.AddChild(Skin.Text("Click to go on", Skin.Data, 19, Skin.BrassLight, HorizontalAlignment.Right).OverPicture().Place(1, 1, 1, 1, -330, -52, -30, -16));
		card.Draw += () => Chip.Draw(card, new Rect2(170, card.Size.Y - 137, 44, 42), show.Runners[Math.Max(0, over._shown)].Number, 32);
		over.AddChild(over._card = card);
		return over;
	}

	public void ShowAt(double time)
	{
		Visible = _parade.On(time);
		if (!Visible)
			return;
		var seen = Math.Max(0, _parade.Seen(time));
		var who = Math.Min((int)seen, _show.Runners.Count - 1);
		if (who != _shown)
		{
			_shown = who;
			var runner = _show.Runners[who];
			_badge.Wear(runner.Silks);
			(_name.Text, _with.Text) = (runner.Horse, runner.Mine ? $"{runner.Jockey} up, for you" : $"{runner.Jockey} up, for {runner.Stable}");
			_name.AddThemeColorOverride("font_color", runner.Mine ? Skin.BrassLight : Skin.Paper);
			_card.QueueRedraw();
		}
		// It goes and comes again between two horses.
		var part = seen - who;
		_card.Modulate = new Color(Colors.White, (float)(Mathf.SmoothStep(0.0, 0.14, part + (who == 0 ? 0.2 : 0)) * (1 - Mathf.SmoothStep(0.88, 1.0, part))));
	}
}
