using System;
using System.Collections.Generic;

namespace HorseGame.Core.Horses;

/// <summary>A guess at a hidden number and how far off it may be. New readings pull it in and narrow it.</summary>
public sealed class Estimate
{
	public double Mean { get; set; }
	public double Sigma { get; set; }

	public Estimate()
	{
	}

	public Estimate(double mean, double sigma)
	{
		Mean = mean;
		Sigma = sigma;
	}

	/// <summary>Takes in a noisy reading: the surer of the two counts for more.</summary>
	public void Read(double value, double noise)
	{
		var mine = Sigma * Sigma;
		var weight = mine / (mine + noise * noise);
		Mean += (value - Mean) * weight;
		Sigma = Math.Sqrt(mine * (1 - weight));
	}

	/// <summary>The hidden number itself moved, by about this much.</summary>
	public void Shift(double by)
	{
		Mean += by;
		Sigma = Math.Sqrt(Sigma * Sigma + by * by * 0.12);
	}

	/// <summary>Two times in three the truth is between these.</summary>
	public (double Low, double High) Band => (Mean - Sigma, Mean + Sigma);
}

/// <summary>
/// What the player knows about a horse. Races are public and teach everyone something; works, schooling and watching
/// teach only the barn that does them. Screens show horses through this and never read the true numbers.
/// </summary>
public sealed class Knowledge
{
	public Estimate[] Now { get; set; } = Fresh(5, 55, 11);
	public Estimate[] Ceiling { get; set; } = Fresh(5, 68, 13);
	public Estimate Dirt { get; set; } = new(0, 0.5);
	public Estimate Turf { get; set; } = new(0, 0.5);
	public Estimate Synthetic { get; set; } = new(0, 0.5);
	public Estimate Wet { get; set; } = new(0, 0.5);
	public Estimate Early { get; set; } = new(0.5, 0.3);

	/// <summary>Evidence so far for things that are known or not known. At 1 it is clear.</summary>
	public double Temper { get; set; }
	public double Growth { get; set; }
	public double Response { get; set; }
	public double Consistency { get; set; }
	public double Adaptability { get; set; }
	public Dictionary<string, double> Quirks { get; set; } = [];

	/// <summary>What the crew and the riders have said, newest last.</summary>
	public List<Remark> Remarks { get; set; } = [];

	private static Estimate[] Fresh(int count, double mean, double sigma)
	{
		var estimates = new Estimate[count];
		for (var i = 0; i < count; i++)
			estimates[i] = new Estimate(mean, sigma);
		return estimates;
	}

	public bool KnowsTemper => Temper >= 1;

	public bool KnowsQuirk(string id) => Quirks.TryGetValue(id, out var evidence) && evidence >= 1;

	/// <summary>Adds evidence. True when this is what makes it clear.</summary>
	public bool Learn(string quirk, double evidence)
	{
		Quirks.TryGetValue(quirk, out var before);
		Quirks[quirk] = before + evidence;
		return before < 1 && before + evidence >= 1;
	}

	public void Say(int week, string who, string text)
	{
		Remarks.Add(new Remark { Week = week, Who = who, Text = text });
		if (Remarks.Count > 40)
			Remarks.RemoveAt(0);
	}
}

public sealed class Remark
{
	public int Week { get; set; }
	public string Who { get; set; } = "";
	public string Text { get; set; } = "";
}
