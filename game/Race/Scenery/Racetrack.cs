using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Lighting;
using HorseGame.Nature;

namespace HorseGame.Race.Scenery;

/// <summary>Everything around the horses: the courses with their rails, and the place they lie in.</summary>
public sealed partial class Racetrack : Node3D
{
	/// <summary>Grass and paving between the outermost rail and the front of the stand.</summary>
	private const float Apron = 15;

	public Oval Oval { get; private set; }
	public Land Land { get; private set; }

	/// <summary>World Z of the front of the stand.</summary>
	public float StandFront => Oval.Radius + Oval.Edge + Apron;

	/// <summary>World X of the wire.</summary>
	public float Wire { get; private set; }

	/// <summary>The way to the sun, and the light of the hour.</summary>
	public Vector3 ToSun { get; private set; }
	public Daylight Light { get; private set; }
	public TimeOfYear Year { get; private set; }

	/// <summary>Where the tote board stands: in the infield, opposite the middle of the stand.</summary>
	public Vector3 ToteAt => new(Wire - 34, 0, Oval.Radius + Oval.InnerEdge - 17);

	/// <summary>World X of the camera before the gate, when the race starts in front of the people.</summary>
	private float _gateCamera = float.MaxValue;

	/// <summary>The hands of the clock on the stand, where there is one.</summary>
	internal (List<Node3D> Minutes, List<Node3D> Hours) Clock { get; set; } = ([], []);

	/// <summary>What the clock says when the gate opens, in hours.</summary>
	private float _hour;

	/// <summary>Whoever works in the gate comes and goes with it.</summary>
	internal Node3D StartingGate => _gate;

	private Gate _gate;
	private Tote _tote;
	private Crowd _crowd;
	private Train _train;
	private CupDay _day;
	private Grass _grass;

	/// <param name="show">Without a recording there is no gate and nobody runs: a place for pictures.</param>
	public static Racetrack Create(RaceShow show)
	{
		var path = show.Path;
		var track = new Racetrack { Name = "Track", Oval = new Oval(path, show.Courses), Year = show.Year, _hour = show.Hour, Wire = (float)path.Place(path.Distance, 0).X };
		track.Land = new Land(track.Oval, track.Wire, show.Track);
		var (x, z, _) = path.Place(0, 0);
		if (z > 0)
			track._gateCamera = (float)x;
		(track.ToSun, track.Light) = Weather.Build(track, show.Sky, track.Land.Setting, show.Year, show.Rain, Wetness(show.Going));
		track.AddChild(track.Ground(show));
		track.AddChild(track._grass = Grass.Create(track, show.Going));
		Rails.Build(track, track.Oval, path);
		if (show.Recording != null)
			track.AddChild(track._gate = Gate.Create(show));
		track.AddChild(track._tote = Tote.Create(show, Architecture.Of(track.Land.Setting)));
		track._tote.Position = track.ToteAt;
		track._crowd = new Crowd(show.Rain);
		Stand.Build(track, show, track._crowd);
		if (show.Occasion >= 2)
			track.AddChild(track._day = CupDay.Create(track, show, track._crowd));
		track._crowd.Build(track);
		var planting = new Planting(track, track.ToSun, show.Track);
		track._train = Landmarks.Build(track, planting);
		planting.Build();
		return track;
	}

	/// <summary>A place on the finish line, so many metres out from the inside rail.</summary>
	public Vector3 WireAt(float d) => new(Wire, 0, Oval.Radius + d);

	/// <summary>Nobody stands right before a camera.</summary>
	public bool FreeOfCameras(float x) => Math.Abs(x - _gateCamera) > 14;

	/// <summary>Where the winner is led in: the middle of the ring, open toward the stand.</summary>
	public Vector3 WinnersCircle => new(Wire + 25, 0, Oval.Radius + Oval.InnerEdge - 12);

	/// <summary>The cup is no longer on its dais: somebody has it in their hands.</summary>
	public void GiveCup() => _day?.Give();

	/// <param name="order">Null when nobody runs.</param>
	public void ShowAt(double time, RaceOrder order, float mood)
	{
		_gate?.ShowAt(time);
		if (order != null)
			_tote.ShowAt(time, order);
		_crowd.ShowAt(time, mood);
		_train?.ShowAt(time);
		_day?.ShowAt(time);
		var hour = _hour + (float)time / 3600;
		foreach (var hand in Clock.Minutes)
			hand.Rotation = new Vector3(0, 0, -hour * Mathf.Tau);
		foreach (var hand in Clock.Hours)
			hand.Rotation = new Vector3(0, 0, -hour / 12 * Mathf.Tau);
	}

	/// <summary>What is only there close to the camera.</summary>
	public void SeenFrom(Camera3D camera, double time) => _grass.ShowAt(camera.Position, -camera.Basis.Z, time);

	/// <summary>The earth of a course, sunlit and in its shade. Every track has its own: sand by the sea, cinders in the town.</summary>
	public (Color Light, Color Dark) Soil(Surface surface) => (surface, Land.Setting) switch
	{
		(Surface.Turf, _) => (new("8a6c4a"), new("4a3724")),
		(Surface.Synthetic, _) => (new("958a7e"), new("544d46")),
		(_, Setting.Shore) => (new("d3b58c"), new("96785a")),
		(_, Setting.Town) => (new("bd9a72"), new("785a40")),
		(_, Setting.Lake) => (new("cba070"), new("83603f")),
		_ => (new("c08d62"), new("795238")),
	};

	/// <summary>Tells a shader that includes courses.gdshaderinc where everything lies, and what the grass is like.</summary>
	public void Plan(ShaderMaterial material)
	{
		material.SetShaderParameter("half_straight", Oval.Half);
		material.SetShaderParameter("radius", Oval.Radius);
		var bands = new Vector4[3];
		for (var i = 0; i < Oval.Bands.Count; i++)
		{
			var band = Oval.Bands[i];
			bands[i] = new Vector4(band.From, band.To, band.Surface switch { Surface.Dirt => 1, Surface.Turf => 2, _ => 3 }, 0);
		}
		material.SetShaderParameter("bands", bands);
		material.SetShaderParameter("chute", Oval.Chute);
		material.SetShaderParameter("chute_side", Oval.ChuteSide);
		var (half, middle) = Stand.Extent(this);
		material.SetShaderParameter("outside", new Vector2(Oval.Edge, Oval.Edge + Apron));
		material.SetShaderParameter("paved", new Vector2(middle - half - 12, Math.Max(middle + half + 12, Wire + 50)));
		Foliage.Lawn(material, Year);
	}

	private MeshInstance3D Ground(RaceShow show)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/ground.gdshader") };
		Plan(material);
		material.SetShaderParameter("dirt_map", GD.Load<Texture2D>("res://assets/textures/dirt.png"));
		material.SetShaderParameter("turf_map", GD.Load<Texture2D>("res://assets/textures/turf.png"));
		(var light, var dark) = Soil(Surface.Dirt);
		material.SetShaderParameter("dirt_light", light);
		material.SetShaderParameter("dirt_dark", dark);
		(light, dark) = Soil(Surface.Synthetic);
		material.SetShaderParameter("synthetic_light", light);
		material.SetShaderParameter("synthetic_dark", dark);
		material.SetShaderParameter("to_sun", ToSun);
		material.SetShaderParameter("wire", Wire);
		material.SetShaderParameter("wet", Wetness(show.Going));
		material.SetShaderParameter("rain", show.Rain ? 1 : 0);
		var (wild, other, bank, plots, sand) = Land.Setting switch
		{
			Setting.Shore => ("7f8a57", "a9a46e", "8a7b5c", 0f, 1f),
			Setting.Town => ("6f8552", "9a9264", "6a5a42", 0.15f, 0f),
			Setting.Lake => ("6b8f4b", "8fa35e", "8a7a55", 0.25f, 0f),
			_ => ("688d47", "8ea557", "75653f", 0.55f, 0f),
		};
		material.SetShaderParameter("wild", Foliage.Country(new Color(wild), Year));
		material.SetShaderParameter("wild_other", Foliage.Country(new Color(other), Year));
		material.SetShaderParameter("bank", new Color(bank));
		material.SetShaderParameter("plots", plots);
		material.SetShaderParameter("sand", sand);
		return new MeshInstance3D { Name = "Ground", Mesh = Land.Mesh(), MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
	}

	public static float Wetness(Going going) => going switch
	{
		Going.Good => 0.25f,
		Going.Yielding => 0.5f,
		Going.Muddy => 0.72f,
		Going.Soft or Going.Sloppy => 1,
		_ => 0,
	};
}
