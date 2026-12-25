using System.Collections.Generic;
using Godot;

namespace HorseGame.Dev;

/// <summary>
/// Shared by the two scenes that show the environment kit: morning light, ground, a way to place pieces, and named
/// cameras. Call <c>Look("name")</c> to change the view; captures do so through the harness.
/// </summary>
public abstract partial class EnvPreview : Node3D
{
	protected static readonly Color Turf = new("7fa35a"), TurfDark = new("6c9149"), Dirt = new("a47c56"), DirtDark = new("936d49"),
		Stone = new("cdbf9f"), StoneDark = new("bdae8d"), Horizon = new("f6d9b0"), SkyBlue = new("9cc3d5");

	protected readonly Dictionary<string, (Vector3 Eye, Vector3 Target, float Fov)> Views = new();
	protected readonly RandomNumberGenerator Rng = new() { Seed = 7 };
	private readonly Dictionary<string, PackedScene> _models = new();
	private Camera3D _camera;

	/// <summary>Where the sun stands: degrees from +z towards +x, and degrees above the ground.</summary>
	protected abstract Vector2 Sun { get; }

	protected abstract void Build();

	public override void _Ready()
	{
		_camera = new Camera3D { Far = 900, Near = 0.1f };
		AddChild(_camera);
		AddLight();
		Build();
		foreach (string name in Views.Keys)
		{
			Look(name);
			break;
		}
	}

	public void Look(string view)
	{
		(Vector3 eye, Vector3 target, float fov) = Views[view];
		_camera.Fov = fov;
		_camera.LookAtFromPosition(eye, target);
	}

	/// <summary>Puts a model of the kit down. A mirrored piece is the other end of a row.</summary>
	protected Node3D Place(string model, float x, float y, float z, float turn = 0, bool mirror = false, float scale = 1)
	{
		if (!_models.TryGetValue(model, out PackedScene scene))
			_models[model] = scene = GD.Load<PackedScene>($"res://assets/models/env/{model}.glb");
		var node = scene.Instantiate<Node3D>();
		Basis basis = Basis.FromScale(new Vector3(mirror ? -scale : scale, scale, scale));
		node.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(turn)) * basis, new Vector3(x, y, z));
		AddChild(node);
		return node;
	}

	/// <summary>A flat piece of ground: grass mown in broad bands across x, or dirt combed along x by the harrow.</summary>
	protected void Ground(float x0, float x1, float z0, float z1, float y, Color light, Color dark, float band, bool harrowed = false)
	{
		var shader = new Shader
		{
			Code = """
				shader_type spatial;
				uniform vec3 light : source_color;
				uniform vec3 dark : source_color;
				uniform float band = 6.0;
				uniform bool harrowed = false;
				varying vec3 world;
				float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
				float noise(vec2 p) {
					vec2 i = floor(p), f = fract(p);
					f = f * f * (3.0 - 2.0 * f);
					return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
				}
				void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
				void fragment() {
					vec2 p = world.xz;
					float mixed;
					if (harrowed) {  // tine marks that wander a little, and wide passes of the harrow
						float s = p.y + 0.05 * noise(vec2(p.x * 0.35, p.y * 0.8));
						float fine = 1.0 - smoothstep(0.25, 0.9, fwidth(s) / band);
						float tines = 0.5 + 0.5 * sin(s * TAU / band + 2.0 * noise(vec2(p.x * 0.5, floor(s / band))));
						float passes = noise(vec2(p.x * 0.02, p.y * 0.45));
						float clods = noise(p * vec2(5.0, 11.0)) * fine;
						mixed = 0.30 + 0.34 * tines * fine + 0.17 * (1.0 - fine) + 0.42 * (passes - 0.5) + 0.22 * clods;
					} else {
						float width = fwidth(p.x) / band + 0.05;
						float mown = smoothstep(-width, width, sin(p.x * PI / band) * 0.5);
						mixed = mix(0.5, mown, clamp(1.0 - fwidth(p.x) / band, 0.0, 1.0));
					}
					vec3 c = mix(dark, light, mixed);
					c *= 0.92 + 0.16 * (0.6 * noise(p * 0.35) + 0.4 * noise(p * 2.7));
					ALBEDO = c;
					ROUGHNESS = 1.0;
					SPECULAR = 0.1;
				}
				""",
		};
		var material = new ShaderMaterial { Shader = shader };
		material.SetShaderParameter("light", light);
		material.SetShaderParameter("dark", dark);
		material.SetShaderParameter("band", band);
		material.SetShaderParameter("harrowed", harrowed);
		AddChild(new MeshInstance3D
		{
			Mesh = new PlaneMesh { Size = new Vector2(x1 - x0, z1 - z0) },
			MaterialOverride = material,
			Position = new Vector3((x0 + x1) / 2, y, (z0 + z1) / 2),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		});
	}

	/// <summary>Turns the pennant or vane of an end piece into the wind. A mirrored piece has its x the other way round.</summary>
	protected static void Wind(Node3D end, string part, float degrees, bool mirrored) =>
		((Node3D)end.FindChild(part)).RotationDegrees = new Vector3(0, mirrored ? 180 - degrees : degrees, 0);

	protected void Trees(int count, Rect2 area, string[] kinds)
	{
		for (int i = 0; i < count; i++)
		{
			float x = Rng.RandfRange(area.Position.X, area.End.X), z = Rng.RandfRange(area.Position.Y, area.End.Y);
			Place(kinds[Rng.RandiRange(0, kinds.Length - 1)], x, 0, z, Rng.RandfRange(0, 360), Rng.Randf() < 0.5f, Rng.RandfRange(0.82f, 1.2f));
		}
	}

	private void AddLight()
	{
		var sky = new ProceduralSkyMaterial
		{
			SkyTopColor = new Color("6ba4c6"), SkyHorizonColor = Horizon, SkyCurve = 0.13f,
			GroundHorizonColor = Horizon, GroundBottomColor = new Color("8d9a72"), GroundCurve = 0.06f,
			SunAngleMax = 30, SunCurve = 0.10f,
		};
		var environment = new Environment
		{
			BackgroundMode = Environment.BGMode.Sky,
			Sky = new Sky { SkyMaterial = sky },
			AmbientLightSource = Environment.AmbientSource.Color,
			AmbientLightColor = new Color("b4cfe0"),
			AmbientLightEnergy = 0.55f,
			TonemapMode = Environment.ToneMapper.Linear, TonemapExposure = 1.12f,       // linear keeps the palette as it is
			SsaoEnabled = true, SsaoRadius = 0.9f, SsaoIntensity = 1.4f,
			FogEnabled = true, FogLightColor = new Color("ecdcc0"), FogDensity = 0.0007f, FogSkyAffect = 0, FogSunScatter = 0.10f,
		};
		AddChild(new WorldEnvironment { Environment = environment });
		float azimuth = Mathf.DegToRad(Sun.X), height = Mathf.DegToRad(Sun.Y);
		var towards = new Vector3(Mathf.Cos(height) * Mathf.Sin(azimuth), Mathf.Sin(height), Mathf.Cos(height) * Mathf.Cos(azimuth));
		AddChild(new DirectionalLight3D
		{
			LightColor = new Color("ffe9c6"), LightEnergy = 1.05f, LightAngularDistance = 0.5f, ShadowEnabled = true,
			DirectionalShadowMaxDistance = 130, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
			ShadowBlur = 1.2f, Basis = Basis.LookingAt(-towards, Vector3.Up),
		});
	}
}
