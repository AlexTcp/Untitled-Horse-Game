using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;

namespace HorseGame.Audio;

/// <summary>
/// Tries all of <see cref="Sound"/> without a loudspeaker and leaves with exit code 1 when something is wrong:
/// godot --headless --audio-driver Dummy --path . res://scenes/dev/sound_check.tscn [-- --save=FOLDER]
/// With a folder it also writes down what would have been heard (stereo floats), which tools/audio/mix.py measures.
/// </summary>
public partial class SoundCheck : Node
{
	private readonly List<Vector2> _heard = [];
	private AudioEffectCapture _ear;
	private Sound _sound;
	private string _folder;
	private int _failed;

	public override async void _Ready()
	{
		Engine.MaxFps = 60;
		_folder = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--save="))?["--save=".Length..];
		try
		{
			Silence();
			await Everything();
			await Warnings();
			await Crossings();
			await Races();
			Sliders();
			if (_folder != null)
				await Listen();
		}
		catch (Exception error)
		{
			Expect("no exceptions", false, error.ToString());
		}
		GD.Print(_failed == 0 ? "SOUND OK" : $"SOUND: {_failed} FAILED");
		GetTree().Quit(_failed == 0 ? 0 : 1);
	}

	public override void _Process(double delta)
	{
		if (_ear?.GetFramesAvailable() is > 0 and var frames)
			_heard.AddRange(_ear.GetBuffer(frames));
	}

	private void Expect(string what, bool good, string detail = "")
	{
		GD.Print($"{(good ? "ok  " : "FAIL")} {what}{(detail == "" ? "" : ": " + detail)}");
		if (!good)
			_failed++;
	}

	/// <summary>A new Sound in place of the old one, and silence.</summary>
	private async Task Fresh()
	{
		_sound.Free();
		AddChild(_sound = new Sound());
		await Wait(0.3);
		_heard.Clear();
	}

	/// <summary>Until nothing plays on a bus any more. Sound runs on its own clock, so counting seconds is not enough.</summary>
	private async Task Quiet(string bus)
	{
		for (var frame = 0; frame < 300 && Playing(bus).Any(); frame++)
			await Frame();
		await Wait(0.05);
	}

	private SignalAwaiter Frame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

	/// <summary>The time Sound has counted in this frame, a long one as a short one. The clock would run ahead of it on a busy machine.</summary>
	private double Step => Math.Min(GetProcessDeltaTime(), 0.05);

	private async Task Wait(double seconds)
	{
		for (var passed = 0.0; passed < seconds; passed += Step)
			await Frame();
	}

	private IEnumerable<AudioStreamPlayer> Playing(string bus) => _sound.GetChildren().OfType<AudioStreamPlayer>().Where(p => p.Playing && p.Bus == bus);
	private static string File(AudioStreamPlayer player) => player.Stream.ResourceName != "" ? player.Stream.ResourceName : player.Stream.ResourcePath.GetFile().GetBaseName();

	// ---- The checks ----

	/// <summary>Before there is a node nothing happens, and nothing breaks.</summary>
	private void Silence()
	{
		Sound.Play("click");
		Sound.Play(null);
		Sound.Ambience("barn");
		Sound.Music("title");
		Sound.Race(1, 1, "dirt");
		Sound.MasterVolume = 0.8f;
		Expect("without a node all calls do nothing", AudioServer.BusCount == 1 && AudioServer.GetBusVolumeDb(0) == 0);
		AddChild(_sound = new Sound());
		var again = new Sound();
		AddChild(again);
		again.QueueFree();
		RemoveChild(_sound);
		AddChild(_sound);
		Expect("coming back does not build it twice", _sound.GetChildCount() == 16, $"{_sound.GetChildCount()} players");
		var buses = Enumerable.Range(0, AudioServer.BusCount).Select(i => AudioServer.GetBusName(i)).ToArray();
		Expect("buses once each", buses.SequenceEqual(["Master", "Music", "Ambience", "Effects", "Hooves"]), string.Join(" ", buses));
		Expect("one limiter on Master", AudioServer.GetBusEffectCount(0) == 1 && AudioServer.GetBusEffect(0, 0) is AudioEffectHardLimiter);
		Expect("a volume set before the node was there holds", Math.Abs(AudioServer.GetBusVolumeDb(0) + 3.23f) < 0.05f, $"{AudioServer.GetBusVolumeDb(0):0.00} dB");
		_ear = new AudioEffectCapture { BufferLength = 4 };
		AudioServer.AddBusEffect(0, _ear);
	}

	/// <summary>Every file in the folder can be played by its name, and variants take turns.</summary>
	private async Task Everything()
	{
		string Plain(string file) => file.Length > 2 && file[^2] == '_' && char.IsDigit(file[^1]) ? file[..^2] : file;
		var files = DirAccess.GetFilesAt("res://assets/audio").Where(f => f.EndsWith(".wav") || f.EndsWith(".ogg")).Select(f => f.GetBaseName()).ToList();
		var names = files.Select(Plain).Distinct().ToList();
		var silent = new List<string>();
		foreach (var name in names)
		{
			Sound.Play(name);
			if (!Playing("Effects").Any(p => Plain(File(p)) == name))
				silent.Add(name);
			await Frame();
		}
		Expect($"{names.Count} names from {files.Count} files", names.Count > 30 && silent.Count == 0, string.Join(" ", silent));
		Expect("never more than 16 at once", Playing("Effects").Count() <= 16);

		var last = "";
		var seen = new HashSet<string>();
		var repeats = 0;
		await Fresh();
		for (var i = 0; i < 14; i++)
		{
			await Quiet("Effects");
			Sound.Play("hoof_turf");
			var now = Playing("Effects").Select(File).Single(f => f.StartsWith("hoof_turf"));
			repeats += now == last ? 1 : 0;
			seen.Add(last = now);
		}
		Expect("variants take turns", repeats == 0 && seen.Count == 4, $"{repeats} repeats, {seen.Count} variants");
		await Quiet("Effects");
		Sound.Play("cant");
		Sound.Play("cant");
		Expect("two calls in one moment are one sound", Playing("Effects").Count(p => File(p) == "cant") == 1);
	}

	/// <summary>Unknown names are reported once (count the warnings in the output) and play nothing.</summary>
	private async Task Warnings()
	{
		await Fresh();
		var before = Playing("Effects").Count();
		for (var i = 0; i < 5; i++)
			Sound.Play("whip");
		Sound.Play("");
		Sound.Play("click", float.NaN);
		Sound.Play("click", -1);
		Sound.Ambience("nowhere");
		Sound.Ambience("nowhere");
		await Wait(0.1);
		Expect("unknown names and bad volumes play nothing", Playing("Effects").Count() <= before && !Playing("Ambience").Any());
		Sound.Ambience(null);
	}

	/// <summary>One loop gives way to the next without a hole, a jump or a leftover, however fast the wishes change.</summary>
	private async Task Crossings()
	{
		Sound.Ambience("barn");
		await Wait(1.7);
		var barn = Playing("Ambience").Single();
		var full = barn.VolumeLinear;
		Expect("an ambience is up after 1.5 s", Math.Abs(full - 1) < 0.01, $"{full:0.00}");
		Sound.Ambience("track");
		double low = 9, high = 0, jump = 0, before = 1, time = 0;
		while (Playing("Ambience").Count() > 1 || time < 0.2)
		{
			await Frame();
			time += Step;
			var own = Playing("Ambience").ToDictionary(File, p => p.VolumeLinear / (File(p) == "track" ? Mathf.DbToLinear(2) : 1));
			var power = Math.Sqrt(own.Values.Sum(v => v * v));
			(low, high) = (Math.Min(low, power), Math.Max(high, power));
			jump = Math.Max(jump, Math.Abs(own.GetValueOrDefault("barn") - before));
			before = own.GetValueOrDefault("barn");
			if (time > 4)
				break;
		}
		Expect("two ambiences cross over in 1.5 s", time is > 1.3 and < 1.8, $"{time:0.00} s");
		Expect("and stay as loud together", low > 0.9 && high < 1.1, $"{low:0.00} to {high:0.00}");
		Expect("in small steps", jump < 0.08, $"{jump:0.000}");
		foreach (var name in new[] { "barn", "track", "", "barn", "rain", "track", "barn" })
		{
			Sound.Ambience(name);
			await Wait(0.12);
		}
		await Wait(2);
		Expect("after a change of mind only the last one plays", Playing("Ambience").Count() == 1 && File(Playing("Ambience").Single()) == "barn");

		Sound.Music("title");
		await Wait(0.5);
		Expect("music from silence starts at once", Playing("Music").Single().VolumeLinear > 0.99f);
		Sound.Music("morning");
		await Wait(0.6);
		Expect("the old piece goes first", Playing("Music").Count() == 1 && File(Playing("Music").Single()) == "title");
		await Wait(1.6);
		Expect("then the new one is alone", Playing("Music").Count() == 1 && File(Playing("Music").Single()) == "morning");
		Sound.Music("");
		await Wait(2.2);
		Sound.Music("morning");
		await Wait(0.3);
		var at = Playing("Music").Single().GetPlaybackPosition();
		Expect("a piece that comes back goes on with its next section", at is > 8.4f and < 10, $"at {at:0.00} s");
		Sound.Play("call_to_post");
		await Wait(1.2);
		Expect("music makes room for the bugle", Playing("Music").Single().VolumeLinear < 0.3f, $"{Playing("Music").Single().VolumeLinear:0.00}");
		Sound.Play("gate_bell");
		await Wait(0.4);
		Expect("the bell ends the bugle", !Playing("Effects").Any(p => File(p) == "call_to_post"));
		await Wait(3.5);
		Expect("and the music comes back", Playing("Music").Single().VolumeLinear > 0.93f, $"{Playing("Music").Single().VolumeLinear:0.00}");
	}

	/// <summary>Whatever a race asks for and however slow the frames are, the level moves in small steps, and it ends in silence.</summary>
	private async Task Races()
	{
		var wild = new[] { 0.2f, 1, 0, float.NaN, 0.7f, -3, 99, float.PositiveInfinity, 0.01f, 1, 1, 0.4f };
		var grounds = new[] { "dirt", "wet", "", null, "turf", "synthetic", "mud", "wet", "dirt", "turf", "dirt", "dirt" };
		double jump = 0, loudest = 0;
		Dictionary<string, float> Levels() => Playing("Hooves").Concat(Playing("Ambience").Where(p => File(p) == "crowd_roar")).GroupBy(File).ToDictionary(g => g.Key, g => g.Max(p => p.VolumeLinear));
		var before = Levels();
		for (var frame = 0; frame < 360; frame++)
		{
			// A camera that cuts four times a second, then settles.
			var i = Math.Min(frame / 15, 23) % 12;
			Sound.Race(wild[i], wild[(i + 5) % 12], grounds[i]);
			if (frame % 5 == 0)
				OS.DelayMsec(70);                            // a slow frame at every cut, as while a race is still loading
			await Frame();
			var now = Levels();
			foreach (var name in now.Keys.Union(before.Keys))
				jump = Math.Max(jump, Math.Abs(now.GetValueOrDefault(name) - before.GetValueOrDefault(name)));
			loudest = Math.Max(loudest, now.Values.DefaultIfEmpty().Max());
			before = now;
		}
		Expect("wild values never jump", jump < 0.16 && loudest is > 0.8 and < 1.5, $"largest step {jump:0.00}, loudest {loudest:0.00}");
		Expect("the music is held back", Playing("Music").Single().VolumeLinear is > 0.4f and < 0.65f, $"{Playing("Music").Single().VolumeLinear:0.00}");
		for (var frame = 0; frame < 240; frame++)
		{
			Sound.Race(0, 0, "");
			await Frame();
		}
		await Wait(3);
		Expect("Race(0, 0, \"\") stops everything", !Playing("Hooves").Any() && !Playing("Ambience").Any(p => File(p) == "crowd_roar"));
		for (var frame = 0; frame < 30; frame++)
		{
			Sound.Race(1, 0.5f, "turf");
			await Frame();
		}
		var ran = Playing("Hooves").Any(p => File(p) == "hooves_turf");
		await Wait(6);
		Expect("a race that just goes away falls silent as well", ran && !Playing("Hooves").Any() && !Playing("Ambience").Any(p => File(p) == "crowd_roar"));
	}

	private void Sliders()
	{
		Sound.MusicVolume = 0;
		var muted = AudioServer.IsBusMute(AudioServer.GetBusIndex("Music"));
		Sound.MusicVolume = 7;
		Expect("sliders work at once and stay between 0 and 1", muted && !AudioServer.IsBusMute(AudioServer.GetBusIndex("Music")) && Sound.MusicVolume == 1);
		(Sound.MasterVolume, Sound.EffectsVolume, Sound.MusicVolume, Sound.AmbienceVolume) = (0.8f, 0.9f, 0.6f, 0.7f);
	}

	// ---- What it sounds like, written down ----

	private void Note(string what) => _marks.Add(FormattableString.Invariant($"{_heard.Count} {what}"));
	private readonly List<string> _marks = [];

	private void Keep(string name)
	{
		using (var file = System.IO.File.Create(Path.Combine(_folder, name + ".f32")))
			file.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(_heard)));
		System.IO.File.WriteAllLines(Path.Combine(_folder, name + ".txt"), _marks);
		_heard.Clear();
		_marks.Clear();
	}

	/// <summary>Three scenes at the volumes the game starts with, and the joins of some loops as the engine plays them.</summary>
	private async Task Listen()
	{
		await Fresh();
		Sound.Music("morning");
		Sound.Ambience("barn");
		await Wait(5);
		foreach (var name in new[] { "click", "page", "draw", "play", "stamp", "canter", "munch", "cant", "coins", "spend", "nail", "hook", "bell_small", "gold", "good", "bad", "snort", "hoof_step" })
		{
			Note(name);
			Sound.Play(name, 1, 0);
			await Wait(name is "gold" or "bell_small" or "munch" or "canter" ? 3.6 : 2);
		}
		Keep("barn");

		await Fresh();
		Sound.Ambience("track");
		await Wait(2);
		Note("track");
		await Wait(3);
		Note("call_to_post");
		Sound.Play("call_to_post", 0.7f, 0);
		await Wait(9);
		Note("gate_bell");
		Sound.Play("gate_bell", 1, 0);
		// Away from the gate close by, down the far side, round the turn and home past the stand.
		(double At, float Hooves, float Crowd)[] race = [(0, 0.9f, 0.5f), (4, 0.7f, 0.35f), (10, 0.15f, 0.25f), (16, 0.3f, 0.45f), (20, 0.8f, 0.8f), (24, 1, 1), (27, 0.6f, 1), (31, 0, 0.5f), (34, 0, 0)];
		var cheered = false;
		for (double time = 0; time < 36; time += GetProcessDeltaTime())
		{
			var next = Array.FindIndex(race, 1, p => p.At > time);
			if (next < 0)
				next = race.Length - 1;                    // over: the last leg stays at its end
			var (a, b) = (race[next - 1], race[next]);
			var u = (float)Math.Clamp((time - a.At) / (b.At - a.At), 0, 1);
			Sound.Race(Mathf.Lerp(a.Hooves, b.Hooves, u), Mathf.Lerp(a.Crowd, b.Crowd, u), "dirt");
			if (!cheered && time > 24)
			{
				cheered = true;
				Note("crowd_cheer");
				Sound.Play("crowd_cheer");
			}
			await Frame();
		}
		Keep("race");

		await Fresh();
		(Sound.MasterVolume, Sound.EffectsVolume, Sound.MusicVolume, Sound.AmbienceVolume) = (1, 1, 1, 1);
		Sound.Ambience("track");
		Sound.Music("title");
		for (var frame = 0; frame < 480; frame++)
		{
			Sound.Race(1, 1, "dirt");
			if (frame % 60 == 0)
				Sound.Play(new[] { "gate_bell", "crowd_cheer", "gold", "stamp" }[frame / 60 % 4]);
			await Frame();
		}
		Keep("everything");
		await Fresh();

		// As the engine plays them, not as the file has them.
		var probe = new AudioStreamPlayer();
		AddChild(probe);
		foreach (var name in new[] { "morning", "barn", "hooves_dirt", "click", "gate_bell" })
		{
			var path = $"res://assets/audio/{name}{(ResourceLoader.Exists($"res://assets/audio/{name}.wav") ? ".wav" : ".ogg")}";
			var stream = (AudioStream)GD.Load<AudioStream>(path).Duplicate();
			if (stream is AudioStreamOggVorbis ogg)
				ogg.Loop = name != "gate_bell";
			probe.Stream = stream;
			_heard.Clear();
			probe.Play(name is "click" or "gate_bell" ? 0 : (float)stream.GetLength() - 1);
			await Wait(2);
			probe.Stop();
			await Wait(0.2);
			Keep("engine_" + name);
		}
	}
}
