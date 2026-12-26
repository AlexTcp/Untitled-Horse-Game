using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;
using HorseGame.Mornings;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>Between two meets: the letter about stalls, people looking for a job, and time to work on the deck.</summary>
public partial class BreakPage : Page
{
	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	public override void Refresh()
	{
		this.Clear();
		AddChild(Sheet.Of(Letter(), 24, ruled: true).Place(0, 0, 0.36f, 1, 14, 14, -7, -14));
		AddChild(Sheet.Of(Work(), 22).Place(0.36f, 0, 1, 1, 7, 14, -14, -14));
	}

	private Control Letter()
	{
		var next = Game.Content.Meet(S.Week + 1);
		var track = Game.Content.Track(next.Track);
		var answer = E.Application(S.Week, S.Me.Points);
		var horses = S.MyHorses.Count();
		var column = Lay.Column(10, Say.Title(track.Name, 30), Say.Data($"{next.Name}, weeks {next.FirstWeek} to {next.LastWeek}", 18, Skin.InkSoft), Sheet.Rule(), Say.Para(track.About, 17), Say.Quote(answer.Text, 19, Skin.Burgundy),
			Say.Para($"You have {Words.Count(horses, "horse")} and {Words.Count(S.Stalls, "stall")}.{(horses > S.Stalls ? " Something has to go before the vans do: look under Sales." : horses < S.Stalls ? " There is room for more." : "")}", 17, horses > S.Stalls ? Skin.Burgundy : Skin.Ink), Sheet.Hair(), Say.Head("What they race over there"));
		foreach (var course in track.Courses)
			column.AddChild(Lay.Row(8, Lay.Panel(Skin.Box(CourseMap.Ground(course.Surface), 3), null).Sized(16, 16).Snug(), Say.Para($"{char.ToUpperInvariant(Words.Surface(course.Surface)[0])}{Words.Surface(course.Surface)[1..]}: {Units.DistanceName(course.Furlongs).ToLowerInvariant()} around, races from {Units.ShortDistance(course.Distances.Min())} to {Units.ShortDistance(course.Distances.Max())}", 16)));
		column.AddChild(Say.Head("Marked in the diary"));
		foreach (var stakes in Game.Content.Stakes.Where(d => d.Week >= next.FirstWeek && d.Week <= next.LastWeek && (d.Grade is 1 or 2 || d.Cup)).OrderBy(d => d.Week).Take(9))
			column.AddChild(Say.Data($"Week {stakes.Week}: {stakes.Name}, {(stakes.Cup ? "Cup" : $"G{stakes.Grade}")}, {Units.ShortDistance(stakes.Furlongs)} {Words.Surface(stakes.Surface)}, {Words.Money(stakes.Purse)}", 16));
		var leave = Buttons.Primary($"Load the vans for {track.Name}", () => Main.Cut(() => Frame.Do(E.LeaveBreak(), "page"), slow: Stage.Open), "van").Unless(horses > S.Stalls ? $"Sell {horses - S.Stalls} first: there are only {S.Stalls} stalls" : null);
		leave.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		return Lay.Pad(Lay.Column(10, Lay.Scroll(Lay.Pad(column, 0, 0, 8, 0)).Tall(), leave), 6);
	}

	private Control Work()
	{
		var column = Lay.Column(12);
		column.AddChild(Lay.Row(8, Say.Title("Looking for work", 26), Lay.Push(), Say.Data($"The first week is paid in advance. {S.Staff.Count} of {SeasonEngine.MostStaff} on the payroll.", 17, Skin.InkSoft)));
		var people = Lay.Row(12);
		foreach (var person in S.Applicants)
			people.AddChild(Applicant(person));
		if (S.Applicants.Count == 0)
			people.AddChild(Say.Quote("Nobody else is asking.", 17));
		column.AddChild(people);
		column.AddChild(Sheet.Hair());

		column.AddChild(Say.Title("Working on the deck", 26));
		column.AddChild(Say.Para("With no racing this week there is time to think. A refined card does its job better; a card taken out leaves the others coming round more often.", 16, Skin.InkSoft));
		var cost = E.RefineCost;
		column.AddChild(Lay.Row(10,
			Buttons.Dark(cost == 0 ? $"Refine a card ({S.Refinements} left)" : $"Refine another ({Words.Money(cost)})", Refine, "up").Unless(E.CannotPay(cost) ? "Not enough money" : null),
			Buttons.Dark($"Take a card out ({S.Removals} left)", Remove, "trash").Unless(S.Removals <= 0 ? "Enough for one break" : E.Deck.Count() <= 6 ? "A deck needs at least six cards" : null)));
		column.AddChild(DeckPage.Grid(E.Deck, null));
		return Lay.Scroll(Lay.Pad(column, 0, 0, 10, 0));
	}

	private Control Applicant(StaffMember person)
	{
		var def = Game.Content.StaffMember(person.Def);
		var hire = Buttons.Primary("Hire", () => Frame.Do(E.Hire(person.Def), "stamp")).Unless(S.Staff.Count >= SeasonEngine.MostStaff ? $"There is room for {SeasonEngine.MostStaff}. Let somebody go first" : E.CannotPay(def.Wage) ? "The first week is paid in advance, and there is not enough money" : null);
		var narrow = Lay.Narrow(this);
		var who = Lay.Column(4, Portrait.Of(person.Name, narrow ? 104 : 126), Lay.Push(), hire).Wide();
		var text = Lay.Column(4, Say.Para(def.Text, 15), Say.Quote(def.About, 15));
		return Lay.Panel(Skin.Box(new Color(Skin.PaperShade, 0.4f), 5, Skin.PaperEdge, 1, 10), Lay.Column(5, Lay.Column(-3, Lay.Row(6, Say.Bold(def.Role, 19, Skin.Burgundy).Wide(), Say.Bold(Words.Money(def.Wage), 17)), Lay.Row(6, Say.Data(person.Name, 17).Wide(), Say.Data("a week", 15, Skin.InkSoft))),
			Lay.Row(8, who, CardView.Of(Game.Content.Card(def.Card), null, narrow ? 0.68f : 0.76f)), text)).Wide();
	}

	private void Refine() => Choose("Refine which card?", "The card on the right is what it becomes.", card => card.Refined ? "Refined already" : Game.Content.Card(card.Def).Refined == null ? "Cannot be refined" : null, card => E.Refine(card.Id), true);

	private void Remove() => Choose("Take which card out?", "It leaves the deck for good.", _ => null, card => E.Remove(card.Id), false);

	private void Choose(string title, string text, Func<Card, string> barred, Func<Card, string> act, bool compare)
	{
		Overlay sheet = null;
		Card chosen = null;
		sheet = Overlay.Of(() =>
		{
			var side = Lay.Column(10);
			if (chosen != null)
			{
				side.AddChild(CardView.Of(chosen));
				if (compare)
				{
					side.AddChild(Icons.Icon("down", 24, Skin.Brass).Snug());
					side.AddChild(CardView.Of(new Card { Def = chosen.Def, Refined = true }));
				}
				side.AddChild(Buttons.Primary(compare ? "Refine it" : "Take it out", () =>
				{
					var card = chosen;
					sheet.Close();
					Frame.Do(act(card), "stamp");
				}).Snug());
			}
			var cards = Lay.Scroll(Lay.Pad(DeckPage.Grid(E.Deck, card =>
			{
				chosen = card;
				sheet.Rebuild();
			}, barred), 0, 4, 8, 4));
			return Sheet.Of(Lay.Column(10, Lay.Row(8, Say.Title(title, 26), Lay.Push(), Buttons.Quiet("Close", () => sheet.Close(), "cross")), Say.Para(text, 16, Skin.InkSoft), Sheet.Rule(), Lay.Row(20, cards.Wide(), side.Sized(190)).Tall()), 24);
		}, new Vector2(1200, 780));
		Frame.Put(sheet);
	}
}
