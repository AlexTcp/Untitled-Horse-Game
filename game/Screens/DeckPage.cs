using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Screens;

using Sky = HorseGame.Race.Sky;

/// <summary>
/// The tack room: every card you own pinned to its wall, and everyone on the payroll at the bench, each with a slip that says
/// what they do for the barn. A card under the mouse is shown large.
/// </summary>
public partial class DeckPage : Page
{
	/// <summary>The cards that hung there when the wall was last looked at. Others are pinned up before our eyes.</summary>
	private static (ulong Seed, HashSet<int> Cards) _known;

	private TackRoom _room;
	private Control _over, _large;
	private string _shown = "";
	private double _wait;

	private static SeasonState S => Game.S;

	public override bool ShowsPlace => true;

	public override void Refresh()
	{
		if (_over == null)
		{
			AddChild(_over = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
			// While the window is being drawn larger the room would be built over and over.
			Resized += () => _wait = 0.12;
		}
		Build();
	}

	public override void _Process(double delta)
	{
		if (_wait > 0 && (_wait -= delta) <= 0)
			Build();
	}

	private void Build()
	{
		var size = GetViewportRect().Size;
		var cards = Game.Engine.Deck.ToList();
		var shown = $"{size} {S.Phase} {S.Draw.Count} {S.Hand.Count} {string.Join(",", cards.Select(c => c.Def + c.Refined))} {string.Join(",", S.Staff.Select(m => m.Def))}";
		if (shown == _shown)
			return;
		_shown = shown;
		var fresh = _known.Seed == S.Seed ? cards.Where(c => !_known.Cards.Contains(c.Id)).ToHashSet() : [];
		_known = (S.Seed, [.. cards.Select(c => c.Id)]);
		var piles = cards.GroupBy(c => (c.Def, c.Refined)).Select(g => new Pile(g.First(), Game.Content.Card(g.Key.Def).Family, g.Count(), g.Any(fresh.Contains))).OrderBy(p => p.Family).ThenBy(p => p.Card.Def, StringComparer.Ordinal).ThenBy(p => p.Card.Refined).ToList();
		var plan = new TackPlan(S.Me.Silks, Rng.Derive(S.Seed, "people"), S.Phase switch { Phase.RaceDay => Sky.Afternoon, Phase.Evening => Sky.Evening, _ => Sky.Morning }, piles, [.. S.MyHorses.OrderBy(h => h.Id).Select(h => h.Name)], [.. S.Staff.Select(m => (m.Name, m.Def))],
			[$"{cards.Count} cards", $"{S.Draw.Count} to draw", $"{S.Hand.Count} in hand", $"{S.Discard.Count + S.Spent.Count} discarded"]);
		_room?.QueueFree();
		AddChild(_room = TackRoom.Create(plan, size, GetTree().Root.Size.Y / size.Y));
		MoveChild(_room, 0);
		Lie(piles, size);
	}

	/// <summary>Lays what is read over the room: the slips of the crew, and what there is to know about each card.</summary>
	private void Lie(List<Pile> piles, Vector2 size)
	{
		_over.Clear();
		foreach (var (i, pile) in piles.Index())
		{
			var spot = _room.Board.Piles[i].Card;
			var over = new Control { Position = spot.Position - GlobalPosition, Size = spot.Size, MouseFilter = MouseFilterEnum.Pass };
			over.MouseEntered += () => Enlarge(pile.Card, spot, size);
			over.MouseExited += () => Enlarge(null, spot, size);
			_over.AddChild(over);
		}
		var wide = size.X / TackRoom.Places - 14;
		foreach (var (i, member) in S.Staff.Index())
			_over.AddChild(Lying(Slip(member), _room.Place(i + 1), wide));
		var room = SeasonEngine.MostStaff - S.Staff.Count;
		if (room > 0)
			_over.AddChild(Lying(Lay.Panel(Skin.Box(Skin.Paper, 2, null, 0, 9, 7), Say.Quote(S.Staff.Count == 0 ? "You, a groom and an exercise rider or two. People apply for jobs between meets." : $"There is room for {new[] { "", "one", "two", "three", "four" }[room]} more. People apply between meets.", 16)), _room.Place(S.Staff.Count == 0 ? 2 : S.Staff.Count + 1), Math.Min(wide, 300)));
		_over.AddChild(_large = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
	}

	/// <summary>A paper on the front of the bench, as high as what is on it.</summary>
	private static Control Lying(Control paper, float middle, float wide)
	{
		paper.Place(0, 1, 0, 1, middle - wide / 2, -8, middle + wide / 2, -8);
		paper.GrowVertical = GrowDirection.Begin;
		return paper;
	}

	private Control Slip(StaffMember member)
	{
		var def = Game.Content.StaffMember(member.Def);
		var column = Lay.Column(0, Lay.Row(6, Say.Bold(member.Name, 18).Wide(), Say.Data($"{Words.Money(def.Wage)} a week", 15, Skin.InkSoft)), Say.Bold(def.Role, 15, Skin.Burgundy), Say.Para(def.Text, 15),
			Lay.Row(4, Say.Data($"Brings the card {Game.Content.Card(def.Card).Name}", 14, Skin.InkSoft).Wide().Level(), Buttons.Quiet("Let go", () => LetGo(member, def.Role), "cross").Unless(S.Phase is Phase.Planning or Phase.Break ? null : "Not while racing is on")));
		var slip = Lay.Panel(Skin.Box(Skin.Paper, 2, null, 0, 8, 7), column);
		slip.TooltipText = def.About;
		return slip;
	}

	private void LetGo(StaffMember member, string role) =>
		Frame.Put(Ask.Open($"Let {member.Name} go?", $"The barn loses its {role.ToLowerInvariant()}, and the card that came along.", "Let them go", () => Frame.Do(Game.Engine.LetGo(member.Def), "page")));

	/// <summary>Shows a card so large that everything on it can be read, over the one on the wall, and under it what the work is.</summary>
	private void Enlarge(Card card, Rect2 spot, Vector2 size)
	{
		_large.Clear();
		if (card == null)
			return;
		var view = CardView.Of(card, 1.35f);
		var face = CardView.Face * 1.35f;
		view.MouseFilter = MouseFilterEnum.Ignore;
		var about = Game.Content.Card(card.Def).About;
		var under = Skin.BodyItalic.GetMultilineStringSize(about, HorizontalAlignment.Left, face.X - 22, 17).Y + 18;
		var at = spot.GetCenter() - face / 2;
		at = new Vector2(Mathf.Clamp(at.X, 12, size.X - face.X - 12), Mathf.Clamp(at.Y, 70, size.Y - face.Y - under - 18)) - GlobalPosition;
		(view.Position, view.Size) = (at, face);
		_large.AddChild(view);
		var note = Lay.Panel(Skin.Box(Skin.Paper, 3, null, 0, 9, 9), Say.Quote(about));
		(note.Position, note.Size, note.MouseFilter) = (at + new Vector2(0, face.Y + 6), new Vector2(face.X, under), MouseFilterEnum.Ignore);
		_large.AddChild(note);
	}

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
