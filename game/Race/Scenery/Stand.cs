using System.Collections.Generic;
using Godot;
using HorseGame.Core;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Scenery;

/// <summary>The stand on the home stretch with everybody in it and along the rail, and the finish before it.</summary>
public static class Stand
{
	/// <summary>Length of one section, and how far the middle of the stand lies before the wire, as a share of its length.</summary>
	private const float Section = 12, BeforeTheWire = 0.14f;

	/// <summary>Rows of benches: where the first stands behind the front wall, and what each next one is higher and further back.</summary>
	private const int Rows = 9;
	private const float FirstRow = 2.12f, FirstTread = 2.0f, Rise = 0.4f, Deep = 0.8f, Seat = 0.58f;

	private static int Sections(Setting setting) => setting switch { Setting.Shore => 3, Setting.Town => 5, Setting.Lake => 7, _ => 11 };

	/// <summary>Half the length of the stand, and where its middle is along the track.</summary>
	public static (float Half, float Middle) Extent(Racetrack track)
	{
		var length = Sections(track.Land.Setting) * Section;
		return (length / 2, track.Wire - length * BeforeTheWire);
	}

	/// <summary>The clock on the tower of the old park: height of its middle, its size, and how far its faces are from the middle of the tower.</summary>
	private const float ClockUp = 16.95f, ClockSize = 1.8f, ClockBack = 2.1f, ClockOut = 3.15f;

	public static void Build(Racetrack track, RaceShow show, Crowd crowd)
	{
		var (half, middle) = Extent(track);
		var sections = Sections(track.Land.Setting);
		var style = Architecture.Of(track.Land.Setting);
		// The kit faces +Z. The track lies on the other side.
		var turned = new Basis(Vector3.Up, Mathf.Pi);
		var places = new List<Transform3D>();
		for (var i = 0; i < sections; i++)
		{
			var at = new Vector3(middle - half + (i + 0.5f) * Section, 0, track.StandFront);
			if (style.Tower != null && i == sections / 2)
			{
				var tower = Kit.Piece(style.Tower).Lit();
				tower.Transform = new Transform3D(turned, at);
				Hoist(tower);
				track.AddChild(tower);
				track.Clock = Clock(tower);
			}
			else if (i > 0 && i < sections - 1)
				places.Add(new Transform3D(turned, at));
			else
			{
				var end = Kit.Piece(style.Stand + "_end").Lit();
				end.Transform = new Transform3D(turned * Basis.FromScale(new Vector3(i == 0 ? 1 : -1, 1, 1)), at);
				Hoist(end);
				track.AddChild(end);
			}
		}
		track.Strew(Kit.Mesh(style.Stand + "_mid"), places, square: 1000, layers: 1 | RaceField.Layer);
		Name(track, show.Track, new Vector3(middle, style.Name.Up, track.StandFront + style.Name.Back), style);
		Seats(track, show, crowd, middle - half, sections, style.Tower != null);
		Guests(track, show, crowd, style, middle, half);
		Rail(track, show, crowd, middle - half - 14, track.Wire + 46);
		Finish(track);
	}

	internal static void Hoist(Node3D piece) => ((MeshInstance3D)piece.FindChild("Pennant")).MaterialOverride = Flags.Cloth(Skin.Burgundy, Skin.Paper, 1, 2);

	/// <summary>Sets the hands of a clock.</summary>
	/// <param name="hour">Of the day, with its part after the point.</param>
	internal static void Set((List<Node3D> Minutes, List<Node3D> Hours) clock, float hour)
	{
		foreach (var hand in clock.Minutes)
			hand.Rotation = new Vector3(0, 0, -hour * Mathf.Tau);
		foreach (var hand in clock.Hours)
			hand.Rotation = new Vector3(0, 0, -hour / 12 * Mathf.Tau);
	}

	/// <summary>Hangs two hands on each of the four faces of the tower's clock. Returns the long ones and the short ones.</summary>
	internal static (List<Node3D> Minutes, List<Node3D> Hours) Clock(Node3D tower)
	{
		var (minutes, hours) = (new List<Node3D>(), new List<Node3D>());
		var black = new Color("1d1f22");
		for (var side = 0; side < 4; side++)
		{
			var face = new Node3D { Position = new Vector3(0, ClockUp, -ClockBack), RotationDegrees = new Vector3(0, side * 90, 0) };
			tower.AddChild(face);
			foreach (var (list, length, wide, lift) in new[] { (hours, 0.58f, 0.20f, 0.17f), (minutes, 0.86f, 0.13f, 0.22f) })
			{
				var hand = new Shapes().Box(new Vector3(0, length * ClockSize * 0.42f, 0), new Vector3(wide, length * ClockSize * 1.16f, 0.03f), black).Stand(new Vector3(0, 0, ClockOut + lift));
				face.AddChild(hand);
				list.Add(hand);
			}
		}
		return (minutes, hours);
	}

	/// <summary>The name of the track on a board over the stand, or cut into its wall.</summary>
	private static void Name(Racetrack track, string name, Vector3 at, Architecture style)
	{
		var tall = style.Name.Tall;
		var font = Skin.TitleHeavy;
		var text = name.ToUpperInvariant();
		var (ground, frame, letters) = style.Board;
		if (tall == 0)
		{
			var cut = Kit.Sign(text, font, 0.78f, letters, at);
			cut.RotationDegrees = new Vector3(0, 180, 0);
			track.AddChild(cut);
			return;
		}
		var wide = font.GetStringSize(text, fontSize: 96).X / 96 * tall * 0.78f + 2;
		var board = new Shapes()
			.Box(new Vector3(0, tall / 2, 0), new Vector3(wide, tall, 0.16f), ground)
			.Box(new Vector3(0, tall, 0), new Vector3(wide + 0.3f, 0.16f, 0.26f), frame).Box(new Vector3(0, 0, 0), new Vector3(wide + 0.3f, 0.16f, 0.26f), frame)
			.Box(new Vector3(-wide / 2 - 0.07f, tall / 2, 0), new Vector3(0.16f, tall, 0.26f), frame).Box(new Vector3(wide / 2 + 0.07f, tall / 2, 0), new Vector3(0.16f, tall, 0.26f), frame);
		for (var x = -wide / 2 + 0.6f; x < wide / 2; x += 2.4f)
			board.Beam(new Vector3(x, 0, 0.1f), new Vector3(x, -1.2f, 0.9f), 0.1f, frame);
		var sign = board.Stand(at);
		sign.RotationDegrees = new Vector3(0, 180, 0);
		sign.AddChild(Kit.Sign(text, font, tall * 0.78f, letters, new Vector3(0, tall / 2, 0.1f)));
		track.AddChild(sign);
	}

	/// <summary>Fills the benches: more people on a big day, and more near the wire.</summary>
	private static void Seats(Racetrack track, RaceShow show, Crowd crowd, float from, int sections, bool tower)
	{
		var rng = Rng.Stream(0, "seats:" + show.Track);
		var full = Full(show);
		for (var section = 0; section < sections; section++)
			for (var row = 0; row < Rows; row++)
			{
				// Families and friends sit together, so seats fill in clumps.
				var clump = rng.Next();
				for (var seat = 0; seat < 20; seat++)
				{
					var x = -Section / 2 + 0.45f + seat * Seat;
					if (Mathf.Abs(x) < (tower && section == sections / 2 ? 4 : 0.75f))
						continue; // the stairs, or the tower
					if (rng.Chance(0.25))
						clump = rng.Next();
					var at = from + (section + 0.5f) * Section + x;
					if (clump < full * (1.12 - Mathf.Min(0.5f, Mathf.Abs(at - track.Wire) / 160)))
						crowd.Add(new Vector3(at + (float)rng.Range(-0.08, 0.08), FirstTread + row * Rise, track.StandFront + FirstRow + row * Deep), Mathf.Pi, false);
				}
			}
	}

	private static double Full(RaceShow show) => show.Occasion switch { 0 => 0, 1 => 0.42, 2 => 0.70, _ => 0.97 };

	/// <summary>The better places: the gallery of the old park, and the terrace on the roof by the lake.</summary>
	private static void Guests(Racetrack track, RaceShow show, Crowd crowd, Architecture style, float middle, float half)
	{
		var rng = Rng.Stream(0, "upstairs:" + show.Track);
		var full = Full(show);
		if (style.Upstairs == Upstairs.Gallery)
			for (var row = 0; row < 3; row++)
				for (var x = -half + 0.5f; x < half; x += Seat)
					if (Mathf.Abs(x) > 4.2f && rng.Chance(full * 0.85))
						crowd.Add(new Vector3(middle + x + (float)rng.Range(-0.1, 0.1), 7.35f + 0.45f * (row + 1), track.StandFront + 0.55f + 0.9f * row + 0.62f), Mathf.Pi, false);
		if (style.Upstairs == Upstairs.Terrace && !show.Rain)
			for (var x = -half + 0.5f; x < half; x += 0.7f)
			{
				if (rng.Chance(full * 0.75))
					crowd.Add(new Vector3(middle + x, 7.64f, track.StandFront - 0.35f + (float)rng.Range(0, 0.25)), Mathf.Pi, true);
				if (rng.Chance(full * 0.45))
					crowd.Add(new Vector3(middle + x, 7.64f, track.StandFront + (float)rng.Range(0.8, 5.8)), (float)rng.Range(0, Mathf.Tau), true);
			}
	}

	/// <summary>People on the lawn: thick along the rail, in small groups behind it.</summary>
	private static void Rail(Racetrack track, RaceShow show, Crowd crowd, float from, float to)
	{
		var rng = Rng.Stream(0, "rail:" + show.Track);
		var full = show.Occasion switch { 0 => 0, 1 => 0.30, 2 => 0.62, _ => 0.95 } * (show.Rain ? 0.7 : 1);
		var rail = track.Oval.Radius + track.Oval.Edge;
		for (var row = 0; row < 5; row++)
			for (var x = from; x < to; x += 0.62f)
			{
				var near = 1 - 0.6 * Mathf.Min(1, Mathf.Abs(x - track.Wire + 12) / 80);
				if (rng.Chance(full * near * Mathf.Pow(0.62f, row)) && track.FreeOfCameras(x))
					crowd.Add(new Vector3(x + (float)rng.Range(-0.2, 0.2), 0, rail + 0.75f + row * 0.72f + (float)rng.Range(0, 0.3)), Mathf.Pi, true);
			}
		// Children at the rail before everybody else, and some up on a shoulder.
		for (var x = from; x < to; x += 0.9f)
			if (rng.Chance(full * (show.Rain ? 0.05 : 0.24)) && track.FreeOfCameras(x))
				crowd.AddChild(rng.Chance(0.78) ? new Vector3(x, 0, rail + 0.36f) : new Vector3(x, 0.98f, rail + 0.82f), Mathf.Pi);
		for (var group = 0; group < 26 * full * (to - from) / 100; group++)
		{
			var middle = new Vector3((float)rng.Range(from, to), 0, (float)rng.Range(rail + 5.5, track.StandFront - 2));
			var count = rng.Int(1, 5);
			var turn = (float)rng.Range(0, Mathf.Tau);
			for (var i = 0; i < count; i++)
			{
				var side = new Vector3(Mathf.Sin(turn + i * Mathf.Tau / count), 0, Mathf.Cos(turn + i * Mathf.Tau / count)) * 0.65f;
				// Some talk, most watch the track.
				if (track.FreeOfCameras(middle.X))
					crowd.Add(middle + side, rng.Chance(0.35) ? Mathf.Atan2(-side.X, -side.Z) : Mathf.Pi, true);
			}
		}
	}

	private static void Finish(Racetrack track)
	{
		var style = Architecture.Of(track.Land.Setting);
		var post = Kit.Piece("finish_post").In(style.Furniture);
		post.Position = track.WireAt(-1.6f);
		post.AddChild(Kit.Sign("FINISH", Skin.DataBold, 0.34f, style.Furniture.GetValueOrDefault("StripeA", Skin.Burgundy), new Vector3(0, 4.42f, 0.2f)));
		track.AddChild(post);
		var circle = Kit.Piece("winners_circle").In(style.Furniture);
		circle.Position = track.WinnersCircle;
		circle.AddChild(Kit.Sign("WINNER'S CIRCLE", Skin.DataBold, 0.42f, Skin.Green, new Vector3(0, 1.83f, -5.56f)));
		track.AddChild(circle);
	}
}
