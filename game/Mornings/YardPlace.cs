using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Barn;
using HorseGame.Figures;
using HorseGame.Lighting;
using HorseGame.Race;

namespace HorseGame.Mornings;

/// <summary>The yard of the stable with the first sun on it: where horses are looked after, shod, washed and turned out.</summary>
public sealed partial class YardPlace : Place
{
	/// <summary>Stalls of the row that are there: more are never seen at once.</summary>
	private int Doors { get; init; } = 6;

	private Yard _yard;

	protected override Vector3 ToSun => Daylight.Toward(-33, 15);
	protected override FogVolume Haze => _yard.Haze;

	public static YardPlace Of(YardPlan plan, List<Lodger> lodgers, int doors = 6)
	{
		var place = new YardPlace { Name = "YardPlace", Doors = doors };
		place.AddChild(place._yard = Yard.Backdrop(plan with { Stalls = doors }, [.. lodgers.Take(doors - 1)], mist: true));
		place.SetUp();
		return place;
	}

	protected override void Seen(Camera3D camera, double time) => _yard.SeenFrom(camera, time);

	public override void Sync(List<Lodger> lodgers) => _yard.Sync(Doors, [.. lodgers.Take(Doors - 1)]);

	private static Vector3 V(double x, double y, double z) => new((float)x, (float)y, (float)z);

	private static float Sway(double time, double often, double much, double start = 0) => (float)(much * Math.Sin(time * often + start));

	/// <summary>A horse of the party in one of the stalls, looking out over the door.</summary>
	private HorseFigure InStall(Scene scene, Party party, int horse, int door, Func<double, (float Low, float Aside)> head, string clip = "stall", float turn = 0)
	{
		var figure = Stands(scene, party.InHand(horse), At(_yard.X(door), -0.86f, turn, 0.05f), clip, head, horse * 1.7);
		Breathes(figure, 3.6 + horse * 0.35, start: horse * 0.8);
		return figure;
	}

	/// <summary>A row of bales to sit on, or to put things on.</summary>
	private void Bales(params (float X, float Z, float Turn, float Up)[] places)
	{
		foreach (var (x, z, turn, up) in places)
		{
			var at = At(x, z, turn, up);
			at.Basis = at.Basis.Scaled(Vector3.One * 1.12f);
			Put("hay_bale", at, _yard.Colours);
		}
	}

	private Node3D Put(Node3D thing, Transform3D at)
	{
		thing.Transform = at;
		return Put<Node3D>(thing);
	}

	/// <summary>Water out of a hose, from one place to another.</summary>
	private void Jet(Scene scene, Func<Vector3> from, Func<Vector3> to)
	{
		var water = new StandardMaterial3D { AlbedoColor = new Color(0.90f, 0.96f, 1, 0.50f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, MetallicSpecular = 0.9f, EmissionEnabled = true, Emission = new Color("cfe0ea"), EmissionEnergyMultiplier = 0.35f };
		var jet = Put(new Cord(0.012f, Colors.White) { MaterialOverride = water, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		scene.Acts.Add(_ =>
		{
			var (a, b) = (from(), to());
			jet.Run([a, a.Lerp(b, 0.34f) + Vector3.Up * 0.055f, a.Lerp(b, 0.68f) + Vector3.Up * 0.050f, b]);
		});
		Vapour.Steam(_ => new Transform3D(Basis.Identity, to()), new Vector3(0.16f, 0.30f, 0.16f), 9, 0.15f, -0.10f, 0.34f, 0.5);
	}

	/// <summary>A soft pipe that hangs from a hand to the ground and runs on from there to a tap.</summary>
	private void Hose(Scene scene, Func<Vector3> hand, params Vector3[] ground)
	{
		var pipe = Put(new Cord(0.013f, new Color("3f7a4c")));
		scene.Acts.Add(_ => pipe.Run([hand(), hand() + new Vector3(0, -0.30f, 0.02f), .. ground]));
	}
}

/// <summary>A soft pipe or a rope laid along some points.</summary>
public sealed partial class Cord : MeshInstance3D
{
	private const int Sides = 6, Parts = 7;

	private readonly ImmediateMesh _skin = new();
	private readonly float _thick;

	public Cord(float thick, Color color)
	{
		_thick = thick;
		(Mesh, MaterialOverride) = (_skin, new StandardMaterial3D { AlbedoColor = color, Roughness = 0.45f });
	}

	/// <summary>Bends softly from point to point.</summary>
	public void Run(IReadOnlyList<Vector3> points)
	{
		List<Vector3> line = [];
		for (var i = 0; i + 1 < points.Count; i++)
			for (var k = 0; k < Parts; k++)
				line.Add(points[i].CubicInterpolate(points[i + 1], points[Math.Max(0, i - 1)], points[Math.Min(points.Count - 1, i + 2)], k / (float)Parts));
		line.Add(points[^1]);
		_skin.ClearSurfaces();
		_skin.SurfaceBegin(Godot.Mesh.PrimitiveType.Triangles);
		for (var i = 0; i + 1 < line.Count; i++)
		{
			var along = (line[Math.Min(i + 1, line.Count - 1)] - line[Math.Max(i - 1, 0)]).Normalized();
			var next = (line[Math.Min(i + 2, line.Count - 1)] - line[i]).Normalized();
			for (var side = 0; side < Sides; side++)
			{
				var (a, b) = (Round(along, side), Round(along, side + 1));
				var (c, d) = (Round(next, side), Round(next, side + 1));
				foreach (var (middle, out_) in new[] { (line[i], a), (line[i + 1], d), (line[i + 1], c), (line[i], a), (line[i], b), (line[i + 1], d) })
				{
					_skin.SurfaceSetNormal(out_);
					_skin.SurfaceAddVertex(middle + out_ * _thick);
				}
			}
		}
		_skin.SurfaceEnd();
	}

	private static Vector3 Round(Vector3 along, int side)
	{
		var one = along.Cross(Mathf.Abs(along.Y) > 0.92f ? Vector3.Right : Vector3.Up).Normalized();
		return (one * Mathf.Cos(side * Mathf.Tau / Sides) + one.Cross(along) * Mathf.Sin(side * Mathf.Tau / Sides)).Normalized();
	}
}
