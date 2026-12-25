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
	}

	/// <summary>Leaves the present screen for another.</summary>
	public static void Go(Control screen) => _it.Change(screen);

	private async void Change(Control next)
	{
		if (_changing)
			return;
		_changing = true;
		_curtain.MouseFilter = MouseFilterEnum.Stop;
		if (_screen != null)
			await ToSignal(Fade(1), Tween.SignalName.Finished);
		Put(next);
		_changing = false;
	}

	/// <summary>For pictures: jumps to a page in the middle of some season, in the words of <see cref="Demo"/>.</summary>
	public void Stage(string words) => Put(Demo.Start(words.Split(' ')));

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
		_curtain.MouseFilter = MouseFilterEnum.Ignore;
		Fade(0);
	}

	private Tween Fade(float to)
	{
		var tween = CreateTween();
		tween.TweenProperty(_curtain, "color:a", to, Settings.CalmMotion ? 0.01 : 0.22);
		return tween;
	}

	public override void _Notification(int what)
	{
		if (what == NotificationWMCloseRequest)
			Game.Save();
	}
}
