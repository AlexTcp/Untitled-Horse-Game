using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HorseGame.Core;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Core.Training;

namespace HorseGame.Tests;

/// <summary>Is data/ complete and sound? A typo in a card should fail here, not in week 14 of somebody's season.</summary>
public static class ContentTests
{
	private static GameContent C => Shared.Content;

	private static readonly HashSet<string> CardEffects =
	[
		"fitness", "freshness", "edge", "train", "look", "lookCeiling", "lookSurfaces", "surface", "settle", "teach", "nature", "nextRace", "blinkers", "point", "sound", "stayHome",
		"hard", "gentle", "draw", "sets", "cash", "cashPerHorse", "scout", "scoutClaims", "claimDiscount", "secretary", "market", "marketDiscount", "repeat",
	];

	private static readonly HashSet<string> EventEffects =
	[
		"allFreshness", "allFitness", "allEdge", "settleAll", "reputation", "cash", "rail", "readMystery", "readYoungest", "readBest", "gainCard", "cardChoice", "soundAll", "coughRisk", "stalls", "riders", "sets", "scout", "draw",
	];

	private static readonly HashSet<string> Perks =
	[
		"sets", "care", "nature", "gallopEase", "trainGate", "gateStart", "gateSafe", "look", "risk", "heal", "workEase", "recovery", "market", "marketLook", "sale", "partner", "riders", "turfWork", "trainFoot", "trainYoung", "claimLook",
	];

	[Test]
	public static void NamesAndIdsAreUnique()
	{
		void Unique(string what, IEnumerable<string> ids)
		{
			var twice = ids.GroupBy(i => i).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
			Check.That(twice.Count == 0, $"{what} used twice: {string.Join(", ", twice)}");
		}
		Unique("card ids", C.Cards.Select(c => c.Id));
		Unique("card names", C.Cards.Select(c => c.Name));
		Unique("staff ids", C.Staff.Select(c => c.Id));
		Unique("quirk ids", C.Quirks.Select(c => c.Id));
		Unique("sires", C.Sires.Select(c => c.Name));
		Unique("trainers", C.Trainers.Select(c => c.Trainer));
		Unique("stables", C.Trainers.Select(c => c.Stable));
		Unique("jockeys", C.Jockeys.Select(c => c.Name));
		Unique("stakes", C.Stakes.Select(c => c.Name));
		Unique("barns", C.Barns.Select(c => c.Id));
		Unique("events", C.Events.Select(c => c.Id));
		Unique("horse names", C.Names.Whole);
	}

	[Test]
	public static void CardsMakeSense()
	{
		foreach (var card in C.Cards)
		{
			Check.That(card.Name != "" && card.About != "", $"{card.Id} has a name and a line of colour");
			Check.That(card.Effects.Count > 0, $"{card.Id} does something");
			Check.Between(0, 3, card.Sets, $"{card.Id} sets");
			Check.That(card.Refined != null || card.Once, $"{card.Id} can be refined");
			foreach (var version in new[] { card, Effects.Resolve(card, true) })
			{
				foreach (var e in version.Effects)
				{
					Check.That(CardEffects.Contains(e.Kind), $"{card.Id}: unknown effect '{e.Kind}'");
					Effects.Holds(e.When, new Horse(), false); // throws when unknown
					if (e.Kind is "train" or "look")
						Check.That(e.Attrs.Length > 0, $"{card.Id}: '{e.Kind}' says what");
					if (e.Kind is "look" or "lookCeiling" or "lookSurfaces" or "surface")
						Check.That(e.Noise > 0, $"{card.Id}: '{e.Kind}' says how exactly");
					if (e.Kind == "teach")
						C.Quirk(e.What);
				}
				Check.That(CardText.Lines(version).Count > 0, $"{card.Id} can be read");
			}
		}
		foreach (var family in Enum.GetValues<CardFamily>())
			Check.That(C.Cards.Any(c => c.Family == family), $"there are {family} cards");
	}

	[Test]
	public static void EverythingReferredToExists()
	{
		foreach (var barn in C.Barns)
		{
			foreach (var card in barn.Deck)
				C.Card(card);
			foreach (var member in barn.Staff)
				C.StaffMember(member);
			Check.That(barn.Perks.Keys.All(Perks.Contains), $"{barn.Id}: known perks");
			Check.That(barn.Horses.Count <= barn.Stalls, $"{barn.Id}: room for its horses");
			var care = barn.Deck.Count(c => C.Card(c).Family == CardFamily.Care);
			Check.That(care >= 1, $"{barn.Id}: some care in the deck");
		}
		foreach (var member in C.Staff)
		{
			C.Card(member.Card);
			Check.That(member.Perks.Keys.All(Perks.Contains), $"{member.Id}: known perks");
		}
		foreach (var trainer in C.Trainers.Where(t => t.Jockey != ""))
			Check.That(C.Jockeys.Any(j => j.Name == trainer.Jockey), $"{trainer.Id}: first call {trainer.Jockey} rides here");
		foreach (var e in C.Events)
		{
			Check.That(e.Choices.Any(c => c.Cost == 0), $"{e.Id}: a choice that costs nothing");
			foreach (var effect in e.Choices.SelectMany(c => c.Effects))
			{
				Check.That(EventEffects.Contains(effect.Kind), $"{e.Id}: unknown effect '{effect.Kind}'");
				if (effect.Kind == "gainCard")
					C.Card(effect.What);
			}
		}
	}

	[Test]
	public static void TheCalendarCanBeRun()
	{
		for (var week = 1; week <= SeasonState.LastWeek; week++)
			C.Track(C.Meet(week).Track);
		foreach (var meet in C.Meets)
		{
			var track = C.Track(meet.Track);
			foreach (var surface in meet.Surfaces.Keys)
				Check.That(track.Courses.Any(c => c.Surface.ToString() == surface), $"{meet.Id}: {track.Name} has {surface}");
			foreach (var type in meet.Mix.Keys)
				Check.That(Enum.TryParse<RaceType>(type, out _) && meet.Purses.ContainsKey(type), $"{meet.Id}: {type} has a purse");
			Check.That(meet.Tags.SequenceEqual(meet.Tags.Order()), $"{meet.Id}: tags in order");
		}
		foreach (var stakes in C.Stakes)
		{
			var course = C.Track(C.Meet(stakes.Week).Track).Courses.FirstOrDefault(c => c.Surface == stakes.Surface);
			Check.That(course != null && course.Distances.Contains(stakes.Furlongs), $"{stakes.Name}: {stakes.Furlongs} furlongs on the {stakes.Surface} can be run there");
			Check.That(stakes.Ages != "2yo" || stakes.Week >= BookWriter.BabyRaces, $"{stakes.Name}: two-year-olds race by then");
			if (stakes.Berth != "")
				Check.That(C.Stakes.Any(s => s.Cup && s.Name == stakes.Berth), $"{stakes.Name}: its berth leads to a Cup race");
		}
		Check.That(C.Stakes.Count(s => s.Cup) >= 4, "Cup Day has a card worth the name");
		Check.That(C.Stakes.Where(s => s.Cup).All(s => s.Week == SeasonState.LastWeek), "and it is the last day");
	}

	/// <summary>Real people, horses, tracks and races stay out. The list is of names the word lists could plausibly drift toward.</summary>
	[Test]
	public static void NothingRealIsNamed()
	{
		string[] real =
		[
			// Trainers and jockeys, by surname where the surname alone would point at them.
			"Baffert", "Pletcher", "Asmussen", "Mott", "Lukas", "Zito", "Mandella", "Attfield", "Frostad", "Casse", "Chad Brown", "Brad Cox", "McGaughey", "Motion", "Clement", "Drysdale", "Frankel", "O'Brien",
			"Gosden", "Stoute", "Appleby", "Mullins", "Elliott", "Weld", "Fabre", "Waller", "Moody", "Shirreffs", "Sadler", "Maker", "Servis", "Ortiz", "Prat", "Velazquez", "Castellano", "Rosario", "Saez",
			"Gaffalione", "Husbands", "Wilson", "Kimura", "Dettori", "Buick", "Bejarano", "Desormeaux", "Stevens", "Bailey", "Shoemaker", "Arcaro", "Pincay", "Cordero", "Krone", "Day", "Borel", "Smith",
			// Tracks and races.
			"Woodbine", "Fort Erie", "Saratoga", "Belmont", "Aqueduct", "Churchill", "Keeneland", "Santa Anita", "Del Mar", "Gulfstream", "Pimlico", "Oaklawn", "Hialeah", "Monmouth", "Tampa Bay", "Fair Grounds", "Laurel",
			"Hastings", "Assiniboia", "Century Mile", "Turfway", "Ascot", "Epsom", "Longchamp", "Flemington", "Breeders' Cup", "Kentucky", "Preakness", "Travers", "Queen's Plate", "King's Plate", "Sovereign Award", "Eclipse Award",
			// Horses.
			"Secretariat", "Man o' War", "Seattle Slew", "Affirmed", "Citation", "American Pharoah", "Justify", "Seabiscuit", "Ruffian", "Zenyatta", "Rachel Alexandra", "Northern Dancer", "Nijinsky", "Storm Cat", "Tapit",
			"Curlin", "Into Mischief", "Danzig", "Mr. Prospector", "A.P. Indy", "Smarty Jones", "Barbaro", "Funny Cide", "Winx", "Galileo", "Dubawi", "Sea the Stars", "Shergar", "Red Rum", "Phar Lap", "Kelso", "Forego",
			"Whirlaway", "War Admiral", "Swaps", "Nashua", "Buckpasser", "Damascus", "Dr. Fager", "Spectacular Bid", "Alydar", "Cigar", "Holy Bull", "Skip Away", "Ghostzapper", "Tiznow", "Flightline", "Gun Runner",
			"California Chrome", "Nyquist", "Medina Spirit", "Mandaloun", "Authentic", "Tiz the Law", "Maximum Security", "Country House", "Orb", "Animal Kingdom", "Mine That Bird", "Big Brown", "Street Sense",
			"Wonder Gadot", "Lexie Lou", "Dance Smartly", "Peaks and Valleys", "Wando", "Mighty Heart", "Sandpit", "Calumet", "Godolphin", "Coolmore", "Juddmonte", "Claiborne", "Stronach", "WinStar", "Darley",
		];
		var ours = new List<(string Where, string Text)>();
		foreach (var file in Directory.GetFiles(Path.Combine(Shared.Root, "data"), "*.json"))
			ours.Add((Path.GetFileName(file), File.ReadAllText(file)));
		// Ordinary words that are also surnames or horses are fine in a sentence, a card or a horse's name, but not as a person's name.
		string[] words = ["Day", "Motion", "Maker", "Orb", "Smith", "Stevens", "Wilson", "Frankel", "Moody", "Justify", "Authentic", "Citation", "Cigar", "Bailey"];
		foreach (var (where, text) in ours)
			foreach (var name in real.Except(words))
				Check.That(!Regex.IsMatch(text, $@"\b{Regex.Escape(name)}\b"), $"{where} names {name}");
		foreach (var person in C.Trainers.Select(t => t.Trainer).Concat(C.Jockeys.Select(j => j.Name)).Concat(C.Names.People).Concat(C.Names.Surnames))
			foreach (var name in real)
				Check.That(!Regex.IsMatch(person, $@"\b{Regex.Escape(name)}\b"), $"{person} shares a name with somebody real");
		// Names put together by the horse maker are checked as they come out.
		var maker = new HorseMaker(C);
		var rng = Rng.Stream(7, "names");
		var made = Enumerable.Range(0, 4000).Select(i => maker.Make(rng, new HorseOrder { Age = 2 + i % 5 }).Name).ToList();
		Check.Equal(made.Count, made.Distinct().Count(), "every horse has its own name");
		Check.That(made.All(n => n.Length <= 18), "registered names have at most 18 characters");
		var taken = made.Where(n => real.Contains(n)).ToList();
		Check.That(taken.Count == 0, $"real champions' names came out: {string.Join(", ", taken)}");
	}

	[Test]
	public static void TextsAreClean()
	{
		foreach (var file in Directory.GetFiles(Path.Combine(Shared.Root, "data"), "*.json"))
		{
			var text = File.ReadAllText(file);
			foreach (Match m in Regex.Matches(text, "\"(?:about|text|rule|result|hint|title|perkText|plan|origin)\": \"([^\"]*)\""))
			{
				var line = m.Groups[1].Value;
				Check.That(!line.Contains("  ") && !line.Contains(" ,") && !line.Contains(" ."), $"{Path.GetFileName(file)}: spacing in \"{line}\"");
				Check.That(!line.Contains('—') && !line.Contains(" - "), $"{Path.GetFileName(file)}: a dash in \"{line}\"");
				Check.That(!Regex.IsMatch(line, @"\b(whips?|bets?|betting|odds|wager|slaughter|euthan)\b", RegexOptions.IgnoreCase), $"{Path.GetFileName(file)}: not in this game: \"{line}\"");
			}
		}
	}

	[Test]
	public static void RandomStreamsAreStable()
	{
		var a = Rng.Stream(42, "book:7");
		var b = Rng.Stream(42, "book:7");
		var c = Rng.Stream(42, "book:8");
		var same = true;
		var differs = false;
		for (var i = 0; i < 100; i++)
		{
			var x = a.Next();
			same &= x == b.Next();
			differs |= x != c.Next();
			Check.That(x is >= 0 and < 1, "0 to 1");
		}
		Check.That(same && differs, "the same name gives the same numbers, another name others");
		var rng = Rng.Stream(1, "normal");
		var draws = Enumerable.Range(0, 20000).Select(_ => rng.Normal(10, 2)).ToList();
		Check.Near(10, draws.Average(), 0.06, "mean of a bell curve");
		Check.Near(2, Math.Sqrt(draws.Average(d => (d - 10) * (d - 10))), 0.06, "and its width");
	}
}
