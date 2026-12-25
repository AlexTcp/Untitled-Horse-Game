using System;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>Saturday night: how the runners did, the week's money, the news, and one new card for the deck.</summary>
public partial class EveningPage : Page
{
	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	public override void Refresh()
	{
		this.Clear();
		AddChild(Sheet.Of(Day(), 22).Place(0, 0, 0.46f, 1, 14, 14, -7, -14));
		AddChild(Sheet.Of(Desk(), 22).Place(0.46f, 0, 1, 1, 7, 14, -14, -14));
	}

	private Control Day()
	{
		var column = Lay.Column(10);
		foreach (var picture in S.Pictures.Where(p => p.Week == S.Week).OrderByDescending(p => p.Cup).ThenByDescending(p => p.Big).ThenByDescending(p => p.Earned))
			column.AddChild(Win(picture));
		foreach (var horse in S.Horses.Where(h => h.LastRace is { } l && l.Week == S.Week && l.StableWas == SeasonState.Mine && l.Finish > 1))
		{
			var line = horse.LastRace;
			var row = Lay.Row(12, HorsePicture.Of(horse, 84, 62), Lay.Column(-2, Say.Bold($"{horse.Name}, {SeasonEngine.Ordinal(line.Finish)} of {line.Field}", 19), Say.Data($"{line.Class}, {Units.ShortDistance(line.Furlongs)}, beaten {Units.Margin(line.Behind)}. Figure {line.Figure}{(line.Earned > 0 ? $", {Words.Money(line.Earned)}" : "")}", 16, Skin.InkSoft), Say.Quote(Sentence(line.Note), 16)).Wide());
			column.AddChild(row);
		}
		if (S.Results.All(r => r.Week != S.Week || !r.Mine))
			column.AddChild(Say.Quote("No runners today. The barn is quiet, and the horses are asleep by nine.", 18));
		var news = S.News.Where(n => n.Week == S.Week && n.Kind is not "win").Reverse().ToList();
		if (news.Count > 0)
		{
			column.AddChild(Sheet.Hair());
			column.AddChild(Say.Head("Around the backstretch"));
			foreach (var item in news)
				column.AddChild(BarnPage.NewsLine(item));
		}
		return Lay.Column(8, Lay.Row(8, Say.Title("Saturday Night", 28), Lay.Push(), Say.Data($"Week {S.Week}", 17, Skin.InkSoft)), Sheet.Rule(), Lay.Scroll(Lay.Pad(column, 0, 0, 8, 0)).Tall());
	}

	/// <summary>A chart caller's note as a sentence.</summary>
	private static string Sentence(string note) => note.Length == 0 ? "" : char.ToUpperInvariant(note[0]) + note[1..] + ".";

	private static Control Win(WinPicture picture)
	{
		var horse = S.Horse(picture.Horse);
		string[] lines = [$"{picture.Race} at {picture.Track}, by {Units.Margin(picture.Margin)}", $"{picture.Jockey} up. {Words.Money(picture.Earned)} to the barn."];
		if (picture.Cup)
		{
			// What the whole season was for.
			var cup = Lay.Column(4, Lay.Row(10, Lay.Push(), Icons.Icon("cup", 30, Skin.Brass), Say.Title($"{picture.Name} wins the Cup!", 30, Skin.Burgundy), Lay.Push()), HorsePicture.Of(horse, 560, 300, Barn.Shot.Win),
				Say.Data(lines[0], 18, Skin.Ink, HorizontalAlignment.Center), Say.Data(lines[1], 17, Skin.InkSoft, HorizontalAlignment.Center));
			return Lay.Panel(Skin.Box(Skin.BrassLight.Lerp(Skin.Paper, 0.5f), 4, Skin.Brass, 3, 14), cup);
		}
		var text = Lay.Column(0, Say.Title($"{picture.Name} wins!", 24, Skin.Burgundy), Say.Data(lines[0], 17), Say.Data(lines[1], 17, Skin.InkSoft)).Wide();
		text.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		return Lay.Panel(Skin.Box(Skin.BrassLight.Lerp(Skin.Paper, 0.65f), 4, Skin.Brass, 2, 10), Lay.Row(14, HorsePicture.Of(horse, 170, 120, Barn.Shot.Win), text));
	}

	private Control Desk()
	{
		var column = Lay.Column(10);
		if (S.Offer.Count > 0)
		{
			column.AddChild(Lay.Row(8, Say.Title("Something to take home", 26), Lay.Push(), Buttons.Quiet("None of these", () =>
			{
				E.SkipCard();
				Frame.Do(null, "page");
			}, "cross", "A smaller deck comes round faster.")));
			column.AddChild(Say.Para("One of these can join your training deck.", 16, Skin.InkSoft));
			column.AddChild(Offer.Row(Frame, null));
			column.AddChild(Sheet.Hair());
		}
		var books = S.Books.Find(b => b.Week == S.Week);
		column.AddChild(Lay.Row(8, Say.Head("The week's books"), Lay.Push(), Say.Data($"In the account: {Words.Money(S.Money)}", 17)));
		var table = Lay.Column(1);
		foreach (var item in books?.Items.OrderByDescending(i => i.Amount).ToList() ?? [])
			table.AddChild(Lay.Row(8, Say.Data(item.What, 17).Wide(), Say.Bold(Words.Money(item.Amount), 17, item.Amount < 0 ? Skin.Burgundy : Skin.Green, HorizontalAlignment.Right)));
		var sum = books?.Items.Sum(i => i.Amount) ?? 0;
		table.AddChild(Sheet.Hair(Skin.InkSoft));
		table.AddChild(Lay.Row(8, Say.Bold("The week", 18).Wide(), Say.Bold(Words.Money(sum), 19, sum < 0 ? Skin.Burgundy : Skin.Green, HorizontalAlignment.Right)));
		column.AddChild(table);
		if (S.Week < SeasonState.LastWeek)
			column.AddChild(Say.Data($"Monday brings feed bills of {Words.Money(SeasonEngine.Upkeep * S.MyHorses.Count())}{(S.Staff.Count > 0 ? $" and wages of {Words.Money(S.Staff.Sum(m => Game.Content.StaffMember(m.Def).Wage))}" : "")}.", 16, Skin.InkSoft));

		var last = S.Week >= SeasonState.LastWeek;
		if (last)
			column.AddChild(Say.Quote("That was the last race of the season. The vans come on Monday, and tonight nobody has anywhere to be.", 18));
		var away = SeasonEngine.Breaks.Contains(S.Week);
		var next = Buttons.Primary(last ? "The end of the season" : away ? "Pack up the barn" : $"On to week {S.Week + 1}", Next, away ? "van" : "right");
		next.AddThemeFontSizeOverride("font_size", 24);
		return Lay.Column(8, Lay.Scroll(Lay.Pad(column, 0, 0, 8, 0)).Tall(), Lay.Row(8, Say.Data($"Leading trainer: {S.Standings()[0].Trainer}, {Words.Count(S.Standings()[0].MeetWins, "win")}. You: {S.Me.MeetWins}.", 17, Skin.InkSoft).Wide(), next));
	}

	private void Next()
	{
		if (S.Offer.Count > 0)
			Frame.Put(Ask.Open("Leave the cards?", "None of the three will be there next week.", "Leave them", () => Frame.Do(E.NextWeek(), "page"), "Let me choose"));
		else
			Frame.Do(E.NextWeek(), "page");
	}
}
