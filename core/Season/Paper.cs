using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;

namespace HorseGame.Core.Season;

/// <summary>The front page of the racing paper on a Saturday night, as far as it is made of words.</summary>
public sealed class FrontPage
{
	public string Headline = "";

	/// <summary>The line under the headline, which says the rest.</summary>
	public string Deck = "";

	/// <summary>The story, one paragraph after the other.</summary>
	public List<string> Story = [];

	/// <summary>Your horse the story is about, and its line of today. Null when none of yours has run.</summary>
	public Horse Horse;
	public RaceLine Line;

	/// <summary>The race the story is about, or null when there is nothing to tell of the day.</summary>
	public PastRace Race;

	/// <summary>What stands under a photograph of the finish, and under any other picture.</summary>
	public string AtTheWire = "", Caption = "";

	/// <summary>The others of your barn that have run, the best first.</summary>
	public List<Runner> Others = [];

	/// <param name="Text">How it did, to go on after its name.</param>
	public sealed record Runner(Horse Horse, RaceLine Line, string Text);
}

/// <summary>
/// Writes the racing paper out of what has happened on a Saturday. Everything in it anybody could have seen from the stand:
/// it never says anything about a horse that a chart does not. The same season gets the same paper.
/// </summary>
public static class Paper
{
	/// <summary>A headline longer than this would have to be set too small.</summary>
	public const int Longest = 44;

	/// <summary>One up to this length can be set large.</summary>
	private const int Good = 34;

	private static readonly string[] Ordinals = ["", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth", "eleventh", "twelfth", "thirteenth", "fourteenth"];
	private static readonly string[] Numbers = ["no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve"];

	private static string Ordinal(int n) => n < Ordinals.Length ? Ordinals[n] : SeasonEngine.Ordinal(n);

	private static string Number(int n) => n < Numbers.Length ? Numbers[n] : n.ToString();

	private static string Cap(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

	private static string Owns(string name) => name.EndsWith('s') ? name + "'" : name + "'s";

	/// <summary>The small notices of a week. None comes back before all the others have been in the paper.</summary>
	public static List<NoticeDef> Notices(GameContent content, SeasonState s, int count)
	{
		var (rng, all) = (Rng.Stream(s.Seed, "notices"), content.Notices.ToList());
		for (var i = all.Count - 1; i > 0; i--)
		{
			var other = rng.Int(0, i + 1);
			(all[i], all[other]) = (all[other], all[i]);
		}
		return [.. Enumerable.Range(s.Week * count, count).Select(i => all[i % all.Count])];
	}

	/// <summary>Tonight's paper.</summary>
	/// <param name="track">What the track is called.</param>
	public static FrontPage Of(SeasonState s, string track)
	{
		var rng = Rng.Stream(s.Seed, $"paper:{s.Week}");
		var mine = s.Horses.Where(h => h.LastRace is { } l && l.Week == s.Week && l.StableWas == SeasonState.Mine).Select(h => (Horse: h, Line: h.LastRace))
			.OrderByDescending(r => Worth(r.Line, RaceOf(s, r.Line))).ThenBy(r => r.Horse.Id).ToList();
		if (mine.Count == 0)
			return WithoutYou(s, track, rng);
		var (horse, line) = mine[0];
		var race = RaceOf(s, line);
		var page = new FrontPage { Horse = horse, Line = line, Race = race, Others = [.. mine.Skip(1).Select(r => new FrontPage.Runner(r.Horse, r.Line, Short(r.Line, RaceOf(s, r.Line))))] };
		(page.Headline, page.Deck) = line.Finish == 1 ? Won(s, horse, line, race, [.. mine.Where(r => r.Line.Finish == 1).Select(r => r.Horse.Name)], track, rng) : Beaten(s, horse, line, race, track, rng);
		page.Story = Tell(s, horse, line, race, rng);
		page.AtTheWire = line.Finish == 1 ? $"{horse.Name} at the wire{(race.Names.Count > 1 ? $", {Gap(Margin(race))} ahead of {race.Names[1]}" : "")}. {line.Jockey} is up."
			: line.Finish == 2 && line.Behind < 1 ? $"{line.Winner} beats {horse.Name} by {Gap(line.Behind)}."
			: $"{horse.Name} in the stretch, with {line.Jockey} up.";
		page.Caption = $"{horse.Name}, {(line.Finish == 1 ? "winner of" : $"{Ordinal(line.Finish)} in")} {Called(race)}.";
		return page;
	}

	private static PastRace RaceOf(SeasonState s, RaceLine line) => s.Results.Find(r => r.Week == line.Week && r.Number == line.Race);

	/// <summary>By how much a race was won.</summary>
	private static double Margin(PastRace race) => race.Behind.Count > 1 ? race.Behind[1] : 0;

	/// <summary>A margin as the paper prints it. Where the judges saw none, the paper still finds one.</summary>
	private static string Gap(double lengths) => lengths < 0.01 ? "the width of a hair" : Units.Margin(lengths);

	/// <summary>What the editor puts first.</summary>
	private static double Worth(RaceLine line, PastRace race) => line.Earned / 1000.0 + (line.Finish, race.Cup, line.Stakes) switch
	{
		(1, true, _) => 9000, (1, _, true) => 3000, (2 or 3, true, _) => 1500, (1, _, _) => 1000, (2 or 3, _, true) => 600, _ => 0,
	} + (line.Finish == 2 && line.Behind < 1 ? 120 : 0) + Math.Max(0, 10 - line.Finish) * 12;

	/// <summary>A race in the middle of a sentence: "the Lakeshore Stakes", "a $10,000 claimer".</summary>
	private static string Called(PastRace race)
	{
		var title = race.Title;
		var tag = title.IndexOf('$') is >= 0 and var at ? title[at..] : "";
		// One says "an eight-thousand", "an eleven-thousand".
		var a = tag.StartsWith("$8") || tag.StartsWith("$11,") || tag.StartsWith("$18,") ? "an" : "a";
		return title switch
		{
			"Maiden Special Weight" => "a maiden race",
			"Allowance, First Level" => "a first-level allowance",
			"Allowance, Second Level" => "a second-level allowance",
			_ when title.StartsWith("Maiden Claiming") => $"{a} {tag} maiden claimer",
			_ when title.StartsWith("Claiming") => $"{a} {tag} claimer",
			_ when title.StartsWith("Allowance Optional") => $"{a} {tag} optional claimer",
			_ => "the " + Plain(title),
		};
	}

	/// <summary>A stakes race without its grade.</summary>
	private static string Plain(string title) => title.IndexOf(" (G") is > 0 and var g ? title[..g] : title;

	/// <summary>A stakes race in a headline: its name, or what kind of race it is when the name is too long to go with that horse.</summary>
	private static (string Title, bool Whole) InHead(string title, string horse)
	{
		if ($"{horse} Takes the {title}".Length <= Longest)
			return (title, true);
		var kind = title[(title.LastIndexOf(' ') + 1)..];
		return (kind == "Stakes" ? "Feature" : kind, false);
	}

	/// <summary>What the paper calls the trainer in a headline, and in the story.</summary>
	private static (string Short, string Full) Trainer(SeasonState s) => s.Me.Trainer is "" or "You" ? (Barn(s), Barn(s)) : (s.Me.Trainer.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1], s.Me.Trainer);

	/// <summary>The barn in the middle of a sentence.</summary>
	private static string Barn(SeasonState s) => s.Me.Name.StartsWith("The ") ? "the " + s.Me.Name[4..] : s.Me.Name;

	/// <summary>One of those that are true today. What is only true of a day like this one goes before what one can always say.</summary>
	private static string Choose(Rng rng, int longest, (bool True, string Text)[] special, params string[] always)
	{
		var fit = special.Where(l => l.True && l.Text.Length <= longest).Select(l => l.Text).Distinct().ToList();
		if (fit.Count < 2)
			fit.AddRange(always.Where(t => t.Length <= longest));
		return fit.Count > 0 ? rng.Pick(fit) : special.Where(l => l.True).Select(l => l.Text).Concat(always).MinBy(t => t.Length);
	}

	private static string Capitals(string margin) => string.Join(' ', margin.Split(' ').Select(w => w is "a" or "of" ? w : Cap(w)));

	// ---- Headlines ----

	private static (string, string) Won(SeasonState s, Horse horse, RaceLine line, PastRace race, List<string> winners, string track, Rng rng)
	{
		var (name, margin, first) = (horse.Name, Margin(race), line.Places[0]);
		var trainer = Trainer(s).Short;
		var by = Gap(margin);
		var (all, near, far) = (line.Places.All(p => p == 1), margin is > 0.01 and < 0.38, margin >= 5);
		var headline = "";
		if (line.Stakes)
		{
			var (title, whole) = InHead(Plain(race.Title), name);
			headline = Choose(rng, Longest,
			[
				(race.Cup, $"{name} Wins the {title}"), (race.Cup && far, $"{name} Runs Off With the {title}"), (race.Cup && winners.Count > 1, $"{Cap(Number(winners.Count))} Cup Day Winners for {trainer}"),
				(!race.Cup, $"{name} Takes the {title}"), (!race.Cup && whole, $"{title} Goes to {name}"), (!race.Cup && far, $"{name} Runs Off With the {title}"), (!race.Cup && near && whole, $"{title} to {name} by {Capitals(by)}"),
				(race.Stables.Count > 1 && race.Stables[1] == SeasonState.Mine, $"One-Two for {trainer} in the {title}"),
			], $"{name} Takes the {title}");
		}
		else if (winners.Count >= 3)
			headline = $"{Cap(Number(winners.Count))} Winners for {trainer}";
		else
		{
			var career = horse.Career();
			headline = Choose(rng, Good,
			[
				(far, $"{name} Runs Away With It"), (far, $"Nobody Near {name}"), (margin is >= 2 and < 5, $"{name} by {Capitals(by)}"), (near, $"{name} by {Capitals(by)}"), (near, $"{name}, but Only Just"),
				(first == line.Field && line.Field >= 6, $"{name} From Last to First"), (first > line.Field * 0.6 && line.Field >= 6, $"{name} Comes From Behind"), (all, $"{name} All the Way"), (all, $"{name} Never Headed"),
				(career.Wins == 1 && career.Starts >= 5, $"{name} Is a Winner at Last"), (career.Wins == 1, $"First Win for {name}"), (winners.Count == 2, $"Double for {trainer} at {track}"), (winners.Count == 2, $"{name} Leads a Double"),
				(horse.Lines.Count(l => l.Week >= 1 && l.Finish == 1 && l.StableWas == SeasonState.Mine) >= 3, $"{name} Does It Again"),
			], $"{name} Wins at {track}", $"{name} Wins for {trainer}", $"{name} Gets It Done");
		}

		var others = winners.Where(w => w != name).ToList();
		var deck = headline.Contains(Capitals(by)) ? $"{line.Jockey} up {(line.Stakes ? Ground(line) : $"in {Called(race)}")}" : $"By {by} {(line.Stakes ? Ground(line) : $"in {Called(race)}")}, {line.Jockey} up";
		return (headline, deck + others.Count switch { 0 => "", 1 => $"; {others[0]} makes it two for {Barn(s)}", _ => $"; {string.Join(", ", others.SkipLast(1))} and {others[^1]} win as well" });
	}

	private static (string, string) Beaten(SeasonState s, Horse horse, RaceLine line, PastRace race, string track, Rng rng)
	{
		var (name, winner, finish) = (horse.Name, line.Winner, line.Finish);
		var trainer = Trainer(s).Short;
		var by = Gap(line.Behind);
		var (near, faded) = (line.Behind is > 0.01 and < 0.38, finish > 3 && line.Places[0] <= 2);
		var headline = finish switch
		{
			2 => Choose(rng, Good, [(near, $"{name} Beaten {Capitals(by)}"), (near, $"{name} Loses It on the Wire"), (near, $"Close, but {winner} Wins"), (line.Stakes, $"{name} Second in the {InHead(Plain(race.Title), name).Title}"), (line.Places[0] == 1, $"{name} Caught in the Stretch")],
				$"{name} Second to {winner}", $"Only {winner} Beats {name}", $"{name} Finds One Too Good", $"Second Place for {name}", $"{name} Runs Second"),
			3 => Choose(rng, Good, [(near, $"{name} Beaten {Capitals(by)}"), (line.Stakes, $"{name} Third in the {InHead(Plain(race.Title), name).Title}")],
				$"{name} Third to {winner}", $"{name} Home in Third", $"Third Place for {name}", $"{name} Runs Third at {track}"),
			_ => Choose(rng, Good, [(faded, $"{name} Fades to {Cap(Ordinal(finish))}"), (line.Places[0] == 1, $"{name} Leads, {winner} Wins"), (line.Stakes, $"{winner} Takes the {InHead(Plain(race.Title), winner).Title}"), (line.Places.All(p => p > line.Field * 0.6) && line.Behind > 6, $"{name} Never in the Hunt")],
				$"{winner} Too Good for {name}", $"No Luck for {trainer} at {track}", $"{name} Only {Cap(Ordinal(finish))}", $"{name} Finds It Too Tough", $"A Day to Forget for {name}"),
		};
		var place = finish == 2 ? $"beaten {by}" : $"{Ordinal(finish)} of {Number(line.Field)}";
		return (headline, headline.Contains(winner) ? $"{line.Jockey} and {name} {place} in {Called(race)}" : $"{winner} wins {Called(race)}, {name} {(finish == 2 ? $"{by} behind" : place)}");
	}

	/// <summary>A Saturday without a runner of yours. The paper has to report something: the best race of the day.</summary>
	private static FrontPage WithoutYou(SeasonState s, string track, Rng rng)
	{
		var race = s.Results.Where(r => r.Week == s.Week).OrderByDescending(r => r.Cup).ThenByDescending(r => r.Purse).ThenBy(r => r.Number).FirstOrDefault();
		var (trainer, full) = Trainer(s);
		var page = new FrontPage();
		if (race == null || race.Names.Count < 2 || !Called(race).StartsWith("the "))
		{
			page.Headline = Choose(rng, Good, [], $"Quiet Saturday for {trainer}", $"{Cap(trainer)} Stays Home", "All Quiet on the Backstretch");
			page.Deck = $"No runners today for {Barn(s)}";
			page.Story = [$"There was racing at {track} this afternoon, and {Barn(s)} had nobody in it.", "The barn was quiet, and the horses were asleep by nine. A week without a race does a horse no harm, and many a trainer has wished for one more of them in the fall."];
			page.Caption = page.AtTheWire = $"The shedrow at {track} on Saturday evening.";
			return page;
		}
		var (winner, second, title, by) = (race.Names[0], race.Names[1], Plain(race.Title), Gap(Margin(race)));
		var who = s.Stables[race.Stables[0]].Trainer;
		var (head, whole) = InHead(title, winner);
		page.Race = race;
		page.Headline = Choose(rng, Longest, [(whole, $"{head} Goes to {winner}")], $"{winner} Takes the {head}");
		page.Deck = $"{who} wins the feature by {by}; no runners today for {Barn(s)}";
		page.Story = [$"{winner} won the {title}{(title.Contains(track) ? "" : $" at {track}")} this afternoon by {by} from {second}{(race.Names.Count > 2 ? $", with {race.Names[2]} third" : "")}. The time was {Units.Time(race.Time)}, and ${race.Purse * 6 / 10:N0} of the purse went to the barn of {who}."];
		if (s.Horses.Find(h => h.Id == race.Order[0]) is { LastRace: { } line } horse && line.Week == s.Week)
			page.Story.Add(Trip(horse, line, Margin(race)));
		page.Story.Add(rng.Pick([$"{Cap(full)} had no runners and spent the afternoon at the rail with everybody else.", $"Nobody ran for {full}. The horses had a quiet day of it, and a quiet day does a horse no harm.", $"{Cap(full)} sat this one out. Next Saturday is never far away."]));
		page.Caption = page.AtTheWire = $"The {title}, as our artist sees it.";
		return page;
	}

	// ---- The story ----

	private static List<string> Tell(SeasonState s, Horse horse, RaceLine line, PastRace race, Rng rng)
	{
		var (name, he, his, him) = (horse.Name, horse.He, horse.His, horse.Him);
		var (won, margin) = (line.Finish == 1, Margin(race));
		var (called, by) = (Called(race), Gap(won ? margin : line.Behind));
		// Another one of yours is called that.
		string One(int place) => race.Names.Count <= place ? "" : race.Stables[place] == SeasonState.Mine ? $"{his} stablemate {race.Names[place]}" : race.Names[place];
		var led = line.Places.All(p => p == 1);
		string lead;
		if (won && led)
			lead = $"{name} went to the front in {called} this afternoon and nobody came past {him}. At the wire {he} had {by} in hand over {One(1)}, with {line.Jockey} up.";
		else if (won && margin >= 5)
			lead = $"{name} had {called} to {him}self this afternoon. {Cap(One(1))} was second, and {by} behind. {line.Jockey} rode the winner.";
		else if (won && margin < 0.38)
			lead = $"It took all of the stretch, but at the wire {name} had {by} on {One(1)}, and {called} was {(his == "her" ? "hers" : "his")}. {line.Jockey} was up.";
		else if (won)
			lead = $"{name} won {called} this afternoon by {by}, {line.Jockey} up. {Cap(One(1))} was second.";
		else if (line.Finish == 2 && line.Behind < 0.38)
			lead = $"{name} lost {called} this afternoon by {by}, and {One(0)} won it. {line.Jockey} rode the second.";
		else if (line.Finish == 2)
			lead = $"{name} ran second to {One(0)} in {called} this afternoon, beaten {by}. {line.Jockey} was up.";
		else
			lead = $"{name} finished {Ordinal(line.Finish)} of {Number(line.Field)} in {called} this afternoon, {by} behind {One(0)}. {line.Jockey} was up.";
		var story = new List<string> { led ? lead : $"{lead} {Trip(horse, line, margin)}" };

		var note = line.Note.Length > 0 ? $" The chart has it “{line.Note}.”" : "";
		story.Add($"{Way(line.Furlongs)} took {Units.Time(line.WinningTime)} {Ground(line)}. {Owns(name)} figure is {line.Figure}.{note}");

		// The season so far, for whoever reads about this horse for the first time.
		var runs = horse.Lines.Where(l => l.Week >= 1 && l.StableWas == SeasonState.Mine).ToList();
		var (wins, purses, career) = (runs.Count(l => l.Finish == 1), runs.Sum(l => l.Earned), horse.Career());
		var season = won
			? career.Wins == 1 ? career.Starts == 1 ? $"{Cap(he)} had never raced before." : $"It was the first win of {his} life, at the {Ordinal(career.Starts)} try."
				: wins == 1 ? $"It was {his} first win of the season." : $"It was {his} {Ordinal(wins)} win of the season, and {his} purses now come to ${purses:N0}."
			: career.Starts == 1 ? $"It was the first race of {his} life." : wins > 0 ? $"{Cap(he)} has won {Number(wins)} of {Number(runs.Count)} this season." : career.Wins == 0 ? $"{Cap(he)} has yet to win a race." : "";
		var standing = Standing(s);
		if (season + standing != "")
			story.Add($"{season} {standing}".Trim());
		story.Add(Quote(horse, line, margin, rng));
		return story;
	}

	/// <summary>How the race went for one horse, from the calls of the chart.</summary>
	/// <param name="margin">Lengths between the first two.</param>
	public static string Trip(Horse horse, RaceLine line, double margin)
	{
		var (he, his) = (Cap(horse.He), horse.His);
		var (first, turn, finish) = (line.Places[0], line.Places[Math.Max(0, line.Places.Count - 2)], line.Finish);
		var back = line.Margins.Count > 0 ? line.Margins[0] : 0;
		var off = back >= 0.4 ? $", {Gap(back)} off the pace," : "";
		if (finish == 1)
			return (first, turn) switch
			{
				(1, 1) when line.Places.All(p => p == 1) => $"{he} led at every call.",
				(1, 1) => $"{he} led, lost the lead and had it back before the stretch.",
				(1, _) => $"{he} led early, was passed on the turn and came again in the stretch.",
				(_, 1) => $"{he} was {Ordinal(first)} early{off} and in front by the head of the stretch.",
				_ => $"{he} was {Ordinal(first)} early and {(turn < first ? "" : "still ")}{Ordinal(turn)} at the head of the stretch, {(margin < 1 ? "and got up in time" : margin < 4 ? "and went by from there" : "and then drew away from all of them")}.",
			};
		if (first == 1)
			return turn == 1 ? $"{he} led to the head of the stretch and was caught there." : finish <= 3 ? $"{he} led early, was passed on the turn and held on for {Ordinal(finish)}." : $"{he} led early and paid for it later.";
		var gained = first - finish;
		if (gained >= 3)
			return $"{he} was {Ordinal(first)} early and ran past {Number(gained)} of them, too late to do more.";
		if (gained <= -3)
			return $"{he} was {Ordinal(first)} early and lost {his} place when the running began.";
		if (back - line.Behind >= 1.5)
			return $"{he} was {Ordinal(first)} early{off} and had cut that to {Gap(line.Behind)} at the wire.";
		if (turn <= 2 && finish > 2)
			return $"{he} had every chance at the head of the stretch.";
		if (gained > 0)
			return $"{he} was {Ordinal(first)} early and passed {(gained == 1 ? "one" : "two")} of them by the wire.";
		return gained == 0 ? line.Places.All(p => p == finish) ? $"{he} was {Ordinal(finish)} at every call." : $"{he} was {Ordinal(first)} early, and {Ordinal(finish)} again at the wire." : $"{he} was {Ordinal(first)} early{off} and had little left for the stretch.";
	}

	private static string Way(double furlongs) => Units.DistanceName(furlongs) is var name && name.StartsWith("One mile") ? "The mile" + name[8..] : "The " + name[..1].ToLowerInvariant() + name[1..];

	private static string Ground(RaceLine line) => line.Surface switch { Surface.Turf => $"on {line.Going.ToString().ToLowerInvariant()} turf", Surface.Synthetic => "on the all-weather track", _ => $"on a {line.Going.ToString().ToLowerInvariant()} track" };

	/// <summary>Where the barn stands at the meet.</summary>
	private static string Standing(SeasonState s)
	{
		var full = Trainer(s).Full;
		string Wins(int n) => $"{Number(n)} {(n == 1 ? "win" : "wins")}";
		if (s.Meets.Find(m => m.Week == s.Week) is { } over)
			return over.Winner == SeasonState.Mine ? $"{Cap(full)} is leading trainer of the {over.Meet} with {Wins(over.Wins)}." : $"{over.Trainer} is leading trainer of the {over.Meet} with {Wins(over.Wins)}; {full} finished {Ordinal(over.MyRank)} with {Number(over.MyWins)}.";
		var (first, wins) = (s.Standings()[0], s.Me.MeetWins);
		if (wins == 0)
			return "";
		if (first.Id == SeasonState.Mine)
			return $"{Cap(full)} leads the trainers with {Wins(wins)}.";
		var gap = first.MeetWins - wins;
		return $"{Cap(full)} has {Wins(wins)} at the meet, {(gap == 0 ? "level with" : $"{Number(gap)} behind")} {first.Trainer}.";
	}

	private static string Quote(Horse horse, RaceLine line, double margin, Rng rng)
	{
		var (he, him, his, He) = (horse.He, horse.Him, horse.His, Cap(horse.He));
		var (first, field, finish) = (line.Places[0], line.Field, line.Finish);
		var (led, late, near) = (line.Places.All(p => p == 1), first > field * 0.6 && field >= 5, margin is > 0.01 and < 0.38);
		var said = finish == 1
			? Choose(rng, 200,
			[
				(led, $"{He} likes it in front, so I let {him}"), (led, "Nobody wanted the lead, so we took it"), (margin >= 5, "All I did was steer"), (margin >= 5, "I never had to ask"), (margin >= 5, "I looked round in the stretch, and there was nobody there"),
				(near, "I did not know until they put the number up"), (near, $"{He} put {his} head down at the right time"), (late, "I had a lot of horse and a long way to go"), (late && margin >= 2, "They came back to us, and then it was easy"),
			], $"{He} did all the work", $"You show {him} the wire and {he} does the rest", $"{He} felt good all the way round", $"{He} waited when I asked {him} to, and went when I asked {him} to", $"{He} was ready today. The barn did that, not me")
			: finish <= 3
			? Choose(rng, 200,
			[
				(line.Behind < 0.6, "One more jump and we had it"), (line.Behind < 0.6, "I thought we had it"), (first - finish >= 2, $"{He} was coming to them at the end"), (first - finish >= 2, "Give us another furlong and it is a different race"),
				(first == 1, $"{He} showed them the way, and one of them knew it better"), (first == 1, $"{He} had the lead and never had it easy"),
			], $"{He} ran {his} race, and somebody ran a better one", $"{He} tried, and you cannot ask for more than that", "We were beaten by a good one", $"{He} will win one like this")
			: Choose(rng, 200,
			[
				(first <= 2, $"{He} went off too fast, and I could not talk {him} out of it"), (first <= 2, $"{He} has the speed. Now we have to make it last"), (late, "We were too far back when the running began"), (late, $"{He} did not like it back there, and I cannot blame {him}"),
			], "We will put a line through that one", $"There is a race for {him}, and this was not it", $"{He} tried, and you cannot ask for more than that", "I asked, and there was not much there today");
		return $"“{said},” said {line.Jockey}.";
	}

	// ---- The rest of the page ----

	/// <summary>One of your other runners in a few words.</summary>
	private static string Short(RaceLine line, PastRace race) => line.Finish == 1 ? $"won {Called(race)} by {Gap(Margin(race))}, {line.Jockey} up" : $"{Ordinal(line.Finish)} of {Number(line.Field)} in {Called(race)}, beaten {Gap(line.Behind)}";

	/// <param name="Head">What kind of race it was.</param>
	/// <param name="Text">Who won it, by how much, who came next, and the time.</param>
	public sealed record Result(PastRace Race, string Head, string Text);

	/// <summary>All races of the day, as the paper prints them in small type.</summary>
	public static List<Result> Results(SeasonState s) => [.. s.Results.Where(r => r.Week == s.Week).OrderBy(r => r.Number).Select(race =>
	{
		var line = s.Horses.Find(h => h.Id == race.Order[0])?.Lines.FindLast(l => l.Week == race.Week && l.Race == race.Number);
		var called = Called(race);
		var trip = line == null ? "" : $", {Units.ShortDistance(line.Furlongs)} {(line.Surface == Surface.Synthetic ? "all-weather" : line.Surface.ToString().ToLowerInvariant())}";
		return new Result(race, Cap(called[(called.IndexOf(' ') + 1)..]) + trip, $"{race.Names[0]}{(race.Names.Count > 1 ? $" by {Gap(Margin(race))}" : "")}{string.Concat(race.Names.Skip(1).Take(2).Select(n => $", {n}"))}. {Units.Time(race.Time)}");
	})];
}
