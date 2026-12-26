using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core.Racing;

namespace HorseGame.Race.Scenery;

/// <summary>The white rails along every course and the furlong poles of the one being raced on.</summary>
public static class Rails
{
	private const float PostStep = 3;

	private readonly record struct Rail(List<Transform3D> Bars, List<Transform3D> Posts);

	public static void Build(Node3D parent, Oval oval, RacePath path)
	{
		// Inside, the wide cover that leads a fallen rider over the posts. Outside, plain pipes to lean on.
		Rail inner = new([], []), outer = new([], []);
		foreach (var band in oval.Bands)
		{
			Ring(oval, band.From, 1, inner);
			Ring(oval, band.To, -1, outer);
		}
		if (oval.Chute > 0)
			ChuteRails(oval, inner, outer);
		// White in the sun is brighter than the picture can show: a shade less keeps its form. Its cap is too slim for the
		// shadow map and would be flecked with its own shadow.
		var paint = new StandardMaterial3D { AlbedoColor = new Color("cfccc2"), Roughness = 0.55f, DisableReceiveShadows = true };
		parent.Strew(Kit.Mesh("rail_bar"), inner.Bars, material: paint);
		parent.Strew(Kit.Mesh("rail_post"), inner.Posts, material: paint, seen: 420);
		parent.Strew(Kit.Mesh("rail_pipe"), outer.Bars, material: paint);
		parent.Strew(Kit.Mesh("rail_stake"), outer.Posts, material: paint, seen: 420);
		Poles(parent, path);
	}

	/// <summary>A rail all the way round, open where the chute comes in.</summary>
	/// <param name="faces">1 when the horses run outside it, -1 when inside.</param>
	private static void Ring(Oval oval, float d, int faces, Rail rail)
	{
		var lap = oval.Lap(d);
		var radius = oval.Radius + d;
		// Long bars on the straights, short ones that follow the curve on the turns.
		for (float u = 0; u < lap - 0.01f;)
		{
			var onStraight = u < 2 * oval.Half - 0.01f || u >= 2 * oval.Half + Mathf.Pi * radius - 0.01f && u < 4 * oval.Half + Mathf.Pi * radius - 0.01f;
			var end = u < 2 * oval.Half - 0.01f ? 2 * oval.Half : u < 2 * oval.Half + Mathf.Pi * radius - 0.01f ? 2 * oval.Half + Mathf.Pi * radius
				: u < 4 * oval.Half + Mathf.Pi * radius - 0.01f ? 4 * oval.Half + Mathf.Pi * radius : lap;
			var length = Math.Min(onStraight ? 12 : 2, end - u);
			var place = oval.At(u + length / 2, d);
			if (!oval.InChute(place.Origin, -0.2f))
				rail.Bars.Add(Turned(place, faces, length + 0.01f));
			u += length;
		}
		var count = Mathf.RoundToInt(lap / PostStep);
		for (var i = 0; i < count; i++)
		{
			var place = oval.At(i * lap / count, d);
			if (!oval.InChute(place.Origin, -0.2f))
				rail.Posts.Add(Turned(place, faces, 1));
		}
	}

	private static Transform3D Turned(Transform3D place, int faces, float length) =>
		new(place.Basis * (faces > 0 ? Basis.Identity : new Basis(Vector3.Up, Mathf.Pi)) * Basis.FromScale(new Vector3(length, 1, 1)), place.Origin);

	private static void ChuteRails(Oval oval, Rail inner, Rail outer)
	{
		var end = oval.Half + oval.Chute;
		// Its inner rail starts where it leaves the outer rail of the turn.
		var edge = oval.Radius + oval.Width;
		var leaves = oval.Half + Mathf.Sqrt(edge * edge - oval.Radius * oval.Radius);
		Line(inner, new Vector3(leaves, 0, -oval.Radius), new Vector3(end, 0, -oval.Radius), Vector3.Forward);
		Line(outer, new Vector3(oval.Half, 0, -edge), new Vector3(end, 0, -edge), Vector3.Back);
		Line(outer, new Vector3(end, 0, -edge), new Vector3(end, 0, -oval.Radius), Vector3.Left);

		void Line(Rail rail, Vector3 from, Vector3 to, Vector3 faces)
		{
			var length = from.DistanceTo(to);
			if (to.X < from.X - 0.1f || length < 1)
				return;
			(from, to, faces) = (from * oval.ChuteSide, to * oval.ChuteSide, faces * oval.ChuteSide);
			var basis = new Basis(Vector3.Up.Cross(faces), Vector3.Up, faces);
			var pieces = Mathf.CeilToInt(length / 12);
			for (var i = 0; i < pieces; i++)
				rail.Bars.Add(new Transform3D(basis * Basis.FromScale(new Vector3(length / pieces, 1, 1)), from.Lerp(to, (i + 0.5f) / pieces)));
			var count = Mathf.CeilToInt(length / PostStep);
			for (var i = 0; i <= count; i++)
				rail.Posts.Add(new Transform3D(basis, from.Lerp(to, (float)i / count)));
		}
	}

	/// <summary>Poles on the inside rail tell riders how far there is to go: every furlong to the wire, and halfway between.</summary>
	private static void Poles(Node3D parent, RacePath path)
	{
		for (var sixteenth = 1; sixteenth * Units.Furlong / 2 < Math.Min(path.Distance, Units.Metres(path.Course.Furlongs) - 20); sixteenth++)
		{
			var (x, z, heading) = path.Place(path.Distance - sixteenth * Units.Furlong / 2, -1.1);
			// Red and white at the quarters, green and white at the eighths, black and white at the sixteenths, as on real tracks.
			var stripe = sixteenth % 4 == 0 ? new Color("a8272f") : sixteenth % 2 == 0 ? new Color("2f6b43") : new Color("26282b");
			var pole = Kit.Piece("pole");
			pole.Transform = new Transform3D(new Basis(Vector3.Up, (float)heading) * Basis.FromScale(Vector3.One * (sixteenth % 2 == 0 ? 1 : 0.8f)), new Vector3((float)x, 0, (float)z));
			pole.Paint("StripeA", stripe);
			parent.AddChild(pole);
		}
	}
}
