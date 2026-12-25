using System.Collections.Generic;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;

namespace HorseGame.Race;

public enum Sky { Morning, Afternoon, Overcast, Evening }

/// <summary>
/// Everything the race view needs to show one race. The race is already run: the view plays the recording back and
/// changes nothing about it.
/// </summary>
public sealed class RaceShow
{
	public RaceRecording Recording;
	public RaceResult Result;

	/// <summary>Like "Race 6, Allowance" and "Six furlongs, dirt (fast), purse $42,000".</summary>
	public string Title = "";
	public string Terms = "";

	/// <summary>"Cinder Creek": the name on the grandstand and the boards. Also picks the scenery.</summary>
	public string Track = "";
	public Going Going;
	public Sky Sky;

	/// <summary>1 for an ordinary weekday card to 3 for Cup Day: how full the stands are and how loud.</summary>
	public int Occasion = 1;

	/// <summary>In post order, the same order as the recording's runners.</summary>
	public List<ShowRunner> Runners = [];
}

public sealed class ShowRunner
{
	public string Horse;
	public string Jockey;
	public string Stable;
	public HorseLook Look;
	public Silks Silks;

	/// <summary>Saddlecloth number, 1 and up. The cloth colour follows from it.</summary>
	public int Number;
	public bool Mine;
	public bool Blinkers;
}
