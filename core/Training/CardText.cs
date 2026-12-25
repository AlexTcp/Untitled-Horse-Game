using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;

namespace HorseGame.Core.Training;

/// <summary>Writes a card's effects out in words, so that text and rules cannot drift apart.</summary>
public static class CardText
{
	public static string AttrName(Attr attr) => attr switch { Attr.Foot => "Turn of Foot", Attr.Sense => "Racing Sense", _ => attr.ToString() };

	/// <summary>What the card always does to a horse's condition: shown as three numbers on its face.</summary>
	public static (double Fitness, double Freshness, double Edge) Condition(CardDef card)
	{
		double Sum(string kind) => card.Effects.Where(e => e.Kind == kind && e.When == "").Sum(e => e.Amount);
		return (Sum("fitness"), Sum("freshness"), Sum("edge"));
	}

	/// <summary>One short line per effect, the numbers first. The rule text, if any, comes last.</summary>
	public static List<string> Lines(CardDef card, bool withCondition = true)
	{
		var lines = new List<string>();
		foreach (var e in card.Effects)
		{
			if (!withCondition && e.When == "" && e.Kind is ("fitness" or "freshness" or "edge"))
				continue;
			var line = Line(e);
			if (line != "")
				lines.Add(line + When(e.When));
		}
		if (card.Rule != "")
			lines.Add(card.Rule);
		if (card.Once)
			lines.Add("Leaves the deck once played.");
		return lines;
	}

	private static string Line(EffectDef e) => e.Kind switch
	{
		"fitness" => $"Fitness {Signed(e.Amount)}",
		"freshness" => $"Freshness {Signed(e.Amount)}",
		"edge" => $"Edge {Signed(e.Amount)}",
		"train" => $"Trains {Names(e.Attrs)}{Together}{Pips(e.Amount)}",
		"look" => e.Attrs.Length >= 5 ? $"{Looks(e.Noise)} every attribute" : $"{Looks(e.Noise)} {Names(e.Attrs)}",
		"lookCeiling" => $"{Looks(e.Noise)} its potential",
		"lookSurfaces" => "Shows which surfaces should suit it",
		"surface" => $"Learns {(e.What == "Turf" ? "turf" : "the synthetic")}, and you see how it likes it",
		"settle" => e.Amount >= 0.12 ? "Calms the horse a good deal" : "Calms the horse a little",
		"teach" => e.What switch { "kickback" => "Eases a dislike of kickback", "gate_dawdler" => "Eases dreaming in the gate", _ => "Eases a habit of hanging" },
		"nature" => e.Amount >= 0.7 ? "Tells you much about its nature" : "Tells you something about its nature",
		"hard" => "Hard on the legs",
		"gentle" => "Easy on the legs",
		"sound" => e.Amount > 0 ? $"Clears the vet's list; a setback ends {Weeks((int)e.Amount)} sooner" : "Clears the vet's list",
		"nextRace" => e.What switch
		{
			"calm" => "Next race: arrives calm",
			"gate" => "Next race: a better break",
			"shoes" => $"Next race: {Faster(e.Amount)}",
			"grass" => $"Next race, if it is on the turf: {Faster(e.Amount)}",
			"partner" => "Next race: horse and rider know each other",
			_ => "",
		},
		"draw" => $"Draw {e.Amount:0}",
		"sets" => $"{Signed(e.Amount)} sets this week",
		"cash" => $"{(e.Amount < 0 ? "Costs" : "Pays")} ${Math.Abs(e.Amount):N0}",
		"cashPerHorse" => $"Pays ${e.Amount:N0} for each horse in the barn",
		_ => "",
	};

	private static string When(string when) => when switch
	{
		"raceWeek" => " if it runs this week",
		"idle" => " for an idle horse",
		"old" => " at five and up",
		"anxious" => " more for a keen or nervous horse",
		"young" => " for a young horse",
		_ => "",
	};

	/// <summary>A lower price of running in lengths over a mile.</summary>
	private static string Faster(double amount) => amount < 0.0055 ? "about a length faster" : "a length and a half faster";

	private static string Weeks(int weeks) => weeks == 1 ? "a week" : $"{weeks} weeks";

	private static string Signed(double amount) => amount > 0 ? $"+{amount:0}" : $"−{-amount:0}";

	private static string Looks(double noise) => noise <= 4 ? "Shows clearly:" : noise <= 7 ? "Shows:" : "Hints at:";

	/// <summary>A space at which no line is broken.</summary>
	private const char Together = '\u00A0';

	private static string Names(IEnumerable<Attr> attrs) => string.Join(", ", attrs.Select(a => AttrName(a).Replace(' ', Together)));

	/// <summary>Size of a training effect as one to four marks.</summary>
	private static string Pips(double amount) => new('•', amount < 0.75 ? 1 : amount < 1.35 ? 2 : amount < 2.05 ? 3 : 4);
}
