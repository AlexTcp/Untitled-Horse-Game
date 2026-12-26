using System;
using System.Linq;
using Godot;
using HorseGame.Core.Content;
using HorseGame.Core.Racing;
using HorseGame.Mornings;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Dev;

/// <summary>
/// A racetrack from high above, for the prints on which the way of a race is drawn. See <see cref="CourseView"/>. Like on an
/// old map, what matters is drawn larger than it is: rails, trees, sails and the stand.
/// </summary>
public sealed partial class CoursePlace : Place
{
	/// <summary>How much larger trees are drawn, and the stand of a track: the smaller it is, the more.</summary>
	private const float Larger = 1.75f;
	private float Grand => _track.Land.Setting == Setting.Park ? 1.35f : 1.7f;

	private Racetrack _track;
	private TrackDef _def;

	protected override Vector3 ToSun => _track.ToSun;

	public static CoursePlace Of(TrackDef track, TimeOfYear year)
	{
		var place = new CoursePlace { Name = "Course", _def = track };
		place.AddChild(place._track = Racetrack.Create(RaceShow.Empty(track, year)));
		place._track.ShowAt(0, null, 0);
		place.Redraw(year);
		place.SetUp();
		return place;
	}

	/// <summary>Makes a map out of the place.</summary>
	private void Redraw(TimeOfYear year)
	{
		// From so far off there would be nothing but air between.
		foreach (var air in _track.FindChildren("*", nameof(WorldEnvironment), true, false).Cast<WorldEnvironment>())
			air.Environment.FogEnabled = false;
		var (half, middle) = Stand.Extent(_track);
		var trees = new[] { "tree_a", "tree_b", "tree_c", Foliage.Poplar }.Select(kind => (Mesh)Foliage.Tree(kind, year)).ToList();
		foreach (var part in _track.FindChildren("*", nameof(GeometryInstance3D), true, false).Cast<GeometryInstance3D>())
		{
			part.VisibilityRangeEnd = 0;
			var shader = (part.MaterialOverride as ShaderMaterial)?.Shader.ResourcePath ?? "";
			if (shader.EndsWith("drift.gdshader"))
				part.Visible = false;
			else if (shader.EndsWith("ground.gdshader"))
			{
				var ground = (ShaderMaterial)part.MaterialOverride;
				ground.SetShaderParameter("paved", new Vector2(99999, 99999));
				ground.SetShaderParameter("bank", ground.GetShaderParameter("wild"));
			}
			if (part is MultiMeshInstance3D { Multimesh: var many } && trees.Contains(many.Mesh))
				for (var i = 0; i < many.InstanceCount; i++)
				{
					var at = many.GetInstanceTransform(i);
					many.SetInstanceTransform(i, new Transform3D(at.Basis.Scaled(Vector3.One * Larger), at.Origin));
				}
			// The stand and everybody in it make room for a larger one.
			var at_ = part.Transform;
			for (var over = part.GetParent(); over is Node3D node && over != _track; over = over.GetParent())
				at_ = node.Transform * at_;
			var box = at_ * part.GetAabb();
			if (box.GetCenter() is var seen && Math.Abs(seen.X - middle) < half + 20 && seen.Z > _track.StandFront - 9 && seen.Z < _track.StandFront + 26 && box.Size.X < 2 * half + 60)
				part.Visible = false;
		}
		foreach (var boat in _track.GetChildren().OfType<MeshInstance3D>().Where(b => b.Position.Y == Land.WaterLevel && b.GetAabb().Size.X < 12))
			boat.Scale = Vector3.One * 3;

		var style = Architecture.Of(_track.Land.Setting);
		var sections = (int)Math.Round(2 * half / 12);
		var stand = new Node3D { Position = new Vector3(middle, 0, _track.StandFront + 4), Rotation = new Vector3(0, Mathf.Pi, 0), Scale = Vector3.One * Grand };
		AddChild(stand);
		for (var i = 0; i < sections; i++)
		{
			var end = i == 0 || i == sections - 1;
			var piece = Kit.Piece(style.Tower != null && i == sections / 2 ? style.Tower : style.Stand + (end ? "_end" : "_mid"));
			piece.Transform = new Transform3D(Basis.FromScale(new Vector3(i == 0 ? -1 : 1, 1, 1)), new Vector3((i + 0.5f - sections / 2f) * 12, 0, 0));
			stand.AddChild(piece);
		}
		AddChild(Drawn(half * Grand, middle).Stand(Vector3.Zero));
	}

	/// <summary>What is drawn over the ground: the rails, every chute, and how the carriages come.</summary>
	private Shapes Drawn(float half, float middle)
	{
		var map = new Shapes();
		var oval = _track.Oval;
		void Rail(Vector3 from, Vector3 to) => map.Beam(from + Vector3.Up * 1.6f, to + Vector3.Up * 1.6f, 1.5f, Skin.Paper);
		foreach (var edge in oval.Bands.SelectMany(b => new[] { b.From - 0.6f, b.To + 0.6f }))
			for (var i = 0; i < 160; i++)
				Rail(oval.At(oval.Lap(edge) * i / 160, edge).Origin, oval.At(oval.Lap(edge) * (i + 1) / 160, edge).Origin);
		foreach (var def in _def.Courses)
		{
			var course = def.Build();
			// Of the chutes that share a place the longest is enough.
			foreach (var path in def.Distances.Select(d => new RacePath(course, d)).Where(p => p.Chute > 20).GroupBy(p => p.Place(0, 0).Z > 0).Select(g => g.MaxBy(p => p.Chute)))
			{
				Vector3 At(double along, double across)
				{
					var (x, z, _) = path.Place(along, across);
					return new Vector3((float)x, 0.5f, (float)z);
				}
				var (from, to, wide) = (-RacePath.RunUp - 10, path.Chute, course.Width);
				var (light, dark) = Racetrack.Soil(course.Surface, _track.Land.Setting);
				if (course.Surface == Surface.Turf)
					(light, dark) = Foliage.Turf(_track.Year);
				var earth = light.Lerp(dark, 0.35f);
				// It ends where the turn comes in, and another course that lies across it goes first.
				bool Free(Vector3 at) => oval.Bands.All(b => oval.Out(at.X, at.Z) is var out_ && (out_ < b.From - 1 || out_ > b.To + 1));
				if (Free(At(from, 0)))
					Rail(At(from, 0), At(from, wide));
				for (var s = from; s < to; s += 4)
				{
					var (a, b, c, d) = (At(s, 0), At(s + 4, 0), At(s + 4, wide), At(s, wide));
					if (Free(a) && Free(b))
						Rail(a, b);
					if (Free(d) && Free(c))
						Rail(d, c);
					for (var k = 0; k < 6; k++)
					{
						var (near, far) = (wide * k / 6, wide * (k + 1) / 6);
						if (!Free(At(s + 2, (near + far) / 2)))
							continue;
						(a, b, c, d) = (At(s, near), At(s + 4, near), At(s + 4, far), At(s, far));
						map.Face(earth, a, b, c, d).Face(earth, d, c, b, a);
					}
				}
			}
		}
		var paving = new Color("d9c8a5");
		var (front, back) = (_track.StandFront + 14, _track.StandFront + 66);
		void Flat(Vector2 a, Vector2 b, Vector2 c, Vector2 d) => map.Face(paving, new Vector3(a.X, 0.6f, a.Y), new Vector3(b.X, 0.6f, b.Y), new Vector3(c.X, 0.6f, c.Y), new Vector3(d.X, 0.6f, d.Y));
		Flat(new(middle - half - 8, front), new(middle + half + 8, front), new(middle + half + 8, back), new(middle - half - 8, back));
		// The drive goes off in a bend.
		Vector2 Drive(float t, float side)
		{
			var (x, z) = (middle + 10 + 120 * t * t, back - 6 + 210 * t);
			var way = new Vector2(240 * t, 210).Normalized();
			return new Vector2(x, z) + new Vector2(way.Y, -way.X) * side * 8;
		}
		for (var i = 0; i < 24; i++)
			Flat(Drive(i / 24f, -1), Drive(i / 24f, 1), Drive((i + 1) / 24f, 1), Drive((i + 1) / 24f, -1));
		return map;
	}

	protected override Scene Make(string card, Party party)
	{
		var view = CourseView.Of(_def);
		return new Scene { Still = 0, Camera = _ => view, Fill = 0 };
	}
}
