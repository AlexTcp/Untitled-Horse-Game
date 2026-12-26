using System;
using Godot;
using HorseGame.Core.Racing;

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

	/// <summary>The way to the sun.</summary>
	public Vector3 ToSun { get; private set; }

	/// <summary>Where the tote board stands: in the infield, opposite the middle of the stand.</summary>
	public Vector3 ToteAt => new(Wire - 34, 0, Oval.Radius + Oval.InnerEdge - 17);

	/// <summary>World X of the camera before the gate, when the race starts in front of the people.</summary>
	private float _gateCamera = float.MaxValue;

	private Gate _gate;
	private Tote _tote;
	private Crowd _crowd;
	private Train _train;

	public static Racetrack Create(RaceShow show)
	{
		var path = show.Recording.Path;
		var track = new Racetrack { Name = "Track", Oval = new Oval(path, show.Courses), Wire = (float)path.Place(path.Distance, 0).X };
		track.Land = new Land(track.Oval, track.Wire, show.Track);
		var (x, z, _) = path.Place(0, 0);
		if (z > 0)
			track._gateCamera = (float)x;
		track.ToSun = Weather.Build(track, show.Sky, track.Land.Setting, show.Rain);
		track.AddChild(track.Ground(show));
		Rails.Build(track, track.Oval, path);
		track.AddChild(track._gate = Gate.Create(show));
		track.AddChild(track._tote = Tote.Create(show));
		track._tote.Position = track.ToteAt;
		track._crowd = new Crowd();
		Stand.Build(track, show, track._crowd);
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

	public void ShowAt(double time, RaceOrder order, float mood)
	{
		_gate.ShowAt(time);
		_tote.ShowAt(time, order);
		_crowd.ShowAt(time, mood);
		_train?.ShowAt(time);
	}

	private MeshInstance3D Ground(RaceShow show)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/ground.gdshader") };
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
		material.SetShaderParameter("wire", Wire);
		var (half, middle) = Stand.Extent(this);
		material.SetShaderParameter("outside", new Vector2(Oval.Edge, Oval.Edge + Apron));
		material.SetShaderParameter("paved", new Vector2(middle - half - 12, Math.Max(middle + half + 12, Wire + 50)));
		material.SetShaderParameter("wet", Wetness(show.Going));
		var (wild, other, bank, plots, sand) = Land.Setting switch
		{
			Setting.Shore => ("7f8a57", "a9a46e", "8a7b5c", 0f, 1f),
			Setting.Town => ("6f8552", "9a9264", "6a5a42", 0.15f, 0f),
			Setting.Lake => ("6b8f4b", "8fa35e", "8a7a55", 0.25f, 0f),
			_ => ("688d47", "8ea557", "75653f", 0.55f, 0f),
		};
		material.SetShaderParameter("wild", new Color(wild));
		material.SetShaderParameter("wild_other", new Color(other));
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
