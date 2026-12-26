using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;
using HorseGame.Ui;

namespace HorseGame.Screens;

using Figures = HorseGame.Core.Season.Figures;

/// <summary>
/// The album of one horse. On its first leaf the horse stands before its own barn, to be walked round, beside all that is
/// known of it and the photos of its races. The second shows its family and its past performances, and when it has won for
/// you there is a third with the photos from the winner's circle.
/// </summary>
internal sealed partial class HorseAlbum : Control
{
	/// <summary>Its size with the tabs, where the window has that much room.</summary>
	public static readonly Vector2 Whole = new(1552, 846);

	/// <summary>Which leaf is open, for whom, and the large picture, which is only set up once.</summary>
	internal sealed class Reading
	{
		public int Horse, Leaf;
		public Turntable Table;

		/// <summary>Whose pages led to this one.</summary>
		public readonly Stack<int> From = [];
	}

	private SeasonFrame _frame;
	private Reading _at;
	private Func<Overlay> _sheet;
	private Horse _horse;
	private Booklet _book;

	/// <summary>Room on one page.</summary>
	private float _wide, _high;

	private static SeasonState S => Game.S;

	/// <summary>With large letters on a small screen there is less room on a page.</summary>
	private bool Slim => _wide < 610;

	private bool Mine => _horse.Stable == SeasonState.Mine;

	/// <summary>Whether more is known than what anybody can read: it is yours, for sale, or a clocker has watched it.</summary>
	private bool Insight => Mine || S.Market.Exists(m => m.Horse == _horse.Id) || S.Scouted.ContainsKey(_horse.Id);

	public static HorseAlbum Of(SeasonFrame frame, Reading at, Func<Overlay> sheet) => new() { Name = "HorseAlbum", _frame = frame, _at = at, _sheet = sheet, _horse = Game.S.Horse(at.Horse), MouseFilter = MouseFilterEnum.Ignore };

	public override void _Ready()
	{
		var canvas = GetViewportRect().Size;
		(_wide, _high) = ((Math.Min(Whole.X, canvas.X - 40) - ThumbIndex.Wide) / 2 - 75, Math.Min(Whole.Y, canvas.Y - 40) - 64);
		var wins = S.Pictures.Where(p => p.Horse == _horse.Id).Reverse().ToList();
		if (_at.Leaf > 1 && wins.Count == 0)
			_at.Leaf = 0;
		_book = Booklet.Album(new Color("20382a"));
		(string Icon, Color Fill, string Hint)[] leaves = [("horse", Skin.Burgundy, "The horse"), ("leaf", Skin.GreenMid, "Its family and its past performances"), ("cup", Skin.Brass, "Its wins for you")];
		for (var i = 0; i < (wins.Count > 0 ? 3 : 2); i++)
		{
			var leaf = i;
			_book.Tab("", leaves[i].Fill, _at.Leaf == i, leaves[i].Hint, () => Turn(leaf), leaves[i].Icon);
		}
		AddChild(_book.Place(0, 0, 1, 1, 0, 0, -ThumbIndex.Wide, 0));
		var (left, right) = _at.Leaf switch { 1 => (Family(), Record()), 2 => (Latest(wins[0]), Others(wins)), _ => (Portrait(), Known()) };
		_book.Left.AddChild(left.Cover());
		_book.Right.AddChild(Lay.Column(8, right.Tall(), Foot()).Cover());
		// While another leaf is open the horse waits unseen.
		if (_at.Leaf > 0 && Table(new Vector2(64, 64)) is { } table)
		{
			table.Visible = false;
			AddChild(table);
		}
	}

	private void Turn(int leaf)
	{
		_at.Leaf = leaf;
		_sheet().Rebuild();
	}

	private void Visit(int horse)
	{
		_at.From.Push(_at.Horse);
		Show(horse);
	}

	private void Show(int horse)
	{
		(_at.Horse, _at.Leaf, _at.Table) = (horse, 0, null);
		_sheet().Rebuild();
	}

	private Control Foot()
	{
		var foot = Lay.Row(8);
		if (_at.From.Count > 0)
			foot.AddChild(Buttons.Quiet($"Back to {S.Horse(_at.From.Peek()).Name}", () => Show(_at.From.Pop()), "left"));
		foot.AddChild(Lay.Push());
		foot.AddChild(Buttons.Primary("Close", () => _sheet().Close()));
		return foot;
	}

	// ---- The first leaf ----

	/// <summary>The live picture. It is taken along from one opening of a leaf to the next.</summary>
	private Turntable Table(Vector2 size)
	{
		var table = _at.Table;
		if (table == null)
		{
			if (_at.Leaf > 0)
				return null;
			table = _at.Table = Turntable.Of(_horse, size);
		}
		table.GetParent()?.RemoveChild(table);
		(table.Visible, table.CustomMinimumSize) = (true, size);
		return table;
	}

	private Control Portrait()
	{
		var stable = S.Stables[_horse.Stable];
		var picture = new Vector2(_wide, Mathf.Round(Math.Min(_wide * 0.628f, _high * 0.56f)));
		var page = Lay.Column(7, Mounted.Of(Table(picture), 30));

		Control owner = Mine
			? Lay.Column(-2, Lay.Row(8, Lay.Push(), Badge.Of(stable.Silks, 28), Say.Bold(stable.Name, 18)), _horse.BarnName != "" ? Say.Pencil($"we call {_horse.Him} {_horse.BarnName}", 21) : null)
			: Lay.Row(10, Lay.Column(-3, Say.Bold(stable.Trainer, 18, align: HorizontalAlignment.Right), Say.Data(stable.Name, 16, Skin.InkSoft, HorizontalAlignment.Right)).Level(), Ui.Portrait.Of(stable.Trainer, 50), Badge.Of(stable.Silks, 28));
		page.AddChild(Lay.Column(-4, Lay.Row(10, Engraved.Of(_horse.Name, Slim ? 34 : 38), owner.Level()), Say.Cell($"{Words.Kind(_horse)}, by {_horse.Sire} out of {_horse.Dam}, by {_horse.DamSire}", 60, 17, Skin.InkSoft).Wide()));
		page.AddChild(Sheet.Hair());

		var notes = Lay.Grid(2, 18, 7);
		void Note(string icon, string text) => notes.AddChild(HorsePage.Note(icon, text).Wide());
		if (!Mine && Game.Content.Trainers.Find(t => t.Id == stable.Def)?.About is { Length: > 0 } about)
			Note("cap", $"{stable.Trainer}: {about}");
		if (Game.Content.Sire(_horse.Sire) is { Text: not "" } sire)
			Note("quill", $"{_horse.Sire}: {sire.Text}");
		if (_horse.Origin != "" && Mine)
			Note("letter", _horse.Origin);
		if (Insight)
		{
			Note("heart", _horse.Known.KnowsTemper ? Effects.Speak(_horse, Advice.TemperText(_horse.Temperament)) : "Nobody can say yet what sort of character this is.");
			foreach (var quirk in _horse.Quirks.Where(_horse.Known.KnowsQuirk).Select(Game.Content.Quirk))
				Note(quirk.Good > 0 ? "star" : quirk.Good < 0 ? "eye" : "leaf", Words.Habit(_horse, quirk));
			if (Advice.RunText(_horse) is { } run)
				Note("bolt", Effects.Speak(_horse, run));
			if (_horse.Known.Growth >= 1)
				Note("easy", _horse.Growth switch { Growth.Early => "An early sort: what you see now is most of it.", Growth.Late => "A late sort: give it time, and it will repay you.", _ => "Comes on at an ordinary pace." });
			if (_horse.Known.Response >= 1)
				Note("work", _horse.Response > 1.15 ? "Learns fast: every lesson counts double with this one." : _horse.Response < 0.85 ? "Learns slowly. Be patient." : "Takes to work like most horses.");
		}
		page.AddChild(Lay.Scroll(notes).Tall());
		page.AddChild(Mine ? Business() : Ornament.Of("tail", 40, new Color(Skin.Ink, 0.55f)));
		return page;
	}

	/// <summary>What can be done about a horse of your own from here, and what binds it.</summary>
	private Control Business()
	{
		var row = Lay.Row(8);
		row.AddChild(Buttons.Make("Barn name", () => _frame.Put(HorsePage.Rename(_frame, _horse)), icon: "pen"));
		row.AddChild(Buttons.Make($"Sell for {Words.Money(Game.Engine.SalePrice(_horse))}", () => HorsePage.Sell(_frame, _horse, _sheet), icon: "coin")
			.Unless(S.Phase is not (Phase.Planning or Phase.Break) ? "Not while racing is on" : S.MyHorses.Count() <= 1 ? "A barn needs at least one horse" : null));
		var said = Lay.Column(-4, Say.Note(HorsePage.Market(_horse)));
		if (_horse.PointedAt > 0 || S.Week < _horse.JailUntil)
			said.AddChild(Lay.Row(10, _horse.PointedAt > 0 ? Say.Data($"Pointed at week {_horse.PointedAt}", 16, Skin.Plum) : null, S.Week < _horse.JailUntil ? Say.Data($"Must run for {Words.Money(_horse.JailTag)} or more until week {_horse.JailUntil}", 16, Skin.Burgundy) : null));
		row.AddChild(said.Wide().Level());
		return row;
	}

	/// <summary>What is known of it, its races in pictures, and what has been said.</summary>
	private Control Known()
	{
		var page = Lay.Column(8);
		if (Insight)
			page.AddChild(Lay.Row(24, HorsePage.Ability(_horse, Mine).Wide(1.25f), HorsePage.Suits(_horse).Wide()));
		else
			page.AddChild(Lay.Row(20, Lay.Column(2, Say.Head("From the past performances"), Say.Data($"Usually runs as: {Words.Style(_horse)}", 18), Say.Data($"Best recent figure: {(_horse.Lines.Count == 0 ? "none" : _horse.Lines.TakeLast(6).Max(l => l.Figure))}", 18), Say.Data($"Worth about {Words.Money(Figures.Value(_horse))}", 18)).Wide(), Say.Quote("Not your horse: this is what the public knows. A clocker's notebook tells you more.", 16).Wide()));
		page.AddChild(Lay.Row(8, Say.Head("Races"), Lay.Push(), Say.Data($"Career {Words.Record(_horse)}", 17, Skin.InkSoft)));
		var remarks = Insight ? _horse.Known.Remarks.AsEnumerable().Reverse().Take(16).ToList() : [];
		page.AddChild(remarks.Count > 0 ? Strip() : Strip().Tall());
		if (remarks.Count == 0)
			return page;
		var said = Lay.Column(3);
		foreach (var remark in remarks)
			said.AddChild(Lay.Row(8, Say.Data(remark.Week < 1 ? "Winter" : $"Week {remark.Week}", 15, Skin.InkSoft).Sized(54).Top(), Say.Para(remark.Text, 16), Say.Data(remark.Who, 15, Skin.InkSoft).Top()));
		page.AddChild(Say.Head("What has been said"));
		page.AddChild(Lay.Scroll(Lay.Pad(said, 0, 0, 8, 0)).Tall());
		return page;
	}

	/// <summary>A photo of every race, the newest first: in one row beside the remarks, in rows of two where there are none.</summary>
	private Control Strip()
	{
		if (_horse.Lines.Count == 0)
			return Lay.Middle(Say.Pencil(_horse.Career().Starts == 0 ? $"{_horse.He[..1].ToUpperInvariant()}{_horse.He[1..]} has never run. Room for the first one!" : "Ran far from here. Nobody has the pictures.", 24));
		var long_ = !(Insight && _horse.Known.Remarks.Count > 0);
		var wide = Mathf.Floor(long_ ? (_wide - 12 - 14) / 2 : (_wide - 36) / 2.3f);
		Container strip = long_ ? Lay.Grid(2, 14, 12) : Lay.Row(12);
		for (var i = _horse.Lines.Count - 1; i >= 0; i--)
		{
			var (line, index) = (_horse.Lines[i], i);
			var won = line.Finish == 1;
			var place = Lay.Row(6, Say.Bold($"{SeasonEngine.Ordinal(line.Finish)} of {line.Field}", 18, won ? Skin.Burgundy : null), won ? Icons.Icon("cup", 16, Skin.Brass) : Say.Data($"by {Units.ShortMargin(line.Behind)}", 16, Skin.InkSoft), Lay.Push(), Say.Bold(line.Figure.ToString(), 17).Hint("Its speed figure in this race"));
			strip.AddChild(Lay.Column(-3, RacePhoto.Of(_horse, line, wide, pressed: () => Enlarge(index)), Lay.Gap(0, 9), place, Say.Cell($"{(line.Week < 1 ? "Winter" : $"Week {line.Week}")}, {Units.ShortDistance(line.Furlongs)}, {line.Class}", wide, 16, Skin.InkSoft)).Sized(wide));
		}
		if (long_)
			return Lay.Scroll(Lay.Pad(strip, 4, 4, 8, 4));
		var scroll = new ScrollContainer { VerticalScrollMode = ScrollContainer.ScrollMode.Disabled };
		scroll.AddChild(Lay.Pad(strip, 4, 4, 4, 6));
		return scroll;
	}

	/// <summary>Shows one of its races large, by its number among all of them.</summary>
	public void Enlarge(int race) => _frame.Put(Enlarged(_horse, race, GetViewportRect().Size));

	/// <summary>One of its races, large, with what the chart says about it. One can leaf on to the others from here.</summary>
	private static Overlay Enlarged(Horse horse, int index, Vector2 canvas)
	{
		Overlay sheet = null;
		var wide = Mathf.Floor(Math.Min(1000, Math.Min(canvas.X - 150, (canvas.Y - 316) * Race.PressPhoto.Shape)));
		sheet = Overlay.Of(() =>
		{
			var line = horse.Lines[index];
			var past = S.Results.Find(r => r.Week == line.Week && r.Number == line.Race && r.Order.Contains(horse.Id));
			var (won, track) = (line.Finish == 1, Game.Content.Tracks.Find(t => t.Code == line.Track));
			void Leaf(int by)
			{
				index += by;
				sheet.Rebuild();
			}
			var title = Say.Title(past?.Title ?? (line.RaceName != "" ? line.RaceName : line.Class), 26);
			Say.Fit(title, wide - 190, 26, 18);
			var ran = $"{(line.Week < 1 ? "In the winter" : $"Week {line.Week}")} at {track.Name}: {Units.DistanceName(line.Furlongs).ToLowerInvariant()}, {Words.Surface(line.Surface)}, {line.Going.ToString().ToLowerInvariant()}. {line.Jockey} up.";
			var home = $"{Paper.Trip(horse, line, past is { Behind.Count: > 1 } ? past.Behind[1] : 1)} {(!won ? $"{line.Winner} won in" : line.Second != "" ? $"{line.Second} was second. The time was" : "The time was")} {Units.Time(line.WinningTime)}.";
			var text = Lay.Column(0, title, Say.Data(ran, 18, Skin.InkSoft), Say.Para(home, 17), Say.Pencil(line.Note, 21, align: HorizontalAlignment.Left));
			var figures = Lay.Column(-6, Skin.Text(SeasonEngine.Ordinal(line.Finish), Skin.TitleHeavy, 44, won ? Skin.Burgundy : Skin.Ink, HorizontalAlignment.Right), Say.Data($"of {line.Field}{(won ? "" : $", by {Units.ShortMargin(line.Behind)}")}", 19, null, HorizontalAlignment.Right), Say.Data($"Figure {line.Figure}{(line.Earned > 0 ? $", {Words.Money(line.Earned)}" : "")}", 17, Skin.InkSoft, HorizontalAlignment.Right));
			var foot = Lay.Row(10, Buttons.Make("Earlier", () => Leaf(-1), icon: "left", sound: "page").Unless(index == 0 ? "This was the first anybody has a chart of" : null), Buttons.Make("Later", () => Leaf(1), icon: "right", sound: "page").Unless(index == horse.Lines.Count - 1 ? "This is the last one so far" : null), Lay.Push(), Buttons.Primary("Back to the album", () => sheet.Close()));
			var page = Lay.Column(12, RacePhoto.Of(horse, line, wide, large: true), Lay.Row(20, text.Wide(), figures).Sized(wide, 118), foot);
			return Cabinet.Of(page);
		}, new Vector2(wide + 110, 860));
		return sheet;
	}

	// ---- The second leaf ----

	private Control Family() => FamilyTree.Of(_horse, Visit, Slim);

	private Control Record() => Lay.Column(6, Lay.Row(8, Say.Head("Past performances"), Lay.Push(), Say.Data($"Career {Words.Record(_horse)}", 17, Skin.InkSoft)), HorsePage.Past(_horse, Enlarge, Slim).Tall(), Ornament.Of("tail", 40, new Color(Skin.Ink, 0.55f)));

	// ---- The third leaf ----

	private Control Latest(WinPicture win)
	{
		var high = Mathf.Round(Math.Min(_wide * 0.68f, _high * 0.62f));
		return Lay.Column(12, Mounted.Of(HorsePicture.Of(_horse, _wide, high, Shot.Win, win.Week), 34), Told(win, 32, 28), Lay.Push(), Ornament.Of("tail", 48, new Color(Skin.Ink, 0.6f)));
	}

	/// <summary>The wins before the latest, two in a row, and always a place for the next. The pages of an album are made before anybody knows what will go in.</summary>
	private Control Others(List<WinPicture> wins)
	{
		var wide = Mathf.Floor((_wide - 16 - 14) / 2);
		var high = Mathf.Round(wide * 0.68f);
		var grid = Lay.Grid(2, 16, 14);
		foreach (var win in wins.Skip(1))
			grid.AddChild(Lay.Column(5, Mounted.Of(HorsePicture.Of(_horse, wide, high, Shot.Win, win.Week), 20), Told(win, 19, 20)).Sized(wide));
		for (var i = wins.Count; i < Math.Max(5, wins.Count + 1 + wins.Count % 2); i++)
			grid.AddChild(Lay.Column(5, Mounted.Of(Lay.Panel(Skin.Box(new Color(Skin.PaperShade, 0.40f), 1, new Color(Skin.PaperEdge, 0.6f)), i == wins.Count ? Lay.Middle(Say.Pencil("for the next one", 26, new Color(Skin.Navy, 0.75f))) : new Control()).Sized(wide, high), 20), Lay.Gap(0, 48)));
		var count = wins.Count == 1 ? "A win this season, in your silks" : $"{wins.Count} wins this season, in your silks";
		return Lay.Column(8, Lay.Row(8, Say.Head(count), Lay.Push(), Say.Data($"Career {Words.Record(_horse)}", 17, Skin.InkSoft)), Lay.Scroll(Lay.Pad(grid, 4, 5, 10, 5)).Tall());
	}

	private static Control Told(WinPicture win, int title, int text)
	{
		var name = Say.Title(win.Race, title, win.Big ? Skin.Burgundy : null);
		name.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		name.CustomMinimumSize = new Vector2(60, 0);
		name.AddThemeConstantOverride("line_spacing", -4);
		return Lay.Column(-1, name, Say.Para($"Week {win.Week}, by {Units.Margin(win.Margin)}. {win.Jockey} up, {Words.Money(win.Earned)}.", text, Skin.Navy, Skin.Hand));
	}
}

/// <summary>The card a large photo is mounted on, with the printer's scrolls in its corners.</summary>
internal sealed partial class Cabinet : PanelContainer
{
	public static Cabinet Of(Control child)
	{
		var card = new Cabinet { TextureFilter = TextureFilterEnum.LinearWithMipmaps };
		var box = Skin.Box(new Color("efe3c8"), 5, new Color("b39a68"), 1, 0, 18);
		(box.ContentMarginLeft, box.ContentMarginRight, box.ContentMarginTop, box.ContentMarginBottom) = (50, 50, 46, 44);
		card.AddThemeStyleboxOverride("panel", box);
		card.AddChild(Lay.Middle(child));
		return card;
	}

	public override void _Draw()
	{
		var (ink, all) = (new Color(Skin.Green, 0.75f), new Rect2(Vector2.Zero, Size).Grow(-9));
		const float long_ = 70;
		foreach (var (at, x, y) in new[] { (all.Position, 1, 1), (new Vector2(all.End.X, all.Position.Y), -1, 1), (new Vector2(all.Position.X, all.End.Y), 1, -1), (all.End, -1, -1) })
		{
			DrawSetTransform(at, 0, new Vector2(x, y));
			DrawTextureRect(Ornament.Get("corner"), new Rect2(0, 0, long_, long_), false, ink);
		}
		DrawSetTransform(Vector2.Zero);
		// The lines of the corners go on along the sides.
		var k = long_ / 200;
		foreach (var (off, thick) in new[] { (8 * k, 5 * k), (19 * k, 1.8f * k) })
		{
			var line = all.Grow(-off);
			DrawLine(new Vector2(all.Position.X + long_ - 2, line.Position.Y), new Vector2(all.End.X - long_ + 2, line.Position.Y), ink, thick, true);
			DrawLine(new Vector2(all.Position.X + long_ - 2, line.End.Y), new Vector2(all.End.X - long_ + 2, line.End.Y), ink, thick, true);
			DrawLine(new Vector2(line.Position.X, all.Position.Y + long_ - 2), new Vector2(line.Position.X, all.End.Y - long_ + 2), ink, thick, true);
			DrawLine(new Vector2(line.End.X, all.Position.Y + long_ - 2), new Vector2(line.End.X, all.End.Y - long_ + 2), ink, thick, true);
		}
	}
}
