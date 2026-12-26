using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core;
using HorseGame.Race.Scenery;

namespace HorseGame.Road;

/// <summary>
/// The vans of the barn on their way to the next meet: horse vans painted like its stable doors, with a horse looking out of each
/// window, and the pick-up with the hay and the trunks behind them. They are built in metres and stand on the map
/// much larger than they are, so that one sees them from above.
/// </summary>
public sealed partial class Vans : Node3D
{
	/// <summary>Metres on the table for a metre of a van, and from one to the next.</summary>
	private const float Scale_ = 0.078f, Apart = 0.74f;

	private readonly List<(Node3D Van, float Back, double Own)> _all = [];
	private Route _road;
	private Country _country;

	/// <param name="coats">Of the horses that travel: three in a van.</param>
	public static Vans Create(Country country, Route road, Color door, Color trim, IReadOnlyList<Color> coats)
	{
		// From so far up a dark green is black.
		door = Color.FromHsv(door.H, door.S * 0.92f, Mathf.Clamp(door.V * 1.25f, 0.44f, 0.80f));
		var vans = new Vans { Name = "Vans", _road = road, _country = country };
		var back = 0f;
		void Follow(Shapes shapes)
		{
			var van = shapes.Stand(Vector3.Zero, Look);
			vans.AddChild(van);
			vans._all.Add((van, back, vans._all.Count * 1.7));
			back += Apart;
		}
		for (var i = 0; i < Mathf.Clamp(Mathf.CeilToInt(coats.Count / 3f), 1, 3); i++)
			Follow(HorseVan(door, trim, [.. Some(coats, i * 3, 3)]));
		Follow(PickUp(door, trim));
		vans.ShowAt(0, 0);
		return vans;
	}

	public static readonly ShaderMaterial Look = new() { Shader = GD.Load<Shader>("res://game/Road/miniature.gdshader") };

	/// <summary>The length of the train of vans on the table.</summary>
	public float Long => _all[^1].Back;

	/// <summary>Where the first of them is.</summary>
	public Vector3 Head { get; private set; }

	/// <summary>Puts them on the road, the first of them so many metres along.</summary>
	/// <param name="speed">In metres a second, for how much they shake.</param>
	public void ShowAt(float far, double time, float speed = 0)
	{
		foreach (var (van, back, own) in _all)
		{
			// The axles stand on the road, and the body follows them.
			var at = far - back;
			var (front, rear) = (_road.At(at + 0.13f), _road.At(at - 0.15f));
			// They keep to the right.
			var side = (front - rear).Normalized();
			var right = new Vector2(-side.Y, side.X) * 0.022f;
			var (a, b) = (_country.On(front + right, 0.004f), _country.On(rear + right, 0.004f));
			var shake = Mathf.Min(speed, 1.4f);
			var along = (a - b).Normalized();
			var up = (Vector3.Up + new Vector3(right.X, 0, right.Y) * Mathf.Sin((float)(time * 7.3 + own)) * shake).Normalized();
			var across = along.Cross(up).Normalized();
			van.Transform = new Transform3D(new Basis(along, across.Cross(along), across).Scaled(Vector3.One * Scale_), (a + b) / 2 + Vector3.Up * (0.0025f * shake * Mathf.Abs(Mathf.Sin((float)(time * 11.1 + own * 2)))));
			if (back == 0)
				Head = van.Position;
		}
	}

	public int Count => _all.Count;

	/// <summary>Where the wheels of a van raise the dust while the first of them is so many metres along.</summary>
	public Vector3 Tail(int van, float far) => _country.On(_road.At(far - _all[van].Back - 0.27f), 0.02f);

	private static IEnumerable<Color> Some(IReadOnlyList<Color> coats, int from, int count)
	{
		for (var i = from; i < Math.Min(from + count, coats.Count); i++)
			yield return coats[i];
	}

	private static readonly Color Rubber = new("26231f"), Hub = new("d9c79c"), Glass = new("8fa7ad"), Metal = new("cfc8b6"), Lamp = new("fff0c0"), Shade = new("3a2f28");

	/// <summary>A horse van with a round nose, its bow to +x. The body is seven metres long.</summary>
	private static Shapes HorseVan(Color door, Color trim, IReadOnlyList<Color> coats)
	{
		var s = new Shapes();
		var roof = trim.Lerp(new Color("fbf4e2"), 0.55f);
		// The box for the horses, light above and dark below, with a bent roof.
		Bent(s, -3.5f, 1.35f, 1.18f, 0.62f, 2.55f, 0.42f, trim, roof);
		s.Box(new Vector3(-1.075f, 1.00f, 0), new Vector3(4.90f, 0.78f, 2.42f), door);
		foreach (var side in new[] { 1, -1 })
		{
			var z = side * 1.19f;
			s.Box(new Vector3(-1.08f, 1.50f, z), new Vector3(4.88f, 0.07f, 0.06f), door);
			for (var i = 0; i < 3; i++)
			{
				var x = 0.45f - i * 1.5f;
				s.Box(new Vector3(x, 2.06f, z), new Vector3(0.98f, 0.82f, 0.05f), door).Box(new Vector3(x, 2.06f, z), new Vector3(0.82f, 0.66f, 0.08f), Shade);
				if (i < coats.Count && side > 0 || i < coats.Count && i == 1)
					Head_(s, new Vector3(x, 1.86f, side * 1.10f), side, coats[i]);
			}
			// Mudguards.
			foreach (var x in new[] { -2.25f, 3.05f })
				s.Ball(new Vector3(x, 0.62f, side * 1.02f), new Vector3(0.72f, 0.52f, 0.24f), x > 0 ? door.Darkened(0.18f) : door.Darkened(0.28f), 10, 4, 0);
		}
		// The ramp at the back.
		s.Box(new Vector3(-3.55f, 1.58f, 0), new Vector3(0.06f, 1.80f, 1.96f), door).Box(new Vector3(-3.57f, 1.58f, 0), new Vector3(0.06f, 1.58f, 1.72f), trim.Darkened(0.06f));
		Cab(s, 1.35f, door, trim, roof, 2.45f);
		return Running(s, [-2.25f, 3.05f]);
	}

	/// <summary>A cab with a bonnet before it.</summary>
	private static void Cab(Shapes s, float from, Color door, Color trim, Color roof, float high)
	{
		Bent(s, from, from + 1.15f, 1.02f, 0.62f, high - 0.32f, 0.26f, door, roof);
		s.Box(new Vector3(from + 1.17f, high - 0.72f, 0), new Vector3(0.05f, 0.58f, 1.72f), Glass);
		foreach (var side in new[] { 1, -1 })
			s.Box(new Vector3(from + 0.62f, high - 0.72f, side * 1.03f), new Vector3(0.72f, 0.56f, 0.05f), Glass).Box(new Vector3(from + 0.60f, 1.06f, side * 1.03f), new Vector3(0.84f, 0.05f, 0.04f), trim);
		// The bonnet: a drum lying on its side, with a grille and two lamps.
		var nose = from + 2.45f;
		s.Box(new Vector3((from + 1.1f + nose) / 2, 0.98f, 0), new Vector3(nose - from - 1.1f, 0.62f, 1.10f), door).Drum(new Vector3(from + 1.05f, 1.22f, 0), new Vector3(nose, 1.12f, 0), 0.56f, 0.46f, door, 12);
		s.Box(new Vector3(nose + 0.02f, 1.02f, 0), new Vector3(0.08f, 0.82f, 0.62f), Metal).Box(new Vector3(nose + 0.05f, 1.02f, 0), new Vector3(0.06f, 0.70f, 0.48f), Shade).Box(new Vector3(nose + 0.16f, 0.52f, 0), new Vector3(0.10f, 0.14f, 2.05f), Metal);
		foreach (var side in new[] { 1, -1 })
			s.Drum(new Vector3(nose - 0.12f, 1.08f, side * 0.70f), new Vector3(nose + 0.12f, 1.08f, side * 0.70f), 0.13f, 0.19f, Metal, 10).Drum(new Vector3(nose + 0.12f, 1.08f, side * 0.70f), new Vector3(nose + 0.15f, 1.08f, side * 0.70f), 0.17f, 0.15f, Lamp, 10);
	}

	private static Shapes PickUp(Color door, Color trim)
	{
		var s = new Shapes();
		var straw = new Color("dcb55e");
		s.Box(new Vector3(-1.25f, 0.86f, 0), new Vector3(3.4f, 0.16f, 1.9f), door.Darkened(0.2f));
		foreach (var side in new[] { 1, -1 })
		{
			s.Box(new Vector3(-1.25f, 1.20f, side * 0.95f), new Vector3(3.4f, 0.56f, 0.08f), door).Box(new Vector3(-1.25f, 1.42f, side * 0.96f), new Vector3(3.42f, 0.10f, 0.10f), trim);
			foreach (var x in new[] { -1.95f, 2.10f })
				s.Ball(new Vector3(x, 0.60f, side * 0.92f), new Vector3(0.68f, 0.50f, 0.22f), door.Darkened(0.2f), 10, 4, 0);
		}
		s.Box(new Vector3(-2.93f, 1.16f, 0), new Vector3(0.08f, 0.50f, 1.9f), door);
		// Hay, a trunk, buckets, and the goat that goes everywhere.
		for (var i = 0; i < 6; i++)
			s.Box(new Vector3(-0.15f - i % 3 * 0.92f, 1.20f + i / 3 * 0.46f, i / 3 == 0 ? 0.42f : 0.30f), new Vector3(0.86f, 0.44f, 0.72f), straw.Darkened(i % 2 * 0.10f));
		s.Box(new Vector3(-0.55f, 1.22f, -0.48f), new Vector3(1.2f, 0.52f, 0.62f), door.Lightened(0.12f)).Box(new Vector3(-0.55f, 1.50f, -0.48f), new Vector3(1.24f, 0.08f, 0.66f), trim);
		foreach (var x in new[] { -1.55f, -1.95f })
			s.Drum(new Vector3(x, 0.94f, -0.52f), new Vector3(x, 1.30f, -0.52f), 0.14f, 0.18f, Metal, 8);
		s.Ball(new Vector3(-2.45f, 1.52f, -0.40f), new Vector3(0.36f, 0.22f, 0.20f), new Color("f4eddd"), 8, 5).Beam(new Vector3(-2.72f, 1.60f, -0.40f), new Vector3(-2.86f, 1.96f, -0.40f), 0.14f, new Color("f4eddd")).Ball(new Vector3(-2.94f, 2.02f, -0.40f), new Vector3(0.20f, 0.11f, 0.10f), new Color("e4d8c0"), 6, 4);
		Cab(s, 0.40f, door, trim, trim.Lerp(new Color("fbf4e2"), 0.55f), 2.1f);
		return Running(s, [-1.95f, 2.10f]);
	}

	/// <summary>Wheels at these places, and the frame between them.</summary>
	private static Shapes Running(Shapes s, float[] axles)
	{
		s.Box(new Vector3((axles[0] + axles[1]) / 2, 0.50f, 0), new Vector3(axles[1] - axles[0] + 1.2f, 0.22f, 1.5f), Shade);
		foreach (var x in axles)
			foreach (var side in new[] { 1, -1 })
				s.Drum(new Vector3(x, 0.46f, side * 0.86f), new Vector3(x, 0.46f, side * 1.14f), 0.46f, 0.46f, Rubber, 14).Drum(new Vector3(x, 0.46f, side * 1.14f), new Vector3(x, 0.46f, side * 1.17f), 0.25f, 0.20f, Hub, 10);
		return s;
	}

	/// <summary>A box along x with a roof that is bent across it.</summary>
	private static void Bent(Shapes s, float from, float to, float half, float low, float high, float crown, Color walls, Color roof)
	{
		s.Box(new Vector3((from + to) / 2, (low + high) / 2, 0), new Vector3(to - from, high - low, 2 * half), walls);
		const int parts = 8;
		Vector2 On(int i)
		{
			var turn = Mathf.Pi * i / parts;
			return new Vector2(-Mathf.Cos(turn) * (half + 0.05f), high - 0.02f + Mathf.Sin(turn) * crown);
		}
		for (var i = 0; i < parts; i++)
		{
			var (a, b) = (On(i), On(i + 1));
			s.Face(roof, new Vector3(from - 0.05f, a.Y, a.X), new Vector3(from - 0.05f, b.Y, b.X), new Vector3(to + 0.05f, b.Y, b.X), new Vector3(to + 0.05f, a.Y, a.X));
			foreach (var (x, side) in new[] { (from - 0.05f, -1), (to + 0.05f, 1) })
			{
				var (p, q, foot) = (new Vector3(x, a.Y, a.X), new Vector3(x, b.Y, b.X), new Vector3(x, high - 0.02f, 0));
				s.Face(walls, side > 0 ? [foot, p, q] : [foot, q, p]);
			}
		}
	}

	/// <summary>A horse looks out of a window: neck, head and ears.</summary>
	private static void Head_(Shapes s, Vector3 at, int side, Color coat)
	{
		var (poll, nose) = (at + new Vector3(0.02f, 0.30f, side * 0.34f), at + new Vector3(0.10f, 0.02f, side * 0.86f));
		s.Drum(at + new Vector3(-0.08f, -0.16f, -side * 0.1f), poll, 0.24f, 0.15f, coat, 8).Drum(poll + new Vector3(0, 0.02f, -side * 0.06f), nose, 0.165f, 0.095f, coat, 8).Ball(nose, Vector3.One * 0.10f, coat.Darkened(0.45f), 8, 4);
		foreach (var x in new[] { -0.08f, 0.09f })
			s.Drum(poll + new Vector3(x, 0.08f, -side * 0.02f), poll + new Vector3(x * 1.3f, 0.30f, 0), 0.05f, 0, coat.Darkened(0.1f), 5);
	}
}
