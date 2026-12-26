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

	public static void Build(Racetrack track, RaceShow show, Crowd crowd)
	{
		var (half, middle) = Extent(track);
		var sections = Sections(track.Land.Setting);
		// The kit faces +Z. The track lies on the other side.
		var turned = new Basis(Vector3.Up, Mathf.Pi);
		var places = new System.Collections.Generic.List<Transform3D>();
		for (var i = 0; i < sections; i++)
		{
			var at = new Vector3(middle - half + (i + 0.5f) * Section, 0, track.StandFront);
			if (i > 0 && i < sections - 1)
				places.Add(new Transform3D(turned, at));
			else
			{
				var end = Kit.Piece("grandstand_end");
				end.Transform = new Transform3D(turned * Basis.FromScale(new Vector3(i == 0 ? 1 : -1, 1, 1)), at);
				((MeshInstance3D)end.FindChild("Pennant")).MaterialOverride = Flags.Cloth(Skin.Burgundy, Skin.Paper, 1, 2);
				track.AddChild(end);
			}
		}
		track.Strew(Kit.Mesh("grandstand_mid"), places, square: 1000);
		Name(track, show.Track, new Vector3(middle, 11.1f, track.StandFront + 4.6f));
		Seats(track, show, crowd, middle - half, sections);
		Rail(track, show, crowd, middle - half - 14, track.Wire + 46);
		Finish(track);
	}

	/// <summary>The name of the track on a board along the ridge.</summary>
	private static void Name(Racetrack track, string name, Vector3 at)
	{
		const float tall = 1.9f;
		var font = Skin.TitleHeavy;
		var text = name.ToUpperInvariant();
		var wide = font.GetStringSize(text, fontSize: 96).X / 96 * tall * 0.78f + 2;
		var board = new Shapes()
			.Box(new Vector3(0, tall / 2, 0), new Vector3(wide, tall, 0.16f), Skin.Green)
			.Box(new Vector3(0, tall, 0), new Vector3(wide + 0.3f, 0.16f, 0.26f), Skin.Paper).Box(new Vector3(0, 0, 0), new Vector3(wide + 0.3f, 0.16f, 0.26f), Skin.Paper)
			.Box(new Vector3(-wide / 2 - 0.07f, tall / 2, 0), new Vector3(0.16f, tall, 0.26f), Skin.Paper).Box(new Vector3(wide / 2 + 0.07f, tall / 2, 0), new Vector3(0.16f, tall, 0.26f), Skin.Paper);
		for (var x = -wide / 2 + 0.6f; x < wide / 2; x += 2.4f)
			board.Beam(new Vector3(x, 0, 0.1f), new Vector3(x, -1.2f, 0.9f), 0.1f, Skin.Paper);
		var sign = board.Stand(at);
		sign.RotationDegrees = new Vector3(0, 180, 0);
		sign.AddChild(Kit.Sign(text, font, tall * 0.78f, Skin.Paper, new Vector3(0, tall / 2, 0.1f)));
		track.AddChild(sign);
	}

	/// <summary>Fills the benches: more people on a big day, and more near the wire.</summary>
	private static void Seats(Racetrack track, RaceShow show, Crowd crowd, float from, int sections)
	{
		var rng = Rng.Stream(0, "seats:" + show.Track);
		var full = show.Occasion switch { 1 => 0.42, 2 => 0.70, _ => 0.97 };
		for (var section = 0; section < sections; section++)
			for (var row = 0; row < Rows; row++)
			{
				// Families and friends sit together, so seats fill in clumps.
				var clump = rng.Next();
				for (var seat = 0; seat < 20; seat++)
				{
					var x = -Section / 2 + 0.45f + seat * Seat;
					if (Mathf.Abs(x) < 0.75f)
						continue; // the stairs
					if (rng.Chance(0.25))
						clump = rng.Next();
					var at = from + (section + 0.5f) * Section + x;
					if (clump < full * (1.12 - Mathf.Min(0.5f, Mathf.Abs(at - track.Wire) / 160)))
						crowd.Add(new Vector3(at + (float)rng.Range(-0.08, 0.08), FirstTread + row * Rise, track.StandFront + FirstRow + row * Deep), Mathf.Pi, false);
				}
			}
	}

	/// <summary>People on the lawn: thick along the rail, in small groups behind it.</summary>
	private static void Rail(Racetrack track, RaceShow show, Crowd crowd, float from, float to)
	{
		var rng = Rng.Stream(0, "rail:" + show.Track);
		var full = show.Occasion switch { 1 => 0.30, 2 => 0.62, _ => 0.95 } * (show.Rain ? 0.7 : 1);
		var rail = track.Oval.Radius + track.Oval.Edge;
		for (var row = 0; row < 5; row++)
			for (var x = from; x < to; x += 0.62f)
			{
				var near = 1 - 0.6 * Mathf.Min(1, Mathf.Abs(x - track.Wire + 12) / 80);
				if (rng.Chance(full * near * Mathf.Pow(0.62f, row)) && track.FreeOfCameras(x))
					crowd.Add(new Vector3(x + (float)rng.Range(-0.2, 0.2), 0, rail + 0.75f + row * 0.72f + (float)rng.Range(0, 0.3)), Mathf.Pi, true);
			}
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
		var post = Kit.Piece("finish_post");
		post.Position = track.WireAt(-1.6f);
		post.AddChild(Kit.Sign("FINISH", Skin.DataBold, 0.34f, Skin.Burgundy, new Vector3(0, 4.42f, 0.2f)));
		track.AddChild(post);
		var circle = Kit.Piece("winners_circle");
		circle.Position = new Vector3(track.Wire + 25, 0, track.Oval.Radius + track.Oval.InnerEdge - 12);
		circle.AddChild(Kit.Sign("WINNER'S CIRCLE", Skin.DataBold, 0.42f, Skin.Green, new Vector3(0, 1.83f, -5.56f)));
		track.AddChild(circle);
	}
}
