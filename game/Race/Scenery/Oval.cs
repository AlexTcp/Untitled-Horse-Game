using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Racing;

namespace HorseGame.Race.Scenery;

/// <summary>One of the courses, as a band round the oval. Metres out from the inside rail of the course being raced on.</summary>
public readonly record struct Band(Surface Surface, float From, float To);

/// <summary>
/// The ground plan. The course of the race lies exactly where the recording has it. The track's other courses lie inside
/// and outside it, the longest outermost, all with the same straights, so that one distance describes any place on them.
/// </summary>
public sealed class Oval
{
	/// <summary>Grass between two courses, with a rail on either side.</summary>
	private const float Between = 7;

	/// <summary>Half the length of a straight, and the radius of the inside rail on the turns.</summary>
	public float Half { get; }
	public float Radius { get; }
	public float Width { get; }
	public IReadOnlyList<Band> Bands { get; }

	/// <summary>Outer edge of the outermost course.</summary>
	public float Edge => Bands.Max(b => b.To);

	/// <summary>Inner edge of the innermost course.</summary>
	public float InnerEdge => Bands.Min(b => b.From);

	/// <summary>Length of the chute with some room behind the gate, or 0.</summary>
	public float Chute { get; }

	/// <summary>1 when the chute leads into the backstretch, -1 when it leads into the home stretch: the same place turned half round.</summary>
	public int ChuteSide { get; }

	public Oval(RacePath path, IReadOnlyList<Course> courses)
	{
		var raced = path.Course;
		(Half, Radius, Width) = ((float)raced.Straight / 2, (float)raced.TurnRadius, (float)raced.Width);
		Chute = path.Chute > 0 ? (float)path.Chute + 34 : 0;
		ChuteSide = path.Place(0, 0).Z < 0 ? 1 : -1;
		var bands = new List<Band> { new(raced.Surface, 0, Width) };
		var order = courses.OrderByDescending(c => c.Furlongs).ToList();
		var own = order.FindIndex(c => c.Surface == raced.Surface);
		for (var i = own - 1; i >= 0; i--)
			bands.Add(new Band(order[i].Surface, bands.Max(b => b.To) + Between, bands.Max(b => b.To) + Between + (float)order[i].Width));
		for (var i = own + 1; i < order.Count; i++)
			bands.Add(new Band(order[i].Surface, bands.Min(b => b.From) - Between - (float)order[i].Width, bands.Min(b => b.From) - Between));
		Bands = bands;
	}

	/// <summary>A walking ring: one path round two straights.</summary>
	/// <param name="half">Half the length of a straight.</param>
	/// <param name="radius">Of the inner edge of the path at both ends.</param>
	public Oval(float half, float radius, float width)
	{
		(Half, Radius, Width, ChuteSide) = (half, radius, width, 1);
		Bands = [new Band(Surface.Dirt, 0, width)];
	}

	/// <summary>Tells a shader that includes courses.gdshaderinc where the courses lie.</summary>
	public void Plan(ShaderMaterial material)
	{
		material.SetShaderParameter("half_straight", Half);
		material.SetShaderParameter("radius", Radius);
		var bands = new Vector4[3];
		for (var i = 0; i < Bands.Count; i++)
			bands[i] = new Vector4(Bands[i].From, Bands[i].To, Bands[i].Surface switch { Surface.Dirt => 1, Surface.Turf => 2, _ => 3 }, 0);
		material.SetShaderParameter("bands", bands);
		material.SetShaderParameter("chute", Chute);
		material.SetShaderParameter("chute_side", ChuteSide);
	}

	/// <summary>Length of the line that runs <paramref name="d"/> metres out from the inside rail.</summary>
	public float Lap(float d) => 4 * Half + Mathf.Tau * (Radius + d);

	/// <summary>
	/// A place on that line, <paramref name="u"/> metres on from the top of the home straight. The axes: X the way the
	/// horses run, Z outward.
	/// </summary>
	public Transform3D At(float u, float d)
	{
		var radius = Radius + d;
		var turn = Mathf.Pi * radius;
		u = Mathf.PosMod(u, Lap(d));
		if (u < 2 * Half)
			return Frame(new Vector3(u - Half, 0, radius), 0);
		u -= 2 * Half;
		if (u < turn)
			return Bend(Half, radius, u / radius);
		u -= turn;
		if (u < 2 * Half)
			return Frame(new Vector3(Half - u, 0, -radius), Mathf.Pi);
		return Bend(-Half, radius, Mathf.Pi + (u - 2 * Half) / radius);
	}

	private static Transform3D Bend(float x, float radius, float heading) => Frame(new Vector3(x + radius * Mathf.Sin(heading), 0, radius * Mathf.Cos(heading)), heading);

	private static Transform3D Frame(Vector3 at, float heading) => new(new Basis(Vector3.Up, heading), at);

	/// <summary>How far out from the inside rail a place in the world is. Below 0 is the infield.</summary>
	public float Out(float x, float z) => new Vector2(Math.Max(Math.Abs(x) - Half, 0), z).Length() - Radius;

	/// <summary>Whether the chute lies here.</summary>
	public bool InChute(Vector3 at, float margin = 0)
	{
		at *= ChuteSide;
		return Chute > 0 && at.X > Half && at.X < Half + Chute + margin && at.Z < -Radius + margin && at.Z > -Radius - Width - margin;
	}
}
