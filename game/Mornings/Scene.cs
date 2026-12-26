using System;
using System.Collections.Generic;
using HorseGame.Race;

namespace HorseGame.Mornings;

/// <summary>
/// A few seconds of a morning: what a training card looks like when it is done. Who is in it stands in its place (see
/// <see cref="Place"/>); everything they do, and where it is seen from, follows from the time alone.
/// </summary>
public sealed class Scene
{
	public double Seconds { get; init; } = 3.8;

	/// <summary>Where it is seen from at a moment.</summary>
	public Func<double, View> Camera { get; init; }

	/// <summary>The moment that says most, and where it is seen from for a picture on paper. Without one, as in the scene.</summary>
	public double Still { get; init; } = 1.6;
	public Func<double, View> Easel { get; init; }

	/// <summary>What moves, each told the time.</summary>
	public List<Action<double>> Acts { get; } = [];

	/// <summary>What is heard, and when.</summary>
	public List<(double At, string Sound, float Volume)> Cues { get; init; } = [];

	/// <summary>How much of the usual mist there is. A long lens against the sun takes little of it.</summary>
	public float Mist { get; init; } = 1;

	/// <summary>How much light falls on them from where they are seen, against the usual.</summary>
	public float Fill { get; init; } = 1;

	/// <summary>How much of the hooves is heard all the while, 0 to 1, and on what ground they run.</summary>
	public float Hooves { get; init; }
	public string Ground { get; init; } = "dirt";
}
