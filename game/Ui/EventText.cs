using System;
using System.Linq;
using HorseGame.App;
using HorseGame.Core.Content;

namespace HorseGame.Ui;

/// <summary>What an answer to an event will do, in the words of the cards.</summary>
public static class EventText
{
	public static string Of(ChoiceDef choice)
	{
		var parts = choice.Effects.Select(One).Where(t => t != "").ToList();
		return parts.Count == 0 ? "Nothing changes." : char.ToUpperInvariant(parts[0][0]) + string.Join(", ", parts)[1..] + ".";
	}

	private static string One(EffectDef effect)
	{
		var amount = effect.Amount;
		var signed = $"{(amount < 0 ? "−" : "+")}{Math.Abs(amount):0}";
		return effect.Kind switch
		{
			"allFreshness" => $"{signed} freshness for every horse",
			"allFitness" => $"{signed} fitness for every horse",
			"allEdge" => $"{signed} edge for every horse",
			"settleAll" => amount >= 0.1 ? "every horse settles down for good" : "every horse a little calmer",
			"sets" => $"{signed} {(Math.Abs(amount) == 1 ? "set" : "sets")} this week",
			"reputation" => $"{signed} standing",
			"cash" => amount < 0 ? $"costs {Words.Money((int)-amount)}" : $"brings {Words.Money((int)amount)}",
			"gainCard" => $"a card for your deck: {Game.Content.Card(effect.What).Name}",
			"cardChoice" => "one of three cards for your deck",
			"readMystery" => "a very good look at the horse you know least",
			"readYoungest" => "a good look at your youngest horse",
			"readBest" => "a very good look at your best horse",
			"soundAll" => "clears the vet's list, and heals everyone a week faster",
			"rail" => effect.What == "deep" ? "the rail will be deep on Saturday" : "the rail will be quick on Saturday",
			"coughRisk" => $"each horse may cough and miss a week (chance {amount * 50:0}%)",
			"stalls" => "one more stall for the rest of the season",
			"scout" => "a look at the horses yours will meet",
			"riders" => "riders say yes to you more easily",
			_ => "",
		};
	}
}
