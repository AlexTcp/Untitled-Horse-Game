using System;
using Godot;
using HorseGame.Core.Horses;

namespace HorseGame.Figures;

/// <summary>
/// Shows the figures without a race: the six coats from light to dark, a ridden field in every silks pattern, and the
/// gaits, and the people. Call <c>Look("coats")</c>, <c>"riders"</c>, <c>"gaits"</c>, <c>"people"</c>, <c>"faces"</c> or <c>"pony"</c>; captures do so through the harness.
/// </summary>
public partial class FigurePreview : Node3D
{
	private Node3D _stage;
	private Camera3D _camera;

	public override void _Ready()
	{
		AddChild(_camera = new Camera3D { Fov = 17, Near = 0.2f, Far = 200 });
		var sky = new ProceduralSkyMaterial { SkyTopColor = new Color("6ba4c6"), SkyHorizonColor = new Color("f6d9b0"), GroundHorizonColor = new Color("f6d9b0"), GroundBottomColor = new Color("8d9a72") };
		AddChild(new WorldEnvironment
		{
			Environment = new Godot.Environment
			{
				BackgroundMode = Godot.Environment.BGMode.Sky, Sky = new Sky { SkyMaterial = sky },
				AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color("b4cfe0"), AmbientLightEnergy = 0.55f,
				TonemapMode = Godot.Environment.ToneMapper.Linear, TonemapExposure = 1.12f, SsaoEnabled = true, SsaoRadius = 0.9f, SsaoIntensity = 1.4f,
			},
		});
		AddChild(new DirectionalLight3D
		{
			LightColor = new Color("ffe9c6"), LightEnergy = 1.05f, ShadowEnabled = true, DirectionalShadowMaxDistance = 60,
			Basis = Basis.LookingAt(-new Vector3(0.55f, 0.62f, 0.56f), Vector3.Up),
		});
		AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(200, 200) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("a47c56"), Roughness = 1 } });
		Look("coats");
	}

	public void Look(string what)
	{
		_stage?.QueueFree();
		AddChild(_stage = new Node3D());
		switch (what)
		{
			case "coats":
				for (var i = 0; i < 18; i++)
				{
					var coat = (Coat)(i / 3);
					var shade = i % 3 * 0.5;
					Put(new HorseLook
					{
						Coat = coat, Shade = shade, Face = (FaceMark)(i % 6), FaceSize = 0.5, Dapple = coat == Coat.Grey ? 0.9 : 0,
						Socks = i % 3 == 0 ? [0, 0.3, 0.6, 0] : i % 3 == 1 ? [0, 0, 0.4, 0.4] : [0, 0, 0, 0],
					}, i % 6 * 2.7f - 6.75f, i / 6 * -4.2f, Gait.Stand);
				}
				Aim(new Vector3(0, 11.5f, 27), new Vector3(0, 0.7f, -4.2f));
				break;
			case "close":
				for (var i = 0; i < 6; i++)
					Put(new HorseLook
					{
						Coat = (Coat)i, Shade = 0.15 + i * 37 % 10 * 0.07, Face = (FaceMark)((i + 1) % 6), FaceSize = 0.3 + 0.13 * i, Dapple = i == 3 ? 0.9 : 0.2, Build = i * 0.4 - 1,
						Socks = i % 3 == 0 ? [0, 0.3, 0.6, 0] : i % 3 == 1 ? [0, 0.2, 0.4, 0.4] : [0, 0, 0, 0],
					}, i % 3 * 2.75f - 2.75f, i / 3 * -5, Gait.Stand).Halter(i == 1 ? new Gear { Hind = Gear.White, Front = Gear.White } : null);
				Aim(new Vector3(0, 4.6f, 17.5f), new Vector3(0, 1.0f, -1.6f));
				break;
			case "riders":
				for (var i = 0; i < 14; i++)
				{
					var horse = Put(new HorseLook { Coat = (Coat)(i % 6), Shade = 0.4, Face = (FaceMark)(i % 6), Dapple = 0.5 }, i % 5 * 3.5f - 7, i / 5 * -4.4f, Gait.Gallop);
					var silks = new Silks
					{
						Pattern = (SilksPattern)i, Main = i % 2 == 0 ? "#1A6FB5" : "#D3273E", Second = i % 2 == 0 ? "#F6D743" : "#F7F4EC", Sleeves = (SleevePattern)(i % 5),
						SleeveMain = i % 2 == 0 ? "#1A6FB5" : "#D3273E", SleeveSecond = i % 2 == 0 ? "#F6D743" : "#F7F4EC", Cap = (CapPattern)(i % 4), CapMain = i % 2 == 0 ? "#F6D743" : "#D3273E", CapSecond = "#1F3D2B",
					};
					horse.Tack(i % 12 + 1, Gear.Of(new HorseLook { Shade = i * 0.137, FaceSize = i * 0.071, Height = 1 + i * 0.0031, Build = i * 0.0417 }, silks, i % 4 == 0));
					horse.Ride(silks);
				}
				Aim(new Vector3(0, 10, 29), new Vector3(0, 0.7f, -4.4f));
				break;
			case "people":
				for (var i = 0; i < 16; i++)
					Somebody(i, i % 8 * 1.25f - 4.4f, i / 8 * -2.6f, (i * 37 % 60) - 30);
				Aim(new Vector3(0, 2.6f, 26), new Vector3(0, 0.95f, -1));
				break;
			case "faces":
				for (var i = 0; i < 8; i++)
					Somebody(i, i * 0.52f - 1.82f, 0, (i % 3 - 1) * 24);
				Aim(new Vector3(0, 1.66f, 6.6f), new Vector3(0, 1.56f, 0));
				break;
			case "pony":
				for (var i = 0; i < 3; i++)
				{
					var pony = Put(new HorseLook { Coat = i == 1 ? Coat.Grey : Coat.Bay, Shade = 0.3, Height = 0.93, Build = 0.8, Face = FaceMark.Blaze, Dapple = 0.6 }, i * 3.1f - 3.1f, 0, i == 2 ? Gait.Canter : i == 1 ? Gait.Walk : Gait.Stand);
					pony.RotationDegrees = new Vector3(0, 60 + i * 30, 0);
					pony.Saddle(new Color("7a1f2b"), new Color("efe6d0"));
					var hand = Person.Create(new Outfit { Shirt = "#a8272f", Coat = "#a8272f", Jacket = i != 1, Vest = i == 1, Hat = Hat.Helmet, HatColour = "#1c1c20", Legs = "#e2dccb", Boots = true, Shoes = "#1d1410" });
					hand.Show("mount", i * 1.3);
					pony.Carry(hand);
				}
				Aim(new Vector3(0, 2.2f, 25), new Vector3(0, 1.25f, 0));
				break;
			default:
				foreach (var gait in Enum.GetValues<Gait>())
				{
					var horse = Put(new HorseLook { Coat = Coat.Bay, Face = FaceMark.Star }, (int)gait * 2.9f - 7.25f, 0, gait);
					if (gait == Gait.Stall)
						continue;
					horse.Tack((int)gait + 1);
					horse.Ride(new Silks());
				}
				Aim(new Vector3(0, 3, 29), new Vector3(0, 1.1f, 0));
				break;
		}
	}

	private void Somebody(int i, float x, float z, float turn)
	{
		string[] clips = ["stand", "hips", "folded", "talk", "hold", "photo", "clap", "point", "walk", "lead", "cheer", "brush", "lean", "stand", "hips", "folded"];
		Outfit[] all =
		[
			new() { Hat = Hat.FlatCap, Vest = true, Coat = "#33523f", Weave = Weave.Checks, Shirt = "#e2dccb", Thread = "#8a3a36", Moustache = true, Age = 0.7f },
			new() { Woman = true, Cut = HairCut.Bun, Hair = "#6b3a22", Shirt = "#4f7f8f", Legs = "#4a5670", Boots = true, Shoes = "#33281f", Age = 0.2f },
			new() { Hat = Hat.Fedora, HatColour = "#7d6a50", Jacket = true, Tie = true, Coat = "#6f6246", Tweed = true, Legs = "#8a7a5e", Age = 0.8f, Skin = "#c99a7c", Hair = "#8a8580" },
			new() { Woman = true, Cut = HairCut.Bob, Hat = Hat.Sunhat, HatColour = "#e6d3a3", Band = "#a33d5e", Skirt = true, Legs = "#dfb7bf", Shirt = "#f0e4e0", Skin = "#7c4f35", Hair = "#241812" },
			new() { Hat = Hat.Helmet, HatColour = "#efe9da", Vest = true, Coat = "#26303c", Shirt = "#b23a34", Beard = 0.45f, Skin = "#9a6a4c", Hair = "#1d1511", Gloves = true },
			new() { Cut = HairCut.Bald, Beard = 1, Hair = "#7a5a3c", Jacket = true, Coat = "#33405a", Shirt = "#dfe4ea", Legs = "#5c5448", Age = 0.5f },
			new() { Woman = true, Cut = HairCut.Bob, Hair = "#c79a56", Jacket = true, Coat = "#7a2433", Skirt = true, Legs = "#7a2433", Skin = "#e2b89c" },
			new() { Hat = Hat.Cap, HatColour = "#24402f", Shirt = "#d8cfae", Weave = Weave.Stripes, Thread = "#5b7a96", Skin = "#5e3a26", Hair = "#120d0a", Age = 0.1f },
		];
		var person = Person.Create(all[i % all.Length] with { Height = 0.96f + i * 7 % 5 * 0.02f });
		person.Position = new Vector3(x, 0, z);
		person.RotationDegrees = new Vector3(0, turn, 0);
		person.Show(clips[i], i * 0.37);
		_stage.AddChild(person);
	}

	private HorseFigure Put(HorseLook look, float x, float z, Gait gait)
	{
		var horse = HorseFigure.Create(look);
		horse.Position = new Vector3(x, 0, z);
		horse.RotationDegrees = new Vector3(0, 90, 0);
		horse.Play(gait, 0);
		_stage.AddChild(horse);
		return horse;
	}

	private void Aim(Vector3 eye, Vector3 target) => _camera.LookAtFromPosition(eye, target);
}
