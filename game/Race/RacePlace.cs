using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Mornings;
using HorseGame.Race.Scenery;

namespace HorseGame.Race;

/// <summary>
/// A race that has been run, to take pictures of: the track on that day, and the horses wherever they were at any moment.
/// Whoever comes for a picture chooses the moment, and where to stand.
/// </summary>
public abstract partial class RacePlace : Place
{
	private Kickback _kickback;
	private RaceOrder _order;
	private Mood _mood;

	protected RaceShow Show { get; private set; }
	protected Racetrack Track { get; private set; }
	protected RaceField Field { get; private set; }

	/// <summary>Everybody who works there.</summary>
	protected Life Life { get; private set; }

	protected Core.Racing.RacePath Path => Show.Path;
	protected double Width => Path.Course.Width;

	protected override Vector3 ToSun => Track.ToSun;
	protected override FogVolume Haze => Track.Haze;

	/// <summary>Builds the track and everybody on it, in several goes: a running game can draw a picture between them.</summary>
	/// <param name="bare">Without rails: they stand between the horses and whoever looks from the infield.</param>
	protected IEnumerable<Node> Build(RaceShow show, bool bare)
	{
		Show = show;
		AddChild(Track = Racetrack.Create(show));
		yield return Track;
		AddChild(Field = RaceField.Create(show));
		yield return Field;
		AddChild(_kickback = Kickback.Create(show, Field, Track));
		yield return _kickback;
		AddChild(Life = Life.Create(show, Field, Track));
		yield return Life;
		var (light, dark) = Track.Soil(show.Path.Course.Surface);
		Field.Earth(dark.Lerp(light, 0.22f));
		(_order, _mood) = (new RaceOrder(show), new Mood(show));
		if (!bare)
			yield break;
		var rails = new[] { "rail_bar", "rail_post", "rail_pipe", "rail_stake" }.Select(Kit.Mesh).ToList();
		foreach (var part in Track.FindChildren("*", nameof(MultiMeshInstance3D), true, false).Cast<MultiMeshInstance3D>().Where(m => rails.Contains(m.Multimesh.Mesh)))
			part.Visible = false;
	}

	protected override void Seen(Camera3D camera, double time)
	{
		Track.SeenFrom(camera, time);
		Life.ShowAt(time, camera.Position);
	}

	/// <summary>Everybody as they were at a moment.</summary>
	protected void Hold(double time)
	{
		Field.ShowAt(time);
		_kickback.ShowAt(time);
		_order.Update(time);
		Track.ShowAt(time, _order, _mood.At(time));
	}

	/// <summary>When the leader comes to a place on the course.</summary>
	protected double When(double along)
	{
		for (var time = 0.0; time < Field.End; time += 0.05)
			if (Enumerable.Range(0, Field.Now.Length).Max(i => Field.At(time, i).Along) >= along)
				return time;
		return Field.End;
	}

	/// <summary>A place on the course, out from the inside rail.</summary>
	protected Vector3 At(double along, double across, double up = 0) => Field.Ground(along, across).Origin + Vector3.Up * (float)up;

	/// <summary>
	/// A view of a place on the course.
	/// </summary>
	/// <param name="around">Where the camera stands as seen from there: 0 right before the horses, 90 on the side of the stand, -90 in the infield, 180 behind.</param>
	/// <param name="wide">Metres from side to side of the picture.</param>
	/// <param name="shape">How wide the picture is for its height.</param>
	/// <param name="up">How far over the ground the middle of the picture is, in its heights.</param>
	protected View From(double along, double across, float around, float far, float high, float wide, float shape, float up = 0.40f)
	{
		var ground = Field.Ground(along, across);
		var turn = Mathf.DegToRad(around);
		var tall = wide / shape;
		var eye = ground.Origin + far * (Mathf.Cos(turn) * ground.Basis.Z - Mathf.Sin(turn) * ground.Basis.X) + Vector3.Up * high;
		var target = ground.Origin + Vector3.Up * (up * tall);
		return new View(eye, target, Mathf.RadToDeg(2 * Mathf.Atan(tall / 2 / eye.DistanceTo(target))));
	}

	/// <summary>Where a horse and its rider are in a picture: across it and up it from -1 to 1.</summary>
	protected readonly record struct Seat(float Left, float Right, float Middle, float Feet, float Cap, float Far)
	{
		/// <summary>How much of the height of the picture they take.</summary>
		public float Size => (Cap - Feet) / 2;

		public bool Whole => Left >= -1 && Right <= 1;
	}

	/// <summary>Finds a point in a picture.</summary>
	protected static Func<Vector3, (Vector2 At, float Far)> On(View view, float shape)
	{
		var seen = new Transform3D(Basis.LookingAt(view.Target - view.Eye), view.Eye).AffineInverse();
		var half = Mathf.Tan(Mathf.DegToRad(view.Fov) / 2);
		return place =>
		{
			var p = seen * place;
			return (new Vector2(p.X / (-p.Z * half * shape), p.Y / (-p.Z * half)), -p.Z);
		};
	}

	/// <summary>Where a horse is in a picture, or null when nothing of it is.</summary>
	protected Seat? In(Func<Vector3, (Vector2 At, float Far)> on, Stance horse)
	{
		var ground = Field.Ground(horse.Along, horse.Across);
		var (middle, far) = on(ground.Origin + Vector3.Up * 1.2f);
		if (far < 3)
			return null;
		var (nose, tail) = (on(ground * new Vector3(0, 1.4f, 1.9f)).At.X, on(ground * new Vector3(0, 1.4f, -1.3f)).At.X);
		var seat = new Seat(Math.Min(nose, tail) - 0.03f, Math.Max(nose, tail) + 0.03f, middle.X, on(ground.Origin).At.Y, on(ground.Origin + Vector3.Up * 2.6f).At.Y, far);
		return seat.Right < -1 || seat.Left > 1 ? null : seat;
	}

	/// <summary>A rail along a stretch of the course, in place of those that were left out.</summary>
	/// <param name="across">Metres from the inside rail.</param>
	protected Node3D Rail(double along, double across, double reach = 60)
	{
		var white = new Color("d9d5c9");
		var rail = new Shapes();
		for (var s = along - reach; s < along + reach; s += 3)
			rail.Beam(At(s, across, 1.12), At(s + 3, across, 1.12), 0.10f, white).Beam(At(s, across, 0.62), At(s + 3, across, 0.62), 0.07f, white).Beam(At(s, across), At(s, across, 1.12), 0.09f, white);
		var stands = rail.Stand(Vector3.Zero);
		AddChild(stands);
		return stands;
	}
}
