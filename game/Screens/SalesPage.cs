using System;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Core.Training;
using HorseGame.Ui;

namespace HorseGame.Screens;

using Figures = HorseGame.Core.Season.Figures;

/// <summary>Horses for sale this week, as the pages of a catalogue, and what your own would bring.</summary>
public partial class SalesPage : Page
{
	private static SeasonEngine E => Game.Engine;
	private static SeasonState S => Game.S;

	public override void Refresh()
	{
		this.Clear();
		var lots = new HFlowContainer();
		lots.AddThemeConstantOverride("h_separation", 14);
		lots.AddThemeConstantOverride("v_separation", 14);
		var number = 1;
		foreach (var sale in S.Market)
			lots.AddChild(Lot(sale, number++));
		if (S.Market.Count == 0)
			lots.AddChild(Say.Quote("Nobody is selling this week.", 20));
		var first = S.Phase == Phase.Planning && S.Week == Game.Content.Meet(S.Week).FirstWeek;
		var catalogue = Lay.Column(10,
			Lay.Row(10, Say.Title(first ? "The Horsemen's Sale" : "Horses for Sale", 28), Lay.Push(), Say.Data(first ? "Opening week of the meet: more horses than usual" : "New ones come up every week", 17, Skin.InkSoft)),
			Sheet.Rule(), Lay.Scroll(Lay.Pad(lots, 0, 0, 8, 0)).Tall());
		AddChild(Sheet.Of(catalogue, 22).Place(0, 0, 1, 1, 14, 14, -404, -14));

		var own = Lay.Column(6);
		foreach (var horse in S.MyHorses.OrderByDescending(Figures.Value))
			own.AddChild(Own(horse));
		var side = Lay.Column(8, Say.Title("Your own", 24), Sheet.Rule(),
			Say.Para($"{Words.Count(S.Stalls - S.MyHorses.Count(), "stall")} empty. {Words.Money(S.Money)} in the account. A private sale brings a little less than a horse is worth, but it is quick.", 16, Skin.InkSoft),
			Sheet.Hair(), Lay.Scroll(Lay.Pad(own, 0, 0, 8, 0)).Tall(),
			Say.Quote("Claiming is the other way to buy: every runner in a claiming race is for sale. Look under The field in the condition book.", 15));
		AddChild(Sheet.Of(side, 20).Place(1, 0, 1, 1, -390, 14, -14, -14));
	}

	private Control Lot(ForSale sale, int number)
	{
		var horse = S.Horse(sale.Horse);
		var known = horse.Known;
		var text = Lay.Column(1,
			Lay.Row(8, Say.Bold($"Lot {number}", 16, Skin.Burgundy), Lay.Push(), Say.Bold(Words.Money(sale.Price), 22, Skin.Green)),
			Say.Title(horse.Name, 21), Say.Data($"{Words.Kind(horse)}  ·  by {horse.Sire}", 16, Skin.InkSoft),
			Say.Data(horse.Career().Starts == 0 ? "Unraced" : $"{Words.Record(horse)}  ·  figures {Words.LastFigures(horse)}", 16),
			Say.Quote(sale.Story, 15));
		var (now, top) = (Figures.Trips.Max(f => Figures.Rating(Advice.Now(horse), f)), Figures.Trips.Max(f => Figures.Rating(Advice.Ceiling(horse), f)));
		var (low, high) = Advice.Trips(horse);
		var trips = low == high ? Core.Racing.Units.ShortDistance(low) : $"{Core.Racing.Units.ShortDistance(low)} to {Core.Racing.Units.ShortDistance(high)}";
		var notes = Lay.Column(0);
		var sure = Advice.Sureness(horse);
		notes.AddChild(Say.Para(sure < 0.25 ? $"By the look of it a {now:0} horse, perhaps {top:0} one day. Not much to go on." : $"Should run about {now:0} at {trips}, and could reach {top:0}. {(sure < 0.6 ? "A fair idea." : "A good look at it.")}", 16));
		if (sale.Checked)
			foreach (var remark in known.Remarks.Where(r => r.Who == "Agent").TakeLast(3))
				notes.AddChild(Say.Quote(remark.Text, 15));
		var buttons = Lay.Row(6,
			Buttons.Make("Page", () => Frame.OpenHorse(horse.Id), icon: "ledger", hint: "Past performances and all that is known"),
			Buttons.Make(sale.Checked ? "Checked" : $"Vet check {Words.Money(SeasonEngine.VetCheck)}", () => Frame.Do(E.Inspect(horse.Id), "coins"), icon: "vet", hint: "Jogged up and gone over from nose to tail: a much better idea of what it is.").Unless(sale.Checked ? "Your vet has been over it" : S.Money < SeasonEngine.VetCheck ? "Not enough money" : null),
			Say.Data(E.WhyNotBuy(sale) ?? "", 15, Skin.Burgundy, HorizontalAlignment.Right).Wide(),
			Buttons.Primary("Buy", () => Buy(sale, horse)).Unless(E.WhyNotBuy(sale)));
		var panel = Lay.Panel(Skin.Box(new Color(Skin.PaperShade, 0.40f), 5, Skin.PaperEdge, 1, 12), Lay.Column(8, Lay.Row(12, HorsePicture.Of(horse, 130, 104).Top(), text.Wide()), notes.Tall(), buttons));
		return panel.Sized(540, 262);
	}

	private void Buy(ForSale sale, Horse horse) =>
		Frame.Put(Ask.Open($"Buy {horse.Name}?", $"{Words.Money(sale.Price)}, and the horse is in your barn this afternoon. That leaves {Words.Money(S.Money - sale.Price)}.", "Sign the slip", () => Frame.Do(E.Buy(horse.Id), "coins")));

	private Control Own(Horse horse)
	{
		var text = Lay.Column(-2, Say.Bold(horse.Name, 17), Say.Data($"Would bring {Words.Money(E.SalePrice(horse))}", 16, Skin.InkSoft)).Wide();
		return Lay.Row(8, HorsePicture.Of(horse, 64, 48), text, Buttons.Quiet("Page", () => Frame.OpenHorse(horse.Id), "ledger"));
	}
}
