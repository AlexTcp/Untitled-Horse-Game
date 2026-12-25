using System.Collections.Generic;
using HorseGame.Core.Racing;

namespace HorseGame.Core.Horses;

/// <summary>One past race, as past performances print it. Public: anyone can read any horse's lines.</summary>
public sealed class RaceLine
{
	public int Week { get; set; }

	/// <summary>Track code, like "CIN".</summary>
	public string Track { get; set; } = "";
	public int Race { get; set; }

	/// <summary>Short class, like "MSW 36k" or "Clm 16000".</summary>
	public string Class { get; set; } = "";
	public string RaceName { get; set; } = "";
	public bool Stakes { get; set; }

	/// <summary>A win here counts against allowance conditions.</summary>
	public bool CountsOpen { get; set; }
	public Surface Surface { get; set; }
	public Going Going { get; set; }
	public double Furlongs { get; set; }
	public int Field { get; set; }
	public int Post { get; set; }
	public int Finish { get; set; }
	public double Behind { get; set; }

	/// <summary>Position and lengths behind at each point of call, the last one the finish.</summary>
	public List<int> Places { get; set; } = [];
	public List<double> Margins { get; set; } = [];
	public double Time { get; set; }
	public double WinningTime { get; set; }

	/// <summary>Speed figure: 60 is an ordinary racehorse, and ten points are about a second at a mile.</summary>
	public int Figure { get; set; }
	public string Jockey { get; set; } = "";
	public int Weight { get; set; }

	/// <summary>Tag it ran for, 0 when it was not for sale.</summary>
	public int Tag { get; set; }
	public string ClaimedBy { get; set; } = "";
	public int Earned { get; set; }
	public bool Blinkers { get; set; }

	/// <summary>The chart caller's note, like "4 wide turn, no late response".</summary>
	public string Note { get; set; } = "";

	/// <summary>First and second home, or the winner and second when beaten: company it ran in.</summary>
	public string Winner { get; set; } = "";
	public string Second { get; set; } = "";
	public int StableWas { get; set; }
}
