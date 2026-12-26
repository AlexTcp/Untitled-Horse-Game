using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core;

namespace HorseGame.Mornings;

/// <summary>
/// Warm air in a cold morning: the breath of horses, steam off a bucket, off a pool or off a horse that has just been washed.
/// Where every puff is follows from the time alone.
/// </summary>
public sealed partial class Vapour : MultiMeshInstance3D
{
	private const int Most = 96;

	private readonly List<Action<double>> _sources = [];
	private int _used;

	public static Vapour Create(Vector3 toSun)
	{
		var paint = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Mornings/vapour.gdshader"), RenderPriority = 1 };
		paint.SetShaderParameter("to_sun", toSun);
		return new Vapour
		{
			Name = "Vapour", MaterialOverride = paint, CastShadow = ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-2000, -10, -2000), new Vector3(4000, 60, 4000)),
			Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = Most, VisibleInstanceCount = 0 },
		};
	}

	public void ShowAt(double time)
	{
		_used = 0;
		foreach (var source in _sources)
			source(time);
		Multimesh.VisibleInstanceCount = _used;
	}

	private void Puff(Vector3 at, float size, float age, float own, float thick)
	{
		if (_used >= Most || thick <= 0.004f)
			return;
		Multimesh.SetInstanceTransform(_used, new Transform3D(Basis.FromScale(Vector3.One * size), at));
		Multimesh.SetInstanceCustomData(_used++, new Color(age, own, thick, 0));
	}

	/// <summary>Steam that rises all the time.</summary>
	/// <param name="where">From somewhere within this box, wherever it is at a moment.</param>
	/// <param name="size">Of a puff when it goes, in metres.</param>
	public void Steam(Func<double, Transform3D> where, Vector3 box, int puffs, float size, float rise, float thick, double lasts = 2.4)
	{
		var rng = Rng.Stream(0, $"steam {_sources.Count}");
		var own = new (Vector3 At, double Phase, float Own)[puffs];
		for (var i = 0; i < puffs; i++)
			own[i] = (new Vector3((float)rng.Range(-0.5, 0.5), (float)rng.Range(-0.5, 0.5), (float)rng.Range(-0.5, 0.5)) * box, (i + rng.Next()) / puffs, (float)rng.Next());
		_sources.Add(time =>
		{
			foreach (var (at, phase, seed) in own)
			{
				var turns = time / lasts + phase;
				var age = (float)(turns - Math.Floor(turns));
				var sway = 0.10f * age * Mathf.Sin(seed * 20 + age * 5);
				Puff(where(time - age * lasts) * at + new Vector3(sway + 0.10f * age, rise * age * (float)lasts, sway * 0.6f), size * (0.45f + 0.9f * age), age, seed + (float)Math.Floor(turns) * 0.377f % 1, thick * Mathf.SmoothStep(0, 0.18f, age) * Mathf.Pow(1 - age, 1.4f));
			}
		});
	}

	/// <summary>A horse breathes out every so often: two small clouds that stay behind when it moves on.</summary>
	/// <param name="nose">Where its nostrils are, their Z the way they point.</param>
	/// <param name="every">Seconds from breath to breath.</param>
	/// <param name="lasts">Seconds until it is gone.</param>
	public void Breath(Func<double, Transform3D> nose, double every, float thick = 0.34f, double start = 0, double lasts = 1.25)
	{
		const int parts = 4;
		var share = 0.42;                          // of a breath goes out
		_sources.Add(time =>
		{
			for (var breath = (int)Math.Ceiling((time - start - lasts) / every) - 1; breath * every + start <= time; breath++)
				for (var i = 0; i < parts; i++)
				{
					var born = start + (breath + share * i / parts) * every;
					var age = (time - born) / lasts;
					if (age is < 0 or >= 1)
						continue;
					var from = nose(born);
					var own = Mathf.PosMod(breath * 0.618f + i * 0.271f, 1);
					var gone = (float)(1 - Math.Exp(-age * lasts * 3.2)) * 0.34f;
					// It is taken along for a moment.
					var taken = (nose(born + 0.02).Origin - from.Origin) / 0.02f * (float)((1 - Math.Exp(-age * lasts * 5)) / 5);
					Puff(from.Origin + taken + from.Basis.Z.Normalized() * gone + from.Basis.X.Normalized() * (0.05f * (i % 2 * 2 - 1) * (1 + gone * 3)) + Vector3.Up * (0.16f * (float)age), 0.12f + 0.42f * (float)age, (float)age, own, thick * Mathf.SmoothStep(0, 0.10f, (float)age) * Mathf.Pow(1 - (float)age, 1.6f));
				}
		});
	}
}
