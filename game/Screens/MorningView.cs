using System;
using System.Collections.Generic;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Mornings;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// A card has been played, and for a few seconds the page cuts to the horse doing it: the print on the card grows, comes to
/// life and covers the yard. A click, a key or the next card ends it, and nothing in the game waits for it.
/// </summary>
public sealed partial class MorningView : Control
{
	/// <summary>Seconds it takes to open and to go, and how long a click may still be the one that played the card.</summary>
	private const double Opens = 0.38, Goes = 0.30, Deaf = 0.28;

	public BarnPage Page;

	private Place _place;
	private readonly TextureRect _shade;
	private Rect2 _from;
	private Texture2D _print;
	private double _time, _left;
	private int _heard;
	private bool _alone;

	public MorningView()
	{
		(MouseFilter, Visible) = (MouseFilterEnum.Ignore, false);
		AddChild((_shade = BarnPage.Shade(false)).Place(0, 1, 1, 1, 0, -258, 0, 0));
	}

	/// <summary>A scene is on, and is not on its way out yet.</summary>
	public bool On { get; private set; }

	/// <summary>How far the hand of cards is up, 0 to 1: the picture is darker under it.</summary>
	public float Hand { set => _shade.Modulate = new Color(1, 1, 1, Mathf.Lerp(0.45f, 1, value)); }

	/// <summary>Shows what a card looks like when it is done.</summary>
	/// <param name="from">Where the print on the card was, on the whole screen.</param>
	public void Open(Stage stage, string card, List<int> horses, Rect2 from)
	{
		End();
		_place = stage.Set(card, horses);
		_print = Prints.Of(card);
		(_from, _time, _heard, _left, _alone, On) = (new Rect2(from.Position - GlobalPosition, from.Size), 0, 0, Goes, false, true);
		(MouseFilter, Visible, Modulate) = (MouseFilterEnum.Stop, true, Colors.White);
		_Process(0);
	}

	/// <summary>Back to the yard. Does nothing when no scene is on.</summary>
	public void Close()
	{
		if (!On)
			return;
		(On, MouseFilter) = (false, MouseFilterEnum.Ignore);
		Alone(false);
		if (Settings.CalmMotion)
			End();
	}

	/// <summary>The stage is empty again.</summary>
	private void End()
	{
		if (_place == null)
			return;
		_place.Rest();
		(_place, On, Visible, MouseFilter) = (null, false, false, MouseFilterEnum.Ignore);
		Alone(false);
	}

	/// <summary>The yard is not seen while the picture covers it all, and need not be drawn.</summary>
	private void Alone(bool alone)
	{
		if (_alone == alone)
			return;
		_alone = alone;
		Page.Frame.Away(alone);
	}

	public override void _ExitTree()
	{
		// The page is being left. Whatever comes next says itself what is seen behind it.
		_alone = false;
		End();
	}

	/// <summary>How far it is open, 0 to 1.</summary>
	private float Wide => Settings.CalmMotion ? 1 : 1 - Mathf.Pow(1 - (float)Math.Clamp(_time / Opens, 0, 1), 3);

	public override void _Process(double delta)
	{
		if (_place == null)
			return;
		_time += Math.Min(delta, 0.1);
		var screen = GetViewportRect().Size;
		_place.Appear(GetWindow().Size, 2 * BarnPage.Free(screen).GetCenter().X / screen.Y - screen.X / screen.Y);
		_place.ShowAt(_time);
		if (On)
		{
			var scene = _place.Scene;
			for (; _heard < scene.Cues.Count && scene.Cues[_heard].At <= _time; _heard++)
				Sound.Play(scene.Cues[_heard].Sound, scene.Cues[_heard].Volume);
			if (scene.Hooves > 0)
				Sound.Race(scene.Hooves * 0.8f, 0, scene.Ground);
			if (_time >= Opens)
				Alone(true);
			if (_time >= scene.Seconds)
				Close();
		}
		else if ((_left -= delta) <= 0)
			End();
		else
			Modulate = new Color(1, 1, 1, Mathf.SmoothStep(0, 1, (float)(_left / Goes)));
		QueueRedraw();
	}

	public override void _Draw()
	{
		if (_place == null)
			return;
		var (open, screen) = (Wide, GetViewportRect().Size);
		var whole = new Rect2(-GlobalPosition, screen);
		var rect = new Rect2(_from.Position.Lerp(whole.Position, open), _from.Size.Lerp(whole.Size, open));
		var picture = _place.GetTexture();
		var full = picture.GetSize();
		// At first only the middle of the scene is seen, as much as there is room for.
		var high = Mathf.Lerp(0.86f, 1, open);
		var wide = Mathf.Min(1, high * rect.Size.X / rect.Size.Y * full.Y / full.X);
		var middle = Mathf.Clamp(Mathf.Lerp(BarnPage.Free(screen).GetCenter().X / screen.X, 0.5f, open), wide / 2, 1 - wide / 2);
		if (open < 1)
		{
			var edge = 10 * (1 - open) + 1.5f;
			DrawStyleBox(Skin.Box(Skin.Paper, 7, Skin.Brass, 1, 0, (int)(22 * (1 - open)) + 4), rect.Grow(edge));
		}
		DrawTextureRectRegion(picture, rect, new Rect2((middle - wide / 2) * full.X, (1 - high) / 2 * full.Y, wide * full.X, high * full.Y));
		if (open < 0.8f && _print != null)
			DrawTextureRect(_print, rect, false, new Color(1, 1, 1, 1 - Mathf.SmoothStep(0.1f, 0.8f, open)));
	}

	public override void _GuiInput(InputEvent input)
	{
		if (input is not InputEventMouseButton { Pressed: true })
			return;
		AcceptEvent();
		if (_time > Deaf)
			Close();
	}
}
