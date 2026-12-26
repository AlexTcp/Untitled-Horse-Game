using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Horses;

namespace HorseGame.Figures;

public enum Gait { Stand, Alert, Walk, Canter, Gallop, Stall }

/// <summary>What for: a race, one that has just been won, or the work of the mornings, for which nobody puts on white breeches.</summary>
public enum Riding { Race, Won, Work }

/// <summary>
/// One moment of a horse at work, for whoever drives a figure by hand, as the race view does. Everything in it is a plain
/// number, so any moment can be shown at any time.
/// </summary>
public struct Moment
{
	/// <summary>Strides taken so far. The part after the point is the phase of the gait.</summary>
	public double Strides;

	/// <summary>Seconds into the jump out of the gate: 0 or less while it stands in, <see cref="HorseFigure.JumpLength"/> once it is away.</summary>
	public double Jump;

	/// <summary>Seconds on a clock of its own, for standing about.</summary>
	public double Idle;

	/// <summary>Metres one stride covers on a horse of ordinary height: the feet are set to it. 0 leaves them as the clips have them.</summary>
	public float Length;

	/// <summary>1 gallops, 0 canters. A walk takes the place of both by <see cref="Walk"/>, a trot by <see cref="Trot"/>.</summary>
	public float Gallop, Walk, Trot;

	/// <summary>0 on the left lead, 1 on the right.</summary>
	public float RightLead;

	/// <summary>How far the neck goes down and out, in radians. Below 0 it comes up, as on a tired horse.</summary>
	public float Reach;

	/// <summary>The rider: 1 driving for the wire, 1 standing in the irons to pull up.</summary>
	public float Drive, Ease;

	/// <summary>1 when the rider sits down in the saddle, as on the way to the gate.</summary>
	public float Sit;

	/// <summary>And there: 1 waves to the people, 1 bends down and pats the neck.</summary>
	public float Salute, Pat;

	/// <summary>How far the horse has its head turned to its left, and how far the rider, in radians.</summary>
	public float Turn, Glance;
}

/// <summary>One horse with optional tack and rider. Origin on the ground under the middle of the barrel, facing +Z.</summary>
public partial class HorseFigure : Node3D
{
	/// <summary>Seconds the jump out of the gate takes, and how far the horse has come by then: it covers <c>4 t²</c> metres.</summary>
	public const double JumpLength = 0.8, JumpMetres = 2.56;

	/// <summary>Metres one full stride of each gait covers on a horse of ordinary height.</summary>
	public const double GallopStride = 7.1, CanterStride = 3.4, TrotStride = 2.75, WalkStride = 1.7;

	private static readonly Lazy<FigureModel> Horses = new(() => new FigureModel("res://assets/models/horse.glb", new HairFlow(), "Coat", "Hair", "Hoof", "Eye"));
	private static readonly Lazy<FigureModel> Riders = new(() => Rider("Goggle")), RidersAfter = new(() => Rider("GoggleUp"));
	private static FigureModel Rider(string goggles) => new("res://assets/models/jockey.glb", "Silk", "Cap", "Breeches", "Boot", "Skin", goggles, "Glove", "Chin");
	private static readonly string[] Tacks = ["Leather", "Steel", "Cloth", "Girth", "Blinkers", "Saddle", "Iron", "Stock", "Blanket", "Roll", "Halter", "Brass", "WrapF", "WrapH", "Flower", "Leaf"];
	private static readonly Dictionary<string, FigureModel> Worn = [];
	private static readonly (string Clip, double Stride)[] Gaits = [("gallop_left", GallopStride), ("gallop_right", GallopStride), ("canter", CanterStride), ("walk", WalkStride), ("trot", TrotStride)];
	private static readonly Lazy<Legs> Steps = new(() => new Legs(Horses.Value, Gaits));

	/// <summary>Metres each foot stands forward of its place when a horse is stood up to be seen from its left: fore left, fore right, hind left, hind right.</summary>
	private static readonly float[] StoodUp = [0.05f, -0.15f, -0.20f, 0.16f];
	private const string TackModel = "res://assets/models/tack.glb";
	private static readonly Lazy<FigureModel> Flowers = new(() => new FigureModel(TackModel, [.. Tacks.Select(name => name is "Flower" or "Leaf" ? name : "")]));

	/// <summary>What each part of the neck and the head add to a turn of the head.</summary>
	private static readonly float[] Turning = [0.10f, 0.24f, 0.32f, 0.34f];
	private static readonly Color[] Denim = [new("3a4660"), new("4a3b30"), new("2d3038"), new("57606e")];
	private static readonly Shader RiderShader = GD.Load<Shader>("res://game/Figures/rider.gdshader");
	private static readonly Shader TackShader = GD.Load<Shader>("res://game/Figures/tack.gdshader");

	private FigureModel _model;
	private Skeleton3D _horse, _rider;
	private Person _hand;
	private ShaderMaterial _coat, _tack, _silks;
	private MeshInstance3D _worn;
	private Pose _pose, _last, _riderPose;
	private int _saddle;
	private int[] _neck;

	// Playing by itself.
	private Gait _gait = Gait.Stand;
	private double _clock, _fade, _fadeLength;

	/// <summary>How tall this horse is against the model.</summary>
	public float Height { get; private set; } = 1;

	/// <summary>While it moves by itself: how far it looks to its left (above 0) or right, in radians, and how low it carries its head (see <see cref="Moment.Reach"/>).</summary>
	public float Aside { get; set; }
	public float Low { get; set; }

	public static HorseFigure Create(HorseLook look)
	{
		var figure = new HorseFigure { Name = "Horse", _model = Horses.Value, Height = (float)look.Height };
		figure._coat = Coats.Material(look);
		figure._horse = figure._model.Make(figure._coat);
		var wide = figure.Height * (1 + 0.045f * (float)look.Build);
		figure._horse.Scale = new Vector3(wide, figure.Height, figure.Height);
		figure.AddChild(figure._horse);
		figure._pose = new Pose(figure._model.Clips);
		figure._last = new Pose(figure._model.Clips);
		figure._saddle = figure._model.Bone("Saddle");
		figure._neck = [figure._model.Bone("Neck1"), figure._model.Bone("Neck2"), figure._model.Bone("Neck3"), figure._model.Bone("Head")];
		figure._clock = GD.Randf() * 7;
		figure.Play(Gait.Stand, 0);
		return figure;
	}

	/// <summary>Saddle, numbered cloth, bridle and reins, and the horse's own gear. Tacking up again changes it.</summary>
	/// <param name="number">0 for a plain cloth in the colours of the gear, as in the mornings.</param>
	public void Tack(int number, Gear gear = null)
	{
		gear ??= new Gear();
		Wear(gear, "Leather", "Steel", "Cloth", "Girth", "Saddle", "Iron", gear.Blinkers ? "Blinkers" : "");
		_tack.SetShaderParameter("numbers", ClothNumbers.Sheet);
		_tack.SetShaderParameter("cloth", gear.Hood);
		_tack.SetShaderParameter("number_colour", gear.Trim);
		_tack.SetShaderParameter("number", 0);
		if (number > 0)
			Number(number);
	}

	/// <summary>Puts another number on its cloth, and with it the colours of that number. Once tacked up.</summary>
	public void Number(int number)
	{
		var (cloth, figure) = Ui.Skin.Cloth(number);
		_tack.SetShaderParameter("cloth", cloth);
		_tack.SetShaderParameter("number_colour", figure);
		_tack.SetShaderParameter("number", number);
	}

	/// <summary>A deep saddle over a blanket and a bridle, for a pony that works at the track.</summary>
	public void Saddle(Color blanket, Color border)
	{
		Wear(new Gear(), "Leather", "Steel", "Girth", "Stock", "Blanket");
		_tack.SetShaderParameter("cloth", blanket);
		_tack.SetShaderParameter("number_colour", border);
	}

	/// <summary>A bridle and nothing else, for the walk to the paddock.</summary>
	public void Bridle(Gear gear) => Wear(gear with { Roll = null, Front = null, Hind = null }, "Leather", "Steel");

	/// <summary>A leather halter with brass, as in the barn, and the bandages if it stands in them.</summary>
	public void Halter(Gear gear = null) => Wear((gear ?? new Gear()) with { Roll = null }, "Halter", "Brass");

	private void Wear(Gear gear, params string[] pieces)
	{
		var all = pieces.Append(gear.Roll == null ? "" : "Roll").Append(gear.Front == null ? "" : "WrapF").Append(gear.Hind == null ? "" : "WrapH").ToHashSet();
		var key = string.Concat(Tacks.Select(name => all.Contains(name) ? '1' : '0'));
		if (!Worn.TryGetValue(key, out var model))
			Worn[key] = model = new FigureModel(TackModel, [.. Tacks.Select(name => all.Contains(name) ? name : "")]);
		_tack ??= new ShaderMaterial { Shader = TackShader };
		_worn?.QueueFree();
		_worn = model.Dress(_horse, _tack);
		_tack.SetShaderParameter("bridle", gear.Bridle);
		_tack.SetShaderParameter("hood", gear.Hood);
		_tack.SetShaderParameter("trim", gear.Trim);
		_tack.SetShaderParameter("roll", gear.Roll ?? Colors.White);
		_tack.SetShaderParameter("wrap_front", gear.Front ?? Colors.White);
		_tack.SetShaderParameter("wrap_hind", gear.Hind ?? Colors.White);
	}

	/// <summary>Lays a blanket of flowers over the withers, as the winner of a great race is given. Once tacked up.</summary>
	/// <returns>The flowers, to take them off again.</returns>
	public Node3D Garland(Color one, Color other, Color heart)
	{
		_tack.SetShaderParameter("flower_one", one);
		_tack.SetShaderParameter("flower_other", other);
		_tack.SetShaderParameter("flower_heart", heart);
		return Flowers.Value.Dress(_horse, _tack);
	}

	/// <summary>Puts somebody else than a jockey into the saddle.</summary>
	public void Carry(Person hand)
	{
		AddChild(_hand = hand);
		ShowIdle();
	}

	/// <summary>Adds the jockey.</summary>
	/// <param name="name">Who it is: every rider has a face.</param>
	public void Ride(Silks silks, string name = "", Riding way = Riding.Race)
	{
		// When it is over and won the goggles are up on the cap, and the rider beams.
		var won = way == Riding.Won;
		if (_rider == null)
		{
			var model = won ? RidersAfter.Value : Riders.Value;
			_silks = new ShaderMaterial { Shader = RiderShader };
			_silks.SetShaderParameter("crown", model.RestInModel(model.Bone("Head")).Origin + new Vector3(0, 0.105f, 0.044f));
			_rider = model.Make(_silks);
			_horse.AddChild(_rider);
			_riderPose = new Pose(model.Clips);
		}
		_silks.SetShaderParameter("pattern", (int)silks.Pattern);
		_silks.SetShaderParameter("main_colour", new Color(silks.Main));
		_silks.SetShaderParameter("second_colour", new Color(silks.Second));
		_silks.SetShaderParameter("sleeves", (int)silks.Sleeves);
		_silks.SetShaderParameter("sleeve_main", new Color(silks.SleeveMain));
		_silks.SetShaderParameter("sleeve_second", new Color(silks.SleeveSecond));
		_silks.SetShaderParameter("cap", (int)silks.Cap);
		_silks.SetShaderParameter("cap_main", new Color(silks.CapMain));
		_silks.SetShaderParameter("cap_second", new Color(silks.CapSecond));
		var face = Faces.Of(name);
		_silks.SetShaderParameter("skin", new Color(face.Skin));
		_silks.SetShaderParameter("hair", new Color(face.Hair));
		_silks.SetShaderParameter("eyes", new Color(face.Eyes));
		_silks.SetShaderParameter("lips", Person.Lips(face));
		_silks.SetShaderParameter("age", face.Age);
		_silks.SetShaderParameter("beard", face.Beard);
		_silks.SetShaderParameter("joy", won ? 1 : 0);
		_silks.SetShaderParameter("breeches", way == Riding.Work ? Denim[Math.Abs(name.Sum(c => c)) % Denim.Length] : new Color("e7e4de"));
		ShowIdle();
	}

	/// <summary>What kind of mud it is that sticks to them.</summary>
	public void Earth(Color mud)
	{
		foreach (var material in new[] { _coat, _tack, _silks })
			material?.SetShaderParameter("mud_colour", mud);
	}

	/// <summary>Rain in the coat and the silks, and mud thrown over both. 0 to 1 each. After tack and rider are on.</summary>
	public void Soak(float wet, float mud)
	{
		foreach (var material in new[] { _coat, _tack, _silks })
		{
			material?.SetShaderParameter("wet", wet);
			material?.SetShaderParameter("mud", mud);
		}
	}

	/// <summary>Lets the figure move by itself, as in the barn and the paddock.</summary>
	public void Play(Gait gait, double blend = 0.25)
	{
		if (blend > 0)
			_last.CopyFrom(_pose);
		(_gait, _fade, _fadeLength) = (gait, blend, blend);
		SetProcess(true);
		ShowIdle();
	}

	public override void _Process(double delta)
	{
		_clock += delta;
		_fade = Math.Max(0, _fade - delta);
		ShowIdle();
	}

	private void ShowIdle()
	{
		var (clip, rate) = _gait switch
		{
			Gait.Alert => ("alert", 1.0),
			Gait.Walk => ("walk", 1.0),
			Gait.Canter => ("canter", 1.7),
			Gait.Gallop => ("gallop_left", 2.35),
			Gait.Stall => ("stall", 1.0),
			_ => ("stand", 1.0),
		};
		_pose.Mix(_model.Clips[clip], _clock * rate);
		var before = _fade > 0 ? (float)(_fade / _fadeLength) : 0;
		if (before > 0)
			_pose.Mix(_last, before);
		// The pose it comes from has its share of these already.
		CarryHead(Low * (1 - before), Aside * (1 - before));
		_pose.Write(_horse);
		SeatHand();
		if (_rider == null)
			return;
		_riderPose.Mix(Riders.Value.Clips[_gait switch { Gait.Gallop => "ride", Gait.Canter => "easy", _ => "sit" }], _clock * rate);
		SeatRider();
	}

	/// <summary>Shows one moment of a race. From now on the figure moves only when it is told to.</summary>
	public void Show(in Moment m)
	{
		SetProcess(false);
		Take(m);
		if (m.Length > 0)
			SetFeet(m);
		_pose.Write(_horse);
		SeatHand();
		if (_rider == null)
			return;
		var rides = Riders.Value.Clips;
		_riderPose.Mix(rides["ride"], m.Strides);
		_riderPose.Mix(rides["drive"], m.Strides, m.Drive);
		_riderPose.Mix(rides["easy"], m.Strides, m.Ease);
		_riderPose.Mix(rides["post"], m.Strides, m.Trot);
		_riderPose.Mix(rides["sit"], m.Idle, Mathf.Max(m.Sit, 1 - Mathf.SmoothStep(0, 0.5f, (float)m.Jump)));
		_riderPose.Mix(rides["salute"], m.Idle, m.Salute);
		_riderPose.Mix(rides["pat"], m.Idle, m.Pat);
		if (m.Glance != 0)
		{
			var rider = Riders.Value;
			rider.Turn(_riderPose, rider.Bone("Chest"), Vector3.Up, m.Glance * 0.18f);
			rider.Turn(_riderPose, rider.Bone("Neck"), Vector3.Up, m.Glance * 0.32f);
			rider.Turn(_riderPose, rider.Bone("Head"), Vector3.Up, m.Glance * 0.50f);
		}
		SeatRider();
	}

	/// <summary>Shows it on one spot at a second of what it does there. From now on it moves only when it is told to.</summary>
	/// <param name="clip">"stand", "alert", "stall" with a hind foot resting, or "shod" with the left forefoot up in somebody's hands.</param>
	/// <param name="low">How low it carries its head, see <see cref="Moment.Reach"/>. At 1.75 it grazes.</param>
	/// <param name="aside">How far it looks to its left, in radians.</param>
	/// <param name="apart">1 stands it up as for a photographer on its left: the feet apart, so that all four legs are seen.</param>
	public void Rest(string clip, double seconds, float low = 0, float aside = 0, float apart = 0)
	{
		SetProcess(false);
		_pose.Mix(_model.Clips[clip], seconds);
		for (var leg = 0; leg < Legs.Count && apart > 0; leg++)
		{
			var (forward, high) = Steps.Value.Hoof(_pose, leg);
			Steps.Value.Lead(_pose, leg, forward + apart * StoodUp[leg], high);
		}
		CarryHead(low, aside);
		_pose.Write(_horse);
		SeatHand();
		if (_rider == null)
			return;
		_riderPose.Mix(Riders.Value.Clips["sit"], seconds);
		SeatRider();
	}

	/// <summary>Where a bone is now, in the space the figure stands in: "HoofF.L" for whoever holds that foot.</summary>
	public Transform3D Limb(string bone) => Transform * _horse.Transform * Place(_model.Bone(bone));

	/// <summary>Fills the rider's jacket with wind, 0 to 1. The time makes it flutter.</summary>
	public void Blow(float wind, float time)
	{
		_silks?.SetShaderParameter("wind", wind);
		_silks?.SetShaderParameter("flutter", time);
	}

	/// <summary>How far in front of the origin the nose is at a moment, in metres.</summary>
	public double NoseIn(in Moment m)
	{
		Take(m);
		var head = _neck[^1];
		return (Place(head) * _model.RestInModel(head).AffineInverse() * _model.Front).Z * Height;
	}

	/// <summary>Where its right eye is in the pose shown now, in the space the figure stands in.</summary>
	public Vector3 Eye => OnHead(new Vector3(-0.105f, 1.757f, 1.243f));

	/// <summary>Where a rein or a lead goes on, under the chin on the left or the right.</summary>
	public Vector3 Bit(bool left) => OnHead(new Vector3(left ? 0.055f : -0.055f, 1.488f, 1.385f));

	/// <summary>A place on its left or right hip, with Y away from the skin and Z down: there a sale sticks the number of the lot.</summary>
	public Transform3D Hip(bool left)
	{
		var (pelvis, side) = (_model.Bone("Pelvis"), left ? 1 : -1);
		var atRest = new Transform3D(new Basis(new Vector3(0, 0, -side), new Vector3(side, 0, 0), Vector3.Down), new Vector3(side * 0.24f, 1.36f, -0.47f));
		return Transform * _horse.Transform * (Place(pelvis) * _model.RestInModel(pelvis).AffineInverse() * atRest);
	}

	/// <summary>Its nostrils, with Z the way its breath goes.</summary>
	public Transform3D Nose
	{
		get
		{
			var (tip, brow) = (OnHead(_model.Front), OnHead(new Vector3(0, 1.80f, 1.20f)));
			return new Transform3D(Basis.LookingAt(brow - tip, Transform.Basis.Y), tip);
		}
	}

	private Vector3 OnHead(Vector3 atRest)
	{
		var head = _neck[^1];
		return Transform * (_horse.Transform * (Place(head) * _model.RestInModel(head).AffineInverse() * atRest));
	}

	/// <summary>
	/// How far in front of the origin a hoof stands halfway through its time on the ground, at a gallop on the left lead.
	/// The legs: fore left, fore right, hind left, hind right.
	/// </summary>
	public double Footing(int leg) => Steps.Value.Middle(_model.Clips["gallop_left"], leg) * Height;

	/// <summary>Works out the pose of the horse at a moment.</summary>
	private void Take(in Moment m)
	{
		var clips = _model.Clips;
		if (m.Jump < JumpLength)
		{
			// Whatever the horse was doing in the gate melts into the jump.
			_pose.Mix(clips["alert"], m.Idle);
			if (m.Jump > 0)
				_pose.Mix(clips["break"], m.Jump, Mathf.Min(1, (float)m.Jump / 0.12f));
		}
		else
		{
			_pose.Mix(clips["gallop_left"], m.Strides);
			_pose.Mix(clips["gallop_right"], m.Strides, m.RightLead);
			_pose.Mix(clips["canter"], m.Strides, 1 - m.Gallop);
			_pose.Mix(clips["walk"], m.Strides, m.Walk);
			_pose.Mix(clips["trot"], m.Strides, m.Trot);
		}
		CarryHead(m.Reach, m.Turn);
	}

	private void CarryHead(float reach, float turn)
	{
		_pose.Nod(_neck[0], reach * 0.45f);
		_pose.Nod(_neck[1], reach * 0.35f);
		_pose.Nod(_neck[2], reach * 0.20f);
		_pose.Nod(_neck[3], -reach * 0.55f);
		for (var i = 0; turn != 0 && i < _neck.Length; i++)
			_model.Turn(_pose, _neck[i], Vector3.Up, turn * Turning[i]);
	}

	/// <summary>Leads the hooves to where a stride of this length has them.</summary>
	private void SetFeet(in Moment m)
	{
		var (clips, legs) = (_model.Clips, Steps.Value);
		if (m.Jump < JumpLength)
		{
			// The jump ends in a full stretched stride. When the next one is shorter, the feet draw together on the way down.
			var gather = Mathf.SmoothStep(0.45f, (float)JumpLength, (float)m.Jump);
			for (var leg = 0; gather > 0 && leg < Legs.Count; leg++)
			{
				var (now, high) = legs.Hoof(_pose, leg);
				var shift = legs.Step(clips["gallop_left"], leg, 0, m.Length / (float)GallopStride).Forward - legs.Step(clips["gallop_left"], leg, 0, 1).Forward;
				legs.Lead(_pose, leg, now + shift * gather, high);
			}
			return;
		}
		var bounds = (1 - m.Walk) * (1 - m.Trot);
		Span<float> weights = [(1 - m.RightLead) * m.Gallop * bounds, m.RightLead * m.Gallop * bounds, (1 - m.Gallop) * bounds, m.Walk * (1 - m.Trot), m.Trot];
		for (var leg = 0; leg < Legs.Count; leg++)
		{
			var (forward, high) = (0f, 0f);
			for (var i = 0; i < Gaits.Length; i++)
				if (weights[i] > 0)
				{
					var step = legs.Step(clips[Gaits[i].Clip], leg, m.Strides, m.Length / (float)Gaits[i].Stride);
					(forward, high) = (forward + step.Forward * weights[i], high + step.High * weights[i]);
				}
			legs.Lead(_pose, leg, forward, high);
		}
	}

	private void SeatHand()
	{
		if (_hand == null)
			return;
		// They keep their own size on a small horse.
		var seat = Place(_saddle);
		_hand.Transform = new Transform3D(seat.Basis, _horse.Scale * seat.Origin);
	}

	private void SeatRider()
	{
		_rider.Transform = Place(_saddle);
		_riderPose.Write(_rider);
	}

	/// <summary>Where a bone is in the pose shown now, before the horse's own size.</summary>
	private Transform3D Place(int bone) => _model.Place(_pose, bone);
}
