using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;

namespace HorseGame.Race;

/// <summary>
/// A race of some weeks ago, put together again for a picture. In the last furlong everybody is where the charts have them, in
/// their own colours and with the number and the rider of that day; how they got there is made up. Of a race far away only
/// the line of one horse is known: the company it ran in is made up as well.
/// </summary>
public static class Remembered
{
	/// <summary>Seconds from the gate to the point where the clock starts.</summary>
	private const double ToTheClock = 2;

	/// <summary>The last call before the wire is an eighth of a mile out.</summary>
	private const double Stretch = Units.Furlong;

	/// <summary>Horses side by side need this much room, and nobody shares a path with one closer than this many lengths before or behind.</summary>
	private const double Path = 1.25, Clear = 1.35;

	/// <summary>One of the runners, and how many lengths it was behind the first at the last call and on the wire.</summary>
	private sealed record Seen(ShowRunner Runner, double Turning, double Home)
	{
		public double Across;

		/// <summary>Lengths behind the first when that one still has so many metres to go.</summary>
		public double Behind(double left)
		{
			var t = Math.Clamp(1 - left / Stretch, 0, 1);
			return Turning + (Home - Turning) * t * t * (3 - 2 * t);
		}
	}

	public static RaceShow Of(SeasonState season, GameContent content, Horse horse, RaceLine line)
	{
		var show = RaceShow.Before(season, content, line);
		var rng = Rng.Stream(season.Seed, $"remembered:{horse.Id}:{line.Week}:{line.Race}");
		var past = season.Results.Find(r => r.Week == line.Week && r.Number == line.Race && content.Track(r.Track).Code == line.Track && r.Order.Contains(horse.Id));
		var field = past != null ? Known(season, content, past, line, rng) : Strangers(season, content, horse, line, rng);
		Spread(field, show.Path, rng);

		// In the order of the posts, as a recording has them.
		var posts = field.OrderBy(s => s.Runner.Number).ToList();
		show.Runners = [.. posts.Select(s => s.Runner)];
		(show.Recording, show.Result) = Run(show.Path, field, posts, line.WinningTime);
		return show;
	}

	/// <summary>Everybody who ran, in the order they finished.</summary>
	private static List<Seen> Known(SeasonState season, GameContent content, PastRace past, RaceLine line, Rng rng)
	{
		var free = Enumerable.Range(1, past.Order.Count).ToList();
		var field = past.Order.Select((id, place) =>
		{
			var other = season.Horse(id);
			var its = other?.Lines.FindLast(l => l.Week == line.Week && l.Race == line.Race && l.Track == line.Track);
			var stable = season.Stables[past.Stables[place]];
			free.Remove(its?.Post ?? 0);
			return new Seen(new ShowRunner
			{
				Id = id, Horse = past.Names[place], Jockey = its?.Jockey ?? rng.Pick(content.Jockeys).Name, Stable = stable.Name, Trainer = stable.Trainer, Look = other?.Look ?? Look(rng), Silks = stable.Silks, Number = its?.Post ?? 0, Mine = past.Stables[place] == SeasonState.Mine, Blinkers = its?.Blinkers == true,
			}, its is { Margins.Count: > 1 } ? its.Margins[^2] : past.Behind[place], past.Behind[place]);
		}).ToList();
		foreach (var seen in field.Where(s => s.Runner.Number == 0))
		{
			seen.Runner.Number = free[0];
			free.RemoveAt(0);
		}
		return field;
	}

	/// <summary>The horse among others whose names nobody wrote down.</summary>
	private static List<Seen> Strangers(SeasonState season, GameContent content, Horse horse, RaceLine line, Rng rng)
	{
		var posts = Enumerable.Range(1, line.Field).Where(p => p != line.Post).ToList();
		var riders = content.Jockeys.Select(j => j.Name).Where(n => n != line.Jockey).ToList();
		var stables = season.Stables.Select((s, i) => (Stable: s, Number: i)).Where(s => s.Number != SeasonState.Mine && s.Number != line.StableWas).Select(s => s.Stable).ToList();
		rng.Shuffle(posts);
		rng.Shuffle(riders);
		rng.Shuffle(stables);
		// Those before it are spread over the room there was, those behind follow at some distance.
		var margins = new double[line.Field];
		for (var i = 1; i < margins.Length; i++)
			margins[i] = i == line.Finish - 1 ? line.Behind : i < line.Finish - 1 ? line.Behind * Math.Pow(i / (line.Finish - 1.0), 1.2) * rng.Range(0.9, 1) : margins[i - 1] + rng.Range(0.2, 2.6);
		var turning = line.Margins.Count > 1 ? line.Margins[^2] : line.Behind;
		return [.. margins.Select((behind, place) =>
		{
			if (place == line.Finish - 1)
				return new Seen(new ShowRunner { Id = horse.Id, Horse = horse.Name, Jockey = line.Jockey, Stable = season.Stables[line.StableWas].Name, Look = horse.Look, Silks = season.Stables[line.StableWas].Silks, Number = line.Post, Mine = line.StableWas == SeasonState.Mine, Blinkers = line.Blinkers }, turning, behind);
			var other = place - (place > line.Finish - 1 ? 1 : 0);
			var stable = stables[other % stables.Count];
			return new Seen(new ShowRunner { Id = -1 - other, Horse = place == 0 ? line.Winner : place == 1 ? line.Second : "", Jockey = riders[other % riders.Count], Stable = stable.Name, Look = Look(rng), Silks = stable.Silks, Number = posts[other], Blinkers = rng.Chance(0.2) }, Math.Max(0, behind * rng.Range(0.55, 1.05) + rng.Range(0, 0.8)), behind);
		})];
	}

	/// <summary>A horse like most.</summary>
	private static HorseLook Look(Rng rng)
	{
		var look = new HorseLook
		{
			Coat = rng.Pick([Coat.Bay, Coat.Bay, Coat.Bay, Coat.DarkBay, Coat.DarkBay, Coat.Chestnut, Coat.Chestnut, Coat.Grey]), Shade = rng.Next(), Face = rng.Pick([FaceMark.None, FaceMark.None, FaceMark.Star, FaceMark.Star, FaceMark.Strip, FaceMark.Blaze, FaceMark.Snip]), FaceSize = rng.Next(),
			Height = rng.Normal(1, 0.018, 0.955, 1.05), Build = rng.Normal(0.1, 0.4, -1, 1),
		};
		for (var leg = 0; leg < 4; leg++)
			look.Socks[leg] = rng.Chance(0.25) ? rng.Range(0.12, 0.7) : 0;
		return look;
	}

	/// <summary>Gives everybody a path for the run to the wire: nearest to the rail where there is room.</summary>
	private static void Spread(List<Seen> field, RacePath path, Rng rng)
	{
		var paths = (int)((path.Course.Width - 2) / Path);
		var first = rng.Int(0, 3);
		foreach (var seen in field)
		{
			var way = Enumerable.Range(0, paths).OrderBy(w => w < first ? 1 : 0).ThenBy(w => w).FirstOrDefault(w => field.TakeWhile(o => o != seen).All(o => Math.Abs(o.Across - (1.4 + w * Path)) > 0.1 || Enumerable.Range(0, 11).All(i => Math.Abs(o.Behind(i * Stretch / 10) - seen.Behind(i * Stretch / 10)) > Clear)));
			seen.Across = 1.4 + way * Path;
		}
	}

	/// <summary>The recording and the result of such a race.</summary>
	private static (RaceRecording, RaceResult) Run(RacePath path, List<Seen> field, List<Seen> posts, double winning)
	{
		var pace = path.Distance / winning;
		var recording = new RaceRecording(path, field.Count) { ClockStart = ToTheClock };
		double First(double time) => time < ToTheClock ? RacePath.RunUp * ((time / ToTheClock) * (time / ToTheClock) - 1) : (time - ToTheClock) * pace;
		double Home(Seen seen) => winning + seen.Home * Units.Length / pace;
		recording.Events.Add(new RaceEvent(0, RaceEventKind.Off, -1));
		var last = field.Max(Home) + ToTheClock + 1;
		for (var step = 0; step * RaceRecording.FrameTime < last; step++)
		{
			var time = step * RaceRecording.FrameTime;
			var (first, before) = (First(time), First(time - RaceRecording.FrameTime));
			var share = Math.Clamp(first / (path.Distance * 0.5), 0, 1);
			recording.Frames.Add([.. posts.Select((seen, post) =>
			{
				double At(double lead) => lead - Units.Length * seen.Behind(path.Distance - lead) * Math.Clamp(lead / (path.Distance * 0.5), 0, 1);
				var home = time >= Home(seen) + ToTheClock;
				var flags = first > path.StretchStart ? RunnerFlags.RightLead : RunnerFlags.None;
				if (step == 0)
					flags = RunnerFlags.InGate;
				else if (home)
					flags |= RunnerFlags.Finished;
				else if (path.Distance - first < 320 && !(seen == field[0] && field.Count > 1 && field[1].Home > 4.5))
					flags |= seen.Home > seen.Turning + 3 ? RunnerFlags.Tiring : RunnerFlags.Asked;
				return new RunnerFrame { S = (float)At(first), D = (float)(1.15 + post * RaceSim.StallWidth + (seen.Across - 1.15 - post * RaceSim.StallWidth) * share), V = (float)Math.Max(0, step == 0 ? 0 : (At(first) - At(before)) / RaceRecording.FrameTime), Reserve = 0.2f, Effort = 0.95f, Flags = flags };
			})]);
		}
		var result = new RaceResult { Path = path, Fractions = [winning] };
		for (var place = 0; place < field.Count; place++)
		{
			var (seen, index) = (field[place], posts.IndexOf(field[place]));
			recording.Events.Add(new RaceEvent(Home(seen) + ToTheClock, RaceEventKind.Finish, index, Home(seen)));
			result.Runners.Add(new RunnerResult { Entrant = new Entrant { HorseId = seen.Runner.Id, Name = seen.Runner.Horse }, Index = index, Position = place + 1, Time = Home(seen), Behind = seen.Home, Calls = [new PointOfCall(place + 1, seen.Home)] });
		}
		return (recording, result);
	}
}
