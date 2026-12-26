using Godot;
using HorseGame.App;
using HorseGame.Nature;
using HorseGame.Race;
using HorseGame.Road;
using HorseGame.Ui;

namespace HorseGame.Dev;

/// <summary>Only for looking at the map between two meets. After `--`: `leg=1|2 barn=ID horses=6`.</summary>
public partial class RoadDemo : Node3D
{
	private RoadMap _map;

	public override void _Ready()
	{
		var (leg, barn, horses) = (1, "homebred", 6);
		foreach (var arg in OS.GetCmdlineUserArgs())
			switch (arg.Split('='))
			{
				case ["leg", var value]: leg = value.ToInt(); break;
				case ["barn", var value]: barn = value; break;
				case ["horses", var value]: horses = value.ToInt(); break;
			}
		var coats = new Color[horses];
		for (var i = 0; i < horses; i++)
			coats[i] = new Color(new[] { "7a4526", "a8602f", "4a2c1e", "b9b3a8", "8d5128", "3a2a24" }[i % 6]);
		AddChild(_map = RoadMap.Create(new RoadPlan(leg, leg == 1 ? TimeOfYear.Spring : TimeOfYear.Summer, leg == 1 ? TimeOfYear.Summer : TimeOfYear.Fall, Game.Content.Barns.Find(b => b.Id == barn).Silks, coats)));
		Look(0, 24, 20, 0, 0, 0.5f, 38);
	}

	public void Look(float x, float y, float z, float atX, float atY, float atZ, float fov) => _map.Look(new View(new Vector3(x, y, z), new Vector3(atX, atY, atZ), fov));
	public void Drive(float share, float front) => _map.Drive(share, 1, front);
	public void ShowAt(float time) => _map.ShowAt(time);
}
