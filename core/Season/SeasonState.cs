using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using HorseGame.Core.Horses;

namespace HorseGame.Core.Season;

public enum Phase
{
	/// <summary>Cards, routines and entries, until the player goes racing.</summary>
	Planning,
	/// <summary>This week's races are being run.</summary>
	RaceDay,
	/// <summary>Results are in; a card may be taken.</summary>
	Evening,
	/// <summary>Between meets: stalls, staff, refining the deck.</summary>
	Break,
	Over,
}

public enum Ending { None, NoStalls, Broke, Plain, LeadingTrainer, CupWinner, GrandSeason }

/// <summary>
/// The whole season as one document: this is what a save holds. Only <see cref="SeasonEngine"/> changes it.
/// </summary>
public sealed class SeasonState
{
	public const int Latest = 1;
	public const int LastWeek = 24;

	/// <summary>The player's own stable has this id.</summary>
	public const int Mine = 0;

	public int Version { get; set; } = Latest;
	public ulong Seed { get; set; }
	public string Barn { get; set; } = "";

	/// <summary>1 to 5: how good the rivals are and how much the racing secretaries expect.</summary>
	public int Class { get; set; } = 1;
	public int Week { get; set; } = 1;
	public Phase Phase { get; set; }
	public int Money { get; set; }
	public int Stalls { get; set; } = 6;
	public int NextHorse { get; set; } = 1;
	public int NextRace { get; set; } = 1;
	public List<Stable> Stables { get; set; } = [];
	public List<Horse> Horses { get; set; } = [];

	/// <summary>Every race still to come that has been written, and this week's.</summary>
	public List<RaceCard> Book { get; set; } = [];
	public List<PastRace> Results { get; set; } = [];

	/// <summary>Meets that are over, and who won their training titles.</summary>
	public List<MeetResult> Meets { get; set; } = [];

	// The training deck.
	public List<Card> Draw { get; set; } = [];
	public List<Card> Hand { get; set; } = [];
	public List<Card> Discard { get; set; } = [];

	/// <summary>
	/// Only in a save made in the middle of race day: the races already run, in order. The rest of the save is the state of
	/// that morning, and resuming runs these again, with the same results. See <see cref="SeasonEngine.Document"/>.
	/// </summary>
	public List<int> Ran { get; set; } = [];

	/// <summary>Cards played this week. They join the discard pile on Saturday, so nothing can be played twice in a week.</summary>
	public List<Card> Spent { get; set; } = [];
	public int NextCard { get; set; } = 1;
	public int Sets { get; set; }

	/// <summary>Freelance riders hired this week, each for one more set.</summary>
	public int Freelance { get; set; }

	/// <summary>Cards taken this week, in order, as the week's training log.</summary>
	public List<Played> Log { get; set; } = [];
	public List<StaffMember> Staff { get; set; } = [];

	/// <summary>People who would take a job, offered between meets.</summary>
	public List<StaffMember> Applicants { get; set; } = [];
	public List<ForSale> Market { get; set; } = [];

	/// <summary>Cards on offer in the evening, by id.</summary>
	public List<string> Offer { get; set; } = [];
	public PendingEvent Event { get; set; }
	public List<string> EventsSeen { get; set; } = [];

	/// <summary>Refinements and card removals left at this break.</summary>
	public int Refinements { get; set; }
	public int Removals { get; set; }
	public int PaidRefinements { get; set; }

	// This week's help.
	public double ClaimDiscount { get; set; }
	public double CoughRisk { get; set; }
	public int RiderGoodwill { get; set; }
	public bool ClaimLookUsed { get; set; }

	/// <summary>Horses whose present condition the player has seen this week, with how exactly.</summary>
	public Dictionary<int, double> Scouted { get; set; } = [];

	/// <summary>0 dry to 3 soaking: today's weather, and what the forecast says for race day.</summary>
	public int Wet { get; set; }
	public double RainChance { get; set; }

	/// <summary>How deep the going is along the rail this week, as RaceSetup.RailDepth. Everyone at the track knows.</summary>
	public double Rail { get; set; } = Racing.RaceTuning.FairRail;

	public int BrokeWeeks { get; set; }
	public Ending Ending { get; set; }
	public List<News> News { get; set; } = [];
	public List<WeekBooks> Books { get; set; } = [];

	/// <summary>Best moments, for the end of the season.</summary>
	public List<WinPicture> Pictures { get; set; } = [];
	public List<string> Berths { get; set; } = [];

	/// <summary>Guided first weeks: steps already shown.</summary>
	public List<string> Shown { get; set; } = [];

	[JsonIgnore] public Stable Me => Stables[Mine];

	[JsonIgnore] public IEnumerable<Horse> MyHorses => Horses.Where(h => h.Stable == Mine);

	[JsonIgnore] public IEnumerable<RaceCard> ThisWeek => Book.Where(r => r.Week == Week).OrderBy(r => r.Number);

	public Horse Horse(int id) => Horses.Find(h => h.Id == id);

	public RaceCard Race(int id) => Book.Find(r => r.Id == id);

	/// <summary>The race a horse is entered in this week, or null.</summary>
	public RaceCard EnteredIn(int horse) => Book.Find(r => r.Week == Week && r.Entries.Exists(e => e.Horse == horse));

	/// <summary>The race for leading trainer of the present meet: most wins first, then seconds, thirds and points.</summary>
	public List<Stable> Standings() => [.. Stables.Where(s => !s.Small || s.MeetWins > 0).OrderByDescending(s => s.MeetWins).ThenByDescending(s => s.MeetSeconds).ThenByDescending(s => s.MeetThirds)
		.ThenByDescending(s => s.Points).ThenBy(s => s.Id)];
}

public sealed class Stable
{
	public int Id { get; set; }

	/// <summary>Trainer id in data/trainers.json, "" for the player.</summary>
	public string Def { get; set; } = "";
	public string Name { get; set; } = "";
	public string Trainer { get; set; } = "";
	public Silks Silks { get; set; } = new();
	public bool Small { get; set; }

	// This meet. The training title goes by wins.
	public int MeetWins { get; set; }
	public int MeetSeconds { get; set; }
	public int MeetThirds { get; set; }

	/// <summary>Standing with the racing office: points for wins and places at this meet, more in better races. They decide the next track's stalls.</summary>
	public int Points { get; set; }

	/// <summary>Points of the whole season: what your name is worth.</summary>
	public int Reputation { get; set; }

	// This season.
	public int Starts { get; set; }
	public int Wins { get; set; }
	public int Seconds { get; set; }
	public int Thirds { get; set; }
	public int Earnings { get; set; }
	public int StakesWins { get; set; }

	/// <summary>A new meet: everybody starts from nothing.</summary>
	public void OpenMeet() => MeetWins = MeetSeconds = MeetThirds = Points = 0;
}

/// <summary>How a meet ended.</summary>
public sealed class MeetResult
{
	public string Meet { get; set; } = "";
	public int Week { get; set; }
	public int Winner { get; set; }
	public string Trainer { get; set; } = "";
	public int Wins { get; set; }
	public int MyWins { get; set; }
	public int MyRank { get; set; }
	public bool Mine => Winner == SeasonState.Mine;
}

/// <summary>One copy of a card in the deck.</summary>
public sealed class Card
{
	public int Id { get; set; }
	public string Def { get; set; } = "";
	public bool Refined { get; set; }
}

/// <summary>A card that was played this week.</summary>
public sealed class Played
{
	public string Card { get; set; } = "";
	public bool Refined { get; set; }
	public List<int> Horses { get; set; } = [];

	/// <summary>What came of it, in a line or two.</summary>
	public List<string> Notes { get; set; } = [];
}

public sealed class StaffMember
{
	public string Def { get; set; } = "";
	public string Name { get; set; } = "";
	public int Since { get; set; }
}

public sealed class ForSale
{
	public int Horse { get; set; }
	public int Price { get; set; }

	/// <summary>Who is selling and why, in a line.</summary>
	public string Story { get; set; } = "";

	/// <summary>Your vet has been over it.</summary>
	public bool Checked { get; set; }
}

public sealed class PendingEvent
{
	public string Def { get; set; } = "";

	/// <summary>The choice made, or -1 while it is open.</summary>
	public int Choice { get; set; } = -1;
}

public sealed class News
{
	public int Week { get; set; }

	/// <summary>"win", "claim", "vet", "money", "rival", "barn", "race": picks the picture beside it.</summary>
	public string Kind { get; set; } = "";
	public string Text { get; set; } = "";
	public int Horse { get; set; }
}

/// <summary>A week's money, by reason.</summary>
public sealed class WeekBooks
{
	public int Week { get; set; }
	public List<Item> Items { get; set; } = [];

	public sealed class Item
	{
		public string What { get; set; } = "";
		public int Amount { get; set; }
	}
}

/// <summary>A result kept for the record: enough for the results page and for telling who beat whom.</summary>
public sealed class PastRace
{
	public int Week { get; set; }
	public int Number { get; set; }
	public string Track { get; set; } = "";
	public string Title { get; set; } = "";
	public string Short { get; set; } = "";
	public int Purse { get; set; }
	public double Time { get; set; }
	public bool Mine { get; set; }
	public bool Cup { get; set; }
	public int Grade { get; set; }
	public List<int> Order { get; set; } = [];
	public List<string> Names { get; set; } = [];
	public List<int> Stables { get; set; } = [];
	public List<double> Behind { get; set; } = [];
}

public sealed class WinPicture
{
	public int Week { get; set; }
	public int Horse { get; set; }
	public string Name { get; set; } = "";
	public string Race { get; set; } = "";
	public string Jockey { get; set; } = "";
	public double Margin { get; set; }
	public int Earned { get; set; }
	public string Track { get; set; } = "";

	/// <summary>A stakes race.</summary>
	public bool Big { get; set; }
	public bool Cup { get; set; }
}
