using System;
using Godot;
using HorseGame.Core.Horses;

namespace HorseGame.Figures;

/// <summary>
/// Shows the figures without a race: the six coats from light to dark, a ridden field in every silks pattern, and the
/// gaits. Call <c>Look("coats")</c>, <c>"riders"</c> or <c>"gaits"</c>; captures do so through the harness.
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
			case "riders":
				for (var i = 0; i < 14; i++)
				{
					var horse = Put(new HorseLook { Coat = (Coat)(i % 6), Shade = 0.4, Face = (FaceMark)(i % 6), Dapple = 0.5 }, i % 5 * 3.5f - 7, i / 5 * -4.4f, Gait.Gallop);
					horse.Tack(i % 12 + 1, i % 4 == 0);
					horse.Ride(new Silks
					{
						Pattern = (SilksPattern)i, Main = i % 2 == 0 ? "#1A6FB5" : "#D3273E", Second = i % 2 == 0 ? "#F6D743" : "#F7F4EC", Sleeves = (SleevePattern)(i % 5),
						SleeveMain = i % 2 == 0 ? "#1A6FB5" : "#D3273E", SleeveSecond = i % 2 == 0 ? "#F6D743" : "#F7F4EC", Cap = (CapPattern)(i % 4), CapMain = i % 2 == 0 ? "#F6D743" : "#D3273E", CapSecond = "#1F3D2B",
					});
				}
				Aim(new Vector3(0, 10, 29), new Vector3(0, 0.7f, -4.4f));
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
