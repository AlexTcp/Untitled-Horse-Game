using System.Collections.Generic;
using HorseGame.Core.Racing;

namespace HorseGame.Race;

/// <summary>Something the caller says, and when.</summary>
public sealed record Line(double At, string Text)
{
	/// <summary>Seconds a line can be read before it fades, when no other follows.</summary>
	public const double Stays = 6;
}

/// <summary>Turns what happened in a race into the words of a race caller.</summary>
public static class Caller
{
	public static List<Line> Call(RaceShow show)
	{
		var lines = new List<Line>();
		foreach (var e in show.Recording.Events)
		{
			var name = e.Runner >= 0 ? show.Runners[e.Runner].Horse : "";
			var text = e.Kind switch
			{
				RaceEventKind.Off => "And they're off!",
				RaceEventKind.Lead => $"{name} takes the lead.",
				RaceEventKind.Call => $"{name} is in front, in {Units.Time(e.Value)}.",
				_ => null,
			};
			if (text != null)
				lines.Add(new Line(e.Time, text));
		}
		return lines;
	}
}
