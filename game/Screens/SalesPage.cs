using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Audio;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;
using HorseGame.Figures;
using HorseGame.Sales;
using HorseGame.Ui;

namespace HorseGame.Screens;

using Figures = HorseGame.Core.Season.Figures;

/// <summary>
/// The horses for sale this week: the catalogue in your hand with a leaf for every lot, and beside it the ring in which the
/// lot of the open leaf is led round. The last leaf is about your own, and what they would bring.
/// </summary>
public partial class SalesPage : Page
{
	/// <summary>Width of the catalogue with its index, and height of the row of lots under the ring.</summary>
	private const float Paper = 614, Row = 112;

	/// <summary>A horse of this week's catalogue. The sale itself is gone from the season once it is sold.</summary>
	private sealed record Offered(int Horse, int Price, string Story);

	// A lot keeps its number all week, also when others have been sold.
	private static (ulong Season, int Week, Phase Phase) _printed;
	private static readonly List<Offered> _lots = [];

	/// <summary>The horse in the ring, and whether the leaf about your own horses is open.</summary>
	private static int _shown;
	private static bool _own;

	private SalesRing _ring;
	private Control _papers;

	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	public override bool ShowsPlace => true;

	private static bool Opening => S.Phase == Phase.Planning && S.Week == Game.Content.Meet(S.Week).FirstWeek;

	private static bool Sold(Offered lot) => S.Horse(lot.Horse) is { Stable: SeasonState.Mine };

	/// <summary>A new week, a new catalogue.</summary>
	private static void Print()
	{
		if (_printed != (S.Seed, S.Week, S.Phase))
		{
			_printed = (S.Seed, S.Week, S.Phase);
			_lots.Clear();
			(_shown, _own) = (0, false);
		}
		foreach (var sale in S.Market.Where(m => !_lots.Exists(l => l.Horse == m.Horse)))
			_lots.Add(new Offered(sale.Horse, sale.Price, sale.Story));
		// Another season with the same number may have been taken up again.
		_lots.RemoveAll(l => !Sold(l) && !S.Market.Exists(m => m.Horse == l.Horse));
		if (!_own && !_lots.Exists(l => l.Horse == _shown))
			_shown = _lots.FirstOrDefault()?.Horse ?? 0;
	}

	public override void Refresh()
	{
		Print();
		if (_ring == null)
		{
			AddChild(_ring = SalesRing.Create(People, busy: Opening));
			AddChild(_papers = new Control { MouseFilter = MouseFilterEnum.Ignore }.Cover());
			Resized += Lie;
		}
		_ring.Show(InTheRing());
		Lie();
	}

	/// <summary>Lays out the papers, and tells the ring how much of it they cover.</summary>
	private void Lie()
	{
		_papers.Clear();
		var number = _lots.FindIndex(l => l.Horse == _shown) + 1;
		var book = Booklet.Page(Skin.Burgundy);
		for (var i = 0; i < _lots.Count; i++)
		{
			var (lot, horse) = (_lots[i], S.Horse(_lots[i].Horse));
			book.Tab((i + 1).ToString(), Sold(lot) ? Skin.PaperShade : Skin.Burgundy, !_own && lot.Horse == _shown, $"{horse.Name}\n{Words.Kind(horse)}{(Sold(lot) ? "\nSold to you" : $"\n{Words.Money(lot.Price)}")}", () => Turn(lot.Horse, own: false));
		}
		book.Tab("", Skin.Green, _own, "Your own horses, and what they would bring", () => Turn(S.MyHorses.OrderByDescending(Figures.Value).First().Id, own: true), "stall");
		_papers.AddChild(book.Place(0, 0, 0, 1, 0, 12, Paper - ThumbIndex.Wide, -12));
		book.Right.AddChild((_own ? Yours() : number > 0 ? Leaf(_lots[number - 1], number) : Nobody()).Cover());
		var size = GetViewportRect().Size;
		if (_lots.Count > 0)
			_papers.AddChild(Lots(size.X - Paper - 20).Place(0, 1, 1, 1, Paper + 6, -Row - 14, -14, -14));
		_ring.Room(Paper / size.Y, (_lots.Count > 0 ? Row + 14 - 58 : -58) / size.Y, (size.X - Paper) / size.Y);
	}

	/// <summary>Leafs to a horse.</summary>
	private void Turn(int horse, bool own)
	{
		(_shown, _own) = (horse, own);
		Refresh();
	}

	// ---- The ring ----

	/// <summary>The number the people of the season come from.</summary>
	private static ulong People => Rng.Derive(S.Seed, "people");

	private static Lot InTheRing()
	{
		if (S.Horse(_shown) is not { } horse)
			return null;
		if (_own)
			return new Lot(horse.Id, horse.Look, 0, "YOUR OWN", Words.Money(E.SalePrice(horse)), Cast.Groom(People, S.Me.Silks));
		var number = _lots.FindIndex(l => l.Horse == _shown);
		if (number < 0)
			return null;
		// Two people of the sale take turns at leading them in.
		var leader = Cast.For(Job.Official, Rng.Stream(People, $"ringman {number % 2}")) with { Hat = Hat.None, Tweed = false };
		return new Lot(horse.Id, horse.Look, number + 1, $"LOT {number + 1}", Sold(_lots[number]) ? "SOLD" : Words.Money(_lots[number].Price), leader);
	}

	public override void _GuiInput(InputEvent input)
	{
		if (input is not InputEventMouse mouse)
			return;
		var horse = _ring.At(GetGlobalTransform() * mouse.Position);
		if (mouse is InputEventMouseMotion)
			MouseDefaultCursorShape = horse ? CursorShape.PointingHand : CursorShape.Arrow;
		else if (horse && mouse is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
			Frame.OpenHorse(_shown);
	}

	/// <summary>The arrow keys leaf, too.</summary>
	public override void _UnhandledKeyInput(InputEvent input)
	{
		if (input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Left or Key.Right } key || Frame.Covered)
			return;
		var leaves = _lots.Select(l => (l.Horse, Own: false)).Concat(S.MyHorses.OrderByDescending(Figures.Value).Take(1).Select(h => (Horse: h.Id, Own: true))).ToList();
		var at = _own ? leaves.Count - 1 : leaves.FindIndex(l => l.Horse == _shown);
		var next = Math.Clamp(at + (key.Keycode == Key.Right ? 1 : -1), 0, leaves.Count - 1);
		if (next != at)
		{
			Sound.Play("page");
			Turn(leaves[next].Horse, leaves[next].Own);
		}
		GetViewport().SetInputAsHandled();
	}

	// ---- The leaf of a lot ----

	private static Control Masthead() => Opening ? Printed.Masthead("The Horsemen’s Sale", "Opening week of the meet: more horses than usual", low: true, size: 40) : Printed.Masthead("Horses for Sale", "New ones come up every week", low: true, size: 40);

	private Control Leaf(Offered lot, int number)
	{
		var horse = S.Horse(lot.Horse);
		var sale = S.Market.Find(m => m.Horse == lot.Horse);
		var name = Lay.Row(13, Initial.Of(number.ToString(), 64, Skin.Burgundy), Lay.Column(-4, Say.Head($"Lot {number}"), Engraved.Of(horse.Name, 35, Skin.Green, least: 20)).Wide().Level());

		var body = Lay.Column(9, name, Pedigree.Of(horse), Sheet.Hair(), Record(horse), Say.Quote(lot.Story, 17));
		if (sale != null)
		{
			body.AddChild(Guess(horse));
			body.AddChild(Opinion(sale, horse));
		}
		else
			body.AddChild(Stamped());
		return Lay.Column(7, Masthead(), Lay.Scroll(Lay.Pad(body, 0, 4, 8, 6)).Tall(), Sheet.Rule(), Foot(lot, sale, horse));
	}

	/// <summary>Across the lower half of the page once the horse is yours. A container would put it straight.</summary>
	private static Control Stamped()
	{
		var stamp = Stamp.Of("SOLD", Skin.Burgundy, 92);
		var size = stamp.CustomMinimumSize;
		var room = new Control { CustomMinimumSize = new Vector2(size.X, size.Y + 70), MouseFilter = MouseFilterEnum.Ignore };
		room.AddChild(stamp.Place(0.5f, 0.5f, 0.5f, 0.5f, -size.X / 2, -size.Y / 2, size.X / 2, size.Y / 2));
		stamp.RotationDegrees = -9;
		return room;
	}

	/// <summary>The last races, the way they are printed, or that there have been none.</summary>
	private static Control Record(Horse horse)
	{
		var head = Lay.Row(8, Say.Head("Race record"), Lay.Push(), Say.Data(Words.Record(horse), 17, Skin.InkSoft));
		if (horse.Lines.Count == 0)
			return Lay.Column(2, head, Say.Data(horse.Career().Starts == 0 ? "Has never run." : "Ran far from here, and nobody has the charts.", 17));
		var rows = Lay.Column(0, Line("WEEK", "TRACK", "TRIP", "CLASS", "FINISH", "FIG", heading: true), Sheet.Hair(Skin.Green));
		foreach (var line in horse.Lines.AsEnumerable().Reverse().Take(5))
			rows.AddChild(Line(line.Week < 1 ? "Winter" : line.Week.ToString(), line.Track, $"{Units.ShortDistance(line.Furlongs)}{(line.Surface == Surface.Turf ? " T" : line.Surface == Surface.Synthetic ? " S" : "")}", line.Class, $"{SeasonEngine.Ordinal(line.Finish)} of {line.Field}", line.Figure.ToString(), won: line.Finish == 1));
		return Lay.Column(2, head, rows);
	}

	private static Control Line(string week, string track, string trip, string kind, string finish, string figure, bool heading = false, bool won = false)
	{
		var (size, ink, strong) = heading ? (13, Skin.InkSoft, Skin.InkSoft) : (17, Skin.Ink, won ? Skin.Burgundy : Skin.Ink);
		return Lay.Row(8, Say.Cell(week, 52, size, ink, bold: heading), Say.Cell(track, 46, size, ink, bold: heading), Say.Cell(trip, 62, size, ink, bold: heading), Say.Cell(kind, 80, size, ink, bold: heading).Wide(), Say.Cell(finish, 72, size, strong, bold: true), Say.Cell(figure, 30, size, strong, HorizontalAlignment.Right, bold: true));
	}

	/// <summary>What you make of it, in pencil at the foot of the page.</summary>
	private static Control Guess(Horse horse)
	{
		var (now, top) = Rate(horse);
		var sure = Advice.Sureness(horse);
		var text = sure < 0.25 ? $"By the look of it a {now:0} today. What it may become is anybody's guess until your vet has seen it." : $"Should run about {now:0} at {Advice.TripWords(horse)}, and could reach {top:0}. {(sure < 0.6 ? "A fair idea." : "A good look at it.")}";
		var note = Say.Pencil(text, 23, Skin.Navy, HorizontalAlignment.Left);
		note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		note.CustomMinimumSize = new Vector2(60, 0);
		note.AddThemeConstantOverride("line_spacing", -7);
		return note.Wide();
	}

	private static (double Now, double Top) Rate(Horse horse) => (Figures.Trips.Max(f => Figures.Rating(Advice.Now(horse), f)), Figures.Trips.Max(f => Figures.Rating(Advice.Ceiling(horse), f)));

	/// <summary>The slip of your vet that is clipped to the page: what has been found, or what it would cost to know.</summary>
	private Control Opinion(ForSale sale, Horse horse)
	{
		var lines = Lay.Column(3, Say.Head(sale.Checked ? "Your vet has been over it" : "Vet's opinion", Skin.Green));
		if (sale.Checked)
		{
			var grid = Lay.Grid(2, 12, 0);
			foreach (var (attr, name, hint) in HorsePage.Abilities)
			{
				grid.AddChild(Say.Data(name, 17).Hint(hint));
				grid.AddChild(Band.Of(horse.Known.Now[(int)attr], horse.Known.Ceiling[(int)attr], 13).Hint($"{hint}\nGreen: today. Brass: what it may grow into."));
			}
			lines.AddChild(Lay.Pad(grid, 0, 0, 52, 0));
			foreach (var remark in horse.Known.Remarks.Where(r => r.Who == "Agent").TakeLast(2))
				lines.AddChild(Say.Quote(remark.Text, 15));
		}
		else
			lines.AddChild(Lay.Row(12, Say.Para("Jogged up and gone over from nose to tail: a much better idea of what it is.", 16).Level(), Lay.Pad(Buttons.Make($"Vet check {Words.Money(SeasonEngine.VetCheck)}", () => Frame.Do(E.Inspect(horse.Id), "spend"), icon: "vet").Unless(S.Money < SeasonEngine.VetCheck ? "Not enough money" : null), 0, 0, 44, 0)));
		return Lay.Pad(VetSlip.Of(lines), 2, 8, 2, 6);
	}

	private Control Foot(Offered lot, ForSale sale, Horse horse)
	{
		var stalls = S.Stalls - S.MyHorses.Count();
		var purse = Say.Data($"{(E.HasStall ? $"{Words.Count(stalls, "stall")} empty  ·  " : "")}{Words.Money(S.Money)} in the account", 16, Skin.InkSoft);
		var page = Buttons.Make("Page", () => Frame.OpenHorse(horse.Id), icon: "ledger", hint: "Past performances and all that is known");
		if (sale == null)
			return Lay.Column(4, Lay.Row(8, Say.Para($"In your barn this afternoon, for {Words.Money(lot.Price)}.", 17).Level(), page), purse);
		var why = E.WhyNotBuy(sale);
		var buy = Buttons.Primary("Buy", () => Buy(sale, horse), hint: "Sign the slip, and the horse is yours").Unless(why);
		buy.AddThemeFontSizeOverride("font_size", 23);
		return Lay.Column(4,
			Lay.Row(10, Say.Bold(Words.Money(sale.Price), 34, Skin.Green).Level(), Lay.Push(), page, buy),
			Lay.Row(8, purse, Lay.Push(), why == null ? null : Say.Data(why, 16, Skin.Burgundy)));
	}

	private void Buy(ForSale sale, Horse horse) =>
		Frame.Put(Ask.Open($"Buy {horse.Name}?", $"{Words.Money(sale.Price)}, and the horse is in your barn this afternoon. That leaves {Words.Money(S.Money - sale.Price)}.", "Sign the slip", () =>
		{
			if (Frame.Do(E.Buy(horse.Id), "nail"))
				_ring.Strike();
		}));

	private static Control Nobody() => Lay.Column(12, Masthead(), Lay.Push(), Say.Pencil("Nobody is selling this week.", 26, Skin.InkSoft, HorizontalAlignment.Center), Printed.End(), Lay.Push(), Claiming());

	// ---- The leaf about your own ----

	private Control Yours()
	{
		var own = Lay.Column(6);
		foreach (var horse in S.MyHorses.OrderByDescending(Figures.Value))
			own.AddChild(Lay.Row(6, Pick.Row(Lay.Row(12, HorsePicture.Of(horse, 60, 68), Lay.Column(-3, Say.Bold(horse.Name, 20), Say.Data(Words.Kind(horse), 16, Skin.InkSoft)).Wide().Level(), Lay.Column(-3, Say.Data("Would bring", 15, Skin.InkSoft, HorizontalAlignment.Right), Say.Bold(Words.Money(E.SalePrice(horse)), 20, Skin.Green, HorizontalAlignment.Right)).Level(), Lay.Gap(2)), horse.Id == _shown, () => Turn(horse.Id, own: true)).Wide(), Buttons.Make("Page", () => Frame.OpenHorse(horse.Id), icon: "ledger", hint: "Everything about this horse, and the button to sell")));
		return Lay.Column(8, Printed.Masthead("Your Own", "What they would bring", low: true, size: 40),
			Say.Para($"{(E.HasStall ? $"{Words.Count(S.Stalls - S.MyHorses.Count(), "stall")} empty" : "No stall is empty")}. {Words.Money(S.Money)} in the account. A private sale brings a little less than a horse is worth, but it is quick.", 17, Skin.InkSoft),
			Sheet.Hair(), Lay.Scroll(Lay.Pad(own, 0, 0, 8, 0)).Tall(), Sheet.Hair(), Claiming());
	}

	private static Control Claiming() => Say.Quote("Claiming is the other way to buy: every runner in a claiming race is for sale. Look under The field in the condition book.", 16);

	// ---- All lots at a glance ----

	private Control Lots(float wide)
	{
		var each = Mathf.Floor(Math.Min(232, (wide - 8 * (_lots.Count - 1)) / _lots.Count));
		var row = Lay.Row(8);
		row.Alignment = BoxContainer.AlignmentMode.Center;
		for (var i = 0; i < _lots.Count; i++)
		{
			var lot = _lots[i];
			row.AddChild(LotCard.Of(S.Horse(lot.Horse), i + 1, Sold(lot) ? "Sold" : Words.Money(lot.Price), $"runs about {Rate(S.Horse(lot.Horse)).Now:0}", each, Row, !_own && lot.Horse == _shown, () => Turn(lot.Horse, own: false)));
		}
		return row;
	}

	/// <summary>A lot on a card: its picture, its number and what it costs. The one in the ring stands a little higher.</summary>
	private sealed partial class LotCard : Control
	{
		private bool _chosen;
		private StyleBoxFlat _box;

		public static LotCard Of(Horse horse, int number, string price, string runs, float wide, float high, bool chosen, Action pressed)
		{
			var card = new LotCard { _chosen = chosen, CustomMinimumSize = new Vector2(wide, high), MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = $"{horse.Name}\n{Words.Kind(horse)}, {runs}" };
			card._box = Skin.Box(chosen ? Skin.Paper : Skin.Paper.Lerp(Skin.PaperShade, 0.55f), 4, chosen ? Skin.Brass : Skin.PaperEdge, chosen ? 2 : 1, 0, 9);
			// Many lots stand closer together, and their names are left to the page.
			var (close, tight) = (wide < 178, wide < 130);
			var picture = Math.Min(74, Mathf.Round(wide * (tight ? 0.38f : 0.45f)));
			var cost = Say.Bold(price, 19, Skin.Green);
			Say.Fit(cost, wide - picture - 21, 19, 14);
			var pencil = Say.Pencil(tight ? runs[^2..] : close ? runs["runs ".Length..] : runs, 19, Skin.Navy, HorizontalAlignment.Left);
			var text = Lay.Column(-3, Say.Head($"Lot {number}", size: 15), close ? null : Say.Cell(horse.Name, 40, 18, bold: true), cost, pencil);
			var inside = Lay.Row(8, HorsePicture.Of(horse, picture, high - 24), text.Wide().Level());
			card.AddChild(inside.Place(0, 0, 1, 1, 6, chosen ? 0 : 12, -6, chosen ? -12 : 0));
			foreach (var part in card.FindChildren("*", "Control", true, false).OfType<Control>())
				part.MouseFilter = MouseFilterEnum.Ignore;
			card.GuiInput += input =>
			{
				if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } || chosen)
					return;
				Sound.Play("page");
				pressed();
			};
			card.MouseEntered += () => card.Light(true);
			card.MouseExited += () => card.Light(false);
			return card;
		}

		private void Light(bool on)
		{
			if (_chosen)
				return;
			_box.BgColor = on ? Skin.Paper : Skin.Paper.Lerp(Skin.PaperShade, 0.55f);
			QueueRedraw();
		}

		public override void _Draw() => DrawStyleBox(_box, new Rect2(0, _chosen ? 0 : 10, Size.X, Size.Y - 10));
	}
}

/// <summary>A pedigree as a catalogue prints it: what the horse is, a brace, and its sire over its dam.</summary>
public partial class Pedigree : Control
{
	public static Control Of(Horse horse)
	{
		var kind = Lay.Column(-3, Say.Title(char.ToUpperInvariant(horse.CoatName[0]) + horse.CoatName[1..], 19), Say.Title(horse.SexName, 19), Say.Data($"{horse.Age} years old", 16, Skin.InkSoft));
		var sire = Lay.Column(-2, Say.Title(horse.Sire, 20), Game.Content.Sire(horse.Sire) is { Text: not "" } known ? Say.Quote(known.Text, 15) : null);
		var dam = Lay.Row(7, Say.Title(horse.Dam, 20), Say.Cell($"by {horse.DamSire}", 60, 17, Skin.InkSoft).Wide().Level());
		return Lay.Row(8, kind.Sized(104).Level(), new Pedigree { CustomMinimumSize = new Vector2(17, 60), MouseFilter = MouseFilterEnum.Ignore }, Lay.Column(9, sire, dam).Wide());
	}

	public override void _Notification(int what)
	{
		if (what == NotificationResized)
			QueueRedraw();
	}

	/// <summary>From the line of the sire to the line of the dam, with its point at the horse.</summary>
	public override void _Draw()
	{
		var (top, foot, stem) = (13.5f, Mathf.Round(Size.Y) - 13.5f, Size.X * 0.45f);
		var middle = Mathf.Round(Size.Y / 2) + 0.5f;
		var (ink, r) = (Skin.Burgundy, 7f);
		var line = new List<Vector2>();
		void Bend(Vector2 at, float from, float to)
		{
			for (var i = 0; i <= 6; i++)
			{
				var turn = Mathf.DegToRad(Mathf.Lerp(from, to, i / 6f));
				line.Add(at + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * r);
			}
		}
		line.Add(new Vector2(Size.X, top));
		Bend(new Vector2(stem + r, top + r), 270, 180);
		Bend(new Vector2(stem - r, middle - r), 0, 90);
		Bend(new Vector2(stem - r, middle + r), 270, 360);
		Bend(new Vector2(stem + r, foot - r), 180, 90);
		line.Add(new Vector2(Size.X, foot));
		DrawPolyline([.. line], ink, 1.6f, true);
	}
}

/// <summary>A slip of green paper with what the vet has found, held to the page by a clip.</summary>
public partial class VetSlip : PanelContainer
{
	public static VetSlip Of(Control child)
	{
		var slip = new VetSlip();
		slip.AddThemeStyleboxOverride("panel", new StyleBoxEmpty { ContentMarginLeft = 16, ContentMarginRight = 14, ContentMarginTop = 11, ContentMarginBottom = 11 });
		slip.AddChild(child);
		return slip;
	}

	public override void _Draw()
	{
		var all = new Rect2(Vector2.Zero, Size);
		DrawStyleBox(Skin.Box(new Color("dfe6cc"), 2, null, 0, 0, 7), all);
		DrawTextureRect(Sheet.Grain, all, true, new Color(1, 1, 1, 0.4f));
		// The clip.
		var (x, steel, shade) = (Size.X - 46, new Color("8b8f8c"), new Color(0, 0, 0, 0.25f));
		foreach (var (off, color, wide) in new[] { (1.4f, shade, 2.4f), (0f, steel, 2.0f) })
		{
			Vector2 At(float a, float b) => new(x + a + off, b + off);
			DrawPolyline([At(0, 20), At(0, -8), At(2, -11), At(9, -11), At(11, -8), At(11, 26), At(9, 29), At(-2, 29), At(-4, 26), At(-4, -4)], color, wide, true);
		}
	}
}
