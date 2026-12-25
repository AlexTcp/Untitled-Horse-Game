using System;

namespace HorseGame.Core.Racing;

/// <summary>Racing measures. The simulation works in metres and seconds.</summary>
public static class Units
{
	public const double Furlong = 201.168;

	/// <summary>One horse length, the unit of every margin.</summary>
	public const double Length = 2.5;
	public const double Foot = 0.3048;

	public static double Metres(double furlongs) => furlongs * Furlong;

	/// <summary>"Six furlongs", "One mile and a sixteenth".</summary>
	public static string DistanceName(double furlongs)
	{
		if (furlongs < 8)
		{
			var whole = (int)furlongs;
			string[] names = ["", "One", "Two", "Three", "Four", "Five", "Six", "Seven"];
			return furlongs - whole > 0.25 ? $"{names[whole]} and one-half furlongs" : $"{names[whole]} furlongs";
		}
		return Math.Round((furlongs - 8) * 2) switch
		{
			0 => "One mile",
			1 => "One mile and one-sixteenth",
			2 => "One mile and one-eighth",
			3 => "One mile and three-sixteenths",
			4 => "One mile and one-quarter",
			5 => "One mile and five-sixteenths",
			6 => "One mile and three-eighths",
			7 => "One mile and seven-sixteenths",
			8 => "One mile and one-half",
			_ => $"{furlongs / 8:0.##} miles",
		};
	}

	/// <summary>"6f", "5½f", "1m", "1 1/16m".</summary>
	public static string ShortDistance(double furlongs)
	{
		if (furlongs < 8)
			return furlongs - (int)furlongs > 0.25 ? $"{(int)furlongs}½f" : $"{(int)furlongs}f";
		string[] parts = ["1m", "1 1/16m", "1 1/8m", "1 3/16m", "1 1/4m", "1 5/16m", "1 3/8m", "1 7/16m", "1 1/2m"];
		var i = (int)Math.Round((furlongs - 8) * 2);
		return i < parts.Length ? parts[i] : $"{furlongs / 8:0.##}m";
	}

	/// <summary>Race time as "1:10.42".</summary>
	public static string Time(double seconds)
	{
		var hundredths = (int)Math.Round(seconds * 100);
		var minutes = hundredths / 6000;
		var rest = hundredths % 6000;
		return minutes > 0 ? $"{minutes}:{rest / 100:00}.{rest % 100:00}" : $"{rest / 100}.{rest % 100:00}";
	}

	/// <summary>A winning margin the way a chart says it: "a nose", "a neck", "2½ lengths".</summary>
	public static string Margin(double lengths)
	{
		if (lengths < 0.01)
			return "a dead heat";
		if (lengths < 0.10)
			return "a nose";
		if (lengths < 0.22)
			return "a head";
		if (lengths < 0.38)
			return "a neck";
		var text = MarginNumber(lengths);
		return text is "½" or "¾" ? $"{(text == "½" ? "half" : "three-quarters of")} a length" : text == "1" ? "a length" : $"{text} lengths";
	}

	/// <summary>The same margin for a table column: "ns", "hd", "nk", "2½".</summary>
	public static string ShortMargin(double lengths)
	{
		if (lengths < 0.01)
			return "dh";
		if (lengths < 0.10)
			return "ns";
		if (lengths < 0.22)
			return "hd";
		return lengths < 0.38 ? "nk" : MarginNumber(lengths);
	}

	private static string MarginNumber(double lengths)
	{
		if (lengths >= 10)
			return $"{Math.Round(lengths)}";
		var quarters = Math.Max(2, (int)Math.Round(lengths * 4));
		string[] fraction = ["", "¼", "½", "¾"];
		var whole = quarters / 4;
		return whole == 0 ? fraction[quarters % 4] : $"{whole}{fraction[quarters % 4]}";
	}
}
