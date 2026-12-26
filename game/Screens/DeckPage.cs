using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>Every card you own, and everyone on the payroll.</summary>
public partial class DeckPage : Page
{
	private static SeasonState S => Game.S;

	public override void Refresh()
	{
		this.Clear();
		var cards = Game.Engine.Deck.ToList();
		var column = Lay.Column(10, Lay.Row(10, Say.Title("The Training Deck", 28), Lay.Push(), Say.Data($"{cards.Count} cards: {S.Draw.Count} to draw, {S.Hand.Count} in hand, {S.Discard.Count + S.Spent.Count} discarded", 17, Skin.InkSoft)), Sheet.Rule(),
			Lay.Scroll(Lay.Pad(Grid(cards, null), 0, 4, 8, 4)).Tall());
		AddChild(Sheet.Of(column, 22).Place(0, 0, 1, 1, 14, 14, -404, -14));

		var crew = Lay.Column(10, Say.Title("The Crew", 26), Sheet.Rule());
		foreach (var member in S.Staff)
			crew.AddChild(Member(member));
		crew.AddChild(Say.Quote(S.Staff.Count == 0 ? "You, a groom and an exercise rider or two. People apply for jobs between meets." : S.Staff.Count >= SeasonEngine.MostStaff ? "A full crew." : "There is room for more. People apply between meets.", 16));
		AddChild(Sheet.Of(Lay.Scroll(crew), 20).Place(1, 0, 1, 1, -390, 14, -14, -14));
	}

	private Control Member(StaffMember member)
	{
		var def = Game.Content.StaffMember(member.Def);
		var who = Lay.Column(1, Say.Bold(member.Name, 19), Lay.Row(8, Say.Bold(def.Role, 16, Skin.Burgundy).Wide(), Say.Data($"{Words.Money(def.Wage)} a week", 15, Skin.InkSoft)), Say.Para(def.Text, 16)).Wide();
		var column = Lay.Column(3, Lay.Row(10, Portrait.Of(member.Name, 92).Top(), who), Say.Quote(def.About, 15),
			Lay.Row(6, Say.Data($"Brings the card {Game.Content.Card(def.Card).Name}", 15, Skin.InkSoft).Wide(), Buttons.Quiet("Let go", () => LetGo(member, def.Role), "cross").Unless(S.Phase is Phase.Planning or Phase.Break ? null : "Not while racing is on")));
		return Lay.Panel(Skin.Box(new Color(Skin.PaperShade, 0.4f), 5, Skin.PaperEdge, 1, 10), column);
	}

	private void LetGo(StaffMember member, string role) =>
		Frame.Put(Ask.Open($"Let {member.Name} go?", $"The barn loses its {role.ToLowerInvariant()}, and the card that came along.", "Let them go", () => Frame.Do(Game.Engine.LetGo(member.Def), "page")));

	/// <summary>Cards by family, equal ones in one pile with a count. With <paramref name="pick"/> they can be chosen.</summary>
	public static Control Grid(IEnumerable<Card> cards, Action<Card> pick, Func<Card, string> barred = null)
	{
		var flow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		flow.AddThemeConstantOverride("h_separation", 12);
		flow.AddThemeConstantOverride("v_separation", 14);
		foreach (var pile in cards.GroupBy(c => (c.Def, c.Refined)).OrderBy(g => Game.Content.Card(g.Key.Def).Family).ThenBy(g => g.Key.Def))
		{
			var card = pile.First();
			var view = CardView.Of(card);
			view.Barred = barred?.Invoke(card);
			if (pick != null && view.Barred == null)
				view.Pressed = () => pick(card);
			if (view.Barred != null)
				view.TooltipText = view.Barred;
			var count = pile.Count();
			flow.AddChild(Lay.Column(2, view, Say.Bold(count > 1 ? $"× {count}" : " ", 17, Skin.InkSoft, HorizontalAlignment.Center)));
		}
		return flow;
	}
}
