using System;
using System.Collections.Generic;
using System.Linq;
using HorseGame.Core;
using HorseGame.Core.Racing;
using HorseGame.Race.Hud;

namespace HorseGame.Race;

/// <summary>Something the caller says, and how long it stands there when no other line follows.</summary>
public sealed record Line(double At, double Until, string Text);

/// <summary>
/// Turns what happened in a race into the words of a race caller. First it notes everything worth saying and for how
/// long it is news. Then it talks its way through the race: whenever it has breath, it says the most important thing
/// that is still true, with the places and margins of that very moment. It never knows more than the crowd does.
/// </summary>
public sealed class Caller
{
	/// <summary>Calls that may cut a sentence short, but never before it could be read.</summary>
	private const int Urgent = 9;
	private const double Read = 1.6;

	private sealed record Note(double From, double Until, int Weight, Func<double, string> Say)
	{
		public bool Done;
	}

	/// <summary>One horse at one moment: metres run, metres out from the rail, lengths behind the leader.</summary>
	private readonly record struct Spot(int Runner, double Run, double Out, double Behind);

	private readonly RaceShow _show;
	private readonly RaceRecording _race;
	private readonly RacePath _path;
	private readonly double _wire;
	private readonly Rng _rng;
	private readonly List<Note> _notes = [];
	private readonly Dictionary<string, int> _said = [];

	/// <summary>The runner last said to be in front, and how often there was time for small talk.</summary>
	private int _front = -1, _chats;

	private Caller(RaceShow show)
	{
		(_show, _race, _path) = (show, show.Recording, show.Recording.Path);
		_wire = show.Result.FinalTime + _race.ClockStart;
		_rng = Rng.Stream((ulong)(show.Result.FinalTime * 1000), "caller:" + show.Title);
	}

	public static List<Line> Call(RaceShow show) => new Caller(show).Talk();

	private List<Line> Talk()
	{
		Start();
		Fractions();
		Turn();
		Trouble();
		Stretch();
		Finish();
		var lines = new List<Line>();
		var (quiet, weight) = (0.0, 0);
		var (lastTurn, home) = (When(_path.StretchStart - Math.PI * _path.Course.TurnRadius), When(_path.StretchStart));
		for (double time = 0; time < _wire + 16; time += 0.1)
		{
			string text = null;
			// A sentence is allowed to end before the next begins, unless something big happens.
			foreach (var note in _notes.Where(n => !n.Done && n.From <= time && time <= n.Until).OrderByDescending(n => n.Weight))
			{
				if (time < quiet && (note.Weight < Urgent || note.Weight <= weight || time < quiet - 2.2 || time < lines[^1].At + Read))
					continue;
				note.Done = true;
				if ((text = note.Say(time)) == null)
					continue;
				weight = note.Weight;
				break;
			}
			// Nothing new for a while, and nothing about to happen: time for a look around.
			if (text == null && time > quiet + (time < lastTurn ? 3 : 5) && time > 20 && time < home - 5 && !_notes.Exists(n => !n.Done && n.Weight is 4 or > 6 && n.From > time && n.From < time + 5))
				(text, weight) = (LookAround(time), 1);
			if (text == null)
				continue;
			// In the stretch nothing stays true for long.
			var until = time + (time < home || time > _wire ? 2.8 + text.Length * 0.05 : 1.8 + text.Length * 0.034);
			quiet = time + 1.3 + text.Length * 0.042;
			// Words about the leader are over when another horse takes the lead.
			var leader = Field(time)[0];
			if (time < _wire && text.Contains(Name(leader)))
			{
				_front = leader.Runner;
				var stale = Math.Max(LosesTheLead(leader.Runner, time, until), time + Read);
				(until, quiet) = (Math.Min(until, stale), Math.Min(quiet, stale));
			}
			lines.Add(new Line(time, until, text));
		}
		return lines;
	}

	private void Tell(double from, double lasts, int weight, Func<double, string> say) => _notes.Add(new Note(from, from + lasts, weight, say));

	// ---- What the caller sees ----

	/// <summary>The field from first to last.</summary>
	private Spot[] Field(double time)
	{
		var spots = Enumerable.Range(0, _race.Runners).Select(i => (Runner: i, Now: _race.At(time, i))).OrderByDescending(p => p.Now.S).ToArray();
		return [.. spots.Select(p => new Spot(p.Runner, p.Now.S, p.Now.D, (spots[0].Now.S - p.Now.S) / Units.Length))];
	}

	/// <summary>When another horse has its head in front of this one, looking no further than <paramref name="until"/>.</summary>
	private double LosesTheLead(int runner, double time, double until)
	{
		for (; time < until; time += RaceRecording.FrameTime)
		{
			var f = Field(time);
			if (f[0].Runner != runner && f.First(s => s.Runner == runner).Behind > 0.12)
				return time;
		}
		return until;
	}

	/// <summary>When the leader comes to a point of the course.</summary>
	private double When(double run)
	{
		var i = _race.Frames.FindIndex(f => f.Max(r => r.S) >= run);
		return i < 0 ? _wire : i * RaceRecording.FrameTime;
	}

	private string Name(Spot spot) => _show.Runners[spot.Runner].Horse;

	private static string By(double lengths) => Units.Margin(Math.Max(0.02, lengths));

	private static string Place(int place) => new[] { "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth", "ninth", "tenth", "eleventh", "twelfth", "thirteenth", "fourteenth", "fifteenth", "sixteenth" }[place];

	/// <summary>One of several ways to put it, never the same twice in a row.</summary>
	private string Pick(params string[] ways)
	{
		var least = ways.Min(w => _said.GetValueOrDefault(Shape(w)));
		var way = _rng.Pick(ways.Where(w => _said.GetValueOrDefault(Shape(w)) == least).ToList());
		_said[Shape(way)] = least + 1;
		return way;
	}

	/// <summary>A sentence without its names and numbers.</summary>
	private string Shape(string text)
	{
		foreach (var runner in _show.Runners)
			text = text.Replace(runner.Horse, "#");
		return string.Concat(text.Where(c => !char.IsDigit(c)));
	}

	/// <summary>"24 and three-fifths": fractions are called in fifths of a second, as they always were.</summary>
	private static string Clock(double seconds)
	{
		var fifths = (int)(seconds * 5 + 1e-6);
		var whole = fifths / 5;
		var text = whole >= 60 ? $"{whole / 60}:{whole % 60:00}" : whole.ToString();
		return text + new[] { " flat", " and a fifth", " and two-fifths", " and three-fifths", " and four-fifths" }[fifths % 5];
	}

	/// <summary>Where a horse is on the track, when that is worth a word.</summary>
	private static string Lane(Spot spot) => spot.Out < 1.9 ? " along the rail" : spot.Out > 5.2 ? " on the outside" : "";

	// ---- What there is to say ----

	/// <summary>In turn: the player's horses, the leader, those in the middle.</summary>
	private string LookAround(double time)
	{
		var f = Field(time);
		var mine = f.Where(s => _show.Runners[s.Runner].Mine).ToList();
		var turn = _chats++;
		if (turn % 2 == 0 && mine.Count > 0)
		{
			var own = mine[turn / 2 % mine.Count];
			var place = Array.IndexOf(f, own);
			return place == 0
				? Pick($"{Name(own)} shows them the way, by {By(f[1].Behind)}.", $"{Name(own)} is still in front, with {By(f[1].Behind)} to spare.")
				: Pick($"{Name(own)} is {Place(place)}{Lane(own)}, {By(own.Behind)} off the lead.", $"{Name(own)} is lying {Place(place)}{Lane(own)}, with {By(own.Behind)} to make up.", $"In {Place(place)}{Lane(own)} it's {Name(own)}, {By(own.Behind)} behind the leader.");
		}
		return turn % 4 == 1 || f.Length < 6
			? Pick($"{Name(f[0])} shows them the way by {By(f[1].Behind)}, {Name(f[1])} is second.", $"It's {Name(f[0])} from {Name(f[1])} and {Name(f[2])}.")
			: Pick($"{Name(f[2])} is third{Lane(f[2])}, then come {Name(f[3])} and {Name(f[4])}.", $"{Name(f[3])} is fourth, and {Name(f[4])} fifth{Lane(f[4])}.");
	}

	private void Start()
	{
		Tell(0.05, 0.5, Urgent + 1, _ => Pick("And they're off!", "They're off!", "And away they go!"));
		// A length or more lost at the gate is seen by everybody.
		var slow = _race.Events.Where(e => e.Kind == RaceEventKind.SlowStart && e.Value > 1.6).OrderByDescending(e => e.Value).ToList();
		if (slow.Count > 0)
		{
			var name = _show.Runners[slow[0].Runner].Horse;
			Tell(1.7, 2.5, 7, _ => slow[0].Value > 7
				? Pick($"{name} was left standing in the gate!", $"{name} missed the break badly.", $"{name} came out long after the others.")
				: Pick($"{name} was slowly away.", $"{name} missed the break.", $"{name} was slow to leave the gate."));
		}
		else
			Tell(1.7, 1.5, 3, _ => Pick("A good, even start.", "They came away in good order.", "A clean break for all of them."));
		var first = _race.Events.Find(e => e.Kind == RaceEventKind.Lead);
		if (first.Kind == RaceEventKind.Lead)
			Tell(first.Time + 0.3, 6, 7, time =>
			{
				var f = Field(time);
				var next = f.Length > 1 ? f[1] : f[0];
				return next.Behind < 0.8 && f.Length > 1
					? Pick($"{Name(f[0])} and {Name(next)} go on for the early lead.", $"{Name(f[0])} shows speed, and {Name(next)} is right there too.", $"Up front it's {Name(f[0])}, but {Name(next)} won't let that one get away.")
					: Pick($"{Name(f[0])} goes to the front.", $"{Name(f[0])} is hustled up to take the early lead.", $"It's {Name(f[0])} who wants the lead, and gets it.");
			});
		// Then once through the field, back to front.
		Tell(first.Time + 4.5, 9, 4, time =>
		{
			var f = Field(time);
			if (_front != f[0].Runner)
				return Pick($"Now {Name(f[0])} has gone on, {Name(f[1])} is second.", $"{Name(f[0])} has worked a way to the front, from {Name(f[1])}.");
			return f.Length < 5 ? null : Pick(
				$"{Name(f[1])} is second, {By(f[1].Behind)} back, then {Name(f[2])} and {Name(f[3])}.",
				$"{Name(f[1])} sits second, {Name(f[2])} is third{Lane(f[2])}, and {Name(f[3])} is next.",
				$"Behind the leader come {Name(f[1])}, {Name(f[2])} and {Name(f[3])}.");
		});
		Tell(first.Time + 9, 14, 3, time =>
		{
			var f = Field(time);
			var last = f[^1];
			return last.Behind < 3 ? Pick($"Only {By(last.Behind)} from first to last.", $"They are all in a bunch, {By(last.Behind)} covers the field.")
				: Pick($"{Name(last)} trails, {By(last.Behind)} off the lead.", $"At the back of the pack is {Name(last)}, with {By(last.Behind)} to find.", $"And the last of them is {Name(last)}, {By(last.Behind)} behind.");
		});
		foreach (var e in _race.Events.Where(e => e.Kind == RaceEventKind.Pulling && _path.Distance - _race.At(e.Time, e.Runner).S > 700).Take(1))
			Tell(e.Time + 0.2, 4, 5, _ =>
			{
				var name = _show.Runners[e.Runner].Horse;
				return Pick($"{name} is fighting the rider down there.", $"{name} wants to go faster than the rider does.", $"{name} is pulling hard.");
			});
	}

	private void Fractions()
	{
		var before = -1;
		foreach (var e in _race.Events.Where(e => e.Kind == RaceEventKind.Call))
		{
			var at = e.Value + _race.ClockStart;
			var quarters = _race.At(at, e.Runner).S / (2 * Units.Furlong);
			var whole = (int)Math.Round(quarters);
			if (Math.Abs(quarters - whole) > 0.1)
				continue; // the eighth pole has its own call
			var still = e.Runner == before;
			before = e.Runner;
			var part = whole switch { 1 => "quarter", 2 => "half", 3 => "three-quarters", 4 => "mile", _ => "mile and a quarter" };
			var clock = Clock(e.Value);
			Tell(at + 0.15, 3.5, 8, time =>
			{
				var f = Field(time);
				var leader = f[0].Runner == e.Runner ? $"{Name(f[0])}{(still ? " still" : "")} leads by {By(f[1].Behind)}" : $"and now {Name(f[0])} is in front";
				return whole == 1
					? Pick($"The opening quarter in {clock}. {Capital(leader)}.", $"{clock} for the first quarter, {leader}.")
					: Pick($"The {part} in {clock}, {leader}.", $"{Capital(part)} in {clock}. {Capital(leader)}.", $"They have gone the {part} in {clock}, and {leader.Replace("and now", "now")}.");
			});
		}
		// Between the calls of a long race there is time to look around.
		var turn = _path.StretchStart - Math.PI * _path.Course.TurnRadius;
		if (turn > 700)
			Tell(When(turn - 330), 9, 4, time =>
			{
				var f = Field(time);
				var own = Array.FindIndex(f, s => _show.Runners[s.Runner].Mine);
				return own > 2
					? Pick($"Down the backstretch, and {Name(f[own])} is {Place(own)}, {By(f[own].Behind)} off the lead.", $"{Name(f[own])} is lying {Place(own)}{Lane(f[own])}, with {By(f[own].Behind)} to make up.")
					: Pick($"Down the backstretch it's {Name(f[0])} by {By(f[1].Behind)}, {Name(f[1])} second and {Name(f[2])} third.", $"Along the backstretch they go, {Name(f[0])}, {Name(f[1])} and {Name(f[2])}.");
			});
	}

	private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];

	/// <summary>Around the last turn: who is moving, and how.</summary>
	private void Turn()
	{
		var start = _path.StretchStart - Math.PI * _path.Course.TurnRadius;
		if (start < 120)
			return;
		var enters = When(start);
		Tell(enters, 3, 7, time =>
		{
			var f = Field(time);
			return f[1].Behind < 1
				? Pick($"Into the turn, and {Name(f[1])} is right alongside {Name(f[0])}.", $"They go into the far turn with {Name(f[0])} and {Name(f[1])} together.")
				: Pick($"Into the far turn, {Name(f[0])} by {By(f[1].Behind)}.", $"{Name(f[0])} takes them into the turn, {By(f[1].Behind)} clear of {Name(f[1])}.");
		});
		// Every second and a half on the turn: has anybody made up ground in the last four seconds?
		var told = new HashSet<int>();
		for (var time = enters + 2.5; time < When(_path.StretchStart) - 0.5; time += 1.5)
			Tell(time, 1.4, 6, now =>
			{
				var (f, old) = (Field(now), Field(now - 4));
				var best = -1;
				var most = 1.2;
				for (var k = 1; k < f.Length; k++)
				{
					var was = old.First(s => s.Runner == f[k].Runner);
					var gained = was.Behind - f[k].Behind + 0.4 * (Array.IndexOf(old, was) - k);
					if (gained > most && f[k].Behind < 9 && !told.Contains(f[k].Runner))
						(best, most) = (k, gained);
				}
				if (best < 0)
					return null;
				told.Add(f[best].Runner);
				var name = Name(f[best]);
				var where = f[best].Out > 4 ? "on the outside" : f[best].Out < 2.2 ? "along the inside" : "between horses";
				return best <= 2
					? Pick($"{name} is moving up {where}, only {By(f[best].Behind)} off the lead.", $"Here comes {name} {where}!", $"{name} goes after the leader {where}.")
					: Pick($"{name} is picking them up {where}.", $"{name} starts to roll {where}.", $"{name} is making ground {where}, now {Place(best)}.");
			});
		Tell((enters + When(_path.StretchStart)) / 2, 3, 4, time =>
		{
			var wide = Field(time).Where(s => s.Out > 6 && s.Behind < 8).OrderByDescending(s => s.Out).FirstOrDefault();
			return wide.Out > 0 ? Pick($"{Name(wide)} is caught {Paths(wide.Out)} wide.", $"{Name(wide)} is going the long way round, {Paths(wide.Out)} wide.") : null;
		});
	}

	/// <summary>Horses side by side take a little more than a metre each.</summary>
	private static string Paths(double out_) => new[] { "three", "four", "five", "six", "seven", "eight" }[Math.Clamp((int)(out_ / 1.25) - 2, 0, 5)];

	private void Trouble()
	{
		foreach (var e in _race.Events)
		{
			if (e.Runner < 0)
				continue;
			var name = _show.Runners[e.Runner].Horse;
			if (e.Kind == RaceEventKind.Blocked)
				Tell(e.Time, 1.5, 6, _ => Pick($"{name} is looking for room.", $"{name} has nowhere to go.", $"{name} is stuck behind a wall of horses."));
			else if (e.Kind == RaceEventKind.Clear)
				Tell(e.Time, 2, 6, _ => Pick($"{name} finds a way through.", $"{name} gets clear at last.", $"There's a gap, and {name} goes for it."));
		}
	}

	private void Stretch()
	{
		var home = When(_path.StretchStart);
		Tell(home, 2.5, Urgent, time =>
		{
			var f = Field(time);
			return f[1].Behind < 0.7
				? Pick($"And into the stretch they come, {Name(f[0])} and {Name(f[1])} together!", $"They turn for home, {Name(f[0])} and {Name(f[1])} head and head!")
				: Pick($"And into the stretch, {Name(f[0])} by {By(f[1].Behind)}!", $"They turn for home and {Name(f[0])} is still in front!", $"Top of the stretch, {Name(f[0])} leads, {Name(f[1])} is second.").Replace(" still", Led(f[0].Runner, time) ? " still" : "");
		});
		var eighth = When(_path.Distance - Units.Furlong);
		Tell(eighth, 2, Urgent, time =>
		{
			var f = Field(time);
			return Pick($"An eighth of a mile to go, {Name(f[0])} by {By(f[1].Behind)}!", $"Inside the last furlong, {Name(f[0])} leads {Name(f[1])} by {By(f[1].Behind)}!", $"A furlong left, and it's {Name(f[0])} from {Name(f[1])}!");
		});
		foreach (var e in _race.Events.Where(e => e.Kind == RaceEventKind.Lead && e.Time > home + 1))
			Tell(e.Time, 1.6, Urgent + 1, time => Field(time)[0].Runner != e.Runner || _front == e.Runner ? null
				: Pick($"{_show.Runners[e.Runner].Horse} takes over!", $"{_show.Runners[e.Runner].Horse} gets to the front!", $"And now it's {_show.Runners[e.Runner].Horse}!"));
		foreach (var e in _race.Events.Where(e => e.Kind == RaceEventKind.Lead && e.Time <= home + 1 && e.Value > 400))
			Tell(e.Time, 2.5, 7, time => Field(time)[0].Runner != e.Runner || _front == e.Runner ? null
				: Pick($"{_show.Runners[e.Runner].Horse} takes over the lead.", $"There's a new leader, {_show.Runners[e.Runner].Horse}.", $"{_show.Runners[e.Runner].Horse} has got to the front."));
		// The run to the wire, as it looks from the stand.
		foreach (var (left, lasts) in new[] { (290.0, 3.0), (110.0, 2.0) })
		{
			var from = When(_path.Distance - left);
			if (from > home + 2)
				Tell(from, lasts, left > 200 ? 6 : 8, time =>
				{
					var (f, old) = (Field(time), Field(time - 2));
					var gap = f[1].Behind;
					var was = old.First(s => s.Runner == f[1].Runner).Behind - old.First(s => s.Runner == f[0].Runner).Behind;
					var (first, second) = (Name(f[0]), Name(f[1]));
					return gap < 0.35 ? Pick($"{first} and {second}, nothing between them!", $"{second} is right there with {first}!", $"It's {first} and {second}, stride for stride!")
						: gap < was - 0.25 ? Pick($"{second} is closing on {first}!", $"{second} is coming, {By(gap)} to make up!", $"Here comes {second}, after {first}!")
						: gap > was + 0.25 && gap > 4 ? Pick($"{first} is running away from them, {By(gap)} clear!", $"{first} opens up by {By(gap)}!")
						: gap > was + 0.25 && gap > 1.5 ? Pick($"{first} is drawing away!", $"{first} opens up by {By(gap)}!")
						: gap > 2.5 ? Pick($"{first} by {By(gap)}, {second} is second!", $"Still {By(gap)} for {first}, and {second} is next!")
						: Pick($"{first} is holding on, {By(gap)} in front of {second}!", $"{second} is trying, but {first} keeps finding more!", $"{first} by {By(gap)}, {second} is second!");
				});
		}
		// And when it is close in the last yards.
		Tell(When(_path.Distance - 42), 1, 8, time =>
		{
			var f = Field(time);
			return f[1].Behind > 0.6 ? null : Pick($"{Name(f[1])} and {Name(f[0])}, here's the wire!", $"They come to the wire, {Name(f[0])} and {Name(f[1])}!");
		});
	}

	/// <summary>Whether a horse was already in front a while ago.</summary>
	private bool Led(int runner, double time) => Field(Math.Max(0, time - 8))[0].Runner == runner;

	private void Finish()
	{
		var order = _show.Result.Runners;
		var (winner, second) = (_show.Runners[order[0].Index].Horse, _show.Runners[order[1].Index].Horse);
		var margin = order[1].Behind;
		if (Photo.Taken(_show))
			Tell(_wire + 0.15, 1.5, Urgent + 3, _ => Pick("They hit the wire together! It's a photo!", $"{(_rng.Chance(0.5) ? winner + " and " + second : second + " and " + winner)}, on the line together! Too close to call!"));
		else
			Tell(_wire + 0.1, 1.5, Urgent + 3, _ => margin > 5
				? Pick($"{winner} wins it going away, by {By(margin)}!", $"It's all {winner}, by {By(margin)}!")
				: margin > 1.5 ? Pick($"{winner} wins by {By(margin)}!", $"And {winner} takes it by {By(margin)}!") : Pick($"{winner} gets there, by {By(margin)}!", $"{winner} holds on to win by {By(margin)}!").Replace("holds on to win", Led(order[0].Index, _wire) ? "holds on to win" : "gets up to win"));
		if (order.Count > 2)
		{
			var third = _show.Runners[order[2].Index].Horse;
			var gap = order[2].Behind - margin;
			Tell(order[2].Time + _race.ClockStart + (Photo.Taken(_show) ? Photo.Told : 1.5), 6, 8, _ => (!Photo.Taken(_show) ? "" : margin < 0.01 ? "The photo cannot split them, it's a dead heat! " : $"The photo says {winner}, by {By(margin)}. ")
				+ (gap < 0.22 ? $"{second} was second, just ahead of {third}." : Pick($"{second} was second and {third} third.", $"{second} runs second, {third} is third.")));
		}
		var mine = order.Find(r => _show.Runners[r.Index].Mine);
		if (mine is { Position: > 3 })
			Tell(mine.Time + _race.ClockStart + 1, 9, 6, _ => $"{_show.Runners[mine.Index].Horse} comes home {Place(mine.Position - 1)}.");
	}
}
