using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;

namespace HorseGame.Dev;

using Skin = Godot.Skin;

/// <summary>
/// Horse, jockey and tack put together as the game does it, in morning light: a bay with black points, a face marking
/// and one white sock, a number on the cloth and two-coloured silks. It proves the masks, both UV sets, the shared bone
/// names and the clips after import. Captures call <c>Show</c>, <c>Ride</c>, <c>Mark</c> and <c>Wear</c> through the
/// harness; <c>Dump</c> writes what the engine really plays, for the numbers.
/// </summary>
public partial class HorsePreview : Node3D
{
	private const string CoatCode = """
		shader_type spatial;
		uniform vec3 body : source_color = vec3(0.45, 0.20, 0.08);
		uniform vec3 points : source_color = vec3(0.05, 0.04, 0.035);
		uniform vec3 white : source_color = vec3(0.93, 0.90, 0.84);
		uniform vec4 socks = vec4(0.0);      // left fore, right fore, left hind, right hind: 0 none, 1 at the knee or hock
		uniform float star = 0.0;
		uniform float blaze = 0.0;
		uniform float dapple = 0.0;
		uniform int show = 0;                // 1 to 5: the masks themselves
		varying vec3 place;
		float hash(vec2 p) {                 // whole numbers only: a hash by sine gives the two sides of a cell different values
			uint h = uint(int(p.x) + 4096) * 1597334673u ^ uint(int(p.y) + 4096) * 3812015801u;
			h = (h ^ (h >> 16u)) * 2246822519u;
			return float((h ^ (h >> 13u)) & 65535u) / 65535.0;
		}
		float noise(vec2 p) {
			vec2 i = floor(p), f = fract(p);
			f = f * f * (3.0 - 2.0 * f);
			return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
		}
		void vertex() { place = VERTEX; }
		void fragment() {
			vec3 c = mix(body, points, COLOR.r);
			c *= 1.0 + dapple * COLOR.b * (0.5 - noise(place.zy * 22.0 + place.x * 5.0)) * 0.7;
			float mark = 0.0;
			if (UV.x < 1.5) {
				float x = abs(UV.x - 0.5), wander = noise(UV * vec2(14.0, 26.0)) - 0.5;
				float r = length(vec2(x / 0.17, (UV.y - 0.27) / 0.075)) + 0.35 * wander;
				mark = star * (1.0 - smoothstep(0.9, 1.05, r));
				float wide = 0.13 + 0.07 * smoothstep(0.4, 0.1, UV.y) + 0.05 * smoothstep(0.7, 0.95, UV.y) + 0.05 * wander;
				float strip = (1.0 - smoothstep(wide - 0.02, wide + 0.02, x)) * smoothstep(0.17, 0.21, UV.y) * (1.0 - smoothstep(0.93, 0.98, UV.y));
				mark = max(mark, blaze * strip);
			}
			int leg = int(round(UV2.x));
			if (leg > 0 && socks[leg - 1] > 0.0) {
				float top = socks[leg - 1] + 0.10 * (noise(place.xz * 40.0) - 0.5);
				mark = max(mark, 1.0 - smoothstep(top - 0.02, top + 0.02, UV2.y));
			}
			c = mix(c, white, mark);
			ALBEDO = c * mix(vec3(0.42, 0.36, 0.36), vec3(1.0), COLOR.g);
			ROUGHNESS = 0.52;
			SPECULAR = 0.35;
			if (show > 0) {
				vec3 m = show == 1 ? vec3(COLOR.r) : show == 2 ? vec3(COLOR.g) : show == 3 ? vec3(COLOR.b)
					: show == 4 ? (UV.x < 1.5 ? vec3(UV, 0.0) : vec3(0.35)) : (leg > 0 ? vec3(float(leg) / 4.0, fract(UV2.y * 5.0), 0.2) : vec3(0.35));
				ALBEDO = vec3(0.0);
				SPECULAR = 0.0;
				EMISSION = m;
			}
		}
		""";

	private const string SilksCode = """
		shader_type spatial;
		uniform vec3 main_colour : source_color;
		uniform vec3 second : source_color;
		void fragment() {
			vec3 c = main_colour;
			if (UV.x < 1.5) {        // body: hoops, and a dot in the middle of the back
				if (fract(UV.y * 2.5) > 0.5) c = second;
			} else {                 // sleeves: an armband, and a seam down the outside
				if (abs(UV.y - 0.45) < 0.10) c = second;
				if (abs(UV.x - 2.5) < 0.05) c = second;
			}
			ALBEDO = c;
			ROUGHNESS = 0.45;
			SPECULAR = 0.4;
		}
		""";

	private static readonly Dictionary<string, (Vector3 Eye, Vector3 Target, float Fov)> Views = new()
	{
		["left"] = (new Vector3(5.83f, 1.35f, 0.10f), new Vector3(0, 1.12f, 0.10f), 30),
		["right"] = (new Vector3(-5.83f, 1.35f, 0.10f), new Vector3(0, 1.12f, 0.10f), 30),
		["small"] = (new Vector3(27.2f, 3.2f, 0), new Vector3(0, 1.1f, 0), 30),
		["tiny"] = (new Vector3(45.6f, 5.0f, 0), new Vector3(0, 1.1f, 0), 30),
		["tiny_right"] = (new Vector3(-45.6f, 5.0f, 0), new Vector3(0, 1.1f, 0), 30),
		["quarter"] = (new Vector3(3.3f, 1.75f, 4.1f), new Vector3(0, 1.22f, 0.25f), 32),
		["rear"] = (new Vector3(3.0f, 2.0f, -4.2f), new Vector3(0, 1.15f, 0), 32),
		["front"] = (new Vector3(0.5f, 1.6f, 6.2f), new Vector3(0, 1.15f, 0), 30),
		["head"] = (new Vector3(1.60f, 1.66f, 2.60f), new Vector3(0, 1.42f, 1.30f), 32),
		["face"] = (new Vector3(0.42f, 1.62f, 3.35f), new Vector3(0, 1.42f, 1.35f), 30),
		["saddle"] = (new Vector3(2.35f, 1.75f, 0.9f), new Vector3(0, 1.45f, 0.18f), 34),
	};

	private readonly List<ShaderMaterial> _coat = new();
	private Camera3D _camera;
	private Skeleton3D _skeleton;
	private AnimationPlayer _horsePlayer, _jockeyPlayer;
	private Node3D _jockey;
	private readonly List<MeshInstance3D> _tack = new();

	public override void _Ready()
	{
		_camera = new Camera3D { Far = 400, Near = 0.05f };
		AddChild(_camera);
		AddLight();

		Node3D horse = Model("horse", this);
		_skeleton = Find<Skeleton3D>(horse);
		_horsePlayer = Find<AnimationPlayer>(horse);
		Dress(Find<MeshInstance3D>(horse), name => name switch
		{
			"Coat" => Coat(new Color("8a4a24")),
			"Hair" => Plain(new Color("1c1613"), 0.6f),
			"Hoof" => Plain(new Color("3a322c"), 0.5f),
			_ => Plain(new Color("0d0806"), 0.08f),
		});

		// The tack has the horse's bones in the same order, so its meshes simply move over to the horse's skeleton.
		Node3D tack = Model("tack", this);
		var bones = Find<Skeleton3D>(tack);
		foreach (MeshInstance3D piece in bones.GetChildren().OfType<MeshInstance3D>().ToArray())
		{
			piece.Skin = Bound(piece.Skin, bones);
			piece.Owner = null;
			piece.GetParent().RemoveChild(piece);
			_skeleton.AddChild(piece);
			piece.Skeleton = new NodePath("..");
			_tack.Add(piece);
			piece.Visible = (string)piece.Name is "Saddle" or "Cloth" or "Bridle" or "Reins" or "Girth";
		}
		tack.QueueFree();

		var seat = new BoneAttachment3D { BoneName = "Saddle" };
		_skeleton.AddChild(seat);
		_jockey = Model("jockey", seat);
		_jockeyPlayer = Find<AnimationPlayer>(_jockey);
		foreach (MeshInstance3D piece in Find<Skeleton3D>(_jockey).GetChildren().OfType<MeshInstance3D>())
			Dress(piece, name => name switch { "Silk" => Silks(), "Cap" => Plain(new Color("6e1f2b"), 0.4f), _ => null });

		Number(7);
		Mark(0, 1, 0, 0, 0.42f, 0);
		Wear(false);
		Ride("stand", "sit", 0);
		Show("left");
	}

	public void Show(string view)
	{
		(Vector3 eye, Vector3 target, float fov) = Views[view];
		_camera.Fov = fov;
		_camera.LookAtFromPosition(eye, target);
	}

	/// <summary>Both at one moment of their clips, 0 to 1 through each.</summary>
	public void Ride(string clip, string jockeyClip, double phase)
	{
		Hold(_horsePlayer, clip, phase);
		_jockey.Visible = jockeyClip != "";
		if (_jockey.Visible)
			Hold(_jockeyPlayer, jockeyClip, phase);
	}

	/// <summary>Lets both clips run; a stride takes `seconds`.</summary>
	public void Go(string clip, string jockeyClip, float seconds)
	{
		foreach ((AnimationPlayer player, string name) in new[] { (_horsePlayer, clip), (_jockeyPlayer, jockeyClip) })
			player.Play(name, 0, (float)player.GetAnimation(name).Length / seconds);
	}

	public void Mark(float star, float blaze, float leftFore, float rightFore, float leftHind, float rightHind)
	{
		foreach (ShaderMaterial m in _coat)
		{
			m.SetShaderParameter("star", star);
			m.SetShaderParameter("blaze", blaze);
			m.SetShaderParameter("socks", new Vector4(leftFore, rightFore, leftHind, rightHind));
		}
	}

	/// <summary>Shows a mask instead of the coat: 1 points, 2 occlusion, 3 dapples, 4 face map, 5 leg map; 0 the coat.</summary>
	public void Mask(int which)
	{
		foreach (ShaderMaterial m in _coat)
			m.SetShaderParameter("show", which);
	}

	public void Wear(bool blinkers)
	{
		foreach (MeshInstance3D piece in _tack.Where(p => p.Name == "Blinkers"))
			piece.Visible = blinkers;
	}

	public void Bare(bool bare)
	{
		foreach (MeshInstance3D piece in _tack.Where(p => p.Name != "Blinkers"))
			piece.Visible = !bare && (string)piece.Name is ("Saddle" or "Cloth" or "Bridle" or "Reins" or "Girth");
	}

	/// <summary>
	/// Paints the number on the cloth, ink on cream. One picture serves both sides, so it stands in the middle; within u 0.27
	/// to 0.73 and v 0.25 to 0.95 neither flap nor leg ever covers it.
	/// </summary>
	public async void Number(int number)
	{
		var page = new SubViewport { Size = new Vector2I(505, 425), RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Disable3D = true };
		page.AddChild(new ColorRect { Color = new Color("f3e9d2"), Size = page.Size });
		var figure = new Label
		{
			Text = number.ToString(CultureInfo.InvariantCulture), Position = new Vector2(0, -24), Size = new Vector2(505, 516),
			HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
		};
		figure.AddThemeFontOverride("font", GD.Load<Font>("res://assets/fonts/BarlowCondensed-SemiBold.ttf"));
		figure.AddThemeFontSizeOverride("font_size", 430);
		figure.AddThemeColorOverride("font_color", new Color("12261b"));
		page.AddChild(figure);
		AddChild(page);
		for (int i = 0; i < 3; i++)
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		Image image = page.GetTexture().GetImage();
		image.GenerateMipmaps();
		foreach (MeshInstance3D cloth in _tack.Where(p => p.Name == "Cloth"))
			cloth.SetSurfaceOverrideMaterial(0, new StandardMaterial3D
			{
				AlbedoTexture = ImageTexture.CreateFromImage(image), TextureRepeat = false, Roughness = 0.85f,
				TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
			});
		page.QueueFree();
	}

	/// <summary>
	/// Writes, as JSON, the hoof bones' places against rest at 240 moments of each gait, and what every surface carries.
	/// </summary>
	public void Dump(string path)
	{
		var bones = new Godot.Collections.Dictionary();
		foreach (string clip in new[] { "gallop_left", "gallop_right", "canter", "walk" })
		{
			var moments = new Godot.Collections.Array();
			for (int i = 0; i < 240; i++)
			{
				Hold(_horsePlayer, clip, i / 240.0);
				var row = new Godot.Collections.Dictionary();
				foreach (string bone in new[] { "HoofF.L", "HoofF.R", "HoofH.L", "HoofH.R", "Saddle" })
				{
					Transform3D t = _skeleton.GetBoneGlobalPose(_skeleton.FindBone(bone));
					row[bone] = new[] { t.Basis.X.X, t.Basis.Y.X, t.Basis.Z.X, t.Origin.X, t.Basis.X.Y, t.Basis.Y.Y, t.Basis.Z.Y, t.Origin.Y, t.Basis.X.Z, t.Basis.Y.Z, t.Basis.Z.Z, t.Origin.Z };
				}
				moments.Add(row);
			}
			bones[clip] = moments;
		}
		var surfaces = new Godot.Collections.Dictionary();
		foreach (MeshInstance3D part in _skeleton.GetChildren().OfType<MeshInstance3D>().Concat(Find<Skeleton3D>(_jockey).GetChildren().OfType<MeshInstance3D>()))
			for (int s = 0; s < part.Mesh.GetSurfaceCount(); s++)
				surfaces[$"{part.Name}/{part.Mesh.SurfaceGetMaterial(s)?.ResourceName}"] = Carried(part.Mesh.SurfaceGetArrays(s));
		var clips = new Godot.Collections.Dictionary();
		foreach (AnimationPlayer player in new[] { _horsePlayer, _jockeyPlayer })
			foreach (string name in player.GetAnimationList())
				clips[(player == _horsePlayer ? "horse " : "jockey ") + name] = new Godot.Collections.Array { player.GetAnimation(name).Length, player.GetAnimation(name).LoopMode.ToString() };
		using FileAccess file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
		file.StoreString(Json.Stringify(new Godot.Collections.Dictionary { ["bones"] = bones, ["surfaces"] = surfaces, ["clips"] = clips }));
	}

	private static Godot.Collections.Dictionary Carried(Godot.Collections.Array arrays)
	{
		var found = new Godot.Collections.Dictionary { ["points"] = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length, ["triangles"] = arrays[(int)Mesh.ArrayType.Index].AsInt32Array().Length / 3 };
		if (arrays[(int)Mesh.ArrayType.Color].AsColorArray() is { Length: > 0 } colours)
			foreach ((string name, System.Func<Color, float> of) in new (string, System.Func<Color, float>)[] { ("r", c => c.R), ("g", c => c.G), ("b", c => c.B) })
				found[name] = new[] { colours.Min(of), colours.Max(of), colours.Average(of) };
		foreach ((string name, Mesh.ArrayType type) in new[] { ("uv0", Mesh.ArrayType.TexUV), ("uv1", Mesh.ArrayType.TexUV2) })
			if (arrays[(int)type].AsVector2Array() is { Length: > 0 } uv)
				found[name] = new[] { uv.Min(p => p.X), uv.Max(p => p.X), uv.Min(p => p.Y), uv.Max(p => p.Y) };
		return found;
	}

	/// <summary>
	/// The tack's skin with its bones by number instead of by name: one of its meshes is called Saddle like the bone, and
	/// the importer then names the bone Saddle_2.
	/// </summary>
	private Skin Bound(Skin skin, Skeleton3D bones)
	{
		var bound = new Skin();
		for (int i = 0; i < skin.GetBindCount(); i++)
		{
			int bone = bones.FindBone(skin.GetBindName(i));
			if (bones.GetBoneName(bone).Replace("_2", "") != _skeleton.GetBoneName(bone))
				GD.PushError($"The tack's bone {bones.GetBoneName(bone)} is the horse's {_skeleton.GetBoneName(bone)}");
			bound.AddBind(bone, skin.GetBindPose(i));
		}
		return bound;
	}

	private static void Hold(AnimationPlayer player, string clip, double phase)
	{
		player.Play(clip);
		player.Pause();
		player.Seek(phase * player.GetAnimation(clip).Length, true);
	}

	private Node3D Model(string name, Node parent)
	{
		var node = GD.Load<PackedScene>($"res://assets/models/{name}.glb").Instantiate<Node3D>();
		parent.AddChild(node);
		return node;
	}

	private static T Find<T>(Node under) where T : Node =>
		under.FindChildren("*", typeof(T).Name, true, false).OfType<T>().First();

	private static void Dress(MeshInstance3D part, System.Func<string, Material> choose)
	{
		for (int i = 0; i < part.Mesh.GetSurfaceCount(); i++)
			if (choose(part.Mesh.SurfaceGetMaterial(i).ResourceName) is { } material)
				part.SetSurfaceOverrideMaterial(i, material);
	}

	private ShaderMaterial Coat(Color body)
	{
		var material = new ShaderMaterial { Shader = new Shader { Code = CoatCode } };
		material.SetShaderParameter("body", body);
		_coat.Add(material);
		return material;
	}

	private static ShaderMaterial Silks()
	{
		var material = new ShaderMaterial { Shader = new Shader { Code = SilksCode } };
		material.SetShaderParameter("main_colour", new Color("6e1f2b"));
		material.SetShaderParameter("second", new Color("f3e9d2"));
		return material;
	}

	private static StandardMaterial3D Plain(Color colour, float roughness) => new() { AlbedoColor = colour, Roughness = roughness };

	private void AddLight()
	{
		var horizon = new Color("f6d9b0");
		var sky = new ProceduralSkyMaterial
		{
			SkyTopColor = new Color("6ba4c6"), SkyHorizonColor = horizon, SkyCurve = 0.13f,
			GroundHorizonColor = horizon, GroundBottomColor = new Color("8d9a72"), GroundCurve = 0.06f,
		};
		AddChild(new WorldEnvironment
		{
			Environment = new Environment
			{
				BackgroundMode = Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = sky },
				AmbientLightSource = Environment.AmbientSource.Color, AmbientLightColor = new Color("b4cfe0"), AmbientLightEnergy = 0.55f,
				TonemapMode = Environment.ToneMapper.Linear, TonemapExposure = 1.12f,
				SsaoEnabled = true, SsaoRadius = 0.4f, SsaoIntensity = 1.2f,
			},
		});
		AddChild(new DirectionalLight3D
		{
			LightColor = new Color("ffe9c6"), LightEnergy = 1.05f, LightAngularDistance = 0.5f, ShadowEnabled = true,
			DirectionalShadowMaxDistance = 70, Basis = Basis.LookingAt(new Vector3(-0.62f, -0.62f, -0.48f), Vector3.Up),
		});
		AddChild(new MeshInstance3D
		{
			Mesh = new PlaneMesh { Size = new Vector2(600, 600) },
			MaterialOverride = Plain(new Color("a47c56"), 1),
		});
	}
}
