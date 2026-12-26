using Godot;
using HorseGame.Race.Scenery;

namespace HorseGame.Figures;

/// <summary>Small things for people's hands.</summary>
public static class Props
{
	/// <summary>A camera, its lens along +Z.</summary>
	public static MeshInstance3D Camera(bool large)
	{
		var (body, ring) = (new Color("1b1b1e"), new Color("3a3a3e"));
		var length = large ? 0.24f : 0.13f;
		return new Shapes().Box(Vector3.Zero, new Vector3(0.145f, 0.10f, 0.072f), body).Box(new Vector3(0, 0.062f, 0), new Vector3(0.055f, 0.035f, 0.06f), body)
			.Drum(new Vector3(0, -0.005f, 0.03f), new Vector3(0, -0.005f, 0.03f + length), 0.034f, large ? 0.048f : 0.038f, body).Drum(new Vector3(0, -0.005f, 0.03f + length), new Vector3(0, -0.005f, 0.035f + length), 0.030f, 0.030f, ring).Stand(Vector3.Zero);
	}

	/// <summary>An open umbrella whose handle is at the origin, for the right hand of somebody who faces +Z.</summary>
	public static MeshInstance3D Umbrella(Color one, Color other)
	{
		var top = new Vector3(0.10f, 0.98f, -0.13f);
		var up = top.Normalized();
		var side = up.Cross(Vector3.Back).Normalized();
		var front = side.Cross(up);
		var umbrella = new Shapes().Drum(up * -0.14f, top + up * 0.07f, 0.010f, 0.008f, new Color("2a2420"), 8).Drum(up * -0.20f, up * 0.03f, 0.017f, 0.015f, new Color("5b3a22"), 10);
		(float Out, float Down)[] rings = [(0.01f, 0), (0.20f, 0.030f), (0.37f, 0.100f), (0.51f, 0.205f), (0.61f, 0.330f)];
		Vector3 At(int rib, int level)
		{
			var turn = rib * Mathf.Tau / 16;
			// Between two ribs the cloth hangs through a little.
			var slack = rib % 2 == 1 ? 0.955f : 1;
			return top + (side * Mathf.Cos(turn) + front * Mathf.Sin(turn)) * rings[level].Out * slack - up * (rings[level].Down * (2 - slack));
		}
		for (var panel = 0; panel < 16; panel++)
			for (var ring = 0; ring + 1 < rings.Length; ring++)
			{
				var colour = panel / 2 % 2 == 0 ? one : other;
				Vector3[] corners = [At(panel, ring + 1), At(panel, ring), At(panel + 1, ring), At(panel + 1, ring + 1)];
				umbrella.Face(colour, corners).Face(colour.Darkened(0.35f), corners[3], corners[2], corners[1], corners[0]);
			}
		return umbrella.Stand(Vector3.Zero);
	}
}

/// <summary>Somebody with a camera round the neck: raises it to the eye and lets it sink again.</summary>
public sealed class HeldCamera
{
	private readonly Person _person;
	private readonly MeshInstance3D _camera;
	private readonly Transform3D _grip;

	public HeldCamera(Person person, bool large)
	{
		(_person, _camera) = (person, Props.Camera(large));
		person.AddChild(_camera);
		// At the eye, it sits so in the hand. The clip lays the hands round it at this place (CAMERA in tools/blender/person_rig.py).
		person.Show("photo", 0);
		_grip = person.Limb("Hand.R").AffineInverse() * person.Limb("Head") * new Transform3D(Basis.Identity, new Vector3(0, 0.088f, 0.170f));
	}

	/// <summary>It can be put away.</summary>
	public void Seen(bool seen) => _camera.Visible = seen;

	/// <param name="up">1 at the eye, 0 at the belt.</param>
	public void Show(double seconds, float up)
	{
		_person.Show("stand", seconds, "photo", seconds, up);
		_camera.Transform = _person.Limb("Hand.R") * _grip;
	}
}

/// <summary>A leather strap from one place to another.</summary>
public sealed partial class Strap : MeshInstance3D
{
	private const int Parts = 8;

	private readonly ImmediateMesh _band = new();

	public Strap()
	{
		(Mesh, MaterialOverride) = (_band, new StandardMaterial3D { AlbedoColor = new Color("5a3620"), Roughness = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled });
	}

	/// <param name="slack">How far it hangs through in the middle, in metres.</param>
	public void Span(Vector3 from, Vector3 to, float slack)
	{
		_band.ClearSurfaces();
		_band.SurfaceBegin(Godot.Mesh.PrimitiveType.TriangleStrip);
		var along = (to - from).Normalized();
		var side = along.Cross(Mathf.Abs(along.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
		var edge = side.Cross(along) * 0.011f;
		for (var i = 0; i <= Parts; i++)
		{
			var t = i / (float)Parts;
			var at = from.Lerp(to, t) + Vector3.Down * (slack * 4 * t * (1 - t));
			foreach (var end in new[] { -1, 1 })
			{
				_band.SurfaceSetNormal(side);
				_band.SurfaceAddVertex(at + edge * end);
			}
		}
		_band.SurfaceEnd();
	}
}
