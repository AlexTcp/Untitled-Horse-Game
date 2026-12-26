using System;
using Godot;
using HorseGame.Core;

namespace HorseGame.Race.Scenery;

/// <summary>
/// A flock on the water of the infield. When the horses thunder down the stretch it goes up, and flies along behind them
/// for a while. Where every bird is follows from the time alone.
/// </summary>
public sealed partial class Geese : MultiMeshInstance3D
{
	private const int Flock = 17;

	/// <summary>Seconds the climb takes, and how fast they fly.</summary>
	private const double Climb = 7, Pace = 13.5;

	private readonly record struct Bird(Vector3 Rests, float Faces, double Leaves, Vector2 Slot, float Beat, float Size);

	private Bird[] _birds;
	private Vector3 _middle;

	/// <summary>Where the first of them is at a moment, when they only come past.</summary>
	private Func<double, Transform3D> _way;

	/// <param name="when">When the field is closest to a place.</param>
	public static Geese Create(Racetrack track, Func<Vector3, double> when)
	{
		var geese = Of(Flock, "geese");
		var rng = Rng.Stream(0, "geese:" + track.Land.Setting);
		var pond = track.Land.PondAt;
		geese._middle = pond;
		var leaves = when(pond) - 0.6;
		for (var i = 0; i < Flock; i++)
		{
			// Somewhere on the water, in a loose bunch.
			var at = pond;
			for (var attempt = 0; attempt < 40; attempt++)
			{
				var angle = rng.Range(0, Math.Tau);
				var place = pond + new Vector3((float)(Math.Cos(angle) * rng.Range(1, 15)), 0, (float)(Math.Sin(angle) * rng.Range(1, 7)));
				if (track.Land.Swims(place.X, place.Z) > 1.2f)
				{
					at = place;
					break;
				}
			}
			at.Y = Land.WaterLevel;
			// In the air they string out in a wedge behind the first.
			var rank = (i + 1) / 2;
			geese._birds[i] = new Bird(at, (float)rng.Range(0, Math.Tau), leaves + rank * 0.16 + rng.Range(0, 0.5), Slot(i, rng), (float)rng.Range(0, 1), (float)rng.Range(0.95, 1.2));
		}
		return geese;
	}

	/// <summary>A flock that only comes past far off, in a wedge and against the light.</summary>
	/// <param name="way">Where the first of them is at a moment, its Z the way they fly.</param>
	public static Geese Past(Func<double, Transform3D> way, int birds)
	{
		var geese = Of(birds, "geese_far");
		(geese._way, geese.CastShadow) = (way, ShadowCastingSetting.Off);
		var rng = Rng.Stream(0, "geese coming past");
		for (var i = 0; i < birds; i++)
			geese._birds[i] = new Bird(Vector3.Zero, 0, 0, Slot(i, rng), (float)rng.Range(0, 1), (float)rng.Range(0.95, 1.2));
		return geese;
	}

	private static Geese Of(int birds, string paint) => new()
	{
		Name = "Geese", _birds = new Bird[birds], CustomAabb = new Aabb(new Vector3(-600, -10, -400), new Vector3(1200, 80, 800)),
		Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = Goose(), InstanceCount = birds },
		MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>($"res://game/Race/Scenery/{paint}.gdshader") },
	};

	/// <summary>The place of a bird in the wedge: how far ahead of the first, and to which side.</summary>
	private static Vector2 Slot(int i, Rng rng) => new(-((i + 1) / 2) * 1.9f + (float)rng.Normal(0, 0.3), (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 1.5f + (float)rng.Normal(0, 0.25));

	public void ShowAt(double time)
	{
		for (var i = 0; i < _birds.Length; i++)
		{
			var bird = _birds[i];
			if (_way != null)
			{
				// One arm of the wedge a little higher than the other, so that it is one from the ground as well.
				var place = _way(time);
				var sways = new Vector3(bird.Slot.Y, 0.35f * bird.Slot.Y + 0.35f * Mathf.Sin((float)time * 1.7f + bird.Beat * 6), bird.Slot.X);
				Put(i, new Transform3D(place.Basis.Scaled(Vector3.One * bird.Size), place * sways), 1, (float)(time * 3.4 + bird.Beat));
				continue;
			}
			var gone = time - bird.Leaves;
			if (gone < 0)
			{
				// Paddling about a little.
				var t = (float)time * 0.11f + bird.Beat * 40;
				var drift = new Vector3(Mathf.Sin(t) * 1.1f, 0, Mathf.Cos(t * 0.83f) * 0.6f);
				var turn = bird.Faces + Mathf.Sin(t * 0.7f) * 0.8f;
				Put(i, new Transform3D(new Basis(Vector3.Up, turn).Scaled(Vector3.One * bird.Size), bird.Rests + drift), 0, 0);
				continue;
			}
			// A run over the water, then up, and in line with the others.
			var up = (float)Mathf.SmoothStep(0.5, Climb, gone);
			var far = (float)(gone < 2.4 ? Pace * gone * gone / 4.8 : Pace * (gone - 1.2));
			var line = (float)Mathf.SmoothStep(0.5, 5, gone);
			var bend = (float)Math.Max(0, gone - 9) * 0.10f;                         // later they swing away over the backstretch
			Vector3 On(float along)
			{
				if (bend <= 0)
					return new Vector3(along, 0, 0);
				var straight = (float)(Pace * (9 - 1.2));
				var over = Math.Max(0, along - straight);
				return new Vector3(Math.Min(along, straight) + Mathf.Sin(Math.Min(over / 95, 2.6f)) * 95, 0, -(1 - Mathf.Cos(Math.Min(over / 95, 2.6f))) * 95);
			}
			var spot = On(far + bird.Slot.X * line);
			var ahead = On(far + bird.Slot.X * line + 1) - spot;
			var facing = Mathf.Atan2(ahead.X, ahead.Z);
			var start = (float)Mathf.SmoothStep(0, 1.2, gone);
			var home = bird.Rests.Lerp(_middle + new Vector3(0, 0, bird.Slot.Y), line);
			var height = 11.5f * up + 0.35f * Mathf.Sin((float)gone * 1.7f + bird.Beat * 6) * up + 0.25f * start;
			var pitch = -0.30f * start * (1 - Mathf.SmoothStep(0.6f, 1, up));
			var basis = new Basis(Vector3.Up, Mathf.LerpAngle(bird.Faces, facing, start)) * new Basis(Vector3.Right, pitch);
			Put(i, new Transform3D(basis.Scaled(Vector3.One * bird.Size), home + spot + Vector3.Up * height), start, (float)(gone * 3.4 + bird.Beat));
		}
	}

	private void Put(int i, Transform3D place, float open, float beat)
	{
		Multimesh.SetInstanceTransform(i, place);
		Multimesh.SetInstanceCustomData(i, new Color(open, beat - Mathf.Floor(beat), i / (float)_birds.Length, 0));
	}

	/// <summary>A goose looking along +Z, the water at 0, wings spread. COLOR.r is what a part is: 0 white, 0.5 the dark ends of the wings, 1 bill and feet. COLOR.g is 1 on a wing, and UV.x how far out.</summary>
	private static ArrayMesh Goose()
	{
		static Color Part(float kind, float wing = 0) => new(kind, wing, 0);
		var goose = new Shapes()
			.Ball(new Vector3(0, 0.09f, -0.02f), new Vector3(0.125f, 0.115f, 0.30f), Part(0), 9, 6)
			.Ball(new Vector3(0, 0.15f, -0.30f), new Vector3(0.065f, 0.035f, 0.13f), Part(0), 6, 4)
			.Drum(new Vector3(0, 0.13f, 0.20f), new Vector3(0, 0.30f, 0.33f), 0.055f, 0.036f, Part(0), 7)
			.Drum(new Vector3(0, 0.30f, 0.33f), new Vector3(0, 0.43f, 0.36f), 0.036f, 0.032f, Part(0), 7)
			.Ball(new Vector3(0, 0.455f, 0.385f), new Vector3(0.040f, 0.042f, 0.062f), Part(0), 7, 5)
			.Drum(new Vector3(0, 0.450f, 0.435f), new Vector3(0, 0.435f, 0.515f), 0.022f, 0.010f, Part(1), 6);
		foreach (var side in new[] { -1f, 1f })
		{
			// Two panels, seen from above and below. The shader folds them in on the water.
			Vector3 At(float out_, float back) => new(side * out_, 0.17f, back);
			void Panel(Color color, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
			{
				goose.Face(color, a, b, c, d);
				goose.Face(color, d, c, b, a);
			}
			Panel(Part(0, 1), At(0.08f, 0.13f), At(0.42f, 0.17f), At(0.42f, -0.10f), At(0.08f, -0.15f));
			Panel(Part(0, 1), At(0.42f, 0.17f), At(0.66f, 0.08f), At(0.62f, -0.10f), At(0.42f, -0.10f));
			Panel(Part(0.5f, 1), At(0.66f, 0.08f), At(0.88f, -0.06f), At(0.80f, -0.13f), At(0.62f, -0.10f));
		}
		return goose.Build(thin: false);
	}
}
