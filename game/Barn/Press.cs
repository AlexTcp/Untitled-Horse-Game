using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Horses;
using HorseGame.Figures;

namespace HorseGame.Barn;

/// <summary>
/// Cuts the pictures on the training cards: a scene is posed with the 3D horses on white ground, photographed once, and
/// turned into an engraving. The result is white with the ink in its transparency, so a card can print it in any colour.
/// </summary>
public partial class Press : Node
{
	public static readonly Vector2I Plate = new(352, 184);

	/// <summary>Scene of each card that has one. The rest go by their icon.</summary>
	private static readonly Dictionary<string, string> Scenes = new()
	{
		["steady_gallop"] = "gallop", ["long_gallop"] = "gallop", ["good_hands"] = "gallop", ["two_minute_lick"] = "lick", ["first_set"] = "string", ["big_string"] = "string", ["second_string"] = "string",
		["gallop_in_company"] = "company", ["company_work"] = "company", ["sit_behind"] = "behind", ["breeze_four"] = "work", ["breeze_five"] = "work", ["easy_half"] = "gallop", ["blowout"] = "drive", ["gallop_out"] = "work",
		["quick_quarter"] = "drive", ["bullet_work"] = "drive", ["ask_the_question"] = "drive", ["over_the_dogs"] = "rail", ["grass_gallop"] = "downs", ["sit_and_sprint"] = "quicken", ["walk_the_course"] = "course", ["all_weather"] = "rail", ["gate_breeze"] = "gate", ["gate_schooling"] = "gate", ["gate_man"] = "gate",
		["paddock_schooling"] = "paddock", ["baby_school"] = "canter", ["old_campaigner"] = "behind", ["switch_leads"] = "canter", ["blinkers"] = "blinkers", ["stable_pony"] = "pair", ["easy_jog"] = "walk",
		["hand_graze"] = "graze", ["turnout"] = "loose", ["quiet_morning"] = "stall", ["massage"] = "stall", ["favourite_groom"] = "stall", ["ice_bandages"] = "legs", ["farrier"] = "legs", ["vet_scan"] = "stand",
		["bran_mash"] = "feed", ["feed_program"] = "feed", ["swim"] = "swim", ["race_routine"] = "paddock", ["rider_up"] = "walk", ["watch_works"] = "lick",
	};

	private static Press _it;
	private readonly Dictionary<string, ImageTexture> _cut = [];
	private readonly Queue<string> _waiting = new(Scenes.Values.Distinct());
	private readonly Dictionary<string, PackedScene> _models = [];
	private SubViewport _port;
	private Camera3D _camera;
	private DirectionalLight3D _sun;
	private Node3D _stage;
	private bool _busy;

	/// <summary>The engraving for a card, or null while it is not cut yet or when there is none.</summary>
	public static Texture2D Of(string card) => _it != null && Scenes.TryGetValue(card, out var scene) ? _it._cut.GetValueOrDefault(scene) : null;

	/// <summary>One of the scenes by its own name, or null while it is not cut yet.</summary>
	public static Texture2D Scene(string scene) => _it?._cut.GetValueOrDefault(scene);

	/// <summary>Whether a picture for this card will come.</summary>
	public static bool Pictured(string card) => Scenes.ContainsKey(card);

	public override void _Ready()
	{
		_it = this;
		_port = new SubViewport { OwnWorld3D = true, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, Size = Plate };
		AddChild(_port);
		_port.AddChild(new WorldEnvironment
		{
			Environment = new Godot.Environment
			{
				BackgroundMode = Godot.Environment.BGMode.Color, BackgroundColor = Colors.White, AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = Colors.White, AmbientLightEnergy = 0.35f,
				TonemapMode = Godot.Environment.ToneMapper.Linear,
			},
		});
		_port.AddChild(_sun = new DirectionalLight3D { LightEnergy = 1.5f, ShadowEnabled = true, DirectionalShadowMaxDistance = 30 });
		_port.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(120, 120) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = Colors.White, Roughness = 1, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled } });
		_port.AddChild(_camera = new Camera3D { Current = true, Near = 0.1f, Far = 200 });
	}

	public override void _Process(double delta)
	{
		if (!_busy && _waiting.Count > 0 && DisplayServer.GetName() != "headless")
			Cut(_waiting.Dequeue());
	}

	private async void Cut(string scene)
	{
		_busy = true;
		_port.AddChild(_stage = new Node3D());
		Shine(-0.45f, -0.80f, -0.40f);
		Pose(scene);
		_port.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
		for (var i = 0; i < 3; i++)
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		_cut[scene] = Engrave(_port.GetTexture().GetImage());
		_port.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
		_stage.QueueFree();
		_busy = false;
	}

	// ---- Scenes ----

	private void Pose(string scene)
	{
		switch (scene)
		{
			case "gallop":
				Ridden(0, 0, 0.62, 1, 0);
				Aim(18.2f, new Vector3(9, 1.5f, 0.2f), new Vector3(0, 1.22f, 0.1f));
				break;
			case "downs":
				Ridden(0, 0, 0.18, 1, 0);
				// Long grass, before and behind.
				var blade = new StandardMaterial3D { AlbedoColor = Color.FromHtml("#444444"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
				for (var i = 0; i < 130; i++)
				{
					var high = 0.10f + i * 29 % 11 * 0.022f;
					_stage.AddChild(new MeshInstance3D
					{
						Mesh = new BoxMesh { Size = new Vector3(0.022f, high, 0.022f) }, MaterialOverride = blade, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
						Position = new Vector3(-1.4f + i * 37 % 41 * 0.075f, high / 2, -2.3f + i * 53 % 97 * 0.048f), RotationDegrees = new Vector3(i * 17 % 31 - 15, 0, 0),
					});
				}
				Aim(18.2f, new Vector3(9, 1.5f, 0.2f), new Vector3(0, 1.18f, 0.1f));
				break;
			case "quicken":
				Ridden(-0.60f, 1.0f, 0.40, 1, 1);
				Ridden(0.70f, -1.1f, 0.74, 1, 0.1f);
				Aim(17.5f, new Vector3(7.0f, 1.6f, 6.6f), new Vector3(0, 1.2f, 0.05f));
				break;
			case "course":
				for (var i = -34; i < 6; i++)
					foreach (var side in new[] { -2.6f, 3.4f })
					{
						Prop("rail_bar", i, 0, side, 90, 1, along: true);
						if (i % 3 == 0)
							Prop("rail_post", i - 0.5f, 0, side, 90, 1, along: true);
					}
				Prop("finish_post", -3.7f, 0, -12);
				Prop("tree_b", -9, 0, -34, 20, 0.8f);
				Prop("tree_a", 8, 0, -38, 120, 0.8f);
				Aim(24, new Vector3(0.9f, 1.65f, 6.5f), new Vector3(-0.5f, 1.35f, -8));
				break;
			case "lick":
				Ridden(0, 0, 0.36, 1, 0.2f);
				Aim(16.8f, new Vector3(6.0f, 1.5f, 6.4f), new Vector3(0, 1.22f, 0.1f));
				break;
			case "work":
				Ridden(0, 0, 0.72, 1, 0.5f);
				Aim(15.4f, new Vector3(7.8f, 1.0f, 5.2f), new Vector3(0, 1.20f, 0.15f));
				break;
			case "drive":
				Ridden(0, 0, 0.40, 1, 1);
				Aim(11.9f, new Vector3(8.5f, 1.35f, 3.6f), new Vector3(0, 1.52f, 0.75f));
				break;
			case "string":
				for (var i = 0; i < 3; i++)
					Ridden(i * -0.9f, 2.7f - i * 2.8f, 0.2 + i * 0.31, 1, 0);
				Aim(18.2f, new Vector3(13, 2.0f, 4.4f), new Vector3(-0.6f, 1.0f, -0.1f));
				break;
			case "company":
				Ridden(0.65f, 0.25f, 0.62, 1, 0.2f);
				Ridden(-0.65f, -0.35f, 0.18, 1, 0.2f);
				Aim(17.5f, new Vector3(6.2f, 1.7f, 6.8f), new Vector3(0, 1.2f, 0.1f));
				break;
			case "behind":
				Ridden(0, 2.2f, 0.30, 1, 0);
				Ridden(0.3f, -1.6f, 0.76, 1, 0);
				Aim(18.2f, new Vector3(11, 1.8f, 2.0f), new Vector3(0, 1.05f, 0.35f));
				break;
			case "canter":
				Ridden(0, 0, 0.3, 0, 0);
				Aim(18.2f, new Vector3(8.6f, 1.5f, 1.6f), new Vector3(0, 1.22f, 0.1f));
				break;
			case "walk":
				Ridden(0, 0, 0.35, 0, 0, walk: 1);
				Aim(18.2f, new Vector3(8.6f, 1.5f, 1.2f), new Vector3(0, 1.22f, 0.1f));
				break;
			case "pair":
				Ridden(0.7f, 0.1f, 0.35, 0, 0, walk: 1);
				Loose(-0.7f, 0.3f, new Moment { Jump = 9, Strides = 0.8, Walk = 1 });
				Aim(18.2f, new Vector3(7.2f, 1.7f, 5.4f), new Vector3(0, 1.2f, 0.1f));
				break;
			case "paddock":
				Loose(0, 0, new Moment { Idle = 1.2 }).Tack(1);
				Aim(18.2f, new Vector3(8.6f, 1.45f, 1.0f), new Vector3(0, 1.12f, 0.15f));
				break;
			case "blinkers":
				Loose(0, 0, new Moment { Idle = 0.4 }).Tack(1, new Gear { Blinkers = true });
				Aim(11.9f, new Vector3(6.4f, 2.0f, 4.0f), new Vector3(0, 1.66f, 0.95f));
				break;
			case "stand":
				Loose(0, 0, new Moment { Idle = 2.0 });
				Aim(18.2f, new Vector3(8.6f, 1.45f, 0.4f), new Vector3(0, 1.08f, 0.15f));
				break;
			case "loose":
				Loose(0, 0, new Moment { Jump = 9, Strides = 0.55, Gallop = 0.5f, Reach = -0.12f });
				for (var i = -4; i < 5; i++)
				{
					Prop("rail_bar", i, 0, -1.7f, 90, 1.0f, along: true);
					if (i % 3 == 0)
						Prop("rail_post", i - 0.5f, 0, -1.7f, 90, 1, along: true);
				}
				Aim(18.9f, new Vector3(8.6f, 1.6f, 1.0f), new Vector3(0, 1.08f, 0.1f));
				break;
			case "graze":
				Loose(0, -0.3f, new Moment { Idle = 1.0, Reach = 1.75f });
				Aim(17.5f, new Vector3(8.6f, 1.35f, 0.8f), new Vector3(0, 0.90f, 0.35f));
				break;
			case "swim":
				Loose(0, 0, new Moment { Jump = 9, Strides = 0.3, Reach = -0.10f });
				var water = new StandardMaterial3D { AlbedoColor = Colors.White, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
				var ripple = new StandardMaterial3D { AlbedoColor = Color.FromHtml("#555555"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
				_stage.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(40, 40) }, MaterialOverride = water, Position = new Vector3(0, 1.22f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
				for (var i = 0; i < 11; i++)
					_stage.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.05f, 0.012f, 0.5f + i * 37 % 5 * 0.32f) }, MaterialOverride = ripple, Position = new Vector3(0.7f + i * 0.21f, 1.23f, (i * 53 % 9 - 4) * 0.42f), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
				Aim(15.4f, new Vector3(7.6f, 2.5f, 2.6f), new Vector3(0, 1.45f, 0.35f));
				break;
			case "legs":
				Loose(0, 0, new Moment { Idle = 2.4 });
				Aim(8.4f, new Vector3(8.2f, 0.95f, 2.6f), new Vector3(0, 0.55f, 0.15f));
				break;
			case "gate":
				for (var i = -1; i <= 1; i++)
					Prop("gate_stall", i * 1.05f, 0, 0);
				Ridden(0, 1.5f, 0.10, 1, 0.3f);
				Aim(20, new Vector3(6.6f, 1.7f, 6.4f), new Vector3(0, 1.30f, 0.6f));
				break;
			case "rail":
				Ridden(0, 0, 0.62, 1, 0);
				for (var i = -5; i < 6; i++)
				{
					Prop("rail_bar", i, 0, 1.5f, 90, 1, along: true);
					if (i % 3 == 0)
						Prop("rail_post", i - 0.5f, 0, 1.5f, 90, 1, along: true);
				}
				Aim(18.2f, new Vector3(9, 2.2f, 1.6f), new Vector3(0, 1.15f, 0.1f));
				break;
			case "stall":
				for (var i = -1; i <= 1; i++)
					Prop("barn_stall", i * 3.6f, 0, 0, painted: true);
				var home = HorseFigure.Create(new HorseLook { Coat = Core.Horses.Coat.Grey, Shade = 0 });
				home.Position = new Vector3(0, 0.05f, -1.3f);
				home.Play(Gait.Stall, 0);
				_stage.AddChild(home);
				// Low, in under the roof: a light head before the dark of the stall.
				Shine(-0.30f, -0.22f, -0.90f);
				Aim(15.5f, new Vector3(1.9f, 1.7f, 4.9f), new Vector3(0.18f, 1.62f, 0.2f));
				break;
			case "feed":
				Prop("bucket", 0.35f, 0, 0.3f, 20, 1.5f);
				Prop("hay_bale", -0.55f, 0, -0.3f, 24);
				Prop("hay_bale", -0.50f, 0.37f, -0.28f, 14);
				Aim(14f, new Vector3(1.4f, 1.35f, 4.2f), new Vector3(-0.1f, 0.36f, 0));
				break;
		}
	}

	private static readonly StandardMaterial3D Pale = new() { AlbedoColor = Color.FromHtml("#D8D4CC"), Roughness = 1, SpecularMode = BaseMaterial3D.SpecularModeEnum.Disabled };

	/// <summary>A light bay takes the light best: enough tone for the needle, and the shadows still show.</summary>
	private static HorseLook Coat => new() { Coat = Core.Horses.Coat.Chestnut, Shade = 0.05, Face = FaceMark.Blaze, FaceSize = 0.5, Socks = [0, 0.4, 0.5, 0] };

	private HorseFigure Loose(float x, float z, Moment moment)
	{
		var figure = HorseFigure.Create(Coat);
		figure.Position = new Vector3(x, 0, z);
		_stage.AddChild(figure);
		figure.Show(moment);
		return figure;
	}

	private void Ridden(float x, float z, double stride, float gallop, float drive, float walk = 0)
	{
		var figure = HorseFigure.Create(Coat);
		figure.Position = new Vector3(x, 0, z);
		_stage.AddChild(figure);
		figure.Tack(1);
		figure.Ride(new Silks { Main = "#C9C2B2", Second = "#6E675C", Pattern = SilksPattern.Sash, SleeveMain = "#C9C2B2", CapMain = "#6E675C" });
		figure.Show(new Moment { Jump = 9, Strides = stride, Gallop = gallop, Drive = drive, Walk = walk, Ease = gallop > 0 ? 0 : 1 });
	}

	/// <param name="along">x runs along the horse instead of across the picture.</param>
	/// <param name="painted">Keeps its colours. Otherwise it is pale all over: the needle draws its form, not its paint.</param>
	private void Prop(string model, float x, float y, float z, float turn = 0, float scale = 1, bool along = false, bool painted = false)
	{
		if (!_models.TryGetValue(model, out var scene))
			_models[model] = scene = GD.Load<PackedScene>($"res://assets/models/env/{model}.glb");
		var node = scene.Instantiate<Node3D>();
		if (!painted)
			foreach (var mesh in node.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
				mesh.MaterialOverride = Pale;
		node.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(turn)).Scaled(Vector3.One * scale), along ? new Vector3(z, y, x) : new Vector3(x, y, z));
		_stage.AddChild(node);
	}

	/// <summary>Which way the light falls.</summary>
	private void Shine(float x, float y, float z) => _sun.Basis = Basis.LookingAt(new Vector3(x, y, z), Vector3.Up);

	private void Aim(float fov, Vector3 eye, Vector3 target)
	{
		_camera.Fov = fov;
		_camera.LookAtFromPosition(eye, target);
	}

	// ---- Engraving ----

	/// <summary>
	/// Turns tone into lines: thin ones that swell where it gets darker, a second set across them in the shadows, and an
	/// outline wherever the tone jumps.
	/// </summary>
	private static ImageTexture Engrave(Image image)
	{
		image.Convert(Image.Format.Rgb8);
		var (w, h) = (image.GetWidth(), image.GetHeight());
		var data = image.GetData();
		var tone = new float[w * h];
		for (var i = 0; i < tone.Length; i++)
			tone[i] = (data[i * 3] * 0.30f + data[i * 3 + 1] * 0.59f + data[i * 3 + 2] * 0.11f) / 255f;
		float At(int x, int y) => tone[Math.Clamp(y, 0, h - 1) * w + Math.Clamp(x, 0, w - 1)];
		var ink = new byte[w * h * 4];
		for (var y = 0; y < h; y++)
			for (var x = 0; x < w; x++)
			{
				var dark = Math.Clamp((0.97f - At(x, y)) / 0.80f, 0, 1);
				float Line(float along, float period) => Math.Abs(along / period - MathF.Floor(along / period) - 0.5f) * 2;
				var first = Mathf.SmoothStep(-0.16f, 0.16f, dark * 0.95f - Line(x + y * 0.55f, 4.6f));
				var second = dark > 0.5f ? Mathf.SmoothStep(-0.16f, 0.16f, (dark - 0.42f) * 1.35f - Line(x - y * 0.8f, 4.6f)) : 0;
				var across = At(x + 1, y - 1) + 2 * At(x + 1, y) + At(x + 1, y + 1) - At(x - 1, y - 1) - 2 * At(x - 1, y) - At(x - 1, y + 1);
				var down = At(x - 1, y + 1) + 2 * At(x, y + 1) + At(x + 1, y + 1) - At(x - 1, y - 1) - 2 * At(x, y - 1) - At(x + 1, y - 1);
				var edge = Mathf.SmoothStep(0.35f, 1.1f, MathF.Sqrt(across * across + down * down));
				var alpha = Math.Max(Math.Max(first * (dark > 0.02f ? 1 : 0), second), Math.Max(edge, dark * 0.30f));
				// Fade out towards the edges of the plate, as a vignette does.
				var side = Math.Min(Math.Min(x, w - 1 - x) / 26f, Math.Min(y / 10f, (h - 1 - y) / 8f));
				var i = (y * w + x) * 4;
				ink[i] = ink[i + 1] = ink[i + 2] = 255;
				ink[i + 3] = (byte)(255 * Math.Clamp(alpha, 0, 1) * Mathf.SmoothStep(0, 1, side));
			}
		var cut = Image.CreateFromData(w, h, false, Image.Format.Rgba8, ink);
		cut.GenerateMipmaps();
		return ImageTexture.CreateFromImage(cut);
	}
}
