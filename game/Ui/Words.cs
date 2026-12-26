using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;

namespace HorseGame.Ui;

/// <summary>How the game says things that come up on more than one page.</summary>
public static class Words
{
	public static string Money(int amount) => amount < 0 ? $"−${-amount:N0}" : $"${amount:N0}";

	/// <summary>The figures a horse is likely to run in a race, by what the barn knows of it.</summary>
	public static string Likely(Horse horse, RaceCard race)
	{
		var (low, high) = Advice.Likely(horse, race.Furlongs, race.Surface);
		return $"most likely runs {low:0} to {high:0}";
	}

	/// <summary>How a race was won: "by 2½ lengths", "in a dead heat".</summary>
	public static string By(double lengths) => lengths < 0.01 ? "in a dead heat" : $"by {Units.Margin(lengths)}";

	/// <summary>"4yo bay filly".</summary>
	public static string Kind(Horse horse) => $"{horse.Age}yo {horse.CoatName} {horse.SexName}";

	/// <summary>"14: 3-2-1, $84,300".</summary>
	public static string Record(Horse horse)
	{
		var career = horse.Career();
		return career.Starts == 0 ? "Unraced" : $"{career}, {Money(career.Earnings)}";
	}

	/// <summary>The last finishes, newest first: "2-1-5".</summary>
	public static string Finishes(Horse horse, int count = 5) => horse.Lines.Count == 0 ? "–" : string.Join("-", horse.Lines.AsEnumerable().Reverse().Take(count).Select(l => l.Finish));

	/// <summary>The last figures, newest first: "61 58 64".</summary>
	public static string LastFigures(Horse horse, int count = 3) => horse.Lines.Count == 0 ? "–" : string.Join("  ", horse.Lines.AsEnumerable().Reverse().Take(count).Select(l => l.Figure));

	public static string Surface(Surface surface) => surface switch { Core.Racing.Surface.Turf => "turf", Core.Racing.Surface.Synthetic => "synthetic", _ => "dirt" };

	/// <summary>"6f dirt".</summary>
	public static string Trip(RaceCard race) => $"{Units.ShortDistance(race.Furlongs)} {Surface(race.Surface)}";

	/// <summary>"3yo and up, fillies and mares".</summary>
	public static string Who(RaceCard race)
	{
		var ages = race.Ages switch { "2yo" => "2yo", "3yo" => "3yo", "4up" => "4yo and up", _ => "3yo and up" };
		return race.Fillies ? $"{ages}, {(race.Ages is "2yo" or "3yo" ? "fillies" : "fillies and mares")}" : ages;
	}

	public static string Style(Horse horse) => Form.Style(horse) is { } style ? Form.Name(style) : "Unknown";

	/// <summary>Jockey's name with the allowance, as programs print it: "Pip Larkin (−7)".</summary>
	public static string Rider(JockeyDef jockey) => jockey.Allowance > 0 ? $"{jockey.Name} (−{jockey.Allowance})" : jockey.Name;

	/// <summary>What the races of the last weeks do to its recovery, or nothing when that hardly matters.</summary>
	public static string Raced(Horse horse, int week) => Condition.Comeback(horse) is < 0.9 and var back
		? $"{Count(horse.Lines.Count(l => l.Week >= week - 6), "race")} in six weeks: for now rest and care help {(back > 0.75 ? "a little less than usual" : back > 0.5 ? "only two thirds as much" : "less than half as much")}." : "";

	/// <summary>A habit the barn knows about, and how much of it schooling has taken away.</summary>
	public static string Habit(Horse horse, QuirkDef quirk) => $"{Effects.Speak(horse, quirk.Name)}: {Effects.Speak(horse, quirk.Text)}" + horse.Taught.GetValueOrDefault(quirk.Id) switch
	{
		<= 0 => "",
		< 0.4 => " Schooling has begun to help.",
		< 0.7 => " Schooling has cured half of it.",
		_ => " Schooling has all but cured it.",
	};

	/// <summary>A rider as the charts print them: surname and initial.</summary>
	public static string Charted(string name) => name.LastIndexOf(' ') is > 0 and var at ? $"{name[(at + 1)..]} {name[0]}" : name;

	public static string Weeks(int weeks) => weeks == 1 ? "1 week" : $"{weeks} weeks";

	public static string Count(int n, string one, string many = null) => n == 1 ? $"1 {one}" : $"{n} {many ?? one + "s"}";

	/// <summary>"This, that and the other".</summary>
	public static string List(IReadOnlyList<string> parts) => parts.Count < 2 ? string.Concat(parts) : $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";

	public static Color FitColor(Fit fit) => fit switch
	{
		Fit.StandsOut => Skin.Green,
		Fit.FitsWell => Skin.GreenMid,
		Fit.HasAChance => Skin.Brass.Darkened(0.12f),
		Fit.UpAgainstIt => Skin.BurgundyLight,
		_ => Skin.InkSoft,
	};

	/// <summary>How a horse of yours feels today, as far as anybody can see it: from 1 full of itself to -1 tired.</summary>
	public static float Spirits(Horse horse) => Condition.Word(horse) switch { "Fresh" => 1, "Sharp" => 0.8f, "Spot on" => 0.6f, "Well" => 0.15f, "Short of work" => -0.1f, "Dull" => -0.7f, "Tired" => -1, _ => 0 };

	/// <summary>Colour of a condition word: green for ready, brass for middling, red for not today.</summary>
	public static Color ConditionColor(string word) => word switch
	{
		"Spot on" or "Sharp" => Skin.GreenMid,
		"Off" or "Tired" => Skin.Burgundy,
		"Dull" or "Short of work" => Skin.BurgundyLight,
		_ => Skin.Brass.Darkened(0.15f),
	};

	/// <summary>How a horse is, in a word or two for a small space.</summary>
	public static (string Text, Color Ink) State(Horse horse)
	{
		var word = Condition.Word(horse);
		return (horse.Off ? $"Off {horse.Setback.Weeks}w" : horse.Watch ? "Vet's list" : word, horse.Watch ? Skin.Burgundy : ConditionColor(word));
	}

	public static string RoutineName(Routine routine) => routine switch { Routine.Rest => "Rest", Routine.Easy => "Easy days", _ => "Gallops" };

	public static string RoutineIcon(Routine routine) => routine switch { Routine.Rest => "rest", Routine.Easy => "leaf", _ => "gallop" };

	public static string RoutineHint(Routine routine) => routine switch
	{
		Routine.Rest => "Stall and paddock only: the most freshness, but fitness and edge slip.",
		Routine.Easy => "Walks and jogs: some freshness back, a little fitness lost.",
		_ => "A gallop most mornings: holds condition and builds fitness slowly.",
	};

	public static string WeatherIcon(double chance) => chance > 0.45 ? "rain" : chance > 0.2 ? "cloud" : "sun";

	public static string Weather(double chance) => chance > 0.6 ? "Rain is likely by Saturday" : chance > 0.4 ? "Rain is as likely as not by Saturday" : chance > 0.2 ? "A chance of rain by Saturday" : "Dry until Saturday, they say";

	/// <summary>What everybody at the track says about the rail this week.</summary>
	public static string Rail(double depth) => depth < 0.012 ? "The rail is riding quick" : depth > 0.035 ? "The rail is deep: the good ground is a path or two out" : "The track is riding fair";

	public static Color FamilyColor(CardFamily family) => family switch
	{
		CardFamily.Gallop => Skin.GreenMid.Darkened(0.12f),
		CardFamily.Work => Skin.Burgundy,
		CardFamily.School => Skin.Navy,
		CardFamily.Care => Skin.Brass.Darkened(0.18f),
		_ => Skin.Plum,
	};

	public static string FamilyIcon(CardFamily family) => family switch { CardFamily.Gallop => "gallop", CardFamily.Work => "work", CardFamily.School => "school", CardFamily.Care => "care", _ => "office" };

	public static string EndingTitle(Ending ending) => ending switch
	{
		Ending.GrandSeason => "A Grand Season",
		Ending.CupWinner => "A Cup on the Shelf",
		Ending.LeadingTrainer => "Leading Trainer",
		Ending.NoStalls => "No Stalls",
		Ending.Broke => "The Feed Man Wants His Money",
		_ => "The Season Is Over",
	};

	public static readonly (PositionCall Call, string Text, string Hint)[] Positions =
	[
		(PositionCall.JockeysCall, "Rider's choice", "The rider puts the horse where it is happiest."),
		(PositionCall.Lead, "Go to the front", "Ask for the lead from the gate. Costs energy if others want it too."),
		(PositionCall.Stalk, "Sit close", "Track the leaders a length or two behind."),
		(PositionCall.Settle, "Settle", "Relax in the middle and save energy."),
		(PositionCall.DropIn, "Drop in behind", "Take back to the rear, find cover, and come late."),
	];

	public static readonly (PathCall Call, string Text, string Hint)[] Paths =
	[
		(PathCall.JockeysCall, "Rider's choice", "The rider picks the path."),
		(PathCall.SaveGround, "Save ground", "Stay down on the inside. Shorter, but it can get tight, and it is wrong when the rail is deep."),
		(PathCall.StayClear, "Stay clear", "Keep out of traffic, a path or two wider. For a horse that hates dirt in its face or a crowd."),
	];

	public static readonly (MoveCall Call, string Text, string Hint)[] Moves =
	[
		(MoveCall.JockeysCall, "Rider's choice", "The rider goes when it feels right, usually a little under two furlongs out."),
		(MoveCall.Early, "Move early", "Start the run about three furlongs from home. For a horse that takes an age to get going."),
		(MoveCall.OnTheTurn, "On the turn", "Ask on the turn for home, two and a half furlongs out. For a horse that needs a long run at it."),
		(MoveCall.Wait, "Wait for the stretch", "Sit still until little more than a furlong from home. For a horse with a short, sharp run, or one that stops in front."),
	];

	/// <summary>What a rider answers to an order. Two ways to say each, and every rider has one of them.</summary>
	private static readonly Dictionary<PositionCall, string[]> OnPosition = new()
	{
		[PositionCall.JockeysCall] = ["I will see how we break and take it from there.", "Leave it to me."],
		[PositionCall.Lead] = ["To the front it is. Let them come and get us.", "Out of the gate and gone. I like it."],
		[PositionCall.Stalk] = ["Just behind the leaders. I will keep them honest.", "Second or third, sitting nicely."],
		[PositionCall.Settle] = ["Nice and quiet in the middle. Will do.", "I will get the head down and let them go on."],
		[PositionCall.DropIn] = ["Last, and in no hurry. We come with one run.", "I will drop in, find cover, and wait."],
	};

	private static readonly Dictionary<PathCall, string[]> OnPath = new()
	{
		[PathCall.JockeysCall] = ["I will go where there is room.", "I will find us a way."],
		[PathCall.SaveGround] = ["Down on the rail. If a gap comes, I take it.", "The short way round. Understood."],
		[PathCall.StayClear] = ["Out in the clear, and no dirt in the face.", "One path wider. Nobody boxes us in."],
	};

	private static readonly Dictionary<MoveCall, string[]> OnMove = new()
	{
		[MoveCall.JockeysCall] = ["I will ask when I feel a horse under me.", "I will know when it is time."],
		[MoveCall.Early] = ["I start asking three furlongs out.", "A long run for home. Good."],
		[MoveCall.OnTheTurn] = ["On the turn I let go of the brakes.", "I will be rolling before the stretch."],
		[MoveCall.Wait] = ["I will sit on my hands until the last furlong.", "One short run, right at the end."],
	};

	/// <summary>What the rider says to new orders, or null when nothing has changed.</summary>
	public static string Answer(Tactics before, Tactics now, int rider) =>
		before == null || now == null ? null : before.Position != now.Position ? OnPosition[now.Position][rider % 2] : before.Path != now.Path ? OnPath[now.Path][rider % 2] : before.Move != now.Move ? OnMove[now.Move][rider % 2] : null;

	/// <summary>Instructions in a phrase: "Sit close, save ground, wait for the stretch".</summary>
	public static string Orders(Tactics tactics)
	{
		var parts = new List<string>();
		if (tactics.Position != PositionCall.JockeysCall)
			parts.Add(Positions.First(p => p.Call == tactics.Position).Text);
		if (tactics.Path != PathCall.JockeysCall)
			parts.Add(Paths.First(p => p.Call == tactics.Path).Text);
		if (tactics.Move != MoveCall.JockeysCall)
			parts.Add(Moves.First(p => p.Call == tactics.Move).Text);
		return parts.Count == 0 ? "Ride as you find" : string.Join(", ", parts.Select((p, i) => i == 0 ? p : p.ToLowerInvariant()));
	}

	/// <summary>Horses of mine by how well they fit a race, those that may run first.</summary>
	public static List<Horse> ByFit(IEnumerable<Horse> horses, RaceCard race) =>
		[.. horses.OrderBy(h => Conditions.Bar(h, race, Conditions.NeedsTag(h, race)) != null).ThenByDescending(h => Advice.Margin(h, race))];
}
