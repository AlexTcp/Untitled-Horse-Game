using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Training;

namespace HorseGame.Core.Season;

/// <summary>A race that has been run, with everything a screen needs to show and explain it.</summary>
public sealed class RaceOutcome
{
	public RaceCard Race;
	public Going Going;
	public RaceResult Result;

	/// <summary>Only when it was asked for: every frame of the race.</summary>
	public RaceRecording Recording;

	/// <summary>One line per runner, in order of finish: the same lines that go into past performances.</summary>
	public List<RaceLine> Lines = [];

	/// <summary>Why your horses finished where they did.</summary>
	public List<RaceReview> Reviews = [];
	public Dictionary<int, int> Earned = [];
}

public sealed partial class SeasonEngine
{
	/// <summary>Shares of the purse for the first five.</summary>
	private static readonly double[] Shares = [0.60, 0.20, 0.10, 0.06, 0.04];

	/// <summary>Results of this week's races, by race id. Not saved: they can be run again from the same state.</summary>
	public Dictionary<int, RaceOutcome> Outcomes { get; } = [];

	/// <summary>
	/// Set for a season somebody plays and saves. A race that has been run then stays run: see <see cref="Document"/>. Bots
	/// do without, because writing the morning down takes longer than running a race.
	/// </summary>
	public bool KeepsMorning { get; set; }

	private readonly List<int> _ran = [];
	private string _morning;

	/// <summary>
	/// The season as it should be saved now. In the middle of race day that is the morning, the orders given since and the
	/// races already run: small, and it brings back the recordings and reviews too, because a race run again is the same race.
	/// </summary>
	public SeasonState Document()
	{
		if (S.Phase != Phase.RaceDay || _ran.Count == 0 || _morning == null)
			return S;
		var morning = Saves.Read(_morning);
		morning.Ran = [.. _ran];
		foreach (var race in S.ThisWeek)
			foreach (var entry in race.Entries.Where(e => Mine(e.Horse) != null))
				if (morning.Race(race.Id).Entries.Find(e => e.Horse == entry.Horse) is { } then)
					then.Tactics = entry.Tactics;
		return morning;
	}

	/// <summary>1 on an ordinary day to 3 on Cup Day: how much there is to be nervous about.</summary>
	public static int Occasion(RaceCard race) => race.Cup ? 3 : race.Type == RaceType.Stakes ? 2 : 1;

	public Going GoingFor(RaceCard race) => Ground.Of(race.Surface, S.Wet);

	/// <summary>Depth of the rail path for a race this week. Synthetic tracks ride the same all over.</summary>
	public double RailFor(RaceCard race) => race.Surface == Surface.Synthetic ? 0.016 : race.Week == S.Week ? S.Rail : RaceTuning.FairRail;

	/// <summary>Closes entries and starts the racing day. Planning is over for this week.</summary>
	public string GoRacing()
	{
		if (S.Phase != Phase.Planning)
			return "Already racing";
		if (S.Event is { Choice: < 0 })
			return "Something needs your attention first";
		var rng = Stream($"raceday:{S.Week}");
		foreach (var horse in S.MyHorses.ToList())
		{
			Condition.Apply(horse, RoutineChange(horse, horse.Routine));
			if (S.EnteredIn(horse.Id) is not { } race)
				continue;
			RaceMorning(horse, horse);
			var fee = EntryCost(horse, race);
			if (horse.Freshness >= Condition.FitToRun && !CannotPay(fee))
			{
				Pay("Entry fees", -fee);
				continue;
			}
			race.Entries.RemoveAll(e => e.Horse == horse.Id);
			Say("vet", horse.Freshness < Condition.FitToRun
				? $"The vet looked at {horse.Name} on Saturday morning and said no: too tired to race."
				: $"The fee for {horse.Name} could not be paid. Scratched.", horse.Id);
		}
		S.Wet = RollWeather(rng, S.RainChance);
		foreach (var race in S.ThisWeek.ToList())
		{
			DrawPosts(race);
			Rivals.NameRiders(S, Content, race, rng);
			Rivals.Claims(S, Content, race, rng);
		}
		S.Discard.AddRange(S.Spent);
		S.Discard.AddRange(S.Hand);
		S.Spent.Clear();
		S.Hand.Clear();
		Outcomes.Clear();
		_ran.Clear();
		_morning = null;
		S.Phase = Phase.RaceDay;
		return null;
	}

	/// <summary>A horse pointed at a race gets there if it has waited for the week that was named.</summary>
	private bool Pointed(Horse horse) => horse.PointedAt > 0 && (S.Week == horse.PointedAt || horse.NextRace.GetValueOrDefault("window") >= 3 && S.Week == horse.PointedAt + 1);

	/// <summary>A race that would not fill gets a horse or two shipped in from other tracks. They stay for the meet.</summary>
	private void FillField(RaceCard race, Rng rng)
	{
		var small = S.Stables.Where(s => s.Small).ToList();
		for (var tries = 0; race.Entries.Count < RaceCard.FewestRunners && tries < 30; tries++)
		{
			var age = race.Ages switch { "2yo" => 2, "3yo" => 3, "4up" => rng.Int(4, 7), _ => rng.Int(3, 7) };
			var horse = AddRival(rng, rng.Pick(small).Id, Math.Clamp(Figures.ClassPar(race) + rng.Normal(-3, 3), 38, 86), star: false, age, race.Fillies ? Sex.Female : null);
			if (race.Maiden)
				horse.Before = new CareerTotals { Starts = age == 2 ? 0 : rng.Int(0, 6) };
			else if (Conditions.Bar(horse, race) != null)
				horse.Before = new CareerTotals { Starts = rng.Int(5, 14), Wins = 1, Seconds = 1, Thirds = 2, Earnings = race.Purse / 2 };
			horse.Freshness = 88;
			horse.Fitness = 74;
			horse.Edge = 56;
			horse.Seen.Add(race.Track);
			horse.Seen.Add(race.Surface.ToString());
			race.Entries.Add(new Entry { Horse = horse.Id, Weight = Conditions.Weight(horse, race) });
		}
	}

	private void DrawPosts(RaceCard race)
	{
		Stream($"posts:{race.Id}").Shuffle(race.Entries);
		for (var i = 0; i < race.Entries.Count; i++)
			race.Entries[i].Post = i + 1;
	}

	/// <summary>Runs one of today's races, once. Asking again returns the same outcome.</summary>
	public RaceOutcome Run(int raceId, bool record = true)
	{
		if (Outcomes.TryGetValue(raceId, out var done))
			return done;
		var race = S.Race(raceId);
		if (S.Phase != Phase.RaceDay || race == null || race.Week != S.Week || race.Run)
			throw new InvalidOperationException("that race is not being run today");
		if (KeepsMorning && _ran.Count == 0)
			_morning = Saves.Write(S);
		_ran.Add(raceId);
		var outcome = RunRace(race, GoingFor(race), record);
		SettleClaims(race, Stream($"claims:{race.Id}"));
		Outcomes[raceId] = outcome;
		return outcome;
	}

	/// <summary>The race as the simulation will run it. The same card and state always give the same setup.</summary>
	private (RaceSetup Setup, List<double> Days) SetUp(RaceCard race, Going going)
	{
		var course = Content.Track(race.Track).Courses.First(c => c.Surface == race.Surface).Build();
		var setup = new RaceSetup { Path = new RacePath(course, race.Furlongs), Going = going, Seed = Rng.Derive(S.Seed, $"race:{race.Id}"), RailDepth = RailFor(race) };
		var days = new List<double>();
		foreach (var entry in race.Entries.OrderBy(e => e.Post))
		{
			var horse = S.Horse(entry.Horse);
			var day = Preparation.Day(Stream($"day:{race.Id}:{horse.Id}"), horse);
			days.Add(day);
			var jockey = Content.Jockeys[entry.Jockey];
			var weight = entry.Weight - jockey.Allowance;
			var profile = Preparation.Profile(Content, horse, race, going, weight, day, Occasion(race));
			var mine = horse.Stable == SeasonState.Mine;
			if (mine)
				profile.GateDelay -= Perk("gateStart") * 0.004;
			setup.Entrants.Add(new Entrant
			{
				HorseId = horse.Id, Name = horse.Name, Profile = profile, Jockey = new JockeySkill(jockey.Tactics, jockey.Hands, jockey.Drive), Tactics = entry.Tactics,
				Partnership = Preparation.Partnership(horse, entry.Jockey, mine ? Perk("partner") : 0),
			});
		}
		return (setup, days);
	}

	private RaceOutcome RunRace(RaceCard race, Going going, bool record)
	{
		var (setup, days) = SetUp(race, going);
		var outcome = new RaceOutcome { Race = race, Going = going };
		if (record)
			(outcome.Result, outcome.Recording) = RaceSim.RunRecorded(setup);
		else
			outcome.Result = RaceSim.Run(setup);
		race.Run = true;
		var result = outcome.Result;
		var winner = result.Runners[0].Entrant.Name;
		var second = result.Runners.Count > 1 ? result.Runners[1].Entrant.Name : "";
		var field = race.Entries.Select(e => S.Horse(e.Horse)).ToList();
		foreach (var runner in result.Runners)
		{
			var horse = S.Horse(runner.Entrant.HorseId);
			var entry = race.Entries.Find(e => e.Horse == horse.Id);
			if (horse.Stable == SeasonState.Mine && race.Week >= 1)
				outcome.Reviews.Add(Reviews.Of(Content, horse, race, going, setup.RailDepth, entry.Weight - Content.Jockeys[entry.Jockey].Allowance, days[entry.Post - 1], Occasion(race), result, runner));
			var line = new RaceLine
			{
				Week = race.Week, Track = Content.Track(race.Track).Code, Race = race.Number, Class = Conditions.Short(race), RaceName = race.Name, Stakes = race.Type == RaceType.Stakes,
				CountsOpen = race.Type is RaceType.Allowance1 or RaceType.Allowance2 or RaceType.Stakes || race.Type == RaceType.OptionalClaiming && !entry.ForTag,
				Surface = race.Surface, Going = going, Furlongs = race.Furlongs, Field = result.Runners.Count, Post = entry.Post, Finish = runner.Position, Behind = Math.Round(runner.Behind, 2),
				Places = [.. runner.Calls.Select(c => c.Position)], Margins = [.. runner.Calls.Select(c => Math.Round(c.Behind, 1))], Time = Math.Round(runner.Time, 2), WinningTime = Math.Round(result.FinalTime, 2),
				Figure = (int)Math.Clamp(Math.Round(Figures.Of(runner.Time, result.Path, going)), 1, 120), Jockey = Content.Jockeys[entry.Jockey].Name, Weight = entry.Weight - Content.Jockeys[entry.Jockey].Allowance,
				Tag = race.ForSale || entry.ForTag ? race.Tag : 0, Blinkers = horse.Blinkers, Winner = winner, Second = second, StableWas = horse.Stable,
				Note = Reviews.Note(runner, result),
			};
			line.Earned = Reward(race, horse, runner.Position, result.Runners.Count);
			outcome.Earned[horse.Id] = line.Earned;
			AfterRace(race, horse, entry, runner, line, outcome);
			horse.Lines.Add(line);
			outcome.Lines.Add(line);
		}
		foreach (var horse in field)
			horse.Seen.UnionWith([race.Track, race.Surface.ToString()]);
		Record(race, outcome);
		return outcome;
	}

	/// <summary>Pays a runner's stable, and its reputation. Returns what the horse earned.</summary>
	private int Reward(RaceCard race, Horse horse, int position, int field)
	{
		var earned = position <= Shares.Length ? (int)Math.Round(race.Purse * Shares[position - 1]) : 0;
		var stable = S.Stables[horse.Stable];
		stable.Starts++;
		stable.Earnings += earned;
		if (position == 1)
			stable.Wins++;
		else if (position == 2)
			stable.Seconds++;
		else if (position == 3)
			stable.Thirds++;
		if (position == 1 && race.Type == RaceType.Stakes)
			stable.StakesWins++;
		if (field >= FullField)
		{
			stable.MeetWins += position == 1 ? 1 : 0;
			stable.MeetSeconds += position == 2 ? 1 : 0;
			stable.MeetThirds += position == 3 ? 1 : 0;
			Credit(stable, Points(race, position));
		}
		if (horse.Stable != SeasonState.Mine || race.Week < 1)
			return earned;
		Pay("Purses", earned);
		// The jockey: a tenth of a win, a twentieth of second and third, otherwise a flat fee.
		var riding = position switch { 1 => earned / 10, 2 or 3 => earned / 20, _ => 0 };
		Pay("Jockeys", -Math.Max(110, riding));
		return earned;
	}

	private static void Credit(Stable stable, int points)
	{
		stable.Points = Math.Max(0, stable.Points + points);
		stable.Reputation = Math.Max(0, stable.Reputation + points);
	}

	/// <summary>Races smaller than this count neither for the title nor with the racing office.</summary>
	private const int FullField = 4;

	/// <summary>Standing for a finish. A win by class, then shares of it.</summary>
	public static int Points(RaceCard race, int position)
	{
		var win = race.Type switch
		{
			RaceType.MaidenClaiming => 3,
			RaceType.Claiming => race.Tag >= 40000 ? 5 : race.Tag >= 20000 ? 4 : 3,
			RaceType.MaidenSpecial => 6,
			RaceType.Allowance1 => 6,
			RaceType.Allowance2 => 8,
			RaceType.OptionalClaiming => 8,
			_ => race.Cup ? 25 : race.Grade switch { 1 => 18, 2 => 15, 3 => 12, _ => 10 },
		};
		return position switch { 1 => win, 2 => (int)Math.Round(win * 0.4), 3 => (int)Math.Round(win * 0.2), 4 => race.Type == RaceType.Stakes ? 1 : 0, _ => 0 };
	}

	/// <summary>What the race takes out of a horse, what it teaches, and what everybody learns about it.</summary>
	private void AfterRace(RaceCard race, Horse horse, Entry entry, RunnerResult runner, RaceLine line, RaceOutcome outcome)
	{
		var rng = Stream($"after:{race.Id}:{horse.Id}");
		var known = horse.Known;
		var starts = horse.Career().Starts;
		var hard = 1 - Num.Share(runner.Behind, 3, 16) * 0.35; // a horse beaten a long way was not asked for everything
		var taken = (20 + race.Furlongs * 1.6) * hard * (runner.Position <= 2 && runner.Behind < 1 ? 1.08 : 1);
		var riskBefore = Condition.Risk(horse, 1.25, Content) * (horse.Stable == SeasonState.Mine ? Math.Max(0.1, 1 + Perk("risk")) : 1);
		Condition.Apply(horse, Condition.For(horse, new Condition.Change(5, -taken, 8), Content));
		Development.Learn(horse, starts);
		horse.Riders[entry.Jockey] = horse.Riders.GetValueOrDefault(entry.Jockey) + 1;
		horse.NextRace.Clear();
		horse.PointedAt = 0;
		if (race.Week >= 1 && rng.Chance(riskBefore))
		{
			horse.Setback = Condition.Problem(rng);
			horse.Setback.New = true;
			if (horse.Stable == SeasonState.Mine)
			{
				horse.Setback.Weeks = Math.Max(1, horse.Setback.Weeks - (int)Perk("heal"));
				Say("vet", $"{horse.Name} came back with {horse.Setback.Name}: {(horse.Setback.Weeks == 1 ? "a week" : $"{horse.Setback.Weeks} weeks")} off.", horse.Id);
			}
		}

		// The figure says how fast the horse is over this trip. Your own barn knows what sort of trip it had.
		var mine = horse.Stable == SeasonState.Mine;
		var review = outcome.Reviews.Find(r => r.Horse == horse.Id);
		var share = Figures.SpeedShare(race.Furlongs);
		var read = mine && review != null ? review.CleanFigure : line.Figure + 1.0;
		var noise = mine ? 4.0 : 6.5;
		if (runner.Behind > 14)
			noise += 3;
		ReadFigure(known, share, read, noise);
		for (var i = 0; i < 5; i++)
			Effects.Order(known, i);
		if (line.Field > 3)
			known.Early.Read((line.Places[0] - 1.0) / (line.Field - 1), 0.20);
		if (!mine || race.Week < 1)
		{
			if (race.Week < 1 && mine)
				Effects.Study(horse, 0.12, "race", Content);
			return;
		}
		known.Now[(int)Attr.Gate].Read(rng.Normal(horse[Attr.Gate], 9), 9);
		known.Now[(int)Attr.Sense].Read(rng.Normal(horse[Attr.Sense], 8), 8);
		var (liking, estimate) = race.Surface switch { Surface.Turf => (horse.Turf, known.Turf), Surface.Synthetic => (horse.Synthetic, known.Synthetic), _ => (horse.Dirt, known.Dirt) };
		estimate.Read(rng.Normal(liking, 0.30), 0.30);
		if (Ground.Wetness(outcome.Going) > 0.3)
			known.Wet.Read(rng.Normal(horse.Wet, 0.30), 0.30);
		foreach (var note in Effects.Study(horse, 0.42, "race", Content))
			Remark(horse, Content.Jockeys[entry.Jockey].Name, note);
	}

	/// <summary>One figure tells something about Speed and Stamina together, by how much of each the trip asks for.</summary>
	private static void ReadFigure(Knowledge known, double share, double figure, double noise)
	{
		var speed = known.Now[(int)Attr.Speed];
		var stamina = known.Now[(int)Attr.Stamina];
		var expected = share * speed.Mean + (1 - share) * stamina.Mean;
		var vs = speed.Sigma * speed.Sigma;
		var vt = stamina.Sigma * stamina.Sigma;
		var total = share * share * vs + (1 - share) * (1 - share) * vt + noise * noise;
		var gs = share * vs / total;
		var gt = (1 - share) * vt / total;
		speed.Mean += gs * (figure - expected);
		stamina.Mean += gt * (figure - expected);
		speed.Sigma = Math.Sqrt(vs * (1 - gs * share));
		stamina.Sigma = Math.Sqrt(vt * (1 - gt * (1 - share)));
	}

	private void Record(RaceCard race, RaceOutcome outcome)
	{
		if (race.Week < 1)
			return;
		var runners = outcome.Result.Runners;
		var winner = S.Horse(runners[0].Entrant.HorseId);
		S.Results.Add(new PastRace
		{
			Week = race.Week, Number = race.Number, Track = race.Track, Title = Conditions.Title(race), Short = Conditions.Short(race), Purse = race.Purse, Time = Math.Round(outcome.Result.FinalTime, 2),
			Mine = race.Entries.Exists(e => S.Horse(e.Horse).Stable == SeasonState.Mine), Cup = race.Cup, Grade = race.Grade,
			Order = [.. runners.Select(r => r.Entrant.HorseId)], Names = [.. runners.Select(r => r.Entrant.Name)], Stables = [.. runners.Select(r => S.Horse(r.Entrant.HorseId).Stable)],
			Behind = [.. runners.Select(r => Math.Round(r.Behind, 2))],
		});
		if (race.Berth != "")
			S.Berths.Add($"{winner.Id}:{race.Berth}");
		var margin = runners.Count > 1 ? runners[1].Behind : 0;
		if (winner.Stable == SeasonState.Mine)
		{
			var jockey = Content.Jockeys[race.Entries.Find(e => e.Horse == winner.Id).Jockey].Name;
			S.Pictures.Add(new WinPicture
			{
				Week = race.Week, Horse = winner.Id, Name = winner.Name, Race = Conditions.Title(race), Jockey = jockey, Margin = margin, Earned = outcome.Earned[winner.Id],
				Track = Content.Track(race.Track).Name, Big = race.Type == RaceType.Stakes,
			});
			Say("win", $"{winner.Name} wins {(race.Type == RaceType.Stakes ? $"the {race.Name}" : $"race {race.Number}")} by {Units.Margin(margin)}!", winner.Id);
		}
		else if (race.Type == RaceType.Stakes)
			Say("rival", $"{winner.Name} took the {race.Name} for {S.Stables[winner.Stable].Trainer} by {Units.Margin(margin)}.", winner.Id);
	}

	/// <summary>What the track gives its leading trainer.</summary>
	public const int TitlePurse = 25000;

	/// <summary>The training title of a meet goes to the stable with the most wins at it.</summary>
	private void CloseMeet()
	{
		var meet = Content.Meet(S.Week);
		var first = S.Standings()[0];
		S.Meets.Add(new MeetResult { Meet = meet.Name, Week = S.Week, Winner = first.Id, Trainer = first.Trainer, Wins = first.MeetWins, MyWins = S.Me.MeetWins, MyRank = Rank });
		if (first.Id == SeasonState.Mine)
		{
			Pay("Training title", TitlePurse);
			Say("win", $"Leading trainer of the {meet.Name}! Your name goes on the board by the paddock.");
		}
		else
			Say("rival", $"{first.Trainer} is leading trainer of the {meet.Name} with {first.MeetWins} wins. You finished {Ordinal(Rank)} with {S.Me.MeetWins}.");
	}

	/// <summary>Runs whatever has not been run and closes the day.</summary>
	public string EndRaceDay()
	{
		if (S.Phase != Phase.RaceDay)
			return "No racing today";
		foreach (var race in S.ThisWeek.Where(r => !r.Run).ToList())
			Run(race.Id, record: false);
		foreach (var horse in S.MyHorses)
		{
			horse.NextRace.Remove("late");
			// A target that was missed is gone.
			if (horse.PointedAt > 0 && S.Week >= horse.PointedAt + (horse.NextRace.GetValueOrDefault("window") >= 3 ? 1 : 0))
			{
				horse.PointedAt = 0;
				horse.NextRace.Remove("window");
			}
		}
		if (S.CoughRisk > 0)
		{
			var rng = Stream($"cough:{S.Week}");
			foreach (var horse in S.MyHorses.Where(h => !h.Off))
				if (rng.Chance(S.CoughRisk * 0.5))
				{
					horse.Setback = new Setback { Name = "a cough", Weeks = 1, New = true };
					Say("vet", $"{horse.Name} has caught the cough: a week off.", horse.Id);
				}
		}
		if (S.Week == Content.Meet(S.Week).LastWeek)
			CloseMeet();
		S.Phase = Phase.Evening;
		OfferCards();
		return null;
	}
}
