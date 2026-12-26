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
		var answered = Game.S.Event.Choice;
		sheet = Overlay.Of(() =>
		{
			var engine = Game.Engine;
			var def = engine.EventNow;
			var column = Lay.Column(12, Say.Head($"Week {Game.S.Week}"), Say.Title(def.Title, 30), Sheet.Rule(), Say.Para(def.Text, 19));
			// Cards to choose from take the place of the picture.
			if (Game.S.Offer.Count == 0)
				column.AddChild(Prints.Letter(def.Id));
			if (answered < 0)
			{
				column.AddChild(Lay.Push());
				column.AddChild(Lay.Row(0, Buttons.Quiet("Look at the horses first", () => sheet.Close(), "eye", "The letter waits in the barn. Nothing else happens until it is answered.")));
				for (var i = 0; i < def.Choices.Count; i++)
				{
					var choice = i;
					var barred = engine.WhyNotChoose(choice);
					var price = def.Choices[i].Cost > 0 ? Words.Money(def.Choices[i].Cost) : "";
					var text = Lay.Column(-2, Say.Bold(def.Choices[i].Text, 19, barred == null ? Skin.Ink : Skin.InkSoft), Say.Para(barred ?? EventText.Of(def.Choices[i]), 16, barred == null ? Skin.InkSoft : Skin.Burgundy, Skin.Data)).Wide();
					column.AddChild(Pick.Row(Lay.Row(12, text, Say.Bold(price, 20, Skin.Burgundy)), false, barred != null ? null : () =>
					{
						answered = choice;
						if (!frame.Do(engine.Choose(choice), "page"))
							answered = -1;
						else if (def.Choices[choice].Effects.Count == 0)
						{
							sheet.Close();
							frame.Tell(def.Choices[choice].Result);
						}
					}));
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
		}, new Vector2(680, 640), must: true);
		return sheet;
	}
}

/// <summary>The cards on offer, of which one may be taken.</summary>
public static class Offer
{
	/// <param name="ink">For what stands under the cards.</param>
	public static Control Row(SeasonFrame frame, Action done, Color? ink = null, int gap = 16)
	{
		var row = Lay.Row(gap);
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
			row.AddChild(Lay.Column(4, card, Say.Data(have == 0 ? "New to your deck" : $"You have {have}", 15, ink ?? Skin.InkSoft, HorizontalAlignment.Center)));
		}
		return row;
	}
}
