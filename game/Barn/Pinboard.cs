using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Ui;

namespace HorseGame.Barn;

/// <summary>
/// How a deck is pinned to the wall: one group for each family, side by side, in as many rows as let the cards be largest.
/// When there are very many, those of a family lie over each other like a hand of cards. All in points of the screen.
/// </summary>
public sealed class Pinboard
{
	/// <summary>Between cards, between rows, and at least between two families.</summary>
	private const float Gap = 9, Row = 13, Apart = 26;

	/// <summary>The largest a card gets, and how much of its width shows at least when another lies over it, both of the size it is drawn in.</summary>
	private const float Most = 1.14f, Least = 114;

	/// <summary>Size of the cards, 1 for that in which they are drawn.</summary>
	public float Scale { get; private set; }

	/// <summary>How much of a card shows when the next one lies over it, of the size it is drawn in.</summary>
	public float Shows { get; private set; }

	/// <summary>Every pile, in the order they were given: where its card is, and whether another one lies over it.</summary>
	public List<(Rect2 Card, bool Covered)> Piles { get; } = [];

	/// <summary>Left and right edge of each family.</summary>
	public List<(float Left, float Right)> Groups { get; } = [];

	/// <summary>The lower edge of the lowest row.</summary>
	public float Foot { get; private set; }

	/// <param name="families">How many piles each family has. None is empty.</param>
	/// <param name="free">The wall there is for them.</param>
	public static Pinboard Of(IReadOnlyList<int> families, Rect2 free)
	{
		var board = new Pinboard { Foot = free.Position.Y, Scale = Most };
		if (families.Count == 0)
			return board;
		var (worth, rows, step) = (0f, 1, 0f);
		var room = free.Size.X - (families.Count - 1) * Apart;
		for (var tried = 1; tried <= 3; tried++)
		{
			var more = families.Sum(n => Columns(n, tried)) - families.Count;
			var high = Math.Min(Most, (free.Size.Y - (tried - 1) * Row) / tried / CardView.Face.Y);
			var beside = Math.Min(high, (room - more * Gap) / ((families.Count + more) * CardView.Face.X));
			if (beside > worth)
				(worth, rows, board.Scale, step) = (beside, tried, beside, CardView.Face.X * beside + Gap);
			if (more == 0)
				continue;
			// A card that shows only in part is worth less than one that shows whole.
			var over = Math.Min(high, room / (families.Count * CardView.Face.X + more * Least));
			var each = Math.Min((room - families.Count * CardView.Face.X * over) / more, CardView.Face.X * over + Gap);
			var value = over * (0.76f + 0.16f * Mathf.InverseLerp(Least, CardView.Face.X, each / over));
			if (value > worth)
				(worth, rows, board.Scale, step) = (value, tried, over, each);
		}
		var face = CardView.Face * board.Scale;
		board.Shows = Math.Min(CardView.Face.X, step / board.Scale);
		var wide = families.Select(n => face.X + (Columns(n, rows) - 1) * step).ToList();
		var gap = families.Count == 1 ? 0 : Math.Min(64, (free.Size.X - wide.Sum()) / (families.Count - 1));
		var left = free.Position.X + (free.Size.X - wide.Sum() - gap * (families.Count - 1)) / 2;
		for (var f = 0; f < families.Count; f++)
		{
			var columns = Columns(families[f], rows);
			for (var i = 0; i < families[f]; i++)
			{
				var (row, column) = (i / columns, i % columns);
				var last = column == columns - 1 || i == families[f] - 1;
				board.Piles.Add((new Rect2(left + column * step, free.Position.Y + row * (face.Y + Row), face), !last && step < face.X));
				board.Foot = Math.Max(board.Foot, board.Piles[^1].Card.End.Y);
			}
			board.Groups.Add((left, left + wide[f]));
			left += wide[f] + gap;
		}
		return board;
	}

	private static int Columns(int piles, int rows) => (piles + rows - 1) / rows;
}
