using System;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Race.Scenery;

namespace HorseGame.Race;

/// <summary>
/// The dirt, turf or water the hooves throw up. The strides say when each hoof last left the ground and where, so all of
/// it is worked out anew for every picture: nothing is lost by a pause, a seek or a different speed.
/// </summary>
public sealed partial class Kickback : Node3D
{
	/// <summary>Seconds a step can be seen, and how many steps of one horse can be in the air at once.</summary>
	private const double Life = 1.1;
	private const int Steps = 13;

	/// <summary>In a stride on the left lead: when each hoof lands, and which side it is on (1 left). Hind, hind, fore, fore.</summary>
	private static readonly (double Lands, int Side, bool Fore)[] Falls = [(0, -1, false), (0.11, 1, false), (0.31, -1, true), (0.45, 1, true)];
	private const double OnTheGround = 0.20;

	/// <summary>The push out of the gate: this long after it opens, this far behind the middle of the horse.</summary>
	private const double Push = 0.30, PushFrom = -0.9;

	private RaceField _field;
	private MultiMesh _clods, _puffs;
	private float[] _numbers;

	public static Kickback Create(RaceShow show, RaceField field)
	{
		var (surface, wet) = (show.Recording.Path.Course.Surface, Racetrack.Wetness(show.Going));
		var kickback = new Kickback { Name = "Kickback", _field = field };
		var count = field.Now.Length * Steps;
		kickback._numbers = new float[count * 16];
		var clod = new Shapes();
		var rng = Core.Rng.Stream(0, "clods");
		Color Any() => new((float)rng.Next(), (float)rng.Next(), (float)rng.Next());
		for (var i = 0; i < 9; i++)
			clod.Ball(Vector3.Zero, new Vector3(0.030f, 0.022f, 0.036f), Any(), 5, 3);
		var bits = Painted("clods");
		var (light, dark) = surface switch { Surface.Turf => ("7d9a4e", "5d5a34"), Surface.Dirt => ("a07a55", "6b4c33"), _ => ("6d645a", "4c453e") };
		if (wet > 0.6f && surface != Surface.Turf)
			(light, dark) = ("a8a196", "4a3a2c"); // water and mud
		bits.SetShaderParameter("light_bit", new Color(light));
		bits.SetShaderParameter("dark_bit", new Color(dark));
		bits.SetShaderParameter("size", surface switch { Surface.Turf => 0.7f + 0.5f * wet, Surface.Dirt => 1f, _ => 0.6f });
		kickback._clods = kickback.Layer(clod.Build(thin: false), bits, count);

		var disc = new Shapes();
		for (var i = 0; i < 3; i++)
			disc.Quad(Any());
		var dust = Painted("puffs");
		// Dry dirt smokes, turf hardly does, and a wet track makes spray.
		var dry = 1 - Mathf.SmoothStep(0.1f, 0.5f, wet);
		var spray = Mathf.SmoothStep(0.6f, 1, wet);
		dust.SetShaderParameter("colour", new Color("c9a77f").Lerp(new Color("b9b8b2"), spray));
		dust.SetShaderParameter("thickness", (surface switch { Surface.Dirt => 0.34f, Surface.Turf => 0.05f, _ => 0.12f }) * dry + spray * 0.30f);
		dust.SetShaderParameter("life", (float)Life);
		dust.SetShaderParameter("spread", 1 - 0.35f * spray);
		kickback._puffs = kickback.Layer(disc.Build(thin: false), dust, count);
		return kickback;
	}

	private static ShaderMaterial Painted(string shader) => new() { Shader = GD.Load<Shader>($"res://game/Race/Scenery/{shader}.gdshader") };

	private MultiMesh Layer(Mesh mesh, Material material, int count)
	{
		var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = count, CustomAabb = new Aabb(new Vector3(-900, -1, -500), new Vector3(1800, 12, 1000)) };
		AddChild(new MultiMeshInstance3D { Multimesh = many, MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		return many;
	}

	public void ShowAt(double time)
	{
		var slot = 0;
		for (var horse = 0; horse < _field.Now.Length; horse++)
		{
			var used = slot + Steps;
			ref readonly var now = ref _field.Now[horse];
			if (time > Push && time < Push + Life)
				Throw(ref slot, _field.At(0, horse), PushFrom, 0, time - Push, 1.1f, horse);
			var often = _field.StridesPerSecond(time, horse);
			// It takes speed to dig in.
			var force = Mathf.Clamp((now.Speed - 5) / 11, 0, 1);
			if (often > 0.3 && force > 0)
				for (var stride = Math.Floor(now.Moment.Strides); stride >= 0 && slot < used; stride--)
					foreach (var (lands, side, fore) in Falls)
					{
						var since = now.Moment.Strides - stride - lands;
						var age = (since - OnTheGround) / often;
						if (age < 0 || age > Life || slot >= used)
							continue;
						var length = now.Moment.Length * _field.Size(horse);
						Throw(ref slot, now, (fore ? 1.3 : 0.25) - since * length, (now.Moment.RightLead > 0.5f ? -side : side) * 0.13, age, force * (fore ? 0.7f : 1), horse + (float)(stride % 97) * 0.13f + (float)lands);
					}
			while (slot < used)
				_numbers[slot++ * 16 + 12] = -1;
		}
		_clods.Buffer = _numbers;
		_puffs.Buffer = _numbers;
	}

	/// <summary>Writes down one step: its place on the ground, the way the horse ran, how long ago and how hard.</summary>
	/// <param name="forward">Metres from the middle of the horse as it is now.</param>
	private void Throw(ref int slot, in Stance stance, double forward, double left, double age, float force, float seed)
	{
		var place = _field.Ground(stance.Along + forward, stance.Across - left - Math.Tan(stance.Drift) * -forward);
		var (x, z) = (place.Basis.X, place.Basis.Z);
		ReadOnlySpan<float> numbers = [x.X, 0, z.X, place.Origin.X, 0, 1, 0, 0, x.Z, 0, z.Z, place.Origin.Z, (float)age, force, Mathf.PosMod(seed * 0.618f, 1), 0];
		numbers.CopyTo(_numbers.AsSpan(slot++ * 16));
	}
}
