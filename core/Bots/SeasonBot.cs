using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;

namespace HorseGame.Core.Bots;

// The game layer has a namespace called Figures, for the horses' 3D models.
using Figures = HorseGame.Core.Season.Figures;

/// <summary>How a bot runs its barn. Each plan stands for a way a person might play.</summary>
public sealed record BotPlan
{
	public string Name = "careful";
	public string Barn = "homebred";

	/// <summary>Freshness a horse must still have on race day.</summary>
	public double Fresh = 62;

	/// <summary>Weeks between races.</summary>
	public int Rhythm = 2;

	/// <summary>Weights on kinds of races and horses: Stakes, Claiming, sprint, route, Turf, Dirt, Synthetic, young.</summary>
	public Dictionary<string, double> Likes = [];

	/// <summary>Money kept back before buying anything.</summary>
	public int Reserve = 20000;

	/// <summary>0 never buys, 1 fills every stall.</summary>
	public double Buys = 0.5;
	public double Claims = 0.3;

	/// <summary>Most horses it wants.</summary>
	public int Horses = 7;
	public string[] Staff = ["assistant", "head_groom", "exercise_rider", "vet_tech"];
	public string[] Themes = [];

	/// <summary>Never plays a card: shows what the deck is worth.</summary>
	public bool NoCards;

	/// <summary>Plays cards and enters races without thinking.</summary>
	public bool Careless;

	/// <summary>Never rests a horse and runs it as often as the vet allows.</summary>
	public bool Overwork;

	/// <summary>Gives riding instructions from the shape of the race.</summary>
	public bool Tactics = true;

	public static readonly BotPlan[] All =
	[
		new() { Name = "careful" },
		new() { Name = "star", Barn = "star", Buys = 0.15, Claims = 0, Horses = 4, Fresh = 70, Rhythm = 3, Likes = { ["Stakes"] = 1.5 }, Themes = ["star", "care"], Staff = ["vet_tech", "head_groom", "jockey_agent", "clocker"] },
		new() { Name = "claiming", Barn = "claiming", Buys = 0.4, Claims = 1, Horses = 9, Reserve = 15000, Likes = { ["Claiming"] = 1.3 }, Themes = ["claiming", "big"], Staff = ["assistant", "agent", "nutritionist", "exercise_rider"] },
		new() { Name = "young", Barn = "nursery", Buys = 0.5, Claims = 0, Horses = 8, Likes = { ["young"] = 1.6 }, Themes = ["young", "care"], Staff = ["colt_breaker", "assistant", "head_groom", "gate_man"] },
		new() { Name = "turf", Barn = "grass", Buys = 0.5, Claims = 0.2, Horses = 7, Likes = { ["Turf"] = 1.6, ["route"] = 1.2 }, Themes = ["turf", "route"], Staff = ["turf_rider", "exercise_rider", "assistant", "jockey_agent"] },
		new() { Name = "sprint", Barn = "speed", Buys = 0.5, Claims = 0.3, Horses = 7, Likes = { ["sprint"] = 1.5 }, Themes = ["sprint"], Staff = ["gate_man", "farrier", "assistant", "vet_tech"] },
		new() { Name = "routes", Barn = "homebred", Buys = 0.5, Claims = 0.2, Horses = 7, Likes = { ["route"] = 1.6 }, Themes = ["route"], Staff = ["exercise_rider", "assistant", "nutritionist", "jockey_agent"] },
		new() { Name = "bigbarn", Barn = "homebred", Buys = 1, Claims = 0.6, Horses = 10, Reserve = 10000, Themes = ["big"], Staff = ["assistant", "nutritionist", "exercise_rider", "vet_tech"] },
		new() { Name = "nocards", NoCards = true },
		new() { Name = "careless", Careless = true, Buys = 0.3, Claims = 0.2, Tactics = false },
		new() { Name = "overwork", Overwork = true, Rhythm = 1, Fresh = 36, Tactics = false },
	];
}

/// <summary>
/// Plays whole seasons through the same commands as the screens, judging horses only by what the player would know.
/// Used by the tests and the balance lab.
/// </summary>
public sealed class SeasonBot(SeasonEngine engine, BotPlan plan, ulong seed)
{
	private readonly SeasonEngine _e = engine;
	private SeasonState S => _e.S;
	private readonly Rng _rng = Rng.Stream(seed, "bot:" + plan.Name);

	public static SeasonEngine Play(GameContent content, BotPlan plan, ulong seed, int level = 1)
	{
		var engine = SeasonEngine.Start(content, new SeasonOptions { Seed = seed, Barn = plan.Barn, Class = level });
		new SeasonBot(engine, plan, seed).ToEnd();
		return engine;
	}

	/// <summary>Why the engine would not go on, the last time it was asked.</summary>
	private string _refused;

	public void ToEnd()
	{
		// Four phases a week. Whoever needs many more steps than that is stuck, and that is a fault in the rules.
		for (var steps = 0; S.Phase != Phase.Over; steps++)
		{
			if (steps > SeasonState.LastWeek * 8)
				throw new InvalidOperationException($"Season {S.Seed} of the {S.Barn} barn, class {S.Class}, is stuck in the {S.Phase} of week {S.Week}: {_refused}");
			Step();
		}
	}

	/// <summary>Does whatever the present phase asks for and moves on.</summary>
	public void Step()
	{
		switch (S.Phase)
		{
			case Phase.Planning:
				PlanWeek();
				_refused = _e.GoRacing();
				break;
			case Phase.RaceDay:
				_refused = _e.EndRaceDay();
				break;
			case Phase.Evening:
				if (S.Offer.Count > 0)
					TakeCard();
				_refused = _e.NextWeek();
				break;
			case Phase.Break:
				Break();
				_refused = _e.LeaveBreak();
				break;
		}
	}

	/// <summary>Everything of a week up to going racing.</summary>
	public void PlanWeek()
	{
		if (_e.EventNow != null)
		{
			var options = Enumerable.Range(0, _e.EventNow.Choices.Count).Where(i => _e.WhyNotChoose(i) == null && (_e.EventNow.Choices[i].Cost < S.Money / 8 || _e.EventNow.Choices[i].Cost == 0)).ToList();
			_e.Choose(options.Count > 0 ? _rng.Pick(options) : _e.EventNow.Choices.FindIndex(c => c.Cost == 0) is >= 0 and var free ? free : 0);
			if (S.Offer.Count > 0)
				TakeCard();
		}
		if (plan.Careless)
		{
			PlanCarelessly();
			return;
		}
		SellIfShort();
		for (var i = 0; i < (S.Week % 8 == 1 ? 3 : 1); i++) // the sale at the start of each meet
			Shop();
		EnterRaces();
		foreach (var horse in S.MyHorses.ToList())
			_e.SetRoutine(horse.Id, RoutineFor(horse));
		PlayCards();
		foreach (var horse in S.MyHorses.ToList())
			_e.SetRoutine(horse.Id, RoutineFor(horse));
		if (plan.Tactics)
			foreach (var horse in S.MyHorses.ToList())
				GiveOrders(horse);
	}

	private void PlanCarelessly()
	{
		foreach (var card in S.Hand.ToList())
		{
			if (_e.WhyNot(card) != null)
				continue;
			var takers = S.MyHorses.Where(h => _e.WhyNot(card, h) == null).Select(h => h.Id).ToList();
			_rng.Shuffle(takers);
			_e.Play(card.Id, [.. takers.Take(_e.Def(card).Target == CardTarget.Several ? _e.Def(card).Count : 1)]);
		}
		foreach (var horse in S.MyHorses.ToList())
		{
			var races = S.ThisWeek.Where(r => _e.WhyNotEnter(horse, r) == null).ToList();
			if (races.Count > 0 && _rng.Chance(0.6))
				_e.Enter(horse.Id, _rng.Pick(races).Id);
			_e.SetRoutine(horse.Id, _rng.Pick([Routine.Gallops, Routine.Gallops, Routine.Easy, Routine.Rest]));
		}
	}

	// ---- What the barn thinks of its horses ----

	private double Like(string what) => plan.Likes.GetValueOrDefault(what, 1);

	/// <param name="form">Points the horse is above or below its usual condition on the day.</param>
	private double Want(Horse horse, RaceCard race, double form = 0)
	{
		var forTag = Conditions.NeedsTag(horse, race);
		if (Conditions.Bar(horse, race, forTag) != null)
			return 0;
		var margin = Advice.Margin(horse, race) + form;
		if (margin < -10)
			return 0;
		var win = Form.WinChance(margin + 4, 8);
		var worth = win * (race.Purse * 0.7 + 1500 * SeasonEngine.Points(race, 1) + (S.Week > 16 ? 9000 : 3000)) + 500; // a win is a win, for the title
		if (race.Cup && !_e.HasCupPlace(horse, race))
			worth -= SeasonEngine.CupFee(race);
		else
			worth -= race.Fee;
		if (race.ForSale || forTag)
		{
			var value = Figures.PriceOf(Advice.Expected(horse, race.Furlongs, race.Surface)) + (horse.Age <= 3 ? 8000 : 0);
			worth -= Math.Max(0, value - race.Tag) * Rivals.ClaimRisk(S, _e.Content, horse, race);
		}
		return worth * Like(race.Type == RaceType.Stakes ? "Stakes" : race.ForSale ? "Claiming" : "") * Like(race.Sprint ? "sprint" : "route") * Like(race.Surface.ToString());
	}

	private void EnterRaces()
	{
		foreach (var horse in S.MyHorses.OrderByDescending(h => Figures.Value(h)).ToList())
		{
			if (horse.Off || horse.Watch)
				continue;
			var since = horse.LastRace == null ? 99 : S.Week - horse.LastRace.Week;
			if (since < plan.Rhythm)
				continue;
			// Next to no point in running a horse that is not ready, unless that is the plan.
			var outlook = _e.Look(horse, Routine.Easy);
			if (outlook.Freshness < plan.Fresh || outlook.Fitness < 54 && !plan.Overwork)
				continue;
			var form = plan.Overwork ? 0 : Advice.Readiness(outlook) - Advice.Usual;
			var best = S.ThisWeek.Where(r => _e.WhyNotEnter(horse, r) == null).Select(r => (Race: r, Worth: Want(horse, r, form))).OrderByDescending(x => x.Worth).FirstOrDefault();
			if (best.Race == null || best.Worth < 900 && !plan.Overwork)
				continue;
			var later = S.Book.Where(r => r.Week > S.Week && r.Week <= S.Week + 2).Select(r => Want(horse, r)).DefaultIfEmpty(0).Max();
			if (!plan.Overwork && later > best.Worth * 1.5)
				continue;
			_e.Enter(horse.Id, best.Race.Id);
		}
	}

	private Routine RoutineFor(Horse horse)
	{
		if (plan.Overwork)
			return Routine.Gallops;
		if (horse.Off || horse.Watch)
			return Routine.Rest;
		var racing = S.EnteredIn(horse.Id) != null;
		if (racing)
			return horse.Freshness > 84 && horse.Fitness < 75 ? Routine.Gallops : Routine.Easy;
		if (horse.Freshness < 58)
			return Routine.Rest;
		return horse.Freshness < 72 || horse.Fitness > 88 ? Routine.Easy : Routine.Gallops;
	}

	// ---- Cards ----

	private void PlayCards()
	{
		if (plan.NoCards)
			return;
		for (var guard = 0; guard < 24; guard++)
		{
			Card best = null;
			int[] on = [];
			var most = 0.15;
			foreach (var card in S.Hand)
			{
				if (_e.WhyNot(card) != null)
					continue;
				var def = _e.Def(card);
				var (worth, horses) = WorthOf(card, def);
				worth /= 0.35 + def.Sets;
				if (worth > most)
					(best, on, most) = (card, horses, worth);
			}
			if (best == null || _e.Play(best.Id, on) != null)
			{
				// Nothing left to do with the sets there are: is there a good card and money for one more?
				if (S.Sets > 0 || S.Hand.Count == 0 || S.Money - _e.SetCost < plan.Reserve * 1.5 || _e.HireRider() != null)
					return;
			}
		}
	}

	private (double, int[]) WorthOf(Card card, CardDef def)
	{
		if (def.Target == CardTarget.Barn)
			return (def.Effects.Sum(e => e.Kind switch { "draw" => 0.9, "sets" => S.Hand.Count > 2 ? 1.5 : 0, "cashPerHorse" => 1.2, "scout" => 0.2, "market" => S.Money > plan.Reserve * 2 && _e.HasStall ? 1 : 0, "scoutClaims" => plan.Claims, "claimDiscount" => plan.Claims * 0.4, _ => 0 }), []);
		var each = S.MyHorses.Where(h => _e.WhyNot(card, h) == null).Select(h => (h.Id, Worth: WorthFor(card, def, h))).OrderByDescending(x => x.Worth).ToList();
		var chosen = def.Target switch { CardTarget.All => each, CardTarget.Several => [.. each.Take(def.Count).Where(x => x.Worth > 0)], _ => each.Take(1).ToList() };
		return (chosen.Sum(x => x.Worth) + def.Effects.Where(e => e.Kind == "draw").Sum(e => 0.8 * e.Amount), [.. chosen.Select(x => x.Id)]);
	}

	/// <summary>
	/// What a card is worth to a horse, in figure points added up over the races it will help: condition for the next
	/// race, training for all of those still to come.
	/// </summary>
	private double WorthFor(Card card, CardDef def, Horse horse)
	{
		if (plan.Overwork)
			return def.Family is CardFamily.Work or CardFamily.Gallop ? 3 : 1;
		var racing = S.EnteredIn(horse.Id) != null;
		var since = horse.LastRace == null ? 99 : S.Week - horse.LastRace.Week;
		var wait = racing ? 0 : horse.Off ? 3 : Math.Max(1, plan.Rhythm - since);
		var before = _e.Look(horse);
		var after = _e.Look(horse, null, card);
		double Shape(Outlook o)
		{
			// Points lost to each kind of unreadiness, and how much of today's state is left when the race comes.
			var fitness = -34 * Math.Pow(1 - o.Fitness / 100, 2) * Math.Pow(0.93, wait);
			var fresh = -20 * Math.Pow(1 - o.Freshness / 100, 2) * Math.Pow(0.35, wait);
			var edge = 4.5 * o.Edge / 100 * Math.Pow(Condition.EdgeKept, wait);
			return fitness + fresh + edge;
		}
		var worth = Shape(after) - Shape(before) - after.Risk * 12;
		var ahead = Math.Max(0, SeasonState.LastWeek - S.Week) / Math.Max(2.0, plan.Rhythm);
		var trip = Figures.BestTrip(Advice.Now(horse));
		double Point(Attr attr)
		{
			var now = Advice.Now(horse);
			var rating = Figures.Rating(now, trip);
			now[(int)attr]++;
			return (Figures.Rating(now, trip) - rating) * Development.Quick(attr);
		}
		foreach (var e in def.Effects)
			worth += e.Kind switch
			{
				"train" => e.Attrs.Sum(a => Math.Clamp((horse.Known.Ceiling[(int)a].Mean - horse.Known.Now[(int)a].Mean) / 14, 0, 1) * 1.25
					* Point(a)) * e.Amount * ahead * 0.7,
				"look" => e.Attrs.Sum(a => Math.Max(0, horse.Known.Now[(int)a].Sigma - 3)) * 0.04,
				"lookCeiling" => 0.04 * horse.Known.Ceiling.Sum(x => Math.Max(0, x.Sigma - 4)),
				"surface" or "lookSurfaces" => 0.25 * Like(e.What == "" ? "Turf" : e.What),
				"nature" => horse.Known.KnowsTemper ? 0.1 : 0.4,
				"settle" => horse.Temperament is Temperament.Nervous or Temperament.Keen ? 3 * e.Amount * (1 - horse.Settled) : 0.3 * e.Amount,
				"point" => !racing && horse.Freshness > 50 ? 1.4 : 0,
				"secretary" => !racing && wait <= 1 ? 1.0 : 0,
				"nextRace" when e.What == "grass" => racing ? S.EnteredIn(horse.Id).Surface == Surface.Turf ? 1.6 : 0 : 0.5 * (Like("Turf") - 1),
				"nextRace" => racing ? 0.6 : 0.05,
				"sound" => horse.Watch || horse.Off ? 2.5 : 0,
				"stayHome" => racing ? -9 : 0,
				"repeat" => 0.6,
				"blinkers" => horse.Temperament == Temperament.Idle ? 1 : -1,
				_ => 0,
			};
		return worth;
	}

	// ---- Orders ----

	private void GiveOrders(Horse horse)
	{
		if (S.EnteredIn(horse.Id) is not { } race)
			return;
		var others = race.Entries.Where(e => e.Horse != horse.Id).Select(e => S.Horse(e.Horse)).ToList();
		var (_, _, fronts) = Form.Pace(others);
		var early = horse.Known.Early.Mean;
		var tactics = new Tactics();
		if (early < 0.35)
			tactics.Position = fronts == 0 ? PositionCall.Lead : fronts >= 3 ? PositionCall.Stalk : PositionCall.JockeysCall;
		else if (fronts >= 3 && early > 0.6)
			tactics.Move = MoveCall.Wait;
		else if (fronts == 0 && early is > 0.35 and < 0.75)
			tactics.Position = PositionCall.Stalk;
		if (tactics.Move == MoveCall.JockeysCall && Advice.Run(horse) is { } run)
			tactics.Move = Tactics.MoveFor(run);
		if (Knows("claustrophobic") || Knows("kickback") && race.Surface == Surface.Dirt)
			tactics.Path = PathCall.StayClear;
		_e.SetTactics(horse.Id, tactics);

		bool Knows(string quirk) => horse.Quirks.Contains(quirk) && horse.Known.KnowsQuirk(quirk);
	}

	// ---- Money and horses ----

	private void SellIfShort()
	{
		while (S.Money < 0 && S.MyHorses.Count(h => !h.Off) > 1)
		{
			var worst = S.MyHorses.Where(h => !h.Off).OrderBy(h => Figures.Value(h) > -S.Money ? 0 : 1).ThenBy(Outlay).First();
			if (_e.Sell(worst.Id) != null)
				return;
		}
	}

	/// <summary>What a horse is worth to this barn: what it can win, not what it would fetch.</summary>
	private double Outlay(Horse horse)
	{
		var known = Advice.Now(horse);
		var best = Figures.Trips.Max(f => Figures.Rating(known, f));
		if (horse.Age <= 3)
			best += (Figures.Trips.Max(f => Figures.Rating(Advice.Ceiling(horse), f)) - best) * 0.35;
		return best;
	}

	/// <summary>
	/// Buys what improves the barn: into an empty stall, or in place of its weakest horse. A price is fair when the horse
	/// should win back about that much.
	/// </summary>
	private void Shop()
	{
		if (S.Week > 20 || plan.Buys <= 0)
			return;
		var full = S.MyHorses.Count() >= plan.Horses || !_e.HasStall;
		var weakest = S.MyHorses.Where(h => !h.Off && S.EnteredIn(h.Id) == null).OrderBy(Outlay).FirstOrDefault();
		if (full && (weakest == null || S.MyHorses.Count() < 2))
			return;
		var floor = full ? Outlay(weakest) + 3 : 50;
		var purse = S.Money - plan.Reserve + (full ? _e.SalePrice(weakest) : 0);
		var generous = 0.85 + 0.45 * plan.Buys + (S.Money > 5 * plan.Reserve ? 0.2 : 0);
		foreach (var sale in S.Market.OrderByDescending(m => Outlay(S.Horse(m.Horse))).ToList())
		{
			var horse = S.Horse(sale.Horse);
			// Nobody buys an unraced horse without a look at it first.
			if (sale.Price <= purse && sale.Price > 15000 && horse.Known.Now[0].Sigma > 6 && Outlay(horse) > floor - 4 && S.Money > plan.Reserve + 3000)
				_e.Inspect(sale.Horse);
			var level = Outlay(horse);
			if (level < floor || sale.Price > purse || Figures.PriceOf(level - 1) * generous * (horse.Age <= 3 ? Like("young") : 1) < sale.Price)
				continue;
			if (full && _e.Sell(weakest.Id) != null)
				return;
			_e.Buy(sale.Horse);
			return;
		}
		if (plan.Claims <= 0 || full)
			return;
		foreach (var race in S.ThisWeek.Where(r => r.ForSale))
			foreach (var entry in race.Entries.ToList())
			{
				var horse = S.Horse(entry.Horse);
				if (horse.Stable == SeasonState.Mine || S.Money - race.Tag < plan.Reserve || Outlay(horse) < floor)
					continue;
				if (Figures.PriceOf(Outlay(horse) - 1) * (0.75 + 0.35 * plan.Claims) > race.Tag && _rng.Chance(0.3 + 0.6 * plan.Claims) && _e.PlaceClaim(race.Id, horse.Id) == null)
					return;
			}
	}

	// ---- Between weeks ----

	private void TakeCard()
	{
		if (plan.Careless)
		{
			_e.TakeCard(_rng.Pick(S.Offer));
			return;
		}
		var size = _e.Deck.Count();
		var best = S.Offer.Select(id => (id, Worth: CardWorth(_e.Content.Card(id)))).MaxBy(x => x.Worth);
		if (best.Worth > 3 + size * 0.12)
			_e.TakeCard(best.id);
		else
			_e.SkipCard();
	}

	private double CardWorth(CardDef card)
	{
		var worth = card.Rarity switch { Rarity.Rare => 7.0, Rarity.Uncommon => 5.6, _ => 4.4 };
		worth += card.Themes.Count(t => plan.Themes.Contains(t)) * 1.6;
		worth -= _e.Deck.Count(c => c.Def == card.Id) * 1.2;
		if (card.Family == CardFamily.Care && _e.Deck.Count(c => _e.Content.Card(c.Def).Family == CardFamily.Care) > 4)
			worth -= 2;
		return worth;
	}

	private void Break()
	{
		if (!plan.Careless)
			while (S.Staff.Count < SeasonEngine.MostStaff && S.Applicants.Count > 0)
			{
				var pick = S.Applicants.OrderBy(a => Array.IndexOf(plan.Staff, a.Def) is >= 0 and var i ? i : 9).First();
				var weekly = S.Staff.Sum(m => _e.Content.StaffMember(m.Def).Wage) + _e.Content.StaffMember(pick.Def).Wage + SeasonEngine.Upkeep * S.MyHorses.Count();
				if (S.Money < weekly * 6 || _e.Hire(pick.Def) != null)
					break;
			}
		foreach (var card in _e.Deck.Where(c => !c.Refined).OrderByDescending(c => CardWorth(_e.Content.Card(c.Def))).ToList())
			if (_e.RefineCost > Math.Max(0, S.Money - plan.Reserve * 3) || _e.Refine(card.Id) != null)
				break;
		foreach (var card in _e.Deck.Where(c => !c.Refined && _e.Content.Card(c.Def).Rarity == Rarity.Starter && _e.Content.Card(c.Def).Family is not CardFamily.Care && !_e.Content.Card(c.Def).Themes.Contains("staff")).Take(2).ToList())
			_e.Remove(card.Id);
		while (S.MyHorses.Count() > S.Stalls)
		{
			var worst = S.MyHorses.OrderBy(h => h.Off ? 1 : 0).ThenBy(Outlay).First();
			if (_e.Sell(worst.Id) != null)
				break;
		}
	}
}
