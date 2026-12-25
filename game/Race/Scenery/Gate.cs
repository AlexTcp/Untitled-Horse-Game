using System.Collections.Generic;
using Godot;
using HorseGame.Core.Racing;

namespace HorseGame.Race.Scenery;

/// <summary>The starting gate, with a stall for every runner. The doors fly open at time 0.</summary>
public sealed partial class Gate : Node3D
{
	/// <summary>Width of a stall as it was modelled.</summary>
	private const float Modelled = 1.05f;

	/// <summary>From the noses to the hinges of the doors.</summary>
	private const float Ahead = 0.25f;

	/// <summary>Seconds after which the gate is off the course, in a race that comes round to it again.</summary>
	private const double Cleared = 22;

	private readonly List<(Node3D Door, float Turn)> _doors = [];
	private bool _inTheWay;

	public static Gate Create(RaceShow show)
	{
		var path = show.Recording.Path;
		var start = show.Recording.Frames[0];
		var middle = (start[0].D + start[^1].D) / 2;
		var (x, z, heading) = path.Place(start[0].S + Ahead, middle);
		var gate = new Gate
		{
			Name = "Gate", Position = new Vector3((float)x, 0, (float)z), Rotation = new Vector3(0, (float)heading + Mathf.Pi / 2, 0),
			_inTheWay = path.Distance + RacePath.RunUp > Units.Metres(path.Course.Furlongs),
		};
		for (var i = 0; i < start.Length; i++)
		{
			// The rail is on the horses' left, which is +X here.
			var stall = Kit.Piece("gate_stall");
			stall.Position = new Vector3(middle - start[i].D, 0, 0);
			stall.Scale = new Vector3((float)RaceSim.StallWidth / Modelled, 1, 1);
			stall.AddChild(Kit.Sign(show.Runners[i].Number.ToString(), Skin.DataBold, 0.42f, Skin.Ink, new Vector3(0, 2.8f, 0.055f)));
			gate._doors.Add(((Node3D)stall.FindChild("DoorL"), 55));
			gate._doors.Add(((Node3D)stall.FindChild("DoorR"), -55));
			gate.AddChild(stall);
		}
		var side = start.Length * (float)RaceSim.StallWidth / 2;
		var outer = Kit.Piece("gate_end");
		(outer.Position, outer.Scale) = (new Vector3(-side, 0, 0), new Vector3(-1, 1, 1));
		gate.AddChild(outer);
		// On the rail there is only room for its frame.
		var inner = Kit.Piece("gate_end");
		(inner.Position, inner.Scale) = (new Vector3(side, 0, 0), new Vector3(0.13f, 1, 1));
		gate.AddChild(inner);
		return gate;
	}

	public void ShowAt(double time)
	{
		Visible = !_inTheWay || time < Cleared;
		// They hit the stops and bounce once.
		var open = time <= 0 ? 0 : 1 - Mathf.Exp((float)time * -17) * Mathf.Cos((float)time * 24);
		foreach (var (door, turn) in _doors)
			door.Rotation = new Vector3(0, Mathf.DegToRad(turn) * open, 0);
	}
}
