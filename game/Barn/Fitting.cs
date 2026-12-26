using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Figures;
using HorseGame.Race;
using HorseGame.Race.Scenery;

namespace HorseGame.Barn;

/// <summary>
/// The yard a season will open in, while somebody is still choosing: the barn in their colours with its name on the gable, its
/// horses at the doors and one of them out on the lawn, and close by a rider who has the colours on. Seen by its own camera, over
/// the whole screen.
/// </summary>
public sealed partial class Fitting : Node3D
{
	private const float Fov = 30;

	/// <summary>The camera stands as high as a rider's chest.</summary>
	private const float EyeHeight = 1.32f;

	/// <summary>From the ground to the button of the cap, in metres.</summary>
	private const float Tall = 1.66f;

	/// <summary>How the rider stands when nobody turns them: a little to the side, so that a sleeve is seen, too.</summary>
	private const float Stands = -0.22f;

	private Yard _yard;
	private Camera3D _camera;
	private DirectionalLight3D _fill;
	private Person _rider, _groom;
	private HorseFigure _horse;
	private Strap _shank;
	private Node3D _boards;
	private Rect2 _free = new(478, 0, 694, 900);
	private Vector2 _screen = new(1600, 900);
	private double _time;

	/// <summary>Seconds since the rider was given other colours, and whether they have shown those from behind.</summary>
	private double _since = 60;
	private bool _shown = true;

	/// <summary>How far they are turned by hand, in radians, how much of a turn of their own they have made, and how far they look down and let their arms hang, 0 to 1.</summary>
	private float _turned, _round, _look, _down;

	public static Fitting Of(YardPlan plan, List<Lodger> horses, Outfit rider)
	{
		var it = new Fitting { Name = "Fitting" };
		it.AddChild(it._yard = Yard.Backdrop(plan, horses));
		it._yard.Clear(walk: true);
		it.AddChild(it._camera = new Camera3D { Name = "Camera", Fov = Fov, Near = 0.2f, Far = 600 });
		it.AddChild(it._rider = Person.Create(rider));
		it._rider.Lit();
		it.AddChild(it._shank = new Strap());
		it._shank.Lit();
		// It comes from the camera, onto the people and horses only.
		it.AddChild(it._fill = new DirectionalLight3D { Name = "Fill", LightColor = new Color("fff0dc"), LightEnergy = 0.12f, LightSpecular = 0.2f, LightVolumetricFogEnergy = 0, LightCullMask = RaceField.Layer, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly });
		it.LeadOut(plan, horses);
		return it;
	}

	public override void _Ready()
	{
		_camera.Current = true;
		Aim();
		Pose(0);
	}

	/// <summary>Another barn: its people and horses are here at once.</summary>
	public void Become(YardPlan plan, List<Lodger> horses)
	{
		_yard.Become(plan, horses);
		_yard.Clear(walk: true);
		_rider.Wear(plan.Silks);
		LeadOut(plan, horses);
		Aim();
		Pose(0);
	}

	/// <summary>The first horse of the barn stands out on the lawn with its groom. All have their names over the doors.</summary>
	private void LeadOut(YardPlan plan, List<Lodger> horses)
	{
		_horse?.QueueFree();
		_groom?.QueueFree();
		_boards?.QueueFree();
		AddChild(_boards = new Node3D { Name = "Boards" });
		Names = [.. horses.Select(h => h.Name)];
		for (var i = 0; i < horses.Count; i++)
		{
			const float letters = 0.21f;
			var (at, wide) = (new Vector3(_yard.X(i), 2.93f, 0.14f), Skin.Title.GetStringSize(horses[i].Name, fontSize: 64).X * letters / 64 + 0.34f);
			_boards.AddChild(new Shapes().Box(at, new Vector3(wide, 0.36f, 0.03f), new Color("8f6a2e")).Box(at + new Vector3(0, 0, 0.012f), new Vector3(wide - 0.05f, 0.31f, 0.03f), new Color("cfa765")).Stand(Vector3.Zero));
			_boards.AddChild(Kit.Sign(horses[i].Name, Skin.Title, letters, new Color("3a2417"), at + new Vector3(0, 0.005f, 0.030f), 64));
		}
		AddChild(_horse = HorseFigure.Create(horses[0].Look));
		_horse.Halter();
		_horse.Lit();
		AddChild(_groom = Person.Create(plan.Groom));
		_groom.Lit();
		_yard.Without([horses[0].Id]);
	}

	/// <summary>Other colours: on the rider, on the groom's back and on the barn. Then the rider shows them from all sides.</summary>
	public void Wear(Silks silks, string name)
	{
		_rider.Wear(silks);
		_groom.Wear(Cast.Hex(silks.Main), Cast.Hex(silks.CapMain));
		_yard.Paint(silks, name);
		(_since, _shown) = (0, false);
	}

	/// <summary>Another name on the gable.</summary>
	public void Call(Silks silks, string name) => _yard.Paint(silks, name);

	/// <summary>Somebody takes the rider by the shoulders.</summary>
	public void Turn(float by)
	{
		_turned += by;
		(_since, _shown) = (60, true);
	}

	/// <summary>Who lives here, door by door. The first is out on the lawn.</summary>
	public List<string> Names { get; private set; }

	/// <summary>Where on the screen the rider stands.</summary>
	public Rect2 Rider
	{
		get
		{
			var foot = _camera.UnprojectPosition(_rider.Position);
			var head = _camera.UnprojectPosition(_rider.Position + Vector3.Up * Tall);
			var half = (foot.Y - head.Y) * 0.19f;
			return new Rect2(head.X - half, head.Y, half * 2, foot.Y - head.Y);
		}
	}

	/// <summary>On the lawn before the hooves of the horse in front, on the screen.</summary>
	public Vector2 Before => _camera.UnprojectPosition(_horse.Position + new Vector3(0, 0, 0.9f));

	/// <summary>The part of the screen that nothing lies on.</summary>
	public void Frame(Rect2 free, Vector2 screen)
	{
		(_free, _screen) = (free, screen);
		if (IsInsideTree())
			Aim();
	}

	/// <summary>
	/// The camera is set so that the rider fills the height of the free part, at its right side, and the barn stands behind with
	/// the board on its gable below the upper edge.
	/// </summary>
	private void Aim()
	{
		var focal = _screen.Y / 2 / Mathf.Tan(Mathf.DegToRad(Fov / 2));
		var foot = _free.End.Y - _free.Size.Y * 0.045f;
		var near = _free.Size.Y * 0.655f / Tall;
		var horizon = foot - EyeHeight * near;
		var tilt = Mathf.Atan((_screen.Y / 2 - horizon) / focal);
		var far = Mathf.Min((horizon - _free.Position.Y - 26) / (4.62f - EyeHeight), 86);
		var x = (_screen.X / 2 - _free.Position.X - _free.Size.X * 0.44f) / far;
		_camera.Transform = new Transform3D(new Basis(Vector3.Right, -tilt), new Vector3(x, EyeHeight, focal / far));
		Vector3 At(float across, float scale) => new(x + (across - _screen.X / 2) / scale, 0, _camera.Position.Z - focal / scale);
		_rider.Position = At(_free.End.X - _free.Size.Y * 0.142f, near);
		_horse.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(66)), At(_free.Position.X + _free.Size.X * 0.31f, near * 0.40f));
		_fill.Basis = _camera.Basis * new Basis(Vector3.Right, -0.35f);
	}

	public override void _Process(double delta)
	{
		if (Settings.CalmMotion)
			(delta, _since, _shown) = (0, 60, true);
		_time += delta;
		_since += delta;
		Pose((float)delta);
	}

	/// <summary>How long somebody has to leave the colours alone before the rider turns round in them.</summary>
	private const double Settled = 1.1;

	private void Pose(float delta)
	{
		// First a look down at the new jacket, then once round, and a smile. Whoever tries one colour after the other sees no pose jump.
		if (_round > 0 || _since > Settled && !_shown)
		{
			_round += delta / 2.2f;
			if (_round >= 1)
				(_round, _shown) = (0, _since > Settled);
		}
		var busy = _since < Settled || _round > 0;
		_look = Mathf.MoveToward(_look, _since < Settled ? 1 : 0, delta * 3.6f);
		_down = Mathf.MoveToward(_down, busy ? 1 : 0, delta * 2.8f);
		_rider.Rotation = new Vector3(0, Stands + _turned + Mathf.Tau * Mathf.SmoothStep(0, 1, _round), 0);
		_rider.Show("hips", _time, "stand", _time, Mathf.SmoothStep(0, 1, _down));
		_rider.TurnHead(0.10f * Mathf.Sin((float)_time * 0.37f) - Stands * 0.6f, 0.44f * Mathf.SmoothStep(0, 1, _look));
		_rider.Beam(0.75f - 0.4f * _down);

		_horse.Rest("alert", _time, -0.04f, 0.10f + 0.20f * Mathf.Sin((float)_time * 0.41f) * Mathf.Sin((float)_time * 0.17f + 1), apart: 1);
		// Beyond its head, turned to it and half to us.
		_groom.Transform = _horse.Transform * new Transform3D(new Basis(Vector3.Up, -1.9f), new Vector3(0.46f, 0, 1.60f * _horse.Height));
		_groom.Show("hold", _time);
		_shank.Span(_horse.Bit(false), _groom.Transform * _groom.Limb("Hand.R").Origin, 0.06f);
		_yard.SeenFrom(_camera, _time);
	}
}
