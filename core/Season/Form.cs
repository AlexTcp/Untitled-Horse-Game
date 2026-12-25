using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;

namespace HorseGame.Core.Season;

/// <summary>What can be read about a horse by anyone, from its published races.</summary>
public static class Form
{
	/// <summary>
	/// What the past lines say a horse should run in a race like this: recent figures, those at a like trip and surface
	/// counting most. Null for a horse that has not run.
	/// </summary>
	public static double? Public(Horse horse, double furlongs, Surface surface)
	{
		double sum = 0, weight = 0;
		var recent = 1.0;
		for (var i = horse.Lines.Count - 1; i >= 0 && i >= horse.Lines.Count - 8; i--)
		{
			var line = horse.Lines[i];
			var alike = 1 - Num.Share(Math.Abs(line.Furlongs - furlongs), 0, 5) * 0.75;
			if (line.Surface != surface)
				alike *= 0.45;
			var w = recent * alike * alike;
			// A bad race says less than a good one: anything can go wrong.
			sum += w * line.Figure;
			weight += w;
			recent *= 0.78;
		}
		if (weight <= 0)
			return null;
		var average = sum / weight;
		var best = horse.Lines.TakeLast(6).Max(l => (double)l.Figure);
		return average * 0.65 + best * 0.35;
	}

	/// <summary>Early position from past races, as a style.</summary>
	public static RunStyle? Style(Horse horse)
	{
		var places = horse.Lines.TakeLast(6).Where(l => l.Places.Count > 0 && l.Field > 1).Select(l => (l.Places[0] - 1.0) / (l.Field - 1)).ToArray();
		return places.Length == 0 ? null : StyleOf(places.Average());
	}

	public static RunStyle StyleOf(double early) => early < 0.18 ? RunStyle.FrontRunner : early < 0.45 ? RunStyle.Stalker : early < 0.75 ? RunStyle.MidPack : RunStyle.Closer;

	public static string Name(RunStyle style) => style switch
	{
		RunStyle.FrontRunner => "Front-runner",
		RunStyle.Stalker => "Stalker",
		RunStyle.MidPack => "Mid-pack",
		_ => "Closer",
	};

	/// <summary>How the early pace should shape up, from everyone's known habits.</summary>
	public static (string Word, string Text, int Fronts) Pace(IReadOnlyList<Horse> field)
	{
		var fronts = field.Count(h => Style(h) == RunStyle.FrontRunner);
		var pressers = field.Count(h => Style(h) == RunStyle.Stalker);
		var green = field.Count(h => Style(h) == null);
		return fronts switch
		{
			0 when green == field.Count => ("Nobody knows", "None of them has ever run. Whoever breaks well may find himself in front.", fronts),
			<= 1 when green * 2 >= field.Count => ("Hard to say", $"{green} of the {field.Count} have never run, and any of them may want the lead.", fronts),
			0 when pressers <= 1 => ("Slow", "Nobody here wants the lead. Whoever takes it may get it cheaply.", fronts),
			0 => ("Modest", "No confirmed front-runner. A stalker may inherit the lead.", fronts),
			1 => ("Fair", "One horse wants the lead and may have it alone.", fronts),
			2 => ("Honest", "Two of them want the lead. They should keep each other honest.", fronts),
			_ => ("Hot", $"{fronts} of them want the lead. It should set up for a horse coming from behind.", fronts),
		};
	}

	/// <summary>Chance of winning for a horse so many points better than the average of its rivals. Fitted to the simulation.</summary>
	public static double WinChance(double better, int field)
	{
		var rivals = Math.Max(1, field - 1);
		return 1 / (1 + rivals * Math.Exp(-better * 0.27));
	}
}
