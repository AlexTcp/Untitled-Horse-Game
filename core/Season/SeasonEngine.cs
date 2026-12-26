using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Training;

namespace HorseGame.Core.Season;

/// <summary>What the player chose on the way in.</summary>
public sealed class SeasonOptions
{
	public ulong Seed { get; set; } = 1;
	public string Barn { get; set; } = "homebred";
	public int Class { get; set; } = 1;
	public string StableName { get; set; } = "";
	public string TrainerName { get; set; } = "";
	public Silks Silks { get; set; }
}

/// <summary>
/// The rules of a season. Every change to a <see cref="SeasonState"/> goes through here: screens, bots and tests all
/// call the same commands. A command that is not allowed says why and changes nothing.
///
/// This file: starting a season and turning the week. Training, entries, race day and the end are in the other parts.
/// </summary>
public sealed partial class SeasonEngine
{
	public const int HandSize = 5;
	public const int SetsAWeek = 4;
	public const int Upkeep = 750;

	public SeasonState S { get; }
	public GameContent Content { get; }
	private readonly HorseMaker _maker;

	private SeasonEngine(GameContent content, SeasonState state)
	{
		Content = content;
		S = state;
		_maker = new HorseMaker(content);
		_maker.Reserve(state.Horses.Select(h => h.Name));
	}

	/// <summary>Goes on with a saved season. A race day that was broken off is brought back to where it was.</summary>
	public static SeasonEngine Resume(GameContent content, SeasonState state)
	{
		var engine = new SeasonEngine(content, state);
		var ran = state.Ran.ToList();
		state.Ran.Clear();
		if (ran.Count == 0)
			return engine;
		engine.KeepsMorning = true;
		foreach (var race in ran)
			engine.Run(race);
		return engine;
	}

	/// <summary>Makes the racing world, runs its winter so that everyone has a record, and opens week 1.</summary>
	public static SeasonEngine Start(GameContent content, SeasonOptions options)
	{
		var engine = new SeasonEngine(content, new SeasonState { Seed = options.Seed, Barn = options.Barn, Class = options.Class });
		engine.MakeWorld(options);
		engine.RunWinter();
		engine.OpenSeason();
		return engine;
	}

	/// <summary>
	/// Which horses will stand in a barn when its season opens: the number of the season and the barn decide that alone. For
	/// whoever is still choosing, so only what can be seen of them.
	/// </summary>
	public static List<(int Id, string Name, HorseLook Look)> HorsesOf(GameContent content, string barn, ulong seed)
	{
		var engine = new SeasonEngine(content, new SeasonState { Seed = seed, Barn = barn });
		engine.MakeMine();
		return [.. engine.S.Horses.Select(h => (h.Id, h.Name, h.Look))];
	}

	/// <summary>One of the season's random streams.</summary>
	private Rng Stream(string name) => Rng.Stream(S.Seed, name);

	private BarnDef Barn => Content.Barns.Find(b => b.Id == S.Barn);

	/// <summary>A standing effect: the starting barn's gift and everyone on the payroll.</summary>
	public double Perk(string name)
	{
		var sum = Barn.Perks.GetValueOrDefault(name);
		foreach (var member in S.Staff)
			sum += Content.StaffMember(member.Def).Perks.GetValueOrDefault(name);
		return sum;
	}

	private BarnHelp Help => new(Perk);

	// ---- The world ----

	private void MakeWorld(SeasonOptions options)
	{
		var barn = Barn;
		S.Money = barn.Money;
		S.Stalls = barn.Stalls;
		S.Stables.Add(new Stable
		{
			Id = SeasonState.Mine, Name = options.StableName != "" ? options.StableName : barn.Name, Trainer = options.TrainerName != "" ? options.TrainerName : "You",
			Silks = options.Silks ?? barn.Silks,
		});
		foreach (var def in Content.Trainers)
			S.Stables.Add(new Stable { Id = S.Stables.Count, Def = def.Id, Name = def.Stable, Trainer = def.Trainer, Silks = def.Silks, Small = def.Small });

		var rng = MakeMine();
		var harder = (S.Class - 1) * 1.5 - 0.7;
		foreach (var stable in S.Stables.Skip(1))
		{
			var def = Rivals.Def(S, Content, stable.Id);
			for (var i = 0; i < def.Horses; i++)
			{
				var star = i < def.Stars + (S.Class >= 4 && def.Stars > 0 ? 1 : S.Class == 1 && def.Stars > 1 ? -1 : 0);
				// The better barns bring more good horses to town as you move up a class.
				var level = star ? rng.Range(78, 86) + harder : Math.Clamp(rng.Normal(def.Level + harder, def.Spread), 40, 79 + harder);
				AddRival(rng, stable.Id, level, star);
			}
		}
	}

	/// <summary>The horses of the starting barn. The rest of the world comes out of the same stream after them.</summary>
	private Rng MakeMine()
	{
		var rng = Stream("world");
		foreach (var plan in Barn.Horses)
			AddMine(rng, plan);
		return rng;
	}

	private int DrawAge(Rng rng, TrainerDef def)
	{
		var young = def?.Likes.GetValueOrDefault("young", 1) ?? 1;
		var old = def?.Likes.GetValueOrDefault("old", 1) ?? 1;
		return rng.Pick<(int Age, double Weight)>([(2, 21 * young / (old * old)), (3, 34 * Math.Sqrt(young) / old), (4, 25 / Math.Sqrt(young)), (5, 15 * old / young), (6, 8 * old / young), (7, 4 * old / young)], a => a.Weight).Age;
	}

	private Horse AddRival(Rng rng, int stable, double level, bool star, int age = 0, Sex? sex = null)
	{
		var def = Rivals.Def(S, Content, stable);
		var likes = def?.Likes ?? [];
		var tilt = 0.0;
		tilt += likes.GetValueOrDefault("sprint", 1) > 1.3 ? 7 : 0;
		tilt -= likes.GetValueOrDefault("route", 1) > 1.3 ? 6 : 0;
		var order = new HorseOrder
		{
			Age = age > 0 ? age : DrawAge(rng, def), Level = level, Tilt = tilt, Week = Math.Max(1, S.Week), Star = star, Sex = sex,
			Surface = likes.GetValueOrDefault("Turf", 1) > 1.4 && rng.Chance(0.62) ? Racing.Surface.Turf : likes.GetValueOrDefault("Synthetic", 1) > 1.4 && rng.Chance(0.75) ? Racing.Surface.Synthetic : null,
			Front = likes.GetValueOrDefault("speed", 1) > 1.3 && rng.Chance(0.6),
		};
		var horse = _maker.Make(rng, order);
		horse.Id = S.NextHorse++;
		horse.Stable = stable;
		horse.Before = PastCareer(rng, horse, level);
		horse.Seen = ["Dirt"];
		S.Horses.Add(horse);
		return horse;
	}

	private void AddMine(Rng rng, BarnHorseDef plan)
	{
		var horse = _maker.Make(rng, new HorseOrder
		{
			Age = plan.Age, Level = plan.Level, Tilt = plan.Tilt, TiltSpread = 2.5, Surface = plan.Surface, Growth = plan.Growth, Temperament = plan.Temperament,
			Star = plan.Kind == "star", Front = plan.Kind == "front", Promise = 1.5,
		});
		horse.Id = S.NextHorse++;
		horse.Stable = SeasonState.Mine;
		horse.Origin = plan.Origin;
		horse.Seen = ["Dirt"];
		if (plan.Raced)
			horse.Before = PastCareer(rng, horse, plan.Level);
		// The better the barn knows a horse, the closer and tighter its first estimates.
		var noise = Num.Lerp(12, 3.5, plan.Known);
		for (var i = 0; i < 5; i++)
		{
			horse.Known.Now[i] = new Estimate(Num.Lerp(54, plan.Level - 3, 0.5), 11);
			horse.Known.Ceiling[i] = new Estimate(plan.Level + 4, 12);
			horse.Known.Now[i].Read(rng.Normal(horse.Now[i], noise), noise);
			horse.Known.Ceiling[i].Read(rng.Normal(horse.Ceiling[i], noise * 1.6), noise * 1.6);
			Effects.Order(horse.Known, i);
		}
		horse.Known.Temper = plan.Known * 1.4;
		foreach (var quirk in horse.Quirks)
			horse.Known.Quirks[quirk] = rng.Range(0, plan.Known * 1.5);
		if (plan.Surface is Racing.Surface.Turf)
			horse.Known.Turf.Read(horse.Turf, 0.2);
		S.Horses.Add(horse);
	}

	/// <summary>Seasons before this one, in totals: believable for the horse's age and class.</summary>
	private static CareerTotals PastCareer(Rng rng, Horse horse, double level)
	{
		var career = new CareerTotals();
		if (horse.Age <= 2)
			return career;
		var seasons = horse.Age - 2;
		var maiden = rng.Chance(horse.Age switch { 3 => 0.60, 4 => 0.16, 5 => 0.05, _ => 0.02 });
		career.Starts = horse.Age == 3 ? rng.Int(0, 5) : rng.Int(3, 7) + (seasons - 1) * rng.Int(4, 9);
		if (maiden)
		{
			career.Seconds = Math.Min(career.Starts, rng.Int(0, 3));
			career.Earnings = career.Starts * rng.Int(900, 3200);
			return career;
		}
		career.Starts = Math.Max(career.Starts, 1 + seasons * 2);
		career.OpenWins = level switch
		{
			>= 74 => rng.Int(2, 4),
			>= 68 => rng.Int(1, 3),
			>= 62 => rng.Int(0, 2),
			_ => rng.Chance(0.12) ? 1 : 0,
		};
		if (horse.Age == 3)
			career.OpenWins = Math.Min(career.OpenWins, 1);
		career.Wins = Math.Min(career.Starts, 1 + career.OpenWins + (int)(career.Starts * rng.Range(0.02, 0.13)));
		var rest = career.Starts - career.Wins;
		career.Seconds = (int)(rest * rng.Range(0.08, 0.24));
		career.Thirds = (int)(rest * rng.Range(0.08, 0.22));
		career.StakesWins = level >= 80 && horse.Age >= 4 ? Math.Min(career.OpenWins, rng.Int(0, 3)) : 0;
		var purse = Figures.PriceOf(level) * 0.9;
		career.Earnings = (int)(career.Wins * purse * 0.6 + career.Seconds * purse * 0.2 + career.Thirds * purse * 0.1) / 10 * 10;
		return career;
	}

	/// <summary>
	/// Ten weeks of winter racing before the season, run in the same simulator with everyone, the player's raced horses
	/// included, in rivals' hands. It gives every horse real past performances and lets each find its level.
	/// </summary>
	private void RunWinter()
	{
		var meet = Content.Meets[0];
		for (var week = meet.FirstWeek; week <= meet.LastWeek; week++)
		{
			S.Week = week;
			foreach (var horse in S.Horses)
			{
				Condition.PassWeek(horse);
				Heal(horse);
			}
			var rng = Stream($"winter:{week}");
			BookWriter.Write(S, Content, week);
			Rivals.Enter(S, Content, week, rng, everyone: true);
			TrainRivals(rng, everyone: true);
			var wet = RollWeather(rng, Content.Track(meet.Track).Rain);
			foreach (var race in S.Book.Where(r => r.Week == week).ToList())
			{
				if (race.Entries.Count < RaceCard.FewestRunners)
					continue;
				DrawPosts(race);
				Rivals.NameRiders(S, Content, race, rng);
				if (week < 0)
					Rivals.Claims(S, Content, race, rng);
				race.Claims.RemoveAll(c => S.Horse(c.Horse).Stable == SeasonState.Mine);
				RunRace(race, Ground.Of(race.Surface, wet), record: false);
				SettleClaims(race, rng);
			}
			S.Book.RemoveAll(r => r.Week == week);
		}
	}

	private void OpenSeason()
	{
		foreach (var stable in S.Stables)
		{
			stable.Reputation = stable.Starts = stable.Wins = stable.Seconds = stable.Thirds = stable.Earnings = stable.StakesWins = 0;
			stable.OpenMeet();
		}
		var rng = Stream("opening");
		foreach (var horse in S.Horses)
		{
			horse.Setback = null;
			horse.Watch = false;
			horse.Freshness = Math.Max(horse.Freshness, rng.Range(76, 96));
			horse.Raced = 0;
			if (horse.Stable != SeasonState.Mine)
				continue;
			horse.Fitness = rng.Range(56, 72);
			horse.Edge = rng.Range(24, 40);
			horse.Routine = Routine.Gallops;
			horse.JailTag = horse.JailUntil = 0;
		}
		S.Week = 1;
		foreach (var horse in S.Horses)
			RunElsewhere(horse);
		S.Results.Clear();
		S.News.Clear();
		foreach (var id in Barn.Deck)
			S.Draw.Add(new Card { Id = S.NextCard++, Def = id });
		Stream("deck:first").Shuffle(S.Draw);
		S.Week = 0;
		BeginWeek();
	}

	// ---- The week ----

	private void BeginWeek()
	{
		S.Week++;
		S.Phase = Phase.Planning;
		var rng = Stream($"week:{S.Week}");
		var meet = Content.Meet(S.Week);
		if (S.Week == meet.FirstWeek)
			Say("barn", $"Opening day at {Content.Track(meet.Track).Name}. {Content.Track(meet.Track).About} The horsemen's sale is on this week.");

		foreach (var horse in S.Horses)
			Overnight(horse, rng);
		if (S.Week > 1)
			PayTheWeek();

		for (var week = S.Week; week <= S.Week + BookWriter.Ahead; week++)
			BookWriter.Write(S, Content, week);
		TrainRivals(rng, everyone: false);
		var entries = Stream($"entries:{S.Week}");
		Rivals.Enter(S, Content, S.Week, entries);
		foreach (var race in S.ThisWeek.ToList())
			FillField(race, entries);
		FillMarket(rng);

		S.Rail = Stream($"rail:{S.Week}").Next() switch { < 0.2 => RaceTuning.QuickRail, < 0.4 => RaceTuning.DeepRail, _ => RaceTuning.FairRail };
		S.RainChance = Num.Clamp01(Content.Track(meet.Track).Rain * rng.Range(0.2, 1.9));
		S.ClaimDiscount = 0;
		S.CoughRisk = 0;
		S.RiderGoodwill = 0;
		S.ClaimLookUsed = false;
		S.Scouted.Clear();
		S.Log.Clear();
		S.Offer.Clear();
		S.Sets = SetsAWeek + (int)Perk("sets");
		S.Freelance = 0;
		DrawCards(HandSize);
		RollEvent();
	}

	/// <summary>The turn of the week for one horse: edge fades, it grows a little, and problems heal.</summary>
	private void Overnight(Horse horse, Rng rng)
	{
		Condition.PassWeek(horse);
		Array.Clear(horse.GainedLately);
		Development.Grow(horse, S.Week, rng);
		horse.NextRace.Remove("home");
		if (Heal(horse) && horse.Stable == SeasonState.Mine)
			Say("vet", $"{horse.Name} jogged sound for the vet and is back in work.", horse.Id);
		if (horse.Stable != SeasonState.Mine)
		{
			horse.Watch = false;
			return;
		}
		horse.WeeksHere++;
		foreach (var note in Effects.Study(horse, 0.10 * (1 + Perk("nature")), "barn", Content))
			Remark(horse, "Groom", note);
		// The vet looks at everyone on Monday. A tired horse may be told to take it easy.
		horse.Watch = !horse.Off && rng.Chance(Condition.Risk(horse, 0.9, Content) * (1 + Perk("risk")) - 0.004);
		if (horse.Watch)
			Say("vet", $"The vet has put {horse.Name} on the list: an easy week, no work and no race.", horse.Id);
	}

	/// <summary>A week off work. True when the horse is sound again. What was found on Saturday starts counting on Monday.</summary>
	private static bool Heal(Horse horse)
	{
		if (horse.Setback == null)
			return false;
		if (horse.Setback.New)
			horse.Setback.New = false;
		else if (--horse.Setback.Weeks <= 0)
			horse.Setback = null;
		return horse.Setback == null;
	}

	private void TrainRivals(Rng rng, bool everyone)
	{
		foreach (var horse in S.Horses)
			if (everyone || horse.Stable != SeasonState.Mine)
				Rivals.Train(horse, Rivals.Def(S, Content, horse.Stable), S.Week, S.EnteredIn(horse.Id) != null, rng, Content);
	}

	private void PayTheWeek()
	{
		var horses = S.MyHorses.Count();
		Pay("Feed, stalls and grooms", -Upkeep * horses);
		// Whoever starts today had this week's wages when they were hired.
		var wages = S.Staff.Where(m => m.Since != S.Week).Sum(m => Content.StaffMember(m.Def).Wage);
		if (wages > 0)
			Pay("Wages", -wages);
	}

	/// <summary>Moves money and writes it in the books.</summary>
	private void Pay(string what, int amount)
	{
		if (amount == 0)
			return;
		S.Money += amount;
		var books = S.Books.Find(b => b.Week == S.Week);
		if (books == null)
			S.Books.Add(books = new WeekBooks { Week = S.Week });
		var item = books.Items.Find(i => i.What == what);
		if (item == null)
			books.Items.Add(new WeekBooks.Item { What = what, Amount = amount });
		else
			item.Amount += amount;
	}

	private void Say(string kind, string text, int horse = 0)
	{
		S.News.Add(new News { Week = S.Week, Kind = kind, Text = text, Horse = horse });
		if (S.News.Count > 160)
			S.News.RemoveAt(0);
	}

	private void Remark(Horse horse, string who, string text) => horse.Known.Say(S.Week, who, text);

	/// <summary>0 dry to 3 soaking.</summary>
	private static int RollWeather(Rng rng, double chance) => !rng.Chance(chance) ? 0 : rng.Chance(0.40) ? 1 : rng.Chance(0.6) ? 2 : 3;
}
