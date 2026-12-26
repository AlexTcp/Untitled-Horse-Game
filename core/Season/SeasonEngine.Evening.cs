using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Training;

namespace HorseGame.Core.Season;

/// <summary>What the next track's racing secretary thinks of a stall application.</summary>
public readonly record struct StallAnswer(int Stalls, int Points, int Least, string Text);

public sealed partial class SeasonEngine
{
	public const int MostStaff = 4;

	/// <summary>Weeks after which the string moves to the next track.</summary>
	public static readonly int[] Breaks = [8, 16];

	// ---- Evening: new cards ----

	/// <summary>
	/// Three cards to choose from after a week with a runner. What you ran steers the choice, and good results bring
	/// rarer ones.
	/// </summary>
	private void OfferCards()
	{
		S.Offer.Clear();
		var mine = S.Results.Where(r => r.Week == S.Week && r.Mine).ToList();
		if (mine.Count == 0 || S.Week >= SeasonState.LastWeek)
			return;
		var themes = new HashSet<string>(Barn.Id switch { "claiming" => ["claiming"], "nursery" => ["young"], "grass" => ["turf"], "speed" => ["sprint"], "star" => ["star"], _ => [] });
		foreach (var race in S.ThisWeek)
			foreach (var entry in race.Entries.Where(e => S.Horse(e.Horse) is { } h && h.LastRace?.StableWas == SeasonState.Mine && h.LastRace.Week == S.Week))
			{
				themes.Add(race.Sprint ? "sprint" : "route");
				if (race.Surface == Racing.Surface.Turf)
					themes.Add("turf");
				if (race.ForSale)
					themes.Add("claiming");
				if (S.Horse(entry.Horse).Age <= 3)
					themes.Add("young");
			}
		if (S.MyHorses.Count() >= 7)
			themes.Add("big");
		var won = S.Pictures.Where(p => p.Week == S.Week).ToList();
		var luck = won.Any(p => p.Big) ? 2 : won.Count > 0 ? 1 : 0;
		var rng = Stream($"offer:{S.Week}");
		while (S.Offer.Count < 3)
			S.Offer.Add(DrawOffer(rng, themes, luck));
	}

	private string DrawOffer(Rng rng, HashSet<string> themes, int luck)
	{
		var pool = Content.Cards.Where(c => c.Rarity != Rarity.Starter && !c.Themes.Contains("staff") && !S.Offer.Contains(c.Id)).ToList();
		return rng.Pick(pool, card =>
		{
			var weight = card.Rarity switch { Rarity.Common => luck switch { 2 => 5, 1 => 8, _ => 10.0 }, Rarity.Uncommon => luck switch { 2 => 11, 1 => 7, _ => 4.5 }, _ => luck switch { 2 => 9, 1 => 3.5, _ => 1.2 } };
			if (card.Themes.Any(themes.Contains))
				weight *= 1.9;
			// A third copy of anything is rarely wanted.
			var have = Deck.Count(c => c.Def == card.Id);
			return have >= 2 ? weight * 0.35 : weight;
		}).Id;
	}

	/// <summary>Takes one of the cards on offer, or none.</summary>
	public string TakeCard(string id)
	{
		if (!S.Offer.Contains(id))
			return "Not on offer";
		S.Discard.Add(new Card { Id = S.NextCard++, Def = id });
		S.Offer.Clear();
		return null;
	}

	public void SkipCard() => S.Offer.Clear();

	/// <summary>Leaves the evening for the next week, the break between meets, or the end of the season.</summary>
	public string NextWeek()
	{
		if (S.Phase != Phase.Evening)
			return "The day is not over";
		S.Offer.Clear();
		S.Book.RemoveAll(r => r.Week <= S.Week);
		if (S.Week >= SeasonState.LastWeek)
		{
			Finish(Ending.Plain);
			return null;
		}
		if (Breaks.Contains(S.Week))
		{
			OpenBreak();
			return null;
		}
		BeginWeek();
		CheckMoney();
		return null;
	}

	private void CheckMoney()
	{
		// No horse, and not the price of one: that is the end of a stable too.
		if (!S.MyHorses.Any() && S.Market.All(m => m.Price > S.Money) && !S.ThisWeek.Any(r => r.ForSale && r.Tag <= S.Money))
		{
			Finish(Ending.Broke);
			return;
		}
		if (S.Money >= 0)
		{
			S.BrokeWeeks = 0;
			return;
		}
		S.BrokeWeeks++;
		if (S.BrokeWeeks >= 2)
			Finish(Ending.Broke);
		else
			Say("money", "The account is overdrawn. The feed man gives you a week to put it right.");
	}

	// ---- Between meets ----

	/// <summary>
	/// The points that bring each number of stalls at the next track. Hardly anything brings three; nothing brings none. A
	/// better class asks more for the good stalls, but one win is enough for the worst of them everywhere.
	/// </summary>
	public (int Points, int Stalls)[] StallSteps(int week)
	{
		var harder = 1 + (S.Class - 1) * 0.15;
		(int Points, int Stalls)[] steps = week <= 8 ? [(3, 3), (8, 5), (16, 6), (30, 8), (48, 10)] : [(5, 3), (12, 5), (24, 8), (42, 10), (64, 12)];
		return [.. steps.Select((s, i) => (i == 0 ? s.Points : (int)(s.Points * harder), s.Stalls))];
	}

	public StallAnswer Application(int week, int points)
	{
		var steps = StallSteps(week);
		var given = steps.LastOrDefault(s => points >= s.Points).Stalls;
		var text = given switch
		{
			0 => "The racing secretary regrets that all stalls have been allotted.",
			3 => "Three stalls behind the manure pit. Take them or leave them.",
			5 => "Five stalls at the far end. It is a start.",
			6 => "Six stalls, with a view of the hay barn.",
			8 => "Eight stalls on the main path. People will notice.",
			_ => $"{(given == 10 ? "Ten" : "Twelve")} stalls by the gap, where the best barns are.",
		};
		return new StallAnswer(given, points, steps[0].Points, text);
	}

	private void OpenBreak()
	{
		var answer = Application(S.Week, S.Me.Points);
		if (answer.Stalls == 0)
		{
			Finish(Ending.NoStalls);
			return;
		}
		S.Stalls = answer.Stalls + (S.EventsSeen.Contains("+stall") ? 1 : 0);
		S.Phase = Phase.Break;
		S.Refinements = 2;
		S.Removals = 2;
		S.PaidRefinements = 0;
		var rng = Stream($"break:{S.Week}");
		S.Applicants.Clear();
		var free = Content.Staff.Where(d => S.Staff.All(m => m.Def != d.Id)).ToList();
		while (S.Applicants.Count < 3 && free.Count > 0)
		{
			var def = rng.Pick(free);
			free.Remove(def);
			var (first, last) = (rng.Pick(Content.Names.People), rng.Pick(Content.Names.Surnames));
			// The crew goes by first names, and by the faces that belong to them: no two in one barn. Another draw decides, so that nothing else changes.
			var taken = S.Staff.Concat(S.Applicants).Select(m => m.Name.Split(' ')[0]).ToHashSet();
			if (taken.Contains(first))
				first = Stream($"name:{S.Week}:{def.Id}").Pick(Content.Names.People.Where(n => !taken.Contains(n)).ToList());
			S.Applicants.Add(new StaffMember { Def = def.Id, Name = $"{first} {last}", Since = S.Week + 1 });
		}
		// The van ride and a few days' rest for everyone.
		foreach (var horse in S.Horses)
			Condition.Apply(horse, new Condition.Change(-2, 10, -4));
	}

	public string Hire(string staffId)
	{
		var person = S.Applicants.Find(a => a.Def == staffId);
		if (S.Phase != Phase.Break || person == null)
			return "Nobody by that description is looking";
		if (S.Staff.Count >= MostStaff)
			return $"There is room for {MostStaff}. Let somebody go first";
		var wage = Content.StaffMember(staffId).Wage;
		if (CannotPay(wage))
			return "The first week is paid in advance, and there is not enough money";
		Pay("Wages", -wage);
		S.Applicants.Remove(person);
		S.Staff.Add(person);
		S.Discard.Add(new Card { Id = S.NextCard++, Def = Content.StaffMember(staffId).Card });
		return null;
	}

	/// <summary>Somebody leaves, and takes their card along.</summary>
	public string LetGo(string staffId)
	{
		var person = S.Staff.Find(a => a.Def == staffId);
		if (S.Phase is not (Phase.Break or Phase.Planning) || person == null)
			return "Not on the payroll";
		S.Staff.Remove(person);
		var card = Content.StaffMember(staffId).Card;
		foreach (var pile in new[] { S.Discard, S.Spent, S.Draw, S.Hand })
			if (pile.FindIndex(c => c.Def == card) is >= 0 and var at)
			{
				pile.RemoveAt(at);
				break;
			}
		return null;
	}

	/// <summary>The first refinements of a break are free. After that a clinic with an old master costs money.</summary>
	public int RefineCost => S.Refinements > 0 ? 0 : 10000 * (S.PaidRefinements + 1);

	public string Refine(int cardId)
	{
		var card = Deck.FirstOrDefault(c => c.Id == cardId);
		if (S.Phase != Phase.Break)
			return "Only between meets";
		if (card == null || card.Refined || Content.Card(card.Def).Refined == null)
			return "This card cannot be refined";
		if (CannotPay(RefineCost))
			return "Not enough money";
		Pay("Training", -RefineCost);
		card.Refined = true;
		if (S.Refinements > 0)
			S.Refinements--;
		else
			S.PaidRefinements++;
		return null;
	}

	public string Remove(int cardId)
	{
		if (S.Phase != Phase.Break || S.Removals <= 0)
			return "No removals left";
		if (Deck.Count() <= 6)
			return "A deck needs at least six cards";
		foreach (var pile in new[] { S.Discard, S.Spent, S.Draw, S.Hand })
			if (pile.RemoveAll(c => c.Id == cardId) > 0)
			{
				S.Removals--;
				return null;
			}
		return "No such card";
	}

	public string LeaveBreak()
	{
		if (S.Phase != Phase.Break)
			return "Not between meets";
		var horses = S.MyHorses.Count();
		if (horses > S.Stalls)
			return $"You have {horses} horses and {S.Stalls} stalls: sell {horses - S.Stalls} first";
		S.Applicants.Clear();
		foreach (var stable in S.Stables)
			stable.OpenMeet();
		BeginWeek();
		CheckMoney();
		return null;
	}

	/// <summary>What costs nothing can be had with an overdrawn account too.</summary>
	public bool CannotPay(int cost) => cost > 0 && cost > S.Money;

	// ---- Events ----

	private void RollEvent()
	{
		S.Event = null;
		var rng = Stream($"event:{S.Week}");
		if (S.Week < 2 || S.Week >= SeasonState.LastWeek || !rng.Chance(0.46))
			return;
		var lately = S.EventsSeen.TakeLast(7).ToHashSet();
		var pool = Content.Events.Where(e => !lately.Contains(e.Id) && !(e.Once && S.EventsSeen.Contains(e.Id))).ToList();
		if (pool.Count == 0)
			return;
		var pick = rng.Pick(pool, e => e.Weight);
		S.Event = new PendingEvent { Def = pick.Id };
		S.EventsSeen.Add(pick.Id);
	}

	public EventDef EventNow => S.Event == null ? null : Content.Events.Find(e => e.Id == S.Event.Def);

	public string WhyNotChoose(int choice) =>
		EventNow is not { } def || S.Event.Choice >= 0 || choice < 0 || choice >= def.Choices.Count ? "Nothing to decide" : CannotPay(def.Choices[choice].Cost) ? "Not enough money" : null;

	/// <summary>Answers this week's event.</summary>
	public string Choose(int choice)
	{
		if (WhyNotChoose(choice) is { } reason)
			return reason;
		var picked = EventNow.Choices[choice];
		S.Event.Choice = choice;
		Pay("Around the barn", -picked.Cost);
		var rng = Stream($"choice:{S.Week}");
		foreach (var effect in picked.Effects)
			DoEvent(effect, rng);
		return null;
	}

	private void DoEvent(EffectDef effect, Rng rng)
	{
		var horses = S.MyHorses.ToList();
		void All(double fitness, double freshness, double edge)
		{
			foreach (var horse in horses)
				Condition.Apply(horse, new Condition.Change(fitness, freshness, edge));
		}
		void Read(Horse horse)
		{
			if (horse == null)
				return;
			for (var i = 0; i < 5; i++)
			{
				horse.Known.Now[i].Read(rng.Normal(horse.Now[i], effect.Noise), effect.Noise);
				horse.Known.Ceiling[i].Read(rng.Normal(horse.Ceiling[i], effect.Noise * 1.5), effect.Noise * 1.5);
				Effects.Order(horse.Known, i);
			}
			foreach (var note in Effects.Study(horse, 1, "", Content))
				Remark(horse, "Crew", note);
			Say("barn", $"You know a good deal more about {horse.Name} now.", horse.Id);
		}
		switch (effect.Kind)
		{
			case "allFreshness":
				All(0, effect.Amount, 0);
				break;
			case "allFitness":
				All(effect.Amount, 0, 0);
				break;
			case "allEdge":
				All(0, 0, effect.Amount);
				break;
			case "settleAll":
				foreach (var horse in horses)
					horse.Settled = Num.Clamp01(horse.Settled + effect.Amount);
				break;
			case "reputation":
				Credit(S.Me, (int)effect.Amount);
				break;
			case "cash":
				Pay("Around the barn", (int)effect.Amount);
				break;
			case "readMystery":
				Read(horses.MaxBy(h => h.Known.Now.Sum(e => e.Sigma) + h.Known.Ceiling.Sum(e => e.Sigma)));
				break;
			case "readYoungest":
				Read(horses.OrderBy(h => h.Age).ThenBy(h => h.Lines.Count).FirstOrDefault());
				break;
			case "readBest":
				Read(horses.MaxBy(h => Figures.Value(h)));
				break;
			case "gainCard":
				S.Discard.Add(new Card { Id = S.NextCard++, Def = effect.What });
				break;
			case "cardChoice":
				S.Offer.Clear();
				while (S.Offer.Count < 3)
					S.Offer.Add(DrawOffer(rng, [], 2));
				break;
			case "soundAll":
				foreach (var horse in horses)
				{
					horse.Watch = false;
					if (horse.Setback != null && --horse.Setback.Weeks <= 0)
						horse.Setback = null;
				}
				break;
			case "rail":
				S.Rail = effect.What == "deep" ? RaceTuning.DeepRail : RaceTuning.QuickRail;
				break;
			case "coughRisk":
				S.CoughRisk = effect.Amount;
				break;
			case "stalls":
				S.Stalls++;
				S.EventsSeen.Add("+stall");
				break;
			case "riders":
				S.RiderGoodwill += (int)effect.Amount;
				break;
			default:
				DoForBarn(effect, horses, rng, null);
				break;
		}
	}

	// ---- The end ----

	private void Finish(Ending ending)
	{
		if (ending == Ending.Plain)
		{
			var first = S.Meets[^1].Mine;
			var cup = S.Results.Any(r => r.Cup && r.Stables[0] == SeasonState.Mine);
			ending = first && cup ? Ending.GrandSeason : cup ? Ending.CupWinner : first ? Ending.LeadingTrainer : Ending.Plain;
		}
		S.Ending = ending;
		S.Phase = Phase.Over;
	}

	/// <summary>Where you stand among all trainers, 1 for first.</summary>
	public int Rank => S.Standings().FindIndex(s => s.Id == SeasonState.Mine) + 1;

	/// <summary>What became of a horse when the season was over.</summary>
	public string Epilogue(Horse horse)
	{
		var career = horse.Career();
		var stakes = career.StakesWins;
		var here = horse.Lines.Count(l => l.Week >= 1 && l.StableWas == SeasonState.Mine && l.Finish == 1);
		var name = horse.Name;
		if (horse.Lines.Any(l => l.Week == SeasonState.LastWeek && l.Finish == 1 && l.Stakes))
			return $"{name} went home a champion, and stood in the best stall in the barn all winter as though it had always been {horse.His}.";
		if (stakes >= 2)
			return $"{name} wintered in a warm place and came back a stakes horse people drove a long way to see.";
		if (horse.Age <= 2)
			return here > 0 ? $"{name} grew an inch over the winter. The spring was full of ideas." : $"{name} was turned out with the other two-year-olds and learned to be a horse. The best was still to come.";
		if (horse.Age == 3 && horse.Growth == Growth.Late)
			return $"{name} filled out over the winter and came back a different animal. You had always said so.";
		if (horse.Age >= 7)
			return $"{name} retired sound to a green field and a job teaching children to post. {Effects.Speak(horse, "He takes it very seriously.")}";
		if (here >= 3)
			return $"{name} won {here} for you this season and got the whole winter off, and the good hay.";
		if (here > 0)
			return $"{name} had {Effects.Speak(horse, "his")} picture taken, spent the winter in a paddock with a friend, and came back in the spring looking for more.";
		return horse.Sex == Sex.Female
			? $"{name} went to a quiet farm with good grass. {horse.Sire}'s daughters often do better the next year."
			: $"{name} found a new owner who thought {horse.He} was the finest horse in the world, which is what every horse should have.";
	}
}
