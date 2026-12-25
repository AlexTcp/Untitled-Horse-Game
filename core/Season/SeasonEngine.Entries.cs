using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Training;

namespace HorseGame.Core.Season;

public sealed partial class SeasonEngine
{
	/// <summary>Weeks a claimed horse must run for a higher tag, and how much higher.</summary>
	public const int JailWeeks = 4;
	public const double JailRaise = 1.25;

	// ---- Entries ----

	/// <summary>Why this horse cannot go in this race, or null.</summary>
	public string WhyNotEnter(Horse horse, RaceCard race)
	{
		if (horse.Stable != SeasonState.Mine)
			return "Not your horse";
		if (race.Week != S.Week)
			return "Entries are not open yet";
		if (Conditions.Bar(horse, race, Conditions.NeedsTag(horse, race)) is { } bar)
			return bar;
		if (horse.NextRace.GetValueOrDefault("home") == S.Week)
			return "Turned out this week";
		if (Look(horse, racing: true).Freshness < Condition.FitToRun)
			return "Too tired: the vet would scratch it";
		if (race.Entries.Count >= RaceCard.MostRunners && race.Entries.All(e => e.Horse != horse.Id))
			return "The race is full";
		// Fees are paid on race day, so what the other runners will cost is spoken for.
		var promised = S.ThisWeek.Sum(r => r.Entries.Where(e => e.Horse != horse.Id && Mine(e.Horse) != null).Sum(e => EntryCost(Mine(e.Horse), r)));
		var cost = EntryCost(horse, race);
		if (cost > 0 && cost + promised > S.Money)
			return (cost > race.Fee ? $"Not qualified, and a supplementary entry costs ${cost:N0}" : $"The entry fee is ${cost:N0}") + (promised > 0 ? $", with ${promised:N0} already promised" : "");
		return null;
	}

	/// <summary>A place in a Cup race comes from winning a prep for it, or from any graded win this season.</summary>
	public bool HasCupPlace(Horse horse, RaceCard race) =>
		S.Berths.Contains($"{horse.Id}:{race.Name}") || horse.Lines.Any(l => l.Week >= 1 && l.Finish == 1 && l.Class.StartsWith('G'));

	/// <summary>Buying into a Cup race without a place costs five times the usual fee.</summary>
	public static int CupFee(RaceCard race) => race.Fee * 5;

	private int EntryCost(Horse horse, RaceCard race) => race.Cup && !HasCupPlace(horse, race) ? CupFee(race) : race.Fee;

	/// <summary>Enters a horse, moving it out of any other race this week. The fee is paid on race day.</summary>
	public string Enter(int horseId, int raceId, int jockey = -1, Tactics tactics = null)
	{
		if (S.Phase != Phase.Planning)
			return "Entries are closed";
		var horse = Mine(horseId);
		var race = S.Race(raceId);
		if (horse == null || race == null)
			return "No such entry";
		if (WhyNotEnter(horse, race) is { } reason)
			return reason;
		if (jockey >= 0 && RiderSaysNo(jockey, horse, race) is { } no)
			return no;
		Scratch(horseId);
		race.Entries.Add(new Entry
		{
			Horse = horseId, Jockey = jockey >= 0 ? jockey : BestRider(horse, race), Tactics = tactics ?? new Tactics(), Weight = Conditions.Weight(horse, race),
			ForTag = Conditions.NeedsTag(horse, race),
		});
		return null;
	}

	public void Scratch(int horseId)
	{
		if (S.Phase == Phase.Planning && S.EnteredIn(horseId) is { } race)
			race.Entries.RemoveAll(e => e.Horse == horseId);
	}

	public string SetRider(int horseId, int jockey)
	{
		if (S.Phase != Phase.Planning || S.EnteredIn(horseId) is not { } race)
			return "Not entered";
		if (RiderSaysNo(jockey, S.Horse(horseId), race) is { } no)
			return no;
		race.Entries.Find(e => e.Horse == horseId).Jockey = jockey;
		return null;
	}

	/// <summary>Instructions may be changed until the horses are in the gate.</summary>
	public string SetTactics(int horseId, Tactics tactics)
	{
		if (S.EnteredIn(horseId) is not { Run: false } race || Mine(horseId) == null)
			return "Not entered";
		race.Entries.Find(e => e.Horse == horseId).Tactics = tactics.Copy();
		return null;
	}

	// ---- Jockeys ----

	public static double RiderRating(JockeyDef jockey) => (jockey.Tactics + jockey.Hands + jockey.Drive) / 3 * 100;

	/// <summary>
	/// Lengths a rider is worth to a horse over a mile, against an ordinary professional and with the weight allowance
	/// counted. Hands matter to a horse that pulls or worries. Measured with `lab riders`.
	/// </summary>
	public static double RiderWorth(JockeyDef jockey, Horse horse)
	{
		var hot = horse.Known.KnowsTemper && horse.Temperament is (Temperament.Keen or Temperament.Nervous);
		return 1.75 * (jockey.Tactics - JockeySkill.Usual) + (hot ? 1.1 : 0.4) * (jockey.Hands - JockeySkill.Usual) + 0.9 * (jockey.Drive - JockeySkill.Usual)
			+ 0.09 * jockey.Allowance;
	}

	/// <summary>Why a jockey turns the ride down, or null for yes. Good riders want live horses and barns they know.</summary>
	public string RiderSaysNo(int index, Horse horse, RaceCard race)
	{
		if (race.Entries.Exists(e => e.Jockey == index && e.Horse != horse.Id))
			return "Already has a ride in this race";
		if (horse.NextRace.ContainsKey("anyRider"))
			return null;
		var jockey = Content.Jockeys[index];
		var rating = RiderRating(jockey);
		return rating <= Appeal(horse, race, index) ? null : rating > 78 ? "Has better offers. Win more, or come back with a better chance" : "Would rather wait for something livelier";
	}

	private double Appeal(Horse horse, RaceCard race, int jockey)
	{
		var chance = Math.Clamp(Rivals.Public(horse, race) - Figures.ClassPar(race) + 4, -8, 10);
		return 57 + Math.Min(18, S.Me.Reputation * 0.11) + chance * 0.9 + 4 * Math.Min(3, horse.Riders.GetValueOrDefault(jockey)) + Perk("riders") + S.RiderGoodwill
			+ (race.Type == RaceType.Stakes ? 4 : 0);
	}

	/// <summary>The best jockey who will say yes. If nobody does, the least of those without a ride is glad of it.</summary>
	public int BestRider(Horse horse, RaceCard race)
	{
		double Worth(int i) => RiderWorth(Content.Jockeys[i], horse) + 0.03 * Math.Min(3, horse.Riders.GetValueOrDefault(i));
		var free = Enumerable.Range(0, Content.Jockeys.Count).Where(i => !race.Entries.Exists(e => e.Jockey == i && e.Horse != horse.Id)).ToList();
		var willing = free.Where(i => RiderSaysNo(i, horse, race) == null).ToList();
		return willing.Count > 0 ? willing.MaxBy(Worth) : free.MinBy(i => RiderRating(Content.Jockeys[i]));
	}

	// ---- Claiming ----

	public int ClaimPrice(RaceCard race) => (int)(race.Tag * (1 - S.ClaimDiscount));

	public bool HasStall => S.MyHorses.Count() + S.Book.Sum(r => r.Claims.Count(c => c.Stable == SeasonState.Mine)) < S.Stalls;

	public string WhyNotClaim(Horse horse, RaceCard race)
	{
		var entry = race.Entries.Find(e => e.Horse == horse.Id);
		if (S.Phase is not (Phase.Planning or Phase.RaceDay) || race.Run || race.Week != S.Week)
			return "Claims are closed";
		if (entry == null || !race.ForSale && !entry.ForTag)
			return "Not for sale in this race";
		if (horse.Stable == SeasonState.Mine)
			return "Already yours";
		if (race.Claims.Exists(c => c.Stable == SeasonState.Mine))
			return "One claim in a race";
		if (!HasStall)
			return "No empty stall";
		return ClaimPrice(race) > S.Money ? "Not enough money" : null;
	}

	/// <summary>Drops a claim in the box. The money is held until the race is run.</summary>
	public string PlaceClaim(int raceId, int horseId)
	{
		var race = S.Race(raceId);
		var horse = S.Horse(horseId);
		if (race == null || horse == null)
			return "No such horse";
		if (WhyNotClaim(horse, race) is { } reason)
			return reason;
		var price = ClaimPrice(race);
		S.ClaimDiscount = 0;
		race.Claims.Add(new Claim { Horse = horseId, Stable = SeasonState.Mine, Price = price });
		Pay("Claims", -price);
		return null;
	}

	public void WithdrawClaim(int raceId)
	{
		if (S.Race(raceId) is not { Run: false } race)
			return;
		foreach (var claim in race.Claims.Where(c => c.Stable == SeasonState.Mine))
			Pay("Claims", claim.Price);
		race.Claims.RemoveAll(c => c.Stable == SeasonState.Mine);
	}

	/// <summary>One horse a week may be looked over for nothing by a barn that lives from claiming.</summary>
	public string LookOver(int horseId)
	{
		if (Perk("claimLook") <= 0)
			return "Your barn has no one for that";
		if (S.ClaimLookUsed)
			return "Already used this week";
		S.ClaimLookUsed = true;
		Scout(horseId, 3.5, Stream($"lookover:{S.Week}:{horseId}"));
		return null;
	}

	/// <summary>After the race: claims are opened, several for one horse are settled by lot, and a hurt horse is not sold.</summary>
	private void SettleClaims(RaceCard race, Rng rng)
	{
		foreach (var group in race.Claims.GroupBy(c => c.Horse).ToList())
		{
			var horse = S.Horse(group.Key);
			var slips = group.ToList();
			var mine = slips.Find(c => c.Stable == SeasonState.Mine);
			if (horse.Off)
			{
				if (mine != null)
				{
					Pay("Claims", mine.Price);
					Say("claim", $"Your claim for {horse.Name} is void: the horse came back with {horse.Setback.Name}.", horse.Id);
				}
				continue;
			}
			var winner = rng.Pick(slips);
			if (mine != null && winner != mine)
			{
				Pay("Claims", mine.Price);
				Say("claim", $"{slips.Count} claims went in for {horse.Name} and {S.Stables[winner.Stable].Trainer} won the shake. Your money is back.", horse.Id);
			}
			Transfer(horse, winner.Stable, race);
			if (winner == mine)
				horse.PaidFor = mine.Price;
		}
	}

	private void Transfer(Horse horse, int to, RaceCard race)
	{
		var from = horse.Stable;
		if (from == SeasonState.Mine)
		{
			Pay("Horses sold", race.Tag);
			Say("claim", $"{S.Stables[to].Trainer} claimed {horse.Name} for ${race.Tag:N0}. The stall is empty tonight.", horse.Id);
		}
		if (horse.LastRace is { } line)
			line.ClaimedBy = S.Stables[to].Trainer;
		horse.Stable = to;
		horse.JailTag = Figures.RoundPrice(race.Tag * JailRaise);
		horse.JailUntil = race.Week + JailWeeks + 1;
		horse.PointedAt = 0;
		horse.NextRace.Clear();
		if (to == SeasonState.Mine)
			Arrive(horse, race.Tag, $"Claimed from {S.Stables[from].Trainer} for ${race.Tag:N0} in week {race.Week}.");
	}

	private void Arrive(Horse horse, int paid, string origin)
	{
		horse.Stable = SeasonState.Mine;
		horse.PaidFor = paid;
		horse.WeeksHere = 0;
		horse.Origin = origin;
		horse.Routine = Routine.Easy;
		horse.Watch = false;
		// The barn has a proper look at a new horse on the first morning.
		var rng = Stream($"arrive:{horse.Id}:{S.Week}");
		for (var i = 0; i < 5; i++)
			horse.Known.Now[i].Read(rng.Normal(horse.Now[i], 8), 8);
		Say("barn", $"{horse.Name} has moved in. {origin}", horse.Id);
	}

	// ---- Buying and selling ----

	private void FillMarket(Rng rng)
	{
		// Horses nobody bought go back where they came from.
		S.Market.RemoveAll(m => S.Horse(m.Horse) is null or { Stable: SeasonState.Mine });
		foreach (var old in S.Market.Where(_ => rng.Chance(0.6)).ToList())
			S.Market.Remove(old);
		var want = (S.Week == Content.Meet(S.Week).FirstWeek ? 6 : 3) + (int)Perk("market");
		while (S.Market.Count < want)
			AddToMarket(rng, looked: Perk("marketLook"));
	}

	/// <summary>
	/// Puts a horse up for sale: usually one that already races here, sometimes a youngster nobody has seen run. Agents
	/// know what you can spend, and call about horses near it.
	/// </summary>
	private void AddToMarket(Rng rng, double looked)
	{
		Horse horse = null;
		var budget = Math.Max(20000, S.Money);
		if (rng.Chance(0.68))
		{
			var candidates = S.Horses.Where(h => h.Stable != SeasonState.Mine && !h.Off && h.Lines.Count > 0 && S.EnteredIn(h.Id) == null && !S.Market.Exists(m => m.Horse == h.Id)
				&& Figures.Value(h) is var v && v > budget * 0.25 && v < budget * 1.15).ToList();
			if (candidates.Count > 0)
				horse = rng.Pick(candidates, h => S.Stables[h.Stable].Small ? 2 : 1);
		}
		if (horse == null)
		{
			var small = S.Stables.Where(s => s.Small).ToList();
			var age = S.Week < 14 && rng.Chance(0.4) ? 3 : 2;
			horse = AddRival(rng, rng.Pick(small).Id, Math.Clamp(rng.Normal(63 + Math.Min(6, S.Money / 40000.0), 6), 50, 82), star: false, age);
			horse.Before = new CareerTotals();
		}
		var value = Figures.Value(horse);
		string[] stories = horse.Lines.Count == 0
			? ["Never been to the races. Moves well.", "By a good sire, out of a mare nobody remembers.", "The farm needs a new roof.", "A yearling buyer changed his mind."]
			: ["The partners have fallen out.", "Owner is buying a boat.", "Reducing the string before the next meet.", "Trainer says there is a better trip for this one somewhere else.", "Dispersal: everything goes.", "Has run through its conditions here.", "They need the stall for a two-year-old."];
		S.Market.Add(new ForSale { Horse = horse.Id, Price = Figures.RoundPrice(value * rng.Range(0.88, 1.25)), Story = $"{S.Stables[horse.Stable].Name}. {rng.Pick(stories)}" });
		if (looked > 0)
			for (var i = 0; i < 5; i++)
			{
				horse.Known.Now[i].Read(rng.Normal(horse.Now[i], looked), looked);
				horse.Known.Ceiling[i].Read(rng.Normal(horse.Ceiling[i], looked * 1.6), looked * 1.6);
			}
	}

	public const int VetCheck = 1500;

	/// <summary>Has a horse for sale looked over and jogged up: money for a much better idea of what it is.</summary>
	public string Inspect(int horseId)
	{
		var sale = S.Market.Find(m => m.Horse == horseId);
		if (sale == null)
			return "No longer for sale";
		if (S.Phase is not (Phase.Planning or Phase.Break))
			return "Not while racing is on";
		if (sale.Checked)
			return "Already looked over";
		if (S.Money < VetCheck)
			return "Not enough money";
		Pay("Vet's opinions", -VetCheck);
		sale.Checked = true;
		var horse = S.Horse(horseId);
		var rng = Stream($"inspect:{S.Week}:{horseId}");
		for (var i = 0; i < 5; i++)
		{
			horse.Known.Now[i].Read(rng.Normal(horse.Now[i], 5), 5);
			horse.Known.Ceiling[i].Read(rng.Normal(horse.Ceiling[i], 7), 7);
			Effects.Order(horse.Known, i);
		}
		foreach (var note in Effects.Study(horse, 0.7, "", Content))
			Remark(horse, "Agent", note);
		return null;
	}

	public string WhyNotBuy(ForSale sale)
	{
		if (S.Phase is not (Phase.Planning or Phase.Break))
			return "Not while racing is on";
		if (!HasStall)
			return "No empty stall";
		return sale.Price > S.Money ? "Not enough money" : null;
	}

	public string Buy(int horseId)
	{
		var sale = S.Market.Find(m => m.Horse == horseId);
		if (sale == null)
			return "No longer for sale";
		if (WhyNotBuy(sale) is { } reason)
			return reason;
		var horse = S.Horse(horseId);
		Pay("Horses bought", -sale.Price);
		S.Market.Remove(sale);
		if (S.EnteredIn(horseId) is { Run: false } race)
			race.Entries.RemoveAll(e => e.Horse == horseId);
		Arrive(horse, sale.Price, $"Bought from {S.Stables[horse.Stable].Name} for ${sale.Price:N0} in week {S.Week}.");
		return null;
	}

	/// <summary>
	/// What a buyer would pay today: a private sale is quick, so it costs you a share of the value. A horse that is off
	/// goes as it is, to somebody with time, for much less. For the first month nobody pays more than you did.
	/// </summary>
	public int SalePrice(Horse horse)
	{
		var price = Figures.RoundPrice(Figures.Value(horse) * (0.82 + Perk("sale")) * (horse.Off ? 0.55 : 1));
		return JustBought(horse) ? Math.Min(price, horse.PaidFor) : price;
	}

	/// <summary>Everybody at the track knows what you paid for a horse that came within the last month, bought or claimed.</summary>
	public bool JustBought(Horse horse) => horse.PaidFor > 0 && horse.WeeksHere <= JailWeeks;

	/// <summary>The week from which a horse that has just come can be sold for what it is worth.</summary>
	public int FreeToSell(Horse horse) => S.Week + JailWeeks + 1 - horse.WeeksHere;

	public string Sell(int horseId)
	{
		if (S.Phase is not (Phase.Planning or Phase.Break))
			return "Not while racing is on";
		var horse = Mine(horseId);
		if (horse == null)
			return "Not your horse";
		if (S.MyHorses.Count() <= 1)
			return "A barn needs at least one horse";
		Scratch(horseId);
		var price = SalePrice(horse);
		var rng = Stream($"sell:{S.Week}:{horseId}");
		var buyer = rng.Pick(S.Stables.Where(s => s.Id != SeasonState.Mine).ToList());
		Pay("Horses sold", price);
		Say("claim", $"{horse.Name} sold to {buyer.Trainer} for ${price:N0}.", horse.Id);
		horse.Stable = buyer.Id;
		horse.PointedAt = 0;
		horse.NextRace.Clear();
		return null;
	}

	/// <summary>Barn names are the trainer's business.</summary>
	public void Rename(int horseId, string barnName)
	{
		if (Mine(horseId) is { } horse && !string.IsNullOrWhiteSpace(barnName))
			horse.BarnName = barnName.Trim()[..Math.Min(14, barnName.Trim().Length)];
	}
}
