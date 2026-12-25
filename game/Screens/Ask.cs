using System;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>A question with two answers.</summary>
public static class Ask
{
	public static Overlay Open(string title, string text, string yes, Action act, string no = "Never mind")
	{
		Overlay sheet = null;
		sheet = Overlay.Of(() => Sheet.Of(Lay.Column(14, Say.Title(title, 26), Say.Para(text, 18).Tall(), Lay.Row(10, Lay.Push(), Buttons.Make(no, () => sheet.Close()), Buttons.Primary(yes, () =>
		{
			sheet.Close();
			act();
		}))), 26, ruled: true), new Vector2(520, 230));
		return sheet;
	}
}

/// <summary>Something that happened in the barn, and what to do about it.</summary>
public static class EventLetter
{
	public static Overlay Open(SeasonFrame frame)
	{
		Overlay sheet = null;
		var answered = -1;
		sheet = Overlay.Of(() =>
		{
			var engine = Game.Engine;
			var def = engine.EventNow;
			var column = Lay.Column(12, Say.Head($"Week {Game.S.Week}"), Say.Title(def.Title, 30), Sheet.Rule(), Say.Para(def.Text, 19));
			if (answered < 0)
			{
				column.AddChild(Lay.Push());
				for (var i = 0; i < def.Choices.Count; i++)
				{
					var choice = i;
					var button = Buttons.Make(def.Choices[i].Cost > 0 ? $"{def.Choices[i].Text}  ({Words.Money(def.Choices[i].Cost)})" : def.Choices[i].Text, () =>
					{
						answered = choice;
						if (!frame.Do(engine.Choose(choice), "page"))
							answered = -1;
					}).Unless(engine.WhyNotChoose(choice));
					button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
					button.CustomMinimumSize = new Vector2(0, 42);
					column.AddChild(button);
				}
			}
			else
			{
				var choice = def.Choices[answered];
				column.AddChild(Sheet.Hair());
				column.AddChild(Say.Bold(choice.Text, 18, Skin.Burgundy));
				column.AddChild(Say.Quote(choice.Result, 19));
				column.AddChild(Lay.Push());
				if (Game.S.Offer.Count > 0)
				{
					column.AddChild(Say.Head("Take one card"));
					column.AddChild(Offer.Row(frame, null));
				}
				else
					column.AddChild(Lay.Row(0, Lay.Push(), Buttons.Primary("Back to work", () => sheet.Close())));
			}
			return Sheet.Of(column, 30, ruled: true);
		}, new Vector2(660, 470), must: true);
		return sheet;
	}
}

/// <summary>The cards on offer, of which one may be taken.</summary>
public static class Offer
{
	public static Control Row(SeasonFrame frame, Action done)
	{
		var row = Lay.Row(16);
		row.Alignment = BoxContainer.AlignmentMode.Center;
		foreach (var id in Game.S.Offer.ToList())
		{
			var card = CardView.Of(Game.Content.Card(id));
			card.Pressed = () =>
			{
				if (frame.Do(Game.Engine.TakeCard(id), "draw"))
				{
					frame.Tell($"{Game.Content.Card(id).Name} goes into your deck.");
					done?.Invoke();
				}
			};
			var have = Game.Engine.Deck.Count(c => c.Def == id);
			row.AddChild(Lay.Column(4, card, Say.Data(have == 0 ? "New to your deck" : $"You have {have}", 15, Skin.InkSoft, HorizontalAlignment.Center)));
		}
		return row;
	}
}
