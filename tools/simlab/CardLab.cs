using System;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Training;

namespace HorseGame.Lab;

/// <summary>Every card as the player reads it: for proofreading and for the longest texts a card face must hold.</summary>
public static class CardLab
{
	public static void Cards(Options options)
	{
		foreach (var card in SeasonLab.Content.Cards.OrderBy(c => c.Family).ThenBy(c => c.Rarity))
		{
			var target = card.Target switch { CardTarget.Several => $"up to {card.Count}", CardTarget.All => "all", CardTarget.Barn => "barn", _ => "one" };
			Console.WriteLine($"{card.Family,-7} {card.Rarity,-9} {card.Sets} {target,-8} {card.Id,-18} {card.Name}: {string.Join(" | ", CardText.Lines(card))}");
			if (options.Has("refined") && card.Refined != null)
				Console.WriteLine($"{"",45} -> {Effects.Resolve(card, true).Name}: {string.Join(" | ", CardText.Lines(Effects.Resolve(card, true)))}");
			if (options.Has("about"))
				Console.WriteLine($"{"",45} {card.About}");
		}
	}
}
