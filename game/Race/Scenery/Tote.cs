using Godot;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Scenery;

/// <summary>The board in the infield. It shows the first four and the clock, in lamps that can be read from the stand.</summary>
public sealed partial class Tote : Node3D
{
	private static readonly Color Lamp = new("ffd27a");

	private RaceShow _show;
	private readonly Label3D[] _numbers = new Label3D[4], _names = new Label3D[4];
	private Label3D _clock;

	public static Tote Create(RaceShow show, Architecture style)
	{
		var tote = new Tote { Name = "Tote", _show = show };
		tote.AddChild(Kit.Piece("tote").In(style.Furniture));
		for (var i = 0; i < 4; i++)
		{
			var y = 5.05f - i * 0.78f;
			tote.Write((i + 1).ToString(), 0.5f, new Vector3(-3.5f, y, 0.14f), new Color(Lamp, 0.55f));
			tote._numbers[i] = tote.Write("", 0.86f, new Vector3(-2.45f, y, 0.14f), Lamp);
			tote._names[i] = tote.Write("", 0.52f, new Vector3(-1.6f, y, 0.14f), Skin.Paper, HorizontalAlignment.Left);
		}
		tote._clock = tote.Write("", 0.72f, new Vector3(0, 2.02f, 0.14f), Lamp);
		return tote;
	}

	private Label3D Write(string text, float height, Vector3 at, Color color, HorizontalAlignment align = HorizontalAlignment.Center)
	{
		var label = Kit.Sign(text, Skin.DataBold, height, color, at, 64);
		(label.Shaded, label.HorizontalAlignment) = (false, align);
		AddChild(label);
		return label;
	}

	public void ShowAt(double time, RaceOrder order)
	{
		for (var i = 0; i < 4; i++)
		{
			var shown = order.Started && i < order.Runners.Length ? _show.Runners[order.Runners[i]] : null;
			Set(_numbers[i], shown?.Number.ToString() ?? "");
			Set(_names[i], shown?.Horse.ToUpperInvariant() ?? "");
		}
		var clock = Mathf.Clamp(time - _show.Recording.ClockStart, 0, _show.Result.FinalTime);
		Set(_clock, clock >= _show.Result.FinalTime ? Units.Time(clock) : $"{(int)clock / 60}:{(int)clock % 60:00}");
	}

	/// <summary>Setting a text builds it anew, so only when it is another one.</summary>
	private static void Set(Label3D label, string text)
	{
		if (label.Text != text)
			label.Text = text;
	}
}
