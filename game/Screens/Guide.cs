using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// Dot, the foreman, who shows a new trainer round during the first weeks: one note at a time, each on the page it is
/// about. A note goes away when it is read, or by itself once the thing it asks for has been done.
/// </summary>
public static class Guide
{
	/// <param name="Id">Remembered in the season once it has been read.</param>
	/// <param name="Page">Page the note belongs to.</param>
	/// <param name="At">Where its corner lies: shares of the page, then pixels.</param>
	/// <param name="When">Only if this holds.</param>
	/// <param name="Done">No longer needed once this holds.</param>
	private sealed record Note(string Id, string Page, Rect2 At, string Text, Func<bool> When = null, Func<bool> Done = null);

	private static SeasonState S => Game.S;

	private static bool Entered => S.MyHorses.Any(h => S.EnteredIn(h.Id) != null);

	// Places on the barn page: on the lawn beside the paper of the horse, in front of the doors, over the hand and what is said about the card in it, under the tabs.
	private static readonly Rect2 ByStall = new(1, 0, -846, 400), OverRow = new(0, 0, 560, 400), OverHand = new(0, 1, 420, -464), TopRight = new(0.5f, 0, -300, 20);

	private static readonly Note[] Notes =
	[
		new("hello", "Barn", OverRow, "Morning. I am Dot, I run your shedrow. It is Monday, there is racing on Saturday, and these horses are as good as we make them. Let me show you round once. After that I will keep to the horses."),
		new("row", "Barn", OverRow, "These are ours. Click one, and it is led out for you. The three bars are fitness, freshness and edge, and the little mark on each is where a horse wants to be on race day."),
		new("stall", "Barn", ByStall, "Everything we know about the horse you are standing with. The pale end of a bar is what this week's routine will do to it: gallops keep it fit, easy days and rest freshen it up. That costs nothing and never depends on the cards."),
		new("cards", "Barn", OverHand, "And this is what you had in mind for the week. Click a card, then a horse, and watch the bars before you let go. The horseshoes are sets: we have the hands for four a week.", Done: () => S.Log.Count > 0),
		new("known", "Barn", ByStall, "There. What the clocker and the rider say is kept in your notebook, at the top. Every work tells us a little more, and nobody ever knows a horse completely. Open its page if you want to see how sure we are.", When: () => S.Log.Count > 0),
		new("book", "Barn", TopRight, "Now for a race. The stall card names the ones that suit a horse, and the Condition Book has them all.", When: () => S.Log.Count > 0, Done: () => Entered),
		new("fits", "Condition Book", new Rect2(0, 1, 36, -226), "Pick a race on the left, and see on the right what our horses would make of it. A horse that has never won goes in a maiden race. If it says claiming, anyone may buy ours for the tag. Look for a race that fits well. Too hard a race teaches nobody anything.", Done: () => Entered),
		new("rider", "Condition Book", new Rect2(0, 1, 36, -200), "Good. The best rider who would have us is on. You can ask for another, and tell them how to ride it. If you have no opinion, let the rider have one.", When: () => Entered),
		new("go", "Barn", new Rect2(1, 1, -846, -360), "When you have done what you can, go racing. Cards you did not play go back in the pile, and you draw five new ones on Monday.", When: () => Entered && S.Week == 1),
		new("program", "Race Day", new Rect2(0, 0, 640, 24), "The program. Have a look at who else wants the lead: if there are three of them, we would rather be behind. You can still change what you tell the rider. Then it is up to the horse.", When: () => Entered, Done: () => Game.Engine.Outcomes.Count > 0),
		new("chart", "Race Day", new Rect2(0, 1, 30, -300), "The chart. Green is what the race gave our horse, red is what it took. When a horse is beaten there is mostly a reason, and mostly it can be mended.", When: () => Game.Engine.Outcomes.Values.Any(o => o.Reviews.Count > 0)),
		new("take", "Evening", new Rect2(0, 1, 40, -210), "You may take one new idea home each week we have had a runner. Take what suits the barn. A small deck comes round quicker, so nothing is also an answer.", When: () => S.Offer.Count > 0),
		new("tired", "Barn", ByStall, "Racing takes it out of a horse. Give the runners an easy week or a Care card before you ask again. When you see freshness under the mark, that is when things go wrong.", When: () => S.Week >= 2 && S.MyHorses.Any(h => h.Freshness < 62)),
		new("goal", "Barn", TopRight, "One more thing. The Standings page tells you what we are playing for. After week eight we move to the next track, and they give out stalls by standing. Below {least} points there are none for us, and that would be the end of it. One win is enough. So let us win something.", When: () => S.Week >= 2),
		new("away", "Between Meets", new Rect2(0, 1, 52, -270), "No racing for a few days. Sort out the deck, see who is looking for work, and mind the number of stalls over there.", When: () => S.Phase == Phase.Break),
	];

	/// <summary>The note this page should show now, laid over it, or nothing.</summary>
	public static void Show(Control layer, string page)
	{
		layer.Clear();
		if (!Settings.Guide || S.Week > 9 && page != "Between Meets")
			return;
		foreach (var done in Notes.Where(n => n.Done?.Invoke() == true && !S.Shown.Contains(n.Id)))
			S.Shown.Add(done.Id);
		// In order: a later note waits for the earlier ones of its page.
		var note = Array.Find(Notes, n => n.Page == page && !S.Shown.Contains(n.Id));
		if (note == null || note.When?.Invoke() == false)
			return;
		var read = Buttons.Primary("All right", () =>
		{
			S.Shown.Add(note.Id);
			Game.Save();
			Show(layer, page);
		});
		var enough = Buttons.Quiet("I know my way round", () =>
		{
			Settings.Guide = false;
			Settings.Save();
			Show(layer, page);
		}, hint: "No more advice. It can be turned on again under Options.");
		var said = Say.Para(note.Text.Replace("{least}", Game.Engine.StallSteps(SeasonEngine.Breaks[0])[0].Points.ToString()), 17);
		var text = Lay.Column(8, Lay.Row(12, Portrait.Of("Dot", 92).Top(), Lay.Column(4, Say.Head("Dot, your foreman"), said).Wide()), Lay.Row(8, enough, Lay.Push(), read));
		var sheet = Lay.Panel(Skin.Box(Skin.Paper.Lightened(0.35f), 6, Skin.Brass, 2, 14, 20), text);
		var (x, y) = (note.At.Position.X, note.At.Position.Y);
		var width = page == "Race Day" ? 460 : 500;
		var (right, down) = (note.At.Size.X, note.At.Size.Y);
		if (note.At == OverRow)
		{
			// Beside the paper and with its foot above the cards, also where everything is shown larger.
			var free = BarnPage.Free(layer.GetViewportRect().Size).Size;
			(right, down) = (Math.Min(right, free.X - 14 - width), free.Y - 14);
			sheet.GrowVertical = Control.GrowDirection.Begin;
		}
		layer.AddChild(sheet.Place(x, y, x, y, right, down, right + width, down));
		if (Settings.CalmMotion)
			return;
		sheet.Modulate = new Color(1, 1, 1, 0);
		var tween = sheet.CreateTween();
		tween.TweenInterval(0.25);
		tween.TweenProperty(sheet, "modulate:a", 1.0f, 0.25f);
	}
}
