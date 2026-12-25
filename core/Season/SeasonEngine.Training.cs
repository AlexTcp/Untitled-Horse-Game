using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Training;

namespace HorseGame.Core.Season;

/// <summary>What a horse's week will do to it, shown before anything is decided.</summary>
public readonly record struct Outlook(double Fitness, double Freshness, double Edge, double Risk);

public sealed partial class SeasonEngine
{
	/// <summary>Cards a horse can take in a week, and how many of them may be works.</summary>
	public const int CardsAHorse = 2;

	public CardDef Def(Card card) => Effects.Resolve(Content.Card(card.Def), card.Refined);

	private void DrawCards(int count)
	{
		for (var i = 0; i < count; i++)
		{
			if (S.Draw.Count == 0)
			{
				if (S.Discard.Count == 0)
					return;
				S.Draw.AddRange(S.Discard);
				S.Discard.Clear();
				Stream($"shuffle:{S.Week}:{S.Hand.Count}:{S.Log.Count}").Shuffle(S.Draw);
			}
			S.Hand.Add(S.Draw[^1]);
			S.Draw.RemoveAt(S.Draw.Count - 1);
		}
	}

	/// <summary>Every card you own, in no particular order.</summary>
	public IEnumerable<Card> Deck => S.Draw.Concat(S.Hand).Concat(S.Spent).Concat(S.Discard);

	public string SetRoutine(int horseId, Routine routine)
	{
		if (S.Phase != Phase.Planning)
			return "The week is already under way";
		var horse = Mine(horseId);
		if (horse == null)
			return "Not your horse";
		horse.Routine = routine;
		return null;
	}

	/// <summary>Cards this horse has had this week.</summary>
	public IEnumerable<Played> CardsOn(int horseId) => S.Log.Where(p => p.Horses.Contains(horseId) && Content.Card(p.Card).Target != CardTarget.All);

	/// <summary>Why a card cannot go to this horse now, or null when it can.</summary>
	public string WhyNot(Card card, Horse horse)
	{
		var def = Def(card);
		if (horse.Off && def.Needs != "off")
			return $"Off with {horse.Setback.Name}";
		if (horse.Watch && def.Needs != "off" && def.Family is CardFamily.Work or CardFamily.Gallop)
			return "On the vet's list: easy days only";
		if (def.Needs == "young" && horse.Age > 3)
			return "For horses up to three years old";
		if (def.Target != CardTarget.All)
		{
			var had = CardsOn(horse.Id).ToList();
			if (had.Count >= CardsAHorse)
				return "Has had its two cards this week";
			if (def.Family == CardFamily.Work && had.Any(p => Content.Card(p.Card).Family == CardFamily.Work))
				return "One work a week is enough";
		}
		if (def.Effects.Any(e => e.Kind == "blinkers") && horse.Blinkers)
			return "Already wears blinkers";
		if (def.Effects.Any(e => e.Kind == "point") && horse.PointedAt >= S.Week)
			return "Already pointed at a race";
		if (def.Effects.Any(e => e.Kind == "secretary") && S.Week >= SeasonState.LastWeek)
			return "There is no next week";
		if (def.Effects.Any(e => e.Kind == "stayHome") && S.EnteredIn(horse.Id) != null)
			return "Entered this week: scratch it first";
		if (def.Effects.Any(e => e.Kind == "repeat") && LastRepeatable() is null)
			return "Play a card on one horse first";
		if (def.Effects.Any(e => e.Kind == "repeat") && LastRepeatable() is { } last)
			return WhyNot(new Card { Id = card.Id, Def = last.Card, Refined = last.Refined }, horse);
		return null;
	}

	/// <summary>Why a card cannot be played at all now, or null.</summary>
	public string WhyNot(Card card)
	{
		if (S.Phase != Phase.Planning)
			return "The week is already under way";
		if (S.Event is { Choice: < 0 })
			return "Something needs your attention first";
		var def = Def(card);
		if (def.Sets > S.Sets)
			return def.Sets == 1 ? "Needs a set, and the crew has none left" : $"Needs {def.Sets} sets";
		if (def.Target is CardTarget.Horse or CardTarget.Several && !S.MyHorses.Any(h => WhyNot(card, h) == null))
			return "No horse can take it this week";
		return null;
	}

	/// <summary>What a freelance rider asks for one more set this week. The second and third are dearer.</summary>
	public int SetCost => 1000 * (S.Freelance + 1) * (S.Freelance + 1);

	public string HireRider()
	{
		if (S.Phase != Phase.Planning)
			return "The week is already under way";
		if (S.Freelance >= 3)
			return "Nobody else is free this week";
		if (SetCost > S.Money)
			return "Not enough money";
		Pay("Training", -SetCost);
		S.Freelance++;
		S.Sets++;
		return null;
	}

	private Played LastRepeatable() => S.Log.LastOrDefault(p => p.Horses.Count == 1 && Content.Card(p.Card) is { Target: CardTarget.Horse, Family: not CardFamily.Office });

	/// <summary>
	/// Plays a card from the hand. Works and lessons happen at once, so what they show can be used in this week's plans.
	/// Returns why not, or null when it was played.
	/// </summary>
	public string Play(int cardId, params int[] horseIds)
	{
		var card = S.Hand.Find(c => c.Id == cardId);
		if (card == null)
			return "That card is not in your hand";
		if (WhyNot(card) is { } no)
			return no;
		var def = Def(card);
		var horses = def.Target switch
		{
			CardTarget.All => S.MyHorses.Where(h => WhyNot(card, h) == null).ToList(),
			CardTarget.Barn => [],
			_ => horseIds.Distinct().Select(Mine).ToList(),
		};
		if (horses.Contains(null))
			return "Not your horse";
		if (def.Target == CardTarget.Horse && horses.Count != 1)
			return "Choose one horse";
		if (def.Target == CardTarget.Several && (horses.Count == 0 || horses.Count > def.Count))
			return $"Choose up to {def.Count} horses";
		foreach (var horse in horses)
			if (WhyNot(card, horse) is { } reason)
				return $"{horse.Name}: {reason}";

		S.Sets -= def.Sets;
		S.Hand.Remove(card);
		if (!def.Once)
			S.Spent.Add(card);
		if (def.Effects.Any(e => e.Kind == "repeat"))
		{
			// The same thing again for another horse.
			var last = LastRepeatable();
			DrawCards((int)def.Effects.Where(e => e.Kind == "draw").Sum(e => e.Amount));
			def = Effects.Resolve(Content.Card(last.Card), last.Refined);
			card = new Card { Id = card.Id, Def = last.Card, Refined = last.Refined };
		}
		var played = new Played { Card = card.Def, Refined = card.Refined, Horses = [.. horses.Select(h => h.Id)] };
		S.Log.Add(played);
		var rng = Stream($"card:{S.Week}:{S.Log.Count}:{card.Def}");
		foreach (var horse in horses)
			Give(def, horse, rng, played);
		foreach (var effect in def.Effects)
			DoForBarn(effect, horses, rng, played);
		return null;
	}

	/// <summary>One horse takes a card: condition first, then learning, then the chance of a problem.</summary>
	private void Give(CardDef def, Horse horse, Rng rng, Played played)
	{
		var racing = S.EnteredIn(horse.Id) != null;
		// Learning comes from how the horse went out, not from how it came back.
		var notes = Effects.Apply(def, horse, rng, S.Week, Help, Content);
		Condition.Apply(horse, Effects.ConditionOf(def, horse, racing, Help, Content));
		if (!racing)
			// "If it runs this week": kept until race day, in case it is entered later.
			horse.NextRace["late"] = horse.NextRace.GetValueOrDefault("late") + def.Effects.Where(e => e.When == "raceWeek" && e.Kind == "edge").Sum(e => e.Amount);
		if (def.Family == CardFamily.Work)
			notes.Insert(0, WorkLine(def, horse, rng));
		if (def.Family is CardFamily.Work or CardFamily.Gallop)
			notes.AddRange(Effects.Study(horse, 0.15, "work", Content));
		foreach (var note in notes)
		{
			played.Notes.Add(horse.Name + ": " + note);
			Remark(horse, def.Family == CardFamily.Work ? "Clocker" : "Crew", note);
		}
		var hardness = Effects.Hardness(def);
		if (hardness > 0 && rng.Chance(RiskNow(horse, hardness)))
			GetHurt(horse, rng, played);
	}

	private double RiskNow(Horse horse, double hardness) => Condition.Risk(horse, hardness, Content) * Math.Max(0.1, 1 + Perk("risk"));

	private void GetHurt(Horse horse, Rng rng, Played played)
	{
		horse.Setback = Condition.Problem(rng);
		horse.Setback.Weeks = Math.Max(1, horse.Setback.Weeks - (int)Perk("heal"));
		var text = $"{horse.Name} has {horse.Setback.Name}. {(horse.Setback.Weeks == 1 ? "A week" : $"{horse.Setback.Weeks} weeks")} off, says the vet, and no harm done.";
		played?.Notes.Add(text);
		Say("vet", text, horse.Id);
		if (S.EnteredIn(horse.Id) is { } race && S.Phase == Phase.Planning)
			race.Entries.RemoveAll(e => e.Horse == horse.Id);
	}

	/// <summary>A clocker's line for a work: a time that tells the truth about the horse, more or less.</summary>
	private string WorkLine(CardDef def, Horse horse, Rng rng)
	{
		var furlongs = def.Id switch { "breeze_five" or "gallop_out" or "company_work" => 5, "blowout" => 3, "quick_quarter" => 2, _ => 4 };
		var shown = horse[Attr.Speed] * 0.7 + horse[Attr.Foot] * 0.3 + Content.QuirkSum(horse, "morning");
		var even = furlongs switch { 2 => 24.0, 3 => 36.4, 4 => 48.9, _ => 61.4 };
		var time = even * (1 - (shown - 60) * 0.0013) + rng.Normal(0, 0.35) + (def.Id is "easy_half" ? 1.4 : def.Id is "bullet_work" ? -0.7 : 0);
		var works = rng.Int(18, 70);
		var place = Math.Clamp((int)Math.Round(works * Num.Share(time, even * 0.955, even * 1.05)) + 1, 1, works);
		var how = place == 1 ? "a bullet, " : "";
		var fifths = Math.Round(time * 5) / 5;
		var clock = fifths >= 60 ? $"1:{fifths - 60:00.0}" : $":{fifths:0.0}";
		return $"{Racing.Units.DistanceName(furlongs)} in {clock}, {how}{Ordinal(place)} of {works} at the distance.";
	}

	public static string Ordinal(int n) => n + (n % 100 is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

	/// <summary>Effects that are about the barn, the office or the rivals rather than one horse.</summary>
	private void DoForBarn(EffectDef effect, List<Horse> horses, Rng rng, Played played)
	{
		switch (effect.Kind)
		{
			case "sets":
				S.Sets = Math.Max(0, S.Sets + (int)effect.Amount);
				break;
			case "draw":
				DrawCards((int)effect.Amount);
				break;
			case "cash":
				Pay(effect.Amount < 0 ? "Extra help" : "Other income", (int)effect.Amount);
				break;
			case "cashPerHorse":
				Pay("Owners", (int)effect.Amount * S.MyHorses.Count());
				break;
			case "scout":
				foreach (var race in S.ThisWeek)
					if (race.Entries.Any(e => S.Horse(e.Horse).Stable == SeasonState.Mine) || S.MyHorses.Any(h => Conditions.Bar(h, race) == null))
						foreach (var entry in race.Entries.Where(e => S.Horse(e.Horse).Stable != SeasonState.Mine))
							Scout(entry.Horse, effect.Noise, rng);
				played?.Notes.Add("The rivals in your races are marked up in the program.");
				break;
			case "scoutClaims":
				foreach (var race in S.ThisWeek.Where(r => r.ForSale || r.Type == RaceType.OptionalClaiming))
					foreach (var entry in race.Entries.Where(e => S.Horse(e.Horse).Stable != SeasonState.Mine && (race.ForSale || e.ForTag)))
						Scout(entry.Horse, effect.Noise, rng);
				played?.Notes.Add("Every horse running for a tag has been looked over.");
				break;
			case "claimDiscount":
				S.ClaimDiscount = Math.Max(S.ClaimDiscount, effect.Amount);
				break;
			case "secretary":
				foreach (var horse in horses)
				{
					var race = BookWriter.ForHorse(S, Content, horse, S.Week + 1);
					if (race == null)
					{
						played?.Notes.Add("The secretary shrugs. Nothing next week would fill.");
						continue;
					}
					S.Book.Add(race);
					played?.Notes.Add($"In next week's book for {horse.Name}: {Conditions.Title(race)}, {Racing.Units.DistanceName(race.Furlongs).ToLowerInvariant()}.");
				}
				break;
			case "market":
				for (var i = 0; i < (int)effect.Amount; i++)
					AddToMarket(rng, looked: effect.Noise);
				played?.Notes.Add("New horses are listed under Buy and Sell.");
				break;
			case "marketDiscount":
				foreach (var sale in S.Market)
					sale.Price = Figures.RoundPrice(sale.Price * (1 - effect.Amount));
				break;
		}
	}

	/// <summary>A good look at a rival's horse: its condition this week, and a private reading of what it can do.</summary>
	private void Scout(int horseId, double noise, Rng rng)
	{
		var horse = S.Horse(horseId);
		S.Scouted[horseId] = noise;
		for (var i = 0; i < 5; i++)
			horse.Known.Now[i].Read(rng.Normal(horse.Now[i], noise), noise);
	}

	/// <summary>
	/// What the week will do, as far as the barn knows the horse: today's condition, with the routine and a card that might
	/// be played. The same steps, in the same order, as playing it and going racing. <paramref name="racing"/> is for asking
	/// how it would be if the horse were entered.
	/// </summary>
	public Outlook Look(Horse horse, Routine? routine = null, Card card = null, bool racing = false)
	{
		var entered = racing || S.EnteredIn(horse.Id) != null;
		var after = AsKnown(horse);
		double risk = 0;
		if (card != null)
		{
			var def = Def(card);
			Condition.Apply(after, Effects.ConditionOf(def, after, entered, Help, Content));
			risk = RiskNow(after, Effects.Hardness(def));
		}
		Condition.Apply(after, RoutineChange(after, routine ?? horse.Routine));
		if (entered)
			RaceMorning(horse, after);
		return new Outlook(after.Fitness, after.Freshness, after.Edge, risk);
	}

	/// <summary>
	/// The horse as the barn knows it. An unknown nature counts as an easy one, and habits nobody has noticed are left out:
	/// a preview must not give away what has yet to be found out.
	/// </summary>
	private static Horse AsKnown(Horse horse) => new()
	{
		Id = horse.Id, Age = horse.Age, Sex = horse.Sex, Taught = horse.Taught, Watch = horse.Watch, Setback = horse.Setback, Raced = horse.Raced,
		Temperament = horse.Known.KnowsTemper ? horse.Temperament : Temperament.Kind, Quirks = [.. horse.Quirks.Where(horse.Known.KnowsQuirk)],
		Fitness = horse.Fitness, Freshness = horse.Freshness, Edge = horse.Edge,
	};

	/// <summary>What was kept for the day a horse runs: sharpening done before it was entered, and a race it was pointed at.</summary>
	private void RaceMorning(Horse horse, Horse body)
	{
		if (horse.NextRace.GetValueOrDefault("late") is > 0 and var late)
			Condition.Apply(body, Condition.For(body, new Condition.Change(0, 0, late), Content));
		if (Pointed(horse))
			Condition.Apply(body, new Condition.Change(6, 8, 24));
	}

	private Condition.Change RoutineChange(Horse horse, Routine routine)
	{
		if (horse.Off || horse.Watch)
			routine = Routine.Rest;
		var change = Condition.For(horse, Condition.Of(routine), Content);
		return change with { Freshness = change.Freshness > 0 ? change.Freshness * (1 + Perk("recovery")) : change.Freshness };
	}

	private Horse Mine(int id) => S.Horse(id) is { Stable: SeasonState.Mine } horse ? horse : null;
}
