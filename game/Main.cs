using System;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Barn;
using HorseGame.Dev;
using HorseGame.Screens;
using HorseGame.Ui;

namespace HorseGame;

/// <summary>Entry point: one screen at a time, with a short fade between them.</summary>
public partial class Main : Control
{
	private static Main _it;
	private Control _screen;
	private ColorRect _curtain;
	private Tween _fade;
	private bool _changing;

	public override void _Ready()
	{
		_it = this;
		this.Cover();
		Theme = Theming.Make();
		GetTree().Root.MinSize = new Vector2I(960, 540);
		AddChild(new Sound());
		AddChild(new Studio());
		AddChild(new Press());
		Settings.Load();
		_curtain = new ColorRect { Color = Skin.GreenDeep, MouseFilter = MouseFilterEnum.Ignore, ZIndex = 100 }.Cover();
		AddChild(_curtain);
		Put(Demo.Start() ?? new TitleScreen());
		Fade(0);
	}

	/// <summary>Leaves the present screen for another.</summary>
	public static void Go(Control screen) => _it.Change(() => _it.Put(screen));

	/// <summary>Changes something big in the dark: the curtain falls, the change, the curtain rises.</summary>
	public static void Cut(Action change) => _it.Change(change);

	private async void Change(Action change)
	{
		if (_changing)
			return;
		_changing = true;
		_curtain.MouseFilter = MouseFilterEnum.Stop;
		await ToSignal(Fade(1), Tween.SignalName.Finished);
		change();
		// What the old screen still asked for was dropped. The new one may ask at once.
		_changing = false;
		// The first picture of something new takes longest. It is over before the light comes back.
		for (var i = 0; i < 3; i++)
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		if (_changing)
			return;
		_curtain.MouseFilter = MouseFilterEnum.Ignore;
		Fade(0);
	}

	/// <summary>For pictures: jumps to a page in the middle of some season, in the words of <see cref="Demo"/>.</summary>
	public void Stage(string words)
	{
		Put(Demo.Start(words.Split(' ')));
		_curtain.Color = new Color(_curtain.Color, 0);
	}

	private void Put(Control screen)
	{
		if (_screen != null)
		{
			RemoveChild(_screen);
			_screen.QueueFree();
		}
		_screen = screen;
		screen.Name = screen.GetType().Name;
		AddChild(screen);
		MoveChild(_curtain, -1);
	}

	private Tween Fade(float to)
	{
		_fade?.Kill();
		_fade = CreateTween();
		_fade.TweenProperty(_curtain, "color:a", to, Settings.CalmMotion ? 0.01 : 0.22);
		return _fade;
	}

	public override void _Notification(int what)
	{
		if (what == NotificationWMCloseRequest)
			Game.Save();
	}
}
