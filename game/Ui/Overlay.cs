using System;
using Godot;
using HorseGame.App;
using HorseGame.Audio;

namespace HorseGame.Ui;

/// <summary>A sheet laid over the page: dims what is behind it, and closes with Escape or a click beside it.</summary>
public partial class Overlay : Control
{
	private Func<Control> _build;
	private CenterContainer _middle;
	private Vector2 _size;

	/// <summary>The player has to answer: no way out by clicking beside it.</summary>
	private bool _must;

	public event Action Closed;

	/// <param name="build">Makes the content. Called again whenever the season changes while it is open.</param>
	/// <param name="size">Size of the sheet. It shrinks to fit a small window.</param>
	public static Overlay Of(Func<Control> build, Vector2 size, bool must = false) => new() { _build = build, _size = size, _must = must };

	public override void _Ready()
	{
		this.Cover();
		var dim = new ColorRect { Color = new Color(0.04f, 0.03f, 0.02f, 0.62f), MouseFilter = MouseFilterEnum.Stop }.Cover();
		dim.GuiInput += input =>
		{
			if (!_must && input is InputEventMouseButton { Pressed: true })
				Close();
		};
		AddChild(dim);
		_middle = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore }.Cover();
		AddChild(_middle);
		Rebuild();
		Resized += Fit;
		if (Settings.CalmMotion)
			return;
		Modulate = new Color(1, 1, 1, 0);
		var tween = CreateTween().SetParallel();
		tween.TweenProperty(this, "modulate:a", 1.0f, 0.12f);
	}

	public void Rebuild()
	{
		_middle.Clear();
		var sheet = _build();
		_middle.AddChild(sheet);
		Fit();
	}

	private void Fit()
	{
		if (_middle.GetChildCount() > 0 && _middle.GetChild(0) is Control sheet)
			sheet.CustomMinimumSize = new Vector2(Math.Min(_size.X, Size.X - 40), Math.Min(_size.Y, Size.Y - 40));
	}

	public override void _UnhandledKeyInput(InputEvent input)
	{
		if (!_must && input.IsActionPressed("ui_cancel"))
		{
			GetViewport().SetInputAsHandled();
			Close();
		}
	}

	public void Close()
	{
		Sound.Play("page", 0.6f);
		QueueFree();
		Closed?.Invoke();
	}
}

/// <summary>Short messages that come and go at the top of the screen.</summary>
public partial class Toasts : VBoxContainer
{
	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
		Alignment = AlignmentMode.Begin;
		AddThemeConstantOverride("separation", 6);
		this.Place(0.5f, 0, 0.5f, 0, -340, 50, 340, 300);
	}

	public void Say(string text, bool trouble = false)
	{
		var label = Skin.Text(text, Skin.BodyMedium, 18, Skin.Paper, HorizontalAlignment.Center);
		label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		label.CustomMinimumSize = new Vector2(Math.Min(640, Skin.BodyMedium.GetStringSize(text, HorizontalAlignment.Left, -1, 18).X + 6), 0);
		var strip = Lay.Panel(Skin.Box(trouble ? Skin.Burgundy : Skin.Green, 6, Skin.Brass, 1, 10, 10), label);
		strip.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
		strip.MouseFilter = MouseFilterEnum.Ignore;
		AddChild(strip);
		var tween = strip.CreateTween();
		tween.TweenInterval(1.6 + text.Length * 0.035);
		tween.TweenProperty(strip, "modulate:a", 0.0f, 0.35f);
		tween.TweenCallback(Callable.From(strip.QueueFree));
	}
}
