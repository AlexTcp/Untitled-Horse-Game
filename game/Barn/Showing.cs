using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Figures;
using HorseGame.Lighting;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Barn;

/// <summary>
/// A horse stood up on the lawn before its own barn, the way it is done for a buyer or a photographer: its groom at its head, the
/// others of the stable at their doors. Whoever looks can walk all the way round it and come closer, and it looks back.
/// </summary>
public sealed partial class Showing : SubViewport
{
	/// <summary>Where it stands. Between its tail and the barn there is room to walk round it.</summary>
	private static readonly Vector3 Spot = new(0, 0, 10.4f);

	/// <summary>Metres from the camera to the horse, and how many metres are seen from side to side when all of it is seen.</summary>
	private const float Away = 8, Wide = 4.45f;

	/// <summary>Where the camera stands at first, in radians round the horse: 0 straight before its left side, above 0 toward its tail.</summary>
	private const float First = -0.20f;

	/// <summary>How many times larger than at first things get when one comes as close as one can.</summary>
	private const float Closest = 3.6f;

	private static readonly Vector3 ToSun = Daylight.Toward(-33, 15);

	/// <summary>Its heading: before the camera it looks to the left, where the light comes from.</summary>
	private static readonly Basis Facing = new(Vector3.Up, -Mathf.Pi / 2);

	private Yard _yard;
	private HorseFigure _horse;
	private Person _groom;
	private Strap _shank;
	private Camera3D _camera;
	private DirectionalLight3D _fill;
	private CameraAttributesPractical _lens;
	private string _clip;
	private float _spirits;
	private double _time;

	// How it is looked at: where from, how high over the ground in radians, how near (0 to 1), and which place of it is in the middle.
	private float _around = First, _up = 0.045f, _near, _aroundNow = First, _upNow = 0.045f, _nearNow;
	private Vector3 _aim, _aimNow;

	/// <summary>How far the head is turned to whoever looks, and on which side of it the groom stands: 1 on its left.</summary>
	private float _turned, _side = -1, _goes = -1;

	/// <summary>The middle of all there is to see: the horse and its groom.</summary>
	private Vector3 Middle => Spot + Facing * new Vector3(0, 1.10f, 0.52f);

	public static Showing Of(Horse horse)
	{
		var (s, mine) = (Game.S, horse.Stable == SeasonState.Mine);
		var stable = s.Stables[horse.Stable];
		var others = s.Horses.Where(h => h.Stable == horse.Stable && h.Id != horse.Id).OrderBy(h => h.Id).Take(5).Select(h => new Lodger(h.Id, h.Name, h.Look, h.Off)).ToList();
		var meet = Game.Content.Meet(s.Week);
		var plan = mine ? YardPlan.Now : new YardPlan(stable.Name, stable.Silks, 6, Foliage.Of(meet.Id), Land.Of(Game.Content.Track(meet.Track).Name), Cast.Groom(Rng.Derive(s.Seed, $"people of {horse.Stable}"), stable.Silks));
		var place = new Showing { Name = "Showing", OwnWorld3D = true, Msaa3D = Msaa.Msaa4X, HandleInputLocally = false, RenderTargetUpdateMode = UpdateMode.WhenParentVisible };
		place.AddChild(place._yard = Yard.Backdrop(plan with { Stalls = 6 }, others, mist: true));
		place._yard.Clear(walk: true);
		place._yard.Haze.Thin(0.55f);
		place.AddChild(place._horse = HorseFigure.Create(horse.Look));
		place._horse.Halter(horse.Off ? new Gear { Front = new Color("f1ece0"), Hind = new Color("f1ece0") } : null);
		place._horse.Transform = new Transform3D(Facing, Spot);
		place._spirits = Words.Spirits(horse);
		place._clip = place._spirits < -0.2f ? "stand" : "alert";
		place.AddChild(place._groom = Person.Create(plan.Groom));
		place.AddChild(place._shank = new Strap());
		place._horse.Lit();
		place._groom.Lit();
		place._shank.Lit();
		place.AddChild(place._camera = new Camera3D { Name = "Camera", Near = 0.2f, Far = 600, Current = true, Attributes = place._lens = new CameraAttributesPractical { DofBlurFarEnabled = true, DofBlurFarTransition = 11, DofBlurAmount = 0.07f } });
		place.AddChild(place._fill = new DirectionalLight3D { Name = "Fill", LightColor = new Color("fff0dc"), LightSpecular = 0.25f, LightVolumetricFogEnergy = 0, LightCullMask = RaceField.Layer, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly });
		place._aim = place._aimNow = place.Middle;
		// One comes a few steps round it before one stands still.
		if (!Settings.CalmMotion)
			place._aroundNow = First - 0.55f;
		place.ShowAt(0);
		return place;
	}

	/// <summary>Walks round it, and looks at it from higher or lower: both in radians.</summary>
	public void Walk(float round, float up)
	{
		_around += round;
		_up = Mathf.Clamp(_up + up, -0.02f, 0.62f);
	}

	/// <summary>Comes closer or goes back. What is under the pointer stays there.</summary>
	/// <param name="steps">Above 0 closer.</param>
	/// <param name="at">Where the pointer is in the picture, from -1 to 1 across it and up it.</param>
	public void Come(float steps, Vector2 at)
	{
		var before = _near;
		_near = Mathf.Clamp(_near + steps * 0.16f, 0, 1);
		if (_near < before)
			_aim = Middle.Lerp(_aim, _near / before);
		else if (_near > before)
		{
			var half = Tall / 2;
			var place = _aim + _camera.Basis.X * (at.X * half * Shape / Scale(before)) + _camera.Basis.Y * (at.Y * half / Scale(before));
			_aim = place + (_aim - place) * (Scale(before) / Scale(_near));
			// Never away from the horse.
			var off = Facing.Inverse() * (_aim - Spot);
			_aim = Spot + Facing * new Vector3(Mathf.Clamp(off.X, -0.4f, 0.4f), Mathf.Clamp(off.Y, 0.2f, 1.9f), Mathf.Clamp(off.Z, -1.2f, 1.9f));
		}
	}

	/// <summary>Back to where one stood at first.</summary>
	public void Again()
	{
		_around = First + Mathf.Tau * Mathf.Round((_around - First) / Mathf.Tau);
		(_up, _near, _aim) = (0.045f, 0, Middle);
	}

	private static float Scale(float near) => Mathf.Pow(Closest, near);

	private float Shape => (float)Size.X / Size.Y;

	/// <summary>Metres from the lower to the upper edge when all of it is seen.</summary>
	private float Tall => Wide / Shape;

	public override void _Process(double delta)
	{
		_time += delta;
		var follow = Settings.CalmMotion ? 1 : 1 - Mathf.Exp(-(float)delta * 7);
		_aroundNow = Mathf.Lerp(_aroundNow, _around, follow);
		_upNow = Mathf.Lerp(_upNow, _up, follow);
		_nearNow = Mathf.Lerp(_nearNow, _near, follow);
		_aimNow = _aimNow.Lerp(_aim, follow);
		ShowAt((float)delta);
	}

	private void ShowAt(float delta)
	{
		var way = new Vector3(Mathf.Sin(_aroundNow) * Mathf.Cos(_upNow), Mathf.Sin(_upNow), Mathf.Cos(_aroundNow) * Mathf.Cos(_upNow));
		_camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(Tall / 2 / Away / Scale(_nearNow)));
		_camera.LookAtFromPosition(_aimNow + way * Away, _aimNow);
		_lens.DofBlurFarDistance = Away + Mathf.Lerp(3.2f, 1.6f, _nearNow);
		_fill.Basis = _camera.Basis * new Basis(Vector3.Right, -0.35f);
		_fill.LightEnergy = Mathf.Lerp(0.62f, 0.10f, Mathf.Clamp(_camera.Basis.Z.Dot(ToSun) * 1.6f, 0, 1));

		// It looks at whoever stands beside or before it, and after a while at something else.
		var toward = Facing.Inverse() * way;
		var seen = Mathf.Atan2(toward.X, toward.Z);
		var life = (float)_time;
		var looks = Mathf.Abs(seen) < 2.0f ? Mathf.Clamp(seen, -0.50f, 0.50f) * 0.62f : 0;
		var wanted = looks + 0.16f * Mathf.Sin(life * 0.41f) * Mathf.Sin(life * 0.17f + 1);
		_turned = delta == 0 ? wanted : Mathf.Lerp(_turned, wanted, 1 - Mathf.Exp(-delta * 1.8f));
		_horse.Rest(_clip, _time, -0.12f * _spirits, _turned, apart: 1);

		// The groom keeps out of the way: always on the far side of the head.
		if (Mathf.Abs(toward.X) > 0.22f)
			_goes = -Mathf.Sign(toward.X);
		_side = delta == 0 || Settings.CalmMotion ? _goes : Mathf.MoveToward(_side, _goes, delta * 1.5f);
		var walks = !Mathf.IsEqualApprox(_side, _goes);
		var (turn, far) = (_side * 0.62f, 1.02f);
		var place = new Vector3(Mathf.Sin(turn) * far, 0, (1.30f + 0.95f * Mathf.Cos(turn)) * _horse.Height);
		var facing = walks ? _goes * Mathf.Pi / 2 : Mathf.Pi + turn * 0.9f;
		_groom.Transform = _horse.Transform * new Transform3D(new Basis(Vector3.Up, facing), place);
		_groom.Show(walks ? "lead" : "hold", _time);
		_shank.Span(_horse.Bit(_side > 0), _groom.Transform * _groom.Limb("Hand.R").Origin, 0.07f);
		_yard.SeenFrom(_camera, Settings.CalmMotion ? 0 : _time);
	}
}

/// <summary>The large picture of a horse in its album: drag it to walk round the horse, turn the wheel to come closer.</summary>
public sealed partial class Turntable : Control
{
	/// <summary>Whether somebody has moved the picture since the game was started. From then on nobody needs telling.</summary>
	private static bool _known;

	private Showing _place;
	private Label _tip;
	private bool _held;
	private float _swing;

	/// <summary>The white edge of the print.</summary>
	private const float Edge = 9;

	public static Turntable Of(Horse horse, Vector2 size)
	{
		var table = new Turntable { Name = "Turntable", CustomMinimumSize = size, MouseDefaultCursorShape = CursorShape.Drag, TooltipText = "Drag to walk round, wheel to come closer. Click twice to step back." };
		table.AddChild(table._place = Showing.Of(horse));
		if (!_known)
			table.AddChild(table._tip = Say.Data("Drag to walk round", 16, Skin.Paper, HorizontalAlignment.Right).OverPicture().Place(1, 1, 1, 1, -200, -36, -Edge - 10, -Edge - 5));
		return table;
	}

	/// <summary>For pictures and tests: walks to a place round the horse, so many degrees, and so near.</summary>
	public void Look(float round, float up, float near, float x = 0, float y = 0)
	{
		_place.Again();
		_place.Walk(Mathf.DegToRad(round), Mathf.DegToRad(up));
		if (near > 0)
			_place.Come(near / 0.16f, new Vector2(x, y));
	}

	public override void _Ready()
	{
		Resized += Fit;
		Fit();
	}

	private void Fit()
	{
		var sharp = GetViewport() is Window window ? window.Size.Y / GetViewportRect().Size.Y : 1;
		_place.Size = (Vector2I)((Size - new Vector2(Edge, Edge) * 2) * sharp).Clamp(new Vector2(64, 64), new Vector2(4096, 4096));
		QueueRedraw();
	}

	public override void _GuiInput(InputEvent input)
	{
		switch (input)
		{
			case InputEventMouseButton { ButtonIndex: MouseButton.Left } press:
				_held = press.Pressed;
				if (press.DoubleClick)
					_place.Again();
				AcceptEvent();
				break;
			case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
				var at = (wheel.Position / Size * 2 - Vector2.One) * new Vector2(1, -1);
				_place.Come(wheel.ButtonIndex == MouseButton.WheelUp ? 1 : -1, at);
				AcceptEvent();
				break;
			case InputEventMouseMotion move when _held:
				_known = true;
				_tip?.Hide();
				_swing = -move.Relative.X / Size.X * 3.4f;
				_place.Walk(_swing, move.Relative.Y / Size.Y * 0.8f);
				AcceptEvent();
				break;
		}
	}

	public override void _Process(double delta)
	{
		// Let go in the middle of a pull, one walks on for a step.
		if (_held || Mathf.Abs(_swing) < 0.0005f)
			return;
		_swing *= Mathf.Exp(-(float)delta * 6);
		if (!Settings.CalmMotion)
			_place.Walk(_swing, 0);
	}

	public override void _Draw()
	{
		var all = new Rect2(Vector2.Zero, Size);
		DrawStyleBox(Skin.Box(new Color("fbf6ea"), 1, null, 0, 0, 7), all);
		DrawTextureRect(_place.GetTexture(), all.Grow(-Edge), false);
	}
}
