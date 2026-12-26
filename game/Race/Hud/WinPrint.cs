using System;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>What is on the screen in the winner's circle: two dark bars while it goes on, then the picture on its mount with everything that belongs under a win photo.</summary>
public partial class WinPrint : Control
{
	private static readonly Vector2 Photo = new(870, 580);

	/// <summary>Seconds after the flash: until the print lies there, and until one can leave.</summary>
	private const double Settles = 0.75, Told = 1.1;

	private RaceShow _show;
	private Control _bars, _print, _words, _on;
	private ColorRect _dark, _white;

	/// <param name="picture">What the photographer has taken.</param>
	/// <param name="leave">The player has seen it.</param>
	public static WinPrint Create(RaceShow show, Texture2D picture, Action leave)
	{
		var over = new WinPrint { _show = show, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
		over.AddChild(over._bars = RaceHud.Bars("The winner's circle", "Click to go on"));
		over.AddChild(over._dark = new ColorRect { Color = Colors.Transparent, MouseFilter = MouseFilterEnum.Ignore }.Cover());
		over.AddChild(over._print = over.Mounted(picture));
		over.AddChild(over._white = new ColorRect { Color = Colors.Transparent, MouseFilter = MouseFilterEnum.Ignore }.Cover());
		over._on = Buttons.Primary("Continue", leave).Place(1, 1, 1, 1, -214, -78, -34, -30);
		over.AddChild(over._on);
		return over;
	}

	private Control Mounted(Texture2D picture)
	{
		var card = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
		var mount = Skin.Box(new Color("f4ecd9"), 2, new Color("cdbb95"), 1, 30, 26);
		(mount.ShadowColor, mount.ShadowSize, mount.ShadowOffset) = (new Color(0, 0, 0, 0.5f), 26, new Vector2(0, 12));
		card.AddThemeStyleboxOverride("panel", mount);
		var paper = new TextureRect { Texture = picture, CustomMinimumSize = Photo, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, MouseFilter = MouseFilterEnum.Ignore };
		// The slanting cut of the mount, which also hides the photo's own edge, and a thin line round it.
		var line = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover();
		line.Draw += () =>
		{
			line.DrawRect(new Rect2(Vector2.Zero, line.Size), new Color("e3d6b8"), false, 3.5f, true);
			line.DrawRect(new Rect2(Vector2.Zero, line.Size).Grow(6), new Color("a8864a"), false, 1.5f, true);
		};
		paper.AddChild(line);
		_words = Words();
		card.AddChild(Lay.Column(12, paper, _words));
		card.Resized += () => card.PivotOffset = card.Size / 2;
		card.Place(0.5f, 0.5f, 0.5f, 0.5f, 0, 0, 0, 0);
		(card.GrowHorizontal, card.GrowVertical) = (GrowDirection.Both, GrowDirection.Both);
		return card;
	}

	/// <summary>Who it is, which race, how far and how fast, who was up, and who came second and third.</summary>
	private Control Words()
	{
		var (runners, winner) = (_show.Result.Runners, _show.Runners[_show.Result.Runners[0].Index]);
		var parts = _show.Title.Split(", ", 2);
		var second = runners.Count > 1 ? $"Second {_show.Runners[runners[1].Index].Horse}, {(runners[1].Behind < 0.01 ? "in a dead heat" : $"beaten {Units.Margin(runners[1].Behind)}")}." : "";
		var third = runners.Count > 2 ? $" Third {_show.Runners[runners[2].Index].Horse}." : "";
		Label Small(string text) => Skin.Text(text, Skin.Data, 19, Skin.InkSoft);
		return Lay.Row(20, Badge.Of(winner.Silks, 92),
			Lay.Column(-1, Skin.Text(winner.Horse, Skin.TitleHeavy, 38, Skin.Burgundy), Small($"{parts[^1]}. {_show.Terms.Split(", purse")[0]}, {Units.Time(_show.Result.FinalTime)}."), Small(second + third)).Wide(),
			Lay.Column(-1, Skin.Text($"{winner.Jockey} up", Skin.TitleItalic, 24, Skin.Ink, HorizontalAlignment.Right), Skin.Text(winner.Stable, Skin.DataBold, 19, Skin.Ink, HorizontalAlignment.Right), Skin.Text($"{_show.Track}, week {_show.Week}, {parts[0].ToLowerInvariant()}", Skin.Data, 19, Skin.InkSoft, HorizontalAlignment.Right)));
	}

	/// <param name="after">Seconds since the flash, below 0 before it.</param>
	public void ShowAt(double after)
	{
		_bars.Visible = after < 0;
		_print.Visible = _dark.Visible = _white.Visible = after >= 0;
		_on.Visible = after >= Told;
		if (after < 0)
			return;
		// It drops onto the desk and stays a little askew.
		var down = 1 - Mathf.Pow(1 - (float)Math.Min(1, after / Settles), 3);
		_print.Scale = Vector2.One * Mathf.Lerp(1.28f, 1, down);
		_print.RotationDegrees = Mathf.Lerp(2.2f, -0.9f, down);
		_words.Modulate = new Color(Colors.White, (float)Mathf.SmoothStep(0.45, 0.95, after));
		_dark.Color = new Color(Skin.GreenDeep, 0.80f * down);
		var bright = 1 - (float)Mathf.SmoothStep(0.0, 0.55, after);
		_white.Color = new Color(1, 0.99f, 0.96f, App.Settings.CalmMotion ? bright * 0.35f : bright);
		_on.Modulate = new Color(Colors.White, (float)Mathf.SmoothStep(Told, Told + 0.3, after));
	}
}
