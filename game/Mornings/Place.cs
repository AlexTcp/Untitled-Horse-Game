using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Barn;
using HorseGame.Figures;
using HorseGame.Race;
using HorseGame.Race.Scenery;

namespace HorseGame.Mornings;

/// <summary>
/// Where the scenes of the mornings are played: a world of its own, drawn into a picture that a page lays over itself. The
/// place is built once and kept; horses and people come and go with every scene.
/// </summary>
public abstract partial class Place : SubViewport
{
	private Camera3D _camera;
	private DirectionalLight3D _fill;
	private Scene _scene;

	/// <summary>Everybody who is only here for the scene that is on, and their breath.</summary>
	private Node3D _cast;
	private Vapour _vapour;
	private readonly List<Action<double>> _clocks = [];

	/// <summary>
	/// The middle of what no paper covers, in halves of the height of the picture to the right of its own middle. The scene is
	/// composed around it.
	/// </summary>
	public float Aside { get; set; }

	protected abstract Vector3 ToSun { get; }

	/// <summary>The mist of the morning, where there is any.</summary>
	protected virtual FogVolume Haze => null;

	protected Place()
	{
		(OwnWorld3D, Msaa3D, RenderTargetUpdateMode, HandleInputLocally) = (true, Msaa.Msaa4X, UpdateMode.Disabled, false);
	}

	public Camera3D Eye => _camera;

	/// <summary>Camera and the light that goes with it. Called once the place is there.</summary>
	protected void SetUp()
	{
		AddChild(_camera = new Camera3D { Name = "Camera", Near = 0.1f, Far = 1800, Current = true });
		// Where they are seen against the sun, a soft light from the camera keeps coats and colours alive.
		AddChild(_fill = new DirectionalLight3D { Name = "Fill", LightColor = new Color("fff0dc"), LightSpecular = 0.25f, LightVolumetricFogEnergy = 0, LightCullMask = RaceField.Layer, SkyMode = DirectionalLight3D.SkyModeEnum.LightOnly });
	}

	/// <summary>Clears the stage and gets ready what one card shows.</summary>
	public void Play(string card, Party party)
	{
		_cast?.QueueFree();
		AddChild(_cast = new Node3D { Name = "Cast" });
		_clocks.Clear();
		_vapour = Put(Vapour.Create(ToSun));
		_scene = Make(card, party);
		Haze?.Thin(_scene.Mist);
		foreach (var mesh in _cast.FindChildren("*", nameof(GeometryInstance3D), true, false))
			((GeometryInstance3D)mesh).Layers |= RaceField.Layer;
	}

	/// <summary>The picture is wanted, in pixels of the screen.</summary>
	public void Appear(Vector2I size, float aside)
	{
		if (Size != size)
			Size = size;
		if (RenderTargetUpdateMode != UpdateMode.Always)
			(RenderTargetUpdateMode, ProcessMode) = (UpdateMode.Always, ProcessModeEnum.Inherit);
		Aside = aside;
	}

	/// <summary>Nothing is on: nobody is about, nothing is drawn, and the picture takes no memory.</summary>
	public void Rest()
	{
		_cast?.QueueFree();
		_cast = null;
		_clocks.Clear();
		(RenderTargetUpdateMode, ProcessMode, Size) = (UpdateMode.Disabled, ProcessModeEnum.Disabled, new Vector2I(2, 2));
	}

	/// <summary>Draws a scene once, small and unseen. The first time takes much longer than any other.</summary>
	public void WarmUp(string card, Party party)
	{
		Play(card, party);
		Size = new Vector2I(192, 108);
		ShowAt(1);
		(RenderTargetUpdateMode, ProcessMode) = (UpdateMode.Once, ProcessModeEnum.Disabled);
	}

	/// <summary>Other horses live in the barn now.</summary>
	public virtual void Sync(List<Lodger> lodgers) { }

	/// <summary>The scene of a card, with everybody in it put on the stage.</summary>
	protected abstract Scene Make(string card, Party party);

	public Scene Scene => _scene;

	/// <summary>Shows the scene that is on at a moment.</summary>
	/// <param name="still">As a picture on paper instead of from the camera of the scene.</param>
	public void ShowAt(double time, bool still = false)
	{
		foreach (var act in _scene.Acts)
			act(time);
		foreach (var tell in _clocks)
			tell(time);
		_vapour.ShowAt(time);
		var view = (still ? _scene.Easel ?? _scene.Camera : _scene.Camera)(time);
		_camera.Fov = view.Fov;
		_camera.LookAtFromPosition(view.Eye, view.Target);
		_camera.RotateObjectLocal(Vector3.Up, Mathf.Atan((still ? 0 : Aside) * Mathf.Tan(Mathf.DegToRad(view.Fov) / 2)));
		_fill.Basis = _camera.Basis * new Basis(Vector3.Right, -0.35f);
		_fill.LightEnergy = _scene.Fill * Mathf.Lerp(0.42f, 0.08f, Mathf.Clamp(_camera.Basis.Z.Dot(ToSun) * 1.6f, 0, 1));
		Seen(_camera, time);
	}

	/// <summary>What is only there close to the camera.</summary>
	protected virtual void Seen(Camera3D camera, double time) { }

	/// <summary>Breath and steam of the scene.</summary>
	protected Vapour Vapour => _vapour;

	// ---- Who does what ----

	/// <summary>Puts something on the stage.</summary>
	protected T Put<T>(T node) where T : Node3D
	{
		_cast.AddChild(node);
		return node;
	}

	/// <summary>A piece of the kit.</summary>
	protected Node3D Put(string model, Transform3D at, Dictionary<string, Color> paints = null)
	{
		var piece = Kit.Piece(model).In(paints ?? []);
		piece.Transform = at;
		return Put(piece);
	}

	/// <summary>A horse that stays where it is.</summary>
	/// <param name="head">How low it carries its head and how far it looks to its left, at every moment.</param>
	protected HorseFigure Stands(Scene scene, HorseFigure horse, Transform3D at, string clip, Func<double, (float Low, float Aside)> head = null, double start = 0)
	{
		Put(horse).Transform = at;
		scene.Acts.Add(time =>
		{
			var (low, aside) = head?.Invoke(time) ?? (0, 0);
			horse.Rest(clip, time + start, low, aside);
		});
		return horse;
	}

	/// <summary>A horse that goes somewhere at a steady pace.</summary>
	/// <param name="way">Where it is once it has gone so many metres.</param>
	protected HorseFigure Goes(Scene scene, HorseFigure horse, Func<double, Transform3D> way, double pace, bool trot = false, float low = 0, double start = 0, float aside = 0)
	{
		Put(horse);
		var stride = trot ? HorseFigure.TrotStride : HorseFigure.WalkStride;
		scene.Acts.Add(time =>
		{
			var gone = start + pace * time;
			horse.Transform = way(gone);
			horse.Show(new Moment
			{
				Idle = time, Jump = HorseFigure.JumpLength, Strides = gone / stride / horse.Height, Length = (float)stride, Walk = trot ? 0 : 1, Trot = trot ? 1 : 0, Reach = low, Sit = trot ? 0 : 1,
				Turn = aside + 0.10f * Mathf.Sin((float)time * 0.9f + horse.Height * 40),
			});
			horse.Blow(trot ? 0.2f : 0.05f, (float)time);
		});
		return horse;
	}

	/// <summary>Somebody at work on one spot.</summary>
	protected Person Works(Scene scene, Outfit outfit, Transform3D at, string clip, double start = 0, double rate = 1)
	{
		var person = Put(Person.Create(outfit));
		person.Transform = at;
		scene.Acts.Add(time => person.Show(clip, start + time * rate));
		return person;
	}

	/// <summary>Somebody who goes somewhere on foot.</summary>
	/// <param name="clip">"walk", or "carry" with something heavy in the right hand.</param>
	protected Person Walks(Scene scene, Outfit outfit, Func<double, Transform3D> way, double pace, string clip = "walk", double start = 0)
	{
		var person = Put(Person.Create(outfit));
		scene.Acts.Add(time =>
		{
			person.Transform = way(pace * time);
			person.Show(clip, start + pace * time / Person.WalkSpeed / outfit.Height);
		});
		return person;
	}

	/// <summary>Somebody who walks at a horse's head with a hand on its lead.</summary>
	protected Person Leads(Scene scene, HorseFigure horse, Outfit outfit, double pace, double start = 0)
	{
		var (person, shank) = (Put(Person.Create(outfit)), Put(new Strap()));
		scene.Acts.Add(time =>
		{
			person.Transform = horse.Transform * new Transform3D(Basis.Identity, new Vector3(0.62f, 0, 1.02f));
			person.Show("lead", (start + pace * time) / Person.WalkSpeed / outfit.Height);
			shank.Span(horse.Bit(true), person.Transform * person.Limb("Hand.R").Origin, 0.05f);
		});
		return person;
	}

	/// <summary>Somebody who stands at a horse's head and holds it.</summary>
	/// <param name="left">On which side of the horse.</param>
	protected Person Holds(Scene scene, HorseFigure horse, Outfit outfit, bool left = true, float turn = 1.9f, double start = 0)
	{
		var (person, shank) = (Put(Person.Create(outfit)), Put(new Strap()));
		var side = left ? 1 : -1;
		scene.Acts.Add(time =>
		{
			person.Transform = horse.Transform * new Transform3D(new Basis(Vector3.Up, -side * turn), new Vector3(side * 0.62f, 0, 1.50f * horse.Height));
			person.Show("hold", start + time);
			shank.Span(horse.Bit(left), person.Transform * person.Limb("Hand.R").Origin, 0.06f);
		});
		return person;
	}

	/// <summary>In the cold its breath can be seen.</summary>
	/// <param name="pace">How fast it goes the way it faces: what it breathed out stays behind.</param>
	protected void Breathes(HorseFigure horse, double every = 3.4, double pace = 0, double start = 0)
	{
		// Asked for in the order of the scene: the horse has been put where it is now before.
		var now = 0.0;
		_clocks.Add(time => now = time);
		_vapour.Breath(time =>
		{
			var nose = horse.Nose;
			nose.Origin -= horse.Basis.Z * (float)(pace * (now - time));
			return nose;
		}, every, start: start);
	}

	/// <summary>Something somebody holds. It goes where the limb goes that has it.</summary>
	/// <param name="clip">What they do with it, and where it is then, seen from where they stand: X to their left, Z before them.</param>
	/// <param name="limb">"Hand.R", "Hand.L", or "Head" for a telephone.</param>
	protected static T Has<T>(Scene scene, Person person, T thing, string clip, Func<Person, Transform3D> place, string limb = "Hand.R") where T : Node3D
	{
		person.Show(clip, 0);
		var grip = person.Limb(limb).AffineInverse() * place(person);
		person.AddChild(thing);
		scene.Acts.Add(_ => thing.Transform = person.Limb(limb) * grip);
		return thing;
	}

	/// <summary>Something to read, before the chest in both hands. Its top edge leans away from the reader.</summary>
	protected static Func<Person, Transform3D> Read(float lean = 48, float up = 0) => person => new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(-lean)), (person.Limb("Hand.L").Origin + person.Limb("Hand.R").Origin) / 2 + new Vector3(0, 0.05f + up, 0.07f));

	/// <summary>A telephone at the right ear.</summary>
	protected static void Rings(Scene scene, Person person) => Has(scene, person, Stuff.Phone(), "phone", p => p.Limb("Head") * new Transform3D(new Basis(Vector3.Right, -0.42f) * new Basis(Vector3.Up, 0.25f), new Vector3(-0.096f, 0.050f, 0.045f)), "Head");

	/// <summary>A bucket that hangs from a hand, upright however the arm swings.</summary>
	protected Node3D Bucket(Scene scene, Person person, Dictionary<string, Color> paints, string limb = "Hand.R")
	{
		var bucket = Put("bucket", Transform3D.Identity, paints);
		scene.Acts.Add(_ => bucket.Transform = new Transform3D(person.Basis.Orthonormalized() * new Basis(Vector3.Up, Mathf.Pi / 2), person.Transform * person.Limb(limb).Origin + Vector3.Down * 0.475f));
		return bucket;
	}

	/// <summary>From one place to another in a straight line.</summary>
	protected static Func<double, Transform3D> Line(Vector3 from, Vector3 to)
	{
		var way = (to - from).Normalized();
		var facing = Basis.LookingAt(-way, Vector3.Up);
		return gone => new Transform3D(facing, from + way * (float)gone);
	}

	/// <summary>A place, and the way one faces there: 0 toward +Z, 90 toward +X.</summary>
	protected static Transform3D At(float x, float z, float facing = 0, float y = 0) => new(new Basis(Vector3.Up, Mathf.DegToRad(facing)), new Vector3(x, y, z));
}
