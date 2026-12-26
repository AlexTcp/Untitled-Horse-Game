using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core;
using HorseGame.Core.Horses;

namespace HorseGame.Figures;

public enum HairCut { Short, Bob, Bun, Bald }

public enum Hat { None, FlatCap, Cap, Fedora, Sunhat, Helmet, Jockey }

public enum Weave { Plain, Checks, Stripes, Silks }

/// <summary>What somebody looks like and has on. Colours are HTML hex, as they show. Everybody is made up: nobody is drawn after a real person.</summary>
public sealed record Outfit
{
	public bool Woman { get; init; }

	/// <summary>Height against the model: a man of 1.77 m, a woman of 1.67.</summary>
	public float Height { get; init; } = 1;

	/// <summary>The head against the model's. That of a child is large for the rest of it.</summary>
	public float Head { get; init; } = 1;

	/// <summary>0 young to 1 old: lines and grey hair.</summary>
	public float Age { get; init; } = 0.3f;

	/// <summary>0 shaved, 0.4 not since yesterday, 1 a full beard.</summary>
	public float Beard { get; init; }
	public bool Moustache { get; init; }
	public string Skin { get; init; } = "#d3a283";
	public string Hair { get; init; } = "#4a3222";
	public string Eyes { get; init; } = "#5a4530";
	public HairCut Cut { get; init; }
	public Hat Hat { get; init; }
	public string HatColour { get; init; } = "#6d6252";

	/// <summary>The ribbon round a hat, and the tie.</summary>
	public string Band { get; init; } = "#5b1a22";
	public Weave Weave { get; init; }
	public string Shirt { get; init; } = "#e4dfd0";

	/// <summary>The second colour of a checked or striped shirt.</summary>
	public string Thread { get; init; } = "#7c2f33";
	public bool Skirt { get; init; }

	/// <summary>Trousers or skirt.</summary>
	public string Legs { get; init; } = "#3d4a63";
	public string Shoes { get; init; } = "#3a2519";
	public bool Boots { get; init; }
	public bool Vest { get; init; }
	public bool Jacket { get; init; }
	public bool Tie { get; init; }

	/// <summary>Vest or jacket.</summary>
	public string Coat { get; init; } = "#5c4c36";
	public bool Tweed { get; init; }
	public bool Gloves { get; init; }

	/// <summary>Worn on foot by a jockey, over a shirt woven as silks.</summary>
	public Silks Silks { get; init; }
}

/// <summary>
/// One person on their feet, or in a saddle. Origin on the ground between the feet, facing +Z; for the clip "mount" on the seat.
/// Whoever shows them drives them by hand with a clip and a time, or lets them play a clip by themselves.
/// </summary>
public sealed partial class Person : Node3D
{
	/// <summary>Metres a second the clips "walk" and "lead" cover, for somebody of the model's height.</summary>
	public const float WalkSpeed = 1.30f;

	/// <summary>All garments of the models. The shader knows them by their place in this list.</summary>
	private static readonly string[] Every = ["Skin", "Short", "Bob", "Bun", "Shirt", "Trousers", "Skirt", "Calves", "Shoe", "Hand", "Vest", "Jacket", "Tie", "FlatCap", "Cap", "Fedora", "Sunhat", "Helmet", "SilkCap", "Goggles"];

	private static readonly Dictionary<string, FigureModel> Models = [];
	private static readonly Shader Look = GD.Load<Shader>("res://game/Figures/person.gdshader");

	private FigureModel _model;
	private Skeleton3D _body;
	private ShaderMaterial _paint;
	private Pose _pose, _last;
	private string _clip = "stand";
	private double _clock, _fade, _fadeLength;
	private bool _plays;

	/// <summary>How fast a clip plays by itself.</summary>
	public double Rate { get; set; } = 1;

	public Outfit Outfit { get; private set; }

	public static Person Create(Outfit outfit)
	{
		var person = new Person { Name = "Person", Outfit = outfit, _model = Model(outfit), _paint = Paint(outfit) };
		person._body = person._model.Make(person._paint);
		person._body.Scale = Vector3.One * outfit.Height;
		if (outfit.Head != 1)
			person._body.SetBonePoseScale(person._model.Bone("Head"), Vector3.One * outfit.Head);
		person.AddChild(person._body);
		(person._pose, person._last) = (new Pose(person._model.Clips), new Pose(person._model.Clips));
		person.Show("stand", 0);
		return person;
	}

	/// <summary>The body with just the garments this outfit has. Everybody dressed alike shares it.</summary>
	private static FigureModel Model(Outfit o)
	{
		List<string> worn = ["Skin", "Shirt", "Shoe", "Hand"];
		if (o.Cut != HairCut.Bald)
			worn.Add(o.Cut.ToString());
		worn.AddRange(o.Skirt ? ["Skirt", "Calves"] : ["Trousers"]);
		if (o.Vest)
			worn.Add("Vest");
		if (o.Jacket)
			worn.Add("Jacket");
		if (o.Tie)
			worn.Add("Tie");
		if (o.Hat != Hat.None)
			worn.AddRange(o.Hat == Hat.Jockey ? ["SilkCap", "Goggles"] : [o.Hat.ToString()]);
		var path = o.Woman ? "res://assets/models/woman.glb" : "res://assets/models/man.glb";
		var key = path + string.Join(",", worn);
		if (!Models.TryGetValue(key, out var model))
			Models[key] = model = new FigureModel(path, [.. Every.Select(name => worn.Contains(name) ? name : "")]);
		return model;
	}

	private static ShaderMaterial Paint(Outfit o)
	{
		var paint = new ShaderMaterial { Shader = Look };
		void Colour(string name, string hex) => paint.SetShaderParameter(name, new Color(hex));
		paint.SetShaderParameter("size", o.Woman ? 0.945f : 1);
		Colour("skin", o.Skin);
		Colour("hair", o.Hair);
		Colour("eyes", o.Eyes);
		paint.SetShaderParameter("lips", Lips(o));
		Colour("shirt", o.Shirt);
		Colour("thread", o.Thread);
		paint.SetShaderParameter("weave", (int)(o.Silks != null ? Weave.Silks : o.Weave));
		Colour("legs", o.Legs);
		Colour("shoes", o.Shoes);
		Colour("coat", o.Coat);
		Colour("hat", o.HatColour);
		Colour("band", o.Band);
		paint.SetShaderParameter("beard", o.Beard);
		paint.SetShaderParameter("moustache", o.Moustache ? 0.95f : 0);
		paint.SetShaderParameter("age", o.Age);
		paint.SetShaderParameter("bald", o.Cut == HairCut.Bald ? 1 : 0);
		paint.SetShaderParameter("gloves", o.Gloves);
		paint.SetShaderParameter("boots", o.Boots);
		paint.SetShaderParameter("tweed", o.Tweed);
		paint.SetShaderParameter("covered", o.Jacket);
		if (o.Silks != null)
			Paint(paint, o.Silks);
		return paint;
	}

	private static void Paint(ShaderMaterial paint, Silks silks)
	{
		void Colour(string name, string hex) => paint.SetShaderParameter(name, new Color(hex));
		paint.SetShaderParameter("pattern", (int)silks.Pattern);
		Colour("main_colour", silks.Main);
		Colour("second_colour", silks.Second);
		paint.SetShaderParameter("sleeves", (int)silks.Sleeves);
		Colour("sleeve_main", silks.SleeveMain);
		Colour("sleeve_second", silks.SleeveSecond);
		paint.SetShaderParameter("cap", (int)silks.Cap);
		Colour("cap_main", silks.CapMain);
		Colour("cap_second", silks.CapSecond);
		Colour("hat", silks.CapMain);
	}

	/// <summary>A jockey on foot changes into other colours.</summary>
	public void Wear(Silks silks)
	{
		Outfit = Outfit with { Silks = silks };
		Paint(_paint, silks);
	}

	/// <summary>Another shirt and cap of the same cut.</summary>
	public void Wear(string shirt, string hat)
	{
		Outfit = Outfit with { Shirt = shirt, HatColour = hat };
		_paint.SetShaderParameter("shirt", new Color(shirt));
		_paint.SetShaderParameter("hat", new Color(hat));
	}

	public static Color Lips(Outfit o) => new Color(o.Skin).Lerp(new Color(o.Woman ? "a8383c" : "9a5248"), o.Woman ? 0.62f : 0.42f);

	/// <summary>A smile, from 0 to one all over the face at 1.</summary>
	public void Beam(float joy) => _paint.SetShaderParameter("joy", joy);

	/// <summary>Rain in the clothes, 0 to 1.</summary>
	public void Soak(float wet) => _paint.SetShaderParameter("wet", wet);

	/// <summary>One moment of a clip. From now on they move only when they are told to.</summary>
	public void Show(string clip, double seconds) => Show(clip, seconds, clip, seconds, 0);

	/// <summary>Something between two moments, for the change from one thing to another.</summary>
	/// <param name="share">0 the first, 1 the second.</param>
	public void Show(string from, double at, string to, double then, float share)
	{
		SetProcess(_plays = false);
		if (share < 1)
			_pose.Mix(_model.Clips[from], at);
		_pose.Mix(_model.Clips[to], then, share);
		_pose.Write(_body);
	}

	/// <summary>Turns the head out of the pose that is shown: to their left above 0, and down above 0. In radians.</summary>
	public void TurnHead(float turn, float nod)
	{
		foreach (var (bone, aside, down) in new[] { ("Chest", 0.16f, 0.0f), ("Neck", 0.36f, 0.35f), ("Head", 0.48f, 0.65f) })
		{
			_model.Turn(_pose, _model.Bone(bone), Vector3.Up, turn * aside);
			_model.Turn(_pose, _model.Bone(bone), Vector3.Right, nod * down);
		}
		_pose.Write(_body);
	}

	/// <summary>Lets them go on by themselves.</summary>
	public void Play(string clip, double blend = 0.3, double start = 0)
	{
		if (blend > 0)
			_last.CopyFrom(_pose);
		(_clip, _clock, _fade, _fadeLength) = (clip, start, blend, blend);
		SetProcess(_plays = true);
		_Process(0);
	}

	public override void _Ready() => SetProcess(_plays);

	public override void _Process(double delta)
	{
		_clock += delta * Rate;
		_fade = Math.Max(0, _fade - delta);
		_pose.Mix(_model.Clips[_clip], _clock);
		if (_fade > 0)
			_pose.Mix(_last, (float)(_fade / _fadeLength));
		_pose.Write(_body);
	}

	/// <summary>Where a bone is now, seen from this figure: "Hand.R" to put something into it.</summary>
	public Transform3D Limb(string bone)
	{
		var place = _model.Place(_pose, _model.Bone(bone));
		return new Transform3D(place.Basis, place.Origin * Outfit.Height);
	}
}
