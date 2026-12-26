using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Race.Scenery;

namespace HorseGame.Race;

/// <summary>
/// What the hooves do to the ground. Every step leaves its mark, throws up earth that stays where it falls, and on a dry
/// track dust that hangs in the sun for some seconds. All steps of the race are known, so all of it is put down once; the
/// shaders show each step from its moment on. Nothing is lost by a pause, a seek or a different speed.
/// </summary>
public sealed partial class Kickback : Node3D
{
	/// <summary>Marks and clods are kept in stretches of the course, so that whatever is out of view costs nothing.</summary>
	private const double Stretch = 36;

	/// <summary>Dust is kept by when it flies: seconds to a bundle, and how long the last of it can be seen.</summary>
	private const double Bundle = 3, Hangs = 4.6;

	/// <summary>Side of a mark on the ground, in metres. The picture of it is half a metre wide.</summary>
	private const float Mark = 0.62f;

	private readonly List<ShaderMaterial> _painted = [];
	private readonly List<(double From, double To, Node3D Dust)> _dust = [];

	public static Kickback Create(RaceShow show, RaceField field, Racetrack track)
	{
		var kickback = new Kickback { Name = "Kickback" };
		var (surface, wet) = (show.Recording.Path.Course.Surface, Racetrack.Wetness(show.Going));
		var turf = surface == Surface.Turf;
		var soil = track.Soil(surface);
		var steps = Enumerable.Range(0, field.Now.Length).SelectMany(field.Steps).ToList();

		var marks = kickback.Painted("prints");
		marks.SetShaderParameter("prints", GD.Load<Texture2D>("res://assets/textures/prints.png"));
		marks.SetShaderParameter("on_turf", turf);
		marks.SetShaderParameter("light", soil.Light);
		marks.SetShaderParameter("dark", soil.Dark);
		marks.SetShaderParameter("wet", wet);
		marks.RenderPriority = -2;
		var clods = kickback.Painted("clods");
		clods.SetShaderParameter("light", soil.Light);
		clods.SetShaderParameter("dark", soil.Dark);
		clods.SetShaderParameter("sods", turf ? 0.55f : 0);
		clods.SetShaderParameter("size", surface switch { Surface.Turf => 1.1f + 0.4f * wet, Surface.Dirt => 1f, _ => 0.6f });
		clods.SetShaderParameter("wet", wet);
		var (mark, clod) = (new PlaneMesh { Size = new Vector2(Mark, Mark) }, Clods());
		foreach (var stretch in steps.Where(s => s.Speed > 2.2f).GroupBy(s => (int)Math.Floor(s.Along / Stretch)))
		{
			kickback.Lay(mark, marks, [.. stretch], field, s => s.Down, 70);
			kickback.Lay(clod, clods, [.. stretch.Where(s => Force(s) > 0.05f)], field, s => s.Off, 46);
		}

		// Dry dirt smokes, turf hardly does, and a wet track makes spray.
		var dry = 1 - Mathf.SmoothStep(0.1f, 0.5f, wet);
		var spray = Mathf.SmoothStep(0.55f, 1, wet);
		var dust = kickback.Painted("puffs");
		dust.SetShaderParameter("puffs", GD.Load<Texture2D>("res://assets/textures/puffs.png"));
		dust.SetShaderParameter("earth", soil.Dark.Lerp(soil.Light, 0.75f).Lerp(new Color("a9aaa4"), 0.75f * spray));
		dust.SetShaderParameter("dust", soil.Light.Lerp(new Color("e6dac6"), 0.62f).Lerp(new Color("c3c8c8"), spray));
		dust.SetShaderParameter("burst", (surface switch { Surface.Dirt => 1.25f, Surface.Turf => 0.35f, _ => 0.6f }) * Mathf.Max(0.5f, dry) + 0.35f * spray);
		dust.SetShaderParameter("hanging", (surface switch { Surface.Dirt => 0.23f, Surface.Turf => 0.01f, _ => 0.06f }) * dry + 0.08f * spray);
		dust.SetShaderParameter("to_sun", track.ToSun);
		dust.SetShaderParameter("sun", track.Light.Sun);
		dust.SetShaderParameter("strength", track.Light.Strength);
		dust.SetShaderParameter("shade", track.Light.Middle.Lerp(new Color("e6dccb"), 0.5f));
		dust.SetShaderParameter("shade_strength", track.Light.Shade * 0.85f);
		dust.RenderPriority = 1;
		if (wet > 0.6f)
		{
			var splash = kickback.Painted("splash");
			splash.SetShaderParameter("splash", GD.Load<Texture2D>("res://assets/textures/splash.png"));
			splash.SetShaderParameter("water", track.Light.Horizon.Lerp(new Color("ffffff"), 0.35f));
			splash.SetShaderParameter("earth", turf ? soil.Dark.Lerp(new Color("6f7a55"), 0.5f) : soil.Dark.Lerp(soil.Light, 0.35f));
			splash.SetShaderParameter("size", (turf ? 0.55f : 1) * wet);
			var crown = Sheets(2);
			foreach (var bundle in steps.Where(s => Force(s) > 0.05f).GroupBy(s => (int)Math.Floor(s.Down / Bundle)))
				kickback._dust.Add((bundle.Key * Bundle, (bundle.Key + 1) * Bundle + 1, kickback.Lay(crown, splash, [.. bundle], field, s => s.Down, 0)));
		}
		var puff = Sheets(4);
		foreach (var bundle in steps.Where(s => Force(s) > 0.05f).GroupBy(s => (int)Math.Floor(s.Off / Bundle)))
			kickback._dust.Add((bundle.Key * Bundle, (bundle.Key + 1) * Bundle + Hangs, kickback.Lay(puff, dust, [.. bundle], field, s => s.Off, 0)));
		return kickback;
	}

	/// <summary>How hard a hoof digs in: it takes speed. The hind feet push, the fore feet carry.</summary>
	private static float Force(in Footfall step) => Mathf.Clamp((step.Speed - 5) / 11, 0, 1) * (step.Fore ? 0.7f : 1);

	private ShaderMaterial Painted(string shader)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/Race/Scenery/{shader}.gdshader") };
		_painted.Add(material);
		return material;
	}

	/// <summary>One copy of a mesh for each step, its Z the way the horse ran. The shader gets when, how hard, a number of its own and whether it is a forefoot.</summary>
	private MultiMeshInstance3D Lay(Mesh mesh, Material material, List<Footfall> steps, RaceField field, Func<Footfall, double> when, float seen)
	{
		if (steps.Count == 0)
			return null;
		var middle = field.Ground(steps[steps.Count / 2].Along, steps[steps.Count / 2].Across).Origin;
		var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = steps.Count };
		for (var i = 0; i < steps.Count; i++)
		{
			var step = steps[i];
			var place = field.Ground(step.Along, step.Across);
			many.SetInstanceTransform(i, new Transform3D(place.Basis * new Basis(Vector3.Up, -step.Drift), place.Origin - middle));
			many.SetInstanceCustomData(i, new Color((float)when(step), Force(step), Mathf.PosMod((float)(step.Down * 7.31 + step.Runner * 0.377), 1), step.Fore ? 1 : 0));
		}
		var laid = new MultiMeshInstance3D { Multimesh = many, Position = middle, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, ExtraCullMargin = 4, VisibilityRangeEnd = seen > 0 ? seen + (float)Stretch : 0 };
		AddChild(laid);
		return laid;
	}

	/// <summary>A handful of earth, each piece with three random numbers for the shader.</summary>
	private static ArrayMesh Clods()
	{
		var rng = Core.Rng.Stream(0, "clods");
		var clods = new Shapes();
		for (var i = 0; i < 13; i++)
			clods.Ball(Vector3.Zero, new Vector3(0.034f, 0.024f, 0.040f), new Color((float)rng.Next(), (float)rng.Next(), (float)rng.Next()), 5, 3);
		return clods.Build(thin: false);
	}

	/// <summary>Sheets for the shader to put somewhere, with random numbers for colours. The first has an alpha of 0: with dust it is the quick burst of earth, the others are the clouds that stay.</summary>
	private static ArrayMesh Sheets(int count)
	{
		var rng = Core.Rng.Stream(0, "puffs");
		var sheets = new Shapes();
		for (var i = 0; i < count; i++)
			sheets.Quad(new Color((float)rng.Next(), (float)rng.Next(), (float)rng.Next(), i == 0 ? 0 : 1));
		return sheets.Build(thin: false);
	}

	public void ShowAt(double time)
	{
		foreach (var material in _painted)
			material.SetShaderParameter("now", (float)time);
		foreach (var (from, to, dust) in _dust)
			if (dust != null)
				dust.Visible = time > from && time < to;
	}
}
