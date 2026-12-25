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

	/// <summary>A flat piece of ground in two colours: bands across x (mown grass) or along it (harrowed dirt).</summary>
	protected void Ground(float x0, float x1, float z0, float z1, float y, Color light, Color dark, float band, bool along = false)
	{
		var shader = new Shader
		{
			Code = """
				shader_type spatial;
				uniform vec3 light : source_color;
				uniform vec3 dark : source_color;
				uniform float band = 6.0;
				uniform bool along = false;
				varying vec3 world;
				float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
				float noise(vec2 p) {
					vec2 i = floor(p), f = fract(p);
					f = f * f * (3.0 - 2.0 * f);
					return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
				}
				void vertex() { world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
				void fragment() {
					float s = along ? world.z : world.x;
					float width = fwidth(s) / band + 0.04;
					float mown = smoothstep(-width, width, sin(s * PI / band) * 0.5);
					float fade = clamp(1.0 - fwidth(s) / band, 0.0, 1.0);
					vec3 c = mix(dark, light, mix(0.5, mown, fade));
					c *= 0.93 + 0.14 * (0.6 * noise(world.xz * 0.35) + 0.4 * noise(world.xz * 2.7));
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
		material.SetShaderParameter("along", along);
		AddChild(new MeshInstance3D
		{
			Mesh = new PlaneMesh { Size = new Vector2(x1 - x0, z1 - z0) },
			MaterialOverride = material,
			Position = new Vector3((x0 + x1) / 2, y, (z0 + z1) / 2),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		});
	}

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
			SkyTopColor = new Color("6fa6c4"), SkyHorizonColor = Horizon, SkyCurve = 0.17f,
			GroundHorizonColor = Horizon, GroundBottomColor = new Color("8d9a72"), GroundCurve = 0.06f,
			SunAngleMax = 24, SunCurve = 0.12f,
		};
		var environment = new Environment
		{
			BackgroundMode = Environment.BGMode.Sky,
			Sky = new Sky { SkyMaterial = sky },
			AmbientLightSource = Environment.AmbientSource.Color,
			AmbientLightColor = new Color("b9cfd8"),
			AmbientLightEnergy = 0.62f,
			TonemapMode = Environment.ToneMapper.Filmic,
			TonemapWhite = 3.2f,
			SsaoEnabled = true, SsaoRadius = 1.0f, SsaoIntensity = 1.6f,
			FogEnabled = true, FogLightColor = new Color("ecd9ba"), FogDensity = 0.0011f, FogSkyAffect = 0, FogSunScatter = 0.12f,
		};
		AddChild(new WorldEnvironment { Environment = environment });
		float azimuth = Mathf.DegToRad(Sun.X), height = Mathf.DegToRad(Sun.Y);
		var towards = new Vector3(Mathf.Cos(height) * Mathf.Sin(azimuth), Mathf.Sin(height), Mathf.Cos(height) * Mathf.Cos(azimuth));
		AddChild(new DirectionalLight3D
		{
			LightColor = new Color("ffe0b2"), LightEnergy = 1.55f, LightAngularDistance = 0.5f, ShadowEnabled = true,
			DirectionalShadowMaxDistance = 130, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits,
			ShadowBlur = 1.2f, Basis = Basis.LookingAt(-towards, Vector3.Up),
		});
	}
}
