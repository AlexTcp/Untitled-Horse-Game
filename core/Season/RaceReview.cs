using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;

namespace HorseGame.Core.Season;

/// <summary>One cause of a result, measured in lengths. Below zero it cost the horse, above zero it helped.</summary>
public sealed class Reason
{
	public string What { get; set; } = "";
	public string Text { get; set; } = "";

	/// <summary>For a cause that cost the race: what would have changed it, as a sentence.</summary>
	public string Cure { get; set; } = "";
	public double Lengths { get; set; }
}

/// <summary>Why a horse finished where it did.</summary>
public sealed class RaceReview
{
	public int Horse { get; set; }
	public string Headline { get; set; } = "";
	public List<Reason> Reasons { get; set; } = [];

	/// <summary>The figure it would have run without the trouble it met.</summary>
	public double CleanFigure { get; set; }
	public double Figure { get; set; }

	/// <summary>What the barn had thought it would run, and what that says about the horse or about the barn.</summary>
	public string Lesson { get; set; } = "";
}

/// <summary>
/// Explains results. Trip troubles are measured by the simulation while it runs; condition, surface and the day are
/// found by running the same horse again on its own with that one thing taken away.
/// </summary>
public static class Reviews
{
	public static RaceReview Of(GameContent content, Horse horse, RaceCard race, Going going, double rail, int weight, double day, int occasion, RaceResult result, RunnerResult mine)
	{
		var path = result.Path;
		var speed = path.Distance / mine.Time;
		double Lengths(double seconds) => seconds * speed / Units.Length;

		// Metres of its one run that a horse wasted, alone and ridden as the rider finds it.
		double wasted = 0;
		double Alone(Factors factors)
		{
			var profile = Preparation.Profile(content, horse, race, going, weight, day, occasion, factors);
			// Nerves and habits are part of the horse, not of this question.
			double sum = 0;
			wasted = 0;
			for (ulong seed = 1; seed <= 3; seed++)
			{
				var alone = RaceSim.Run(new RaceSetup { Path = path, Going = going, Seed = seed, Entrants = [new Entrant { Profile = profile, HoldPath = RaceSim.RailGap }], RailDepth = 0 });
				sum += alone.FinalTime;
				wasted += (alone.Runners[0].RunUnused + alone.Runners[0].RunSpent) / 3;
			}
			return sum / 3;
		}

		var full = Alone(Factors.All);
		var usualWaste = wasted;
		var review = new RaceReview { Horse = horse.Id, Figure = Figures.Of(mine.Time, path, going, rail) };
		void Add(string what, double lengths, string text, double least, string cure)
		{
			if (Math.Abs(lengths) >= least)
				review.Reasons.Add(new Reason { What = what, Lengths = Math.Round(lengths * 2) / 2, Text = Training.Effects.Speak(horse, text), Cure = lengths < 0 ? Training.Effects.Speak(horse, cure) : "" });
		}

		// The trip.
		var others = result.Runners.Where(r => r != mine).ToList();
		double Path(RunnerResult r) => r.ExtraGround + r.DeepGoing;
		var usual = others.Count > 0 ? others.Average(Path) : 0;
		var broke = -mine.GateLoss / Units.Length;
		Add("Break", broke, broke < -1.8 ? "Missed the break and gave them a long start." : "Left the gate a step slow.", 0.7, "A clean break might have won it.");
		var ground = (usual - Path(mine)) / Units.Length;
		var paths = (int)Math.Round(mine.PathsWide) + 1;
		var inside = mine.PathsWide < 1.2;
		var deep = rail > (RaceTuning.FairRail + RaceTuning.DeepRail) / 2;
		Add("Path", ground, ground < 0
			? inside ? deep ? "Spent the race down on the inside, where the ground was deep." : "Saved ground on the inside, and the heavier going down there took more than it gave." : $"Raced about {paths} wide on the turns and covered {mine.ExtraGround / Units.Foot:0} feet more than the race."
			: inside ? "Saved ground along the inside while others went wide." : deep ? "Stayed off the deep rail and had the better ground under foot." : "Kept to the better ground a path or two off the rail.", 0.8, "A better path round the turns might have won it.");
		var traffic = -mine.HeldUp / Units.Length;
		Add("Traffic", traffic, "Had run left and nowhere to go with it.", 0.5, "A clear run might have won it.");
		var dirt = -mine.Kickback / Units.Length;
		Add("Kickback", dirt, "Hated the dirt flying in his face.", 0.7, "Out of the kickback he might have won it.");
		var crowd = -mine.Crowded / Units.Length;
		Add("Company", crowd, "Raced with a horse on his outside most of the way, and could not relax in there.", 1.0, "With more room around him he might have won it.");

		var ride = mine.Riding / Units.Length;
		Add("Rider", ride, ride > 0 ? "Beautifully ridden: never a wrong move, and strong to the wire." : "The rider is still learning the trade, and it cost him ground all the way round.", 0.7, "With a better rider up he might have won it.");

		// The run for home: a horse has only one, and it can be asked for too late or too soon.
		var late = mine.RunUnused > mine.RunSpent;
		Add("Run", -Math.Max(mine.RunUnused, mine.RunSpent) / Units.Length, late ? $"Was still finding his stride at the wire. {(Advice.Run(horse) > LongRun ? "He takes a while to get going." : "He was asked too late.")}" : "Made his run too soon, and it was over before the race was.", 0.7,
			late ? "Asked a little sooner he might have won it." : "Asked a little later he might have won it.");
		var timing = (usualWaste - mine.RunUnused - mine.RunSpent) / Units.Length;

		// Pace: what is left once the trip is taken off, against the same horse running its own even race.
		var pace = -(Lengths(mine.Time - full) + ground - usual / Units.Length + broke + traffic + dirt + crowd + ride + timing);
		var easyLead = mine.Calls.Count > 2 && mine.Calls[0].Position == 1 && mine.Calls[1].Position == 1 && mine.Calls[1].Behind < 0.01;
		var spent = mine.ReserveAtHalf;
		var fought = mine.Fought > 0.12;
		Add("Pace", pace, pace < 0
			? fought ? "Fought the rider early and left some of the race back there. Let him roll along if that is what he wants, or give him a rider with good hands."
				: spent < 0.45 ? easyLead ? "Set a pace that was always going to hurt." : "Chased a fast early pace and paid for it late."
				: "Never quite got into a rhythm: too much stopping and starting."
			: easyLead ? "Left alone in front and allowed to set a comfortable pace." : "Sat in behind the others with cover and saved energy.", 1.0,
			fought ? "Had he settled early on he might have won it." : spent < 0.45 ? "A gentler early pace might have won it." : "With a smoother trip he might have won it.");

		// The horse on the day.
		var shape = Lengths(Alone(Factors.All & ~Factors.Condition) - full);
		Add("Condition", shape, ConditionText(horse, shape), 0.7, "At his very best he might have won it.");
		var ground2 = Lengths(Alone(Factors.All & ~Factors.Ground) - full);
		var surface = race.Surface switch { Surface.Turf => "turf", Surface.Synthetic => "synthetic", _ => "dirt" };
		var wet = Ground.Wetness(going) > 0.3;
		Add("Surface", ground2, ground2 < 0 ? $"Never looked happy on the {(wet ? $"{going.ToString().ToLowerInvariant()} {surface}" : surface)}." : $"Loved the {(wet ? $"{going.ToString().ToLowerInvariant()} {surface}" : surface)}.", 0.8, "On ground he likes he might have won it.");
		var form = Lengths(Alone(Factors.All & ~Factors.Day) - full);
		Add(TheDay, form, Pick(form < 0 ? FlatDays : GoodDays, horse.Id * 7 + race.Id), 1.0, "On one of his better days he wins it.");

		// The trip length, judged from how the horse really divides.
		var here = Figures.Rating(horse.Now, race.Furlongs);
		var best = Figures.Trips.Select(f => (f, r: Figures.Rating(horse.Now, f))).MaxBy(x => x.r);
		var short_ = (here - best.r) / Figures.PerPercent(race.Furlongs) / 100 * mine.Time * speed / Units.Length;
		if (Math.Abs(best.f - race.Furlongs) >= 1)
			Add("Distance", short_, best.f < race.Furlongs ? "The trip looked a bit too far. Shorter would suit." : "Ran on as if a longer race would suit.", 1.5, best.f < race.Furlongs ? "Over a shorter trip he might have won it." : "Over a longer trip he might have won it.");

		review.Reasons = [.. review.Reasons.OrderByDescending(r => Math.Abs(r.Lengths))];
		var trouble = Math.Min(0, broke) - (mine.RunUnused + mine.RunSpent) / Units.Length + Math.Min(0, ground) + Math.Min(0, traffic) + dirt + crowd + ride + Math.Min(0, pace) * 0.6;
		review.CleanFigure = review.Figure - trouble * Units.Length / speed / mine.Time * 100 * Figures.PerPercent(race.Furlongs);
		review.Headline = Training.Effects.Speak(horse, Headline(horse, mine, result, review));
		var (low, high) = Advice.Likely(horse, race.Furlongs, race.Surface, new Outlook(horse.Fitness, horse.Freshness, horse.Edge, 0));
		var ran = $"A figure of {review.Figure:0}. We had thought {low:0} to {high:0}";
		review.Lesson = Training.Effects.Speak(horse, review.Figure > high + 1 ? $"{ran}: he is better than we believed."
			: review.Figure > low - 1 ? $"{ran}." : review.CleanFigure > low ? $"{ran}, and with a better trip he would have run it." : $"{ran}. Perhaps we think too much of him.");
		return review;
	}

	private const string TheDay = "On the day";

	/// <summary>Metres from which a horse's run for home is a long one.</summary>
	public const double LongRun = 425;

	private static readonly string[] FlatDays =
	[
		"Just flat today. It happens, and there is nothing to find.",
		"Not his day. He has eaten up and he trots out sound, so there is nothing to mend.",
		"Never really took hold of the bit. Some days they would rather be elsewhere.",
		"Ran below himself, and nobody can say why.",
	];

	private static readonly string[] GoodDays =
	[
		"Had one of his very good days.",
		"Everything went right in his head today, and he flew.",
		"Got up on the right side of the stall this morning.",
	];

	private static string Pick(string[] texts, int number) => texts[number % texts.Length];

	private static string ConditionText(Horse horse, double lengths)
	{
		if (lengths > 0)
			return horse.Edge > 60 && horse.Freshness > 70 ? "Came to the race exactly right: fit, fresh and sharp." : "Came to the race in good order.";
		// Name what cost most.
		var (unfit, tired, dull) = Advice.Short(horse.Fitness, horse.Freshness, horse.Edge);
		if (tired >= unfit && tired >= dull)
			return horse.Raced > 1.5 ? "Has raced too often lately. He had not come back from the last one."
				: horse.Freshness < 60 ? "Came into it tired. The legs were there, the spark was not." : "Could have come into it a little fresher.";
		if (unfit >= dull)
			return horse.Fitness < 62 ? "Short of a gallop or two, and it showed late." : "A gallop or two short of his very best.";
		return horse.Edge < 38 ? "Needed a sharper work before this. Ran a little dull." : "Could have been a touch sharper.";
	}

	private static string Headline(Horse horse, RunnerResult mine, RaceResult result, RaceReview review)
	{
		// A bad day is nobody's doing. When something else cost nearly as much, that is worth hearing first.
		var day = review.Reasons.Find(r => r.What == TheDay && r.Lengths < 0);
		var worst = review.Reasons.Find(r => r != day && r.Lengths < 0 && (day == null || r.Lengths <= day.Lengths * 0.6)) ?? day;
		var help = review.Reasons.FirstOrDefault(r => r.Lengths > 0);
		if (mine.Position == 1)
		{
			var margin = result.Runners.Count > 1 ? result.Runners[1].Behind : 0;
			var given = -review.Reasons.Where(r => r.Lengths < 0).Sum(r => r.Lengths);
			var gained = review.Reasons.Where(r => r.Lengths > 0).Sum(r => r.Lengths);
			if (worst is { Lengths: < -2.5 } || given - gained > 3)
				return worst == day ? "Not his best day, and still too good for them." : $"Won it the hard way: gave away {given:0} lengths and still got there first.";
			return margin > 4 ? "Much the best today." : help != null && gained >= given ? $"A good win, and {Named(help)} did no harm." : "A good, honest win.";
		}
		if (worst != null && mine.Behind + worst.Lengths < 0.5 && worst.Lengths <= -1.5)
			return $"Beaten {Units.Margin(mine.Behind)}. {worst.Cure}";
		if (mine.Behind < 2)
			return $"Beaten {Units.Margin(mine.Behind)}, and ran a race to be proud of.";
		if (worst is { Lengths: <= -2 })
			return worst == day ? $"Beaten {Units.Margin(mine.Behind)}, and nowhere near his best." : $"Beaten {Units.Margin(mine.Behind)}, and {Named(worst)} cost him most.";
		return Pick(NoExcuses, horse.Id + mine.Position);
	}

	/// <summary>A cause as the subject of a sentence. The reasons listed below the headline tell the rest.</summary>
	private static string Named(Reason reason) => reason.What switch
	{
		"Break" => "the start", "Path" => "the path round the turns", "Traffic" => "the traffic", "Kickback" => "the kickback", "Company" => "the horse on his outside", "Rider" => "the ride", "Run" => "the timing of his run", "Pace" => "the pace", "Condition" => "his condition", "Surface" => "the ground", "Distance" => "the distance", _ => "the day",
	};

	private static readonly string[] NoExcuses =
	[
		"Beaten fair and square by better horses today.",
		"No excuses. He ran his race, and others ran a faster one.",
		"He tried all the way. This was simply a lot to ask.",
	];

	/// <summary>The chart caller's note for one runner, from what the simulation saw.</summary>
	public static string Note(RunnerResult r, RaceResult result)
	{
		var notes = new List<string>();
		var field = result.Runners.Count;
		var first = r.Calls[0].Position;
		var stretch = r.Calls[^2];
		var late = r.Position - stretch.Position;
		var gained = stretch.Behind - r.Behind;
		if (r.GateLoss > 4)
			notes.Add("broke very slowly");
		else if (r.GateLoss > 2.2)
			notes.Add("off slowly");
		if (r.Fought > 0.35)
			notes.Add("rank early");
		var duel = result.Runners.Count(o => o != r && o.Calls[0].Behind < 1.0 && o.Calls[Math.Min(1, o.Calls.Count - 1)].Behind < 1.3) > 0;
		if (first == 1 && r.Calls[Math.Min(1, r.Calls.Count - 1)].Position == 1)
			notes.Add(duel ? "duelled for the lead" : "set the pace");
		else if (first <= 3 && r.Calls[0].Behind < 2.5)
			notes.Add("pressed the pace");
		if (r.PathsWide >= 2.6)
			notes.Add($"{(int)Math.Round(r.PathsWide) + 1} wide on the turn");
		else if (r.PathsWide < 0.45 && field > 5)
			notes.Add("saved ground");
		if (r.HeldUp > 2.5)
			notes.Add("lacked room");
		else if (r.Bumps >= 3)
			notes.Add("bumped");
		if (r.Position == 1)
		{
			var margin = field > 1 ? result.Runners[1].Behind : 0;
			notes.Add(margin >= 5 ? "drew off" : stretch.Position == 1 ? margin < 0.7 ? "held on gamely" : "in command" : margin < 0.7 ? "just up" : "going away");
		}
		else if (gained > 2.5 && late <= -1)
			notes.Add("rallied");
		else if (gained > 1.2)
			notes.Add("finished well");
		else if (late >= 3 || gained < -5)
			notes.Add("stopped");
		else if (gained < -2)
			notes.Add("weakened");
		else if (r.Behind < 1.5)
			notes.Add("just missed");
		else if (r.Behind > 10)
			notes.Add("never a threat");
		else
			notes.Add("evenly");
		return string.Join(", ", notes.Take(4));
	}
}
