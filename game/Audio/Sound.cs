using System;
using System.Collections.Generic;
using Godot;

namespace HorseGame.Audio;

/// <summary>
/// Every sound in the game by name. Main adds one of these; everything else calls the static methods. While there is none,
/// as in tests, they do nothing.
/// The files are made by tools/audio, which brings each group to one loudness. How loud a sound is in the game is decided here.
/// </summary>
public partial class Sound : Node
{
	private const string Folder = "res://assets/audio/";
	private const string MusicBus = "Music", AmbienceBus = "Ambience", EffectsBus = "Effects", HoovesBus = "Hooves";

	// Levels in dB with the slider at the top. They suit sliders that start out near 0.8, 0.9, 0.6 and 0.7.
	private const float EffectsLevel = 0, MusicLevel = 9, AmbienceLevel = 6;

	/// <summary>
	/// How a sound is used: its level in dB on top of that of its bus, when to let go of it early (in seconds), and whether
	/// a new one silences the last.
	/// </summary>
	private readonly record struct Way(float Level = 0, float End = 0, bool Alone = false);

	private static readonly Dictionary<string, Way> Ways = new()
	{
		// Under the player's hand all the time, so kept small.
		["click"] = new(-3), ["page"] = new(-3), ["draw"] = new(-4), ["play"] = new(-2), ["cant"] = new(-1), ["stamp"] = new(-2), ["hook"] = new(-5),
		["coins"] = new(-2), ["spend"] = new(-2), ["nail"] = new(-2), ["bell_small"] = new(-2), ["gold"] = new(-1), ["good"] = new(-2),
		["bad"] = new(-2),
		// Horses in the barn and on the training track. The munching is a loop; a few bites answer a card.
		["snort"] = new(-5), ["munch"] = new(-9, End: 2.6f, Alone: true), ["hoof_step"] = new(-4), ["canter"] = new(-3, Alone: true),
		// The races.
		["call_to_post"] = new(1, Alone: true), ["gate_bell"] = new(2, Alone: true), ["crowd_cheer"] = new(2, Alone: true),
		["shutter"] = new(1), ["hoof_dirt"] = new(-2), ["hoof_turf"] = new(-2),
	};

	/// <summary>The same for loops: dB on top of the level of the bus.</summary>
	private static readonly Dictionary<string, float> LoopLevels = new()
	{
		["track"] = 2, ["rain"] = 1, ["hooves_dirt"] = 3, ["hooves_turf"] = 3, ["hooves_wet"] = 3, ["crowd_roar"] = 0,
	};

	/// <summary>
	/// Where the sections of each piece begin, in seconds (check.py --score prints them). A piece that comes back goes on
	/// with the section after the one it was left in, so that a short week does not always hear the same opening.
	/// </summary>
	private static readonly Dictionary<string, float[]> Sections = new()
	{
		["morning"] = [0, 8.58f, 25.72f, 42.85f, 51.43f, 68.57f, 85.71f],
		["evening"] = [0, 21.82f, 43.63f, 65.45f, 87.26f],
		["title"] = [0, 9.01f, 27f, 45f, 63f, 81f, 98.99f],
	};

	private static Sound _it;
	private static float _master = 1, _effects = 1, _music = 1, _ambience = 1;

	private readonly Dictionary<string, List<AudioStream>> _files = [];
	private readonly Dictionary<string, AudioStream> _endless = [];
	private readonly Dictionary<string, (ulong At, int Pick)> _last = [];
	private readonly Dictionary<string, float> _left = [];
	private readonly HashSet<string> _missing = [];
	private readonly RandomNumberGenerator _random = new();
	private readonly Shot[] _shots = new Shot[16];
	private readonly Deck _band, _around, _field, _stands;
	private AudioEffectLowPassFilter _air;
	private float _hooves, _crowd, _hoovesAsked, _crowdAsked, _sinceAsked;

	// ---- What the game calls ----

	/// <summary>Plays a sound once, one of its variants when there are several. An unknown name is reported once.</summary>
	public static void Play(string name, float volume = 1, float pitchSpread = 0.04f) => _it?.Strike(name, volume, pitchSpread);

	/// <summary>"barn", "track", "rain" or "" for none.</summary>
	public static void Ambience(string name) => _it?._around.Want(name);

	/// <summary>"title", "morning", "evening" or "" for none.</summary>
	public static void Music(string name) => _it?._band.Want(name);

	/// <summary>
	/// Called every frame by a race: how near and strong the hooves are and how loud the crowd is, both 0 to 1, on "dirt",
	/// "turf" or "wet" ground. Race(0, 0, "") stops it, and so does not calling it any more.
	/// </summary>
	public static void Race(float hooves, float crowd, string ground) => _it?.Follow(hooves, crowd, ground);

	public static float MasterVolume { get => _master; set => Slide("Master", ref _master, value, 0); }
	public static float EffectsVolume { get => _effects; set => Slide(EffectsBus, ref _effects, value, EffectsLevel); }
	public static float MusicVolume { get => _music; set => Slide(MusicBus, ref _music, value, MusicLevel); }
	public static float AmbienceVolume { get => _ambience; set => Slide(AmbienceBus, ref _ambience, value, AmbienceLevel); }

	// ---- The node ----

	public Sound()
	{
		Name = "Sound";
		ProcessMode = ProcessModeEnum.Always;
		_band = new Deck(this, MusicBus, leave: 2, enter: 0.15f, wait: 1.2f);
		_around = new Deck(this, AmbienceBus, leave: 1.5f, enter: 1.5f);
		_field = new Deck(this, HoovesBus, leave: 0.4f, enter: 0.4f);
		_stands = new Deck(this, AmbienceBus, leave: 0.6f, enter: 0.6f);
		for (var i = 0; i < _shots.Length; i++)
			AddChild((_shots[i] = new Shot()).Player);
	}

	public override void _EnterTree()
	{
		MakeBuses();
		// From the disk now, so that the first click of the day is not late.
		foreach (var name in Ways.Keys)
			Variants(name);
		_it = this;
		(MasterVolume, EffectsVolume, MusicVolume, AmbienceVolume) = (_master, _effects, _music, _ambience);
	}

	public override void _ExitTree()
	{
		if (_it == this)
			_it = null;
		// The audio thread lets go of a stopped sound with its next mix, some hundredths of a second away. If the game ends
		// before that, the engine complains of resources still in use.
		foreach (var child in GetChildren())
			(child as AudioStreamPlayer)?.Stop();
		OS.DelayMsec((int)(Math.Max(0, AudioServer.GetTimeToNextMix()) * 1000) + 15);
	}

	public override void _Process(double delta)
	{
		// After a long frame everything goes on from where it was.
		var step = Math.Min((float)delta, 0.05f);
		foreach (var shot in _shots)
			shot.Step(step);
		_sinceAsked += step;
		if (_sinceAsked > 0.4f)
			(_hoovesAsked, _crowdAsked) = (0, 0);        // the race is gone, or waits: it falls silent as well
		// Hooves follow a change of camera quickly, a crowd takes its time.
		_hooves = Ease(_hooves, _hoovesAsked, step, 0.14f, 0.30f);
		_crowd = Ease(_crowd, _crowdAsked, step, 0.45f, 0.60f);
		if (_hooves == 0)
			_field.Want("");
		if (_crowd == 0)
			_stands.Want("");
		_field.Gain = Mathf.Pow(_hooves, 1.2f);
		_stands.Gain = Mathf.Pow(_crowd, 1.3f);
		_air.CutoffHz = 500 * Mathf.Pow(28, Mathf.Pow(_hooves, 0.6f));      // far away only the thunder is left
		// The band makes room: a lot for the bugle, a little for a race.
		var room = Sounding("call_to_post") ? 0.25f : _hooves + _crowd > 0.05f ? 0.5f : 1;
		_band.Gain = Ease(_band.Gain, room, step, 1.2f, 0.20f);
		_band.Step(step);
		_around.Step(step);
		_field.Step(step);
		_stands.Step(step);
	}

	/// <summary>Music, Ambience and Effects run into Master, where a limiter catches what adds up. Hooves pass through the air first.</summary>
	private void MakeBuses()
	{
		foreach (var name in new[] { MusicBus, AmbienceBus, EffectsBus, HoovesBus })
		{
			if (AudioServer.GetBusIndex(name) >= 0)
				continue;
			AudioServer.AddBus();
			var index = AudioServer.BusCount - 1;
			AudioServer.SetBusName(index, name);
			AudioServer.SetBusSend(index, name == HoovesBus ? EffectsBus : "Master");
		}
		_air = On(HoovesBus, () => new AudioEffectLowPassFilter { Resonance = 0.4f });
		On("Master", () => new AudioEffectHardLimiter { CeilingDb = -1, Release = 0.15f });
	}

	/// <summary>The effect of this kind on a bus, put there if it is not yet.</summary>
	private static T On<T>(string bus, Func<T> make) where T : AudioEffect
	{
		var index = AudioServer.GetBusIndex(bus);
		for (var i = 0; i < AudioServer.GetBusEffectCount(index); i++)
			if (AudioServer.GetBusEffect(index, i) is T there)
				return there;
		var made = make();
		AudioServer.AddBusEffect(index, made);
		return made;
	}

	/// <summary>Half way a slider sounds half as loud, which takes 10 dB.</summary>
	private static void Slide(string bus, ref float slider, float value, float level)
	{
		slider = Fraction(value);
		if (_it == null)
			return;
		var index = AudioServer.GetBusIndex(bus);
		AudioServer.SetBusMute(index, slider <= 0);
		AudioServer.SetBusVolumeDb(index, level + Mathf.LinearToDb(Mathf.Pow(Mathf.Max(slider, 0.001f), 5 / 3f)));
	}

	private static float Fraction(float value) => float.IsFinite(value) ? Mathf.Clamp(value, 0, 1) : 0;

	/// <summary>Moves a level towards another, quickly at first. The times are for most of the way, up and down.</summary>
	private static float Ease(float now, float goal, float step, float up, float down)
	{
		now = goal + (now - goal) * Mathf.Exp(-step / (goal > now ? up : down));
		return Mathf.Abs(now - goal) < 0.002f ? goal : now;
	}

	// ---- Short sounds ----

	/// <summary>One of the players for short sounds.</summary>
	private sealed class Shot
	{
		private const float LetGo = 0.25f;

		public readonly AudioStreamPlayer Player = new() { Bus = EffectsBus };
		public string Name = "";
		public ulong Began;
		private float _loud, _share, _end;

		public void Play(string name, AudioStream stream, float loud, float pitch, float from, float end)
		{
			(Name, Began, _loud, _share, _end) = (name, Time.GetTicksMsec(), loud, 1, end > 0 ? end : float.MaxValue);
			(Player.Stream, Player.VolumeLinear, Player.PitchScale) = (stream, loud, pitch);
			Player.Play(from);
		}

		public void Stop() => _end = 0;

		public void Step(float step)
		{
			if (!Player.Playing || (_end -= step) > 0)
				return;
			_share -= step / LetGo;
			if (_share > 0)
				Player.VolumeLinear = _loud * _share;
			else
				Player.Stop();
		}
	}

	private void Strike(string name, float volume, float pitchSpread)
	{
		if (string.IsNullOrEmpty(name) || !(volume > 0))
			return;
		var variants = Variants(name);
		if (variants.Count == 0)
			return;
		// Two callers within the same moment mean one event. Twice the same sound at once would only ring hollow.
		var now = Time.GetTicksMsec();
		var known = _last.TryGetValue(name, out var last);
		if (known && now - last.At < 40)
			return;
		var pick = _random.RandiRange(0, variants.Count - 1);
		if (known && pick == last.Pick)
			pick = (pick + 1) % variants.Count;
		_last[name] = (now, pick);

		var way = Ways.GetValueOrDefault(name);
		if (way.Alone)
			Hush(name);
		if (name == "gate_bell")
			Hush("call_to_post");
		var shot = _shots[0];
		foreach (var other in _shots)
			if (shot.Player.Playing && (!other.Player.Playing || other.Began < shot.Began))
				shot = other;                              // a free one, or the one that has sounded longest
		var spread = Mathf.Min(Fraction(pitchSpread), 0.5f);
		var from = way.End > 0 ? _random.Randf() * Mathf.Max(0, (float)variants[pick].GetLength() - way.End - 1) : 0;
		shot.Play(name, variants[pick], Mathf.Min(volume, 2) * Mathf.DbToLinear(way.Level), 1 + _random.RandfRange(-spread, spread), from, way.End);
	}

	private void Hush(string name)
	{
		foreach (var shot in _shots)
			if (shot.Name == name)
				shot.Stop();
	}

	private bool Sounding(string name)
	{
		foreach (var shot in _shots)
			if (shot.Name == name && shot.Player.Playing)
				return true;
		return false;
	}

	// ---- Races ----

	private void Follow(float hooves, float crowd, string ground)
	{
		(_hoovesAsked, _crowdAsked, _sinceAsked) = (Fraction(hooves), Fraction(crowd), 0);
		if (_hoovesAsked > 0)
			_field.Want(ground switch { "turf" => "hooves_turf", "wet" => "hooves_wet", _ => "hooves_dirt" });
		if (_crowdAsked > 0)
			_stands.Want("crowd_roar");
	}

	// ---- Loops ----

	/// <summary>
	/// A place where one loop plays at a time and the next one crosses over with it. The two are heard as the sine and the
	/// cosine of one angle, so together they stay as loud. `wait` lets the old one get out of the way first: music then
	/// comes in with its own first note.
	/// </summary>
	private sealed class Deck(Sound owner, string bus, float leave, float enter, float wait = 0)
	{
		private sealed class Loop
		{
			public string Name;
			public AudioStreamPlayer Player;
			public float Loud, Share, Volume, Wait, From;
		}

		/// <summary>The most a volume moves in one frame. While a race loads frames are slow, and larger steps are heard as jolts.</summary>
		private const float Stride = 0.15f;

		private readonly List<Loop> _loops = [];
		private string _wanted = "";

		/// <summary>How loud the deck is as a whole.</summary>
		public float Gain = 1;

		public void Want(string name)
		{
			name ??= "";
			if (name == _wanted)
				return;
			_wanted = name;
			if (name == "" || _loops.Exists(l => l.Name == name) || owner.Endless(name) is not { } stream)
				return;                                    // one that was on its way out turns round
			var player = new AudioStreamPlayer { Stream = stream, Bus = bus, VolumeLinear = 0 };
			owner.AddChild(player);
			_loops.Add(new Loop
			{
				Name = name, Player = player, Loud = Mathf.DbToLinear(LoopLevels.GetValueOrDefault(name)),
				Wait = _loops.Count > 0 ? wait : 0, From = owner.Entrance(name, (float)stream.GetLength(), enter),
			});
		}

		public void Step(float step)
		{
			for (var i = _loops.Count - 1; i >= 0; i--)
			{
				var loop = _loops[i];
				var wanted = loop.Name == _wanted;
				if (wanted && loop.Wait > 0)
				{
					loop.Wait -= step;
					continue;
				}
				loop.Share = Mathf.MoveToward(loop.Share, wanted ? 1 : 0, step / (wanted ? enter : leave));
				loop.Volume = Mathf.MoveToward(loop.Volume, Mathf.Sin(loop.Share * Mathf.Pi / 2) * loop.Loud * Gain, Stride);
				if (!wanted && loop.Share <= 0 && loop.Volume <= 0)
				{
					if (loop.Player.Playing)
						owner._left[loop.Name] = loop.Player.GetPlaybackPosition();
					loop.Player.QueueFree();
					_loops.RemoveAt(i);
					continue;
				}
				loop.Player.VolumeLinear = loop.Volume;
				if (!loop.Player.Playing)
					loop.Player.Play(loop.From);
			}
		}
	}

	/// <summary>
	/// Where a loop starts: music with a section it has not just played, so much earlier that it is up when the first note
	/// comes; everything else anywhere.
	/// </summary>
	private float Entrance(string name, float length, float enter)
	{
		if (!Sections.TryGetValue(name, out var starts))
			return _random.Randf() * length;
		var next = _left.TryGetValue(name, out var left) ? Array.Find(starts, s => s > left) : 0;
		return (next - enter + length) % length;
	}

	// ---- Files ----

	/// <summary>All the files of a name: name.wav, or name_1.wav, name_2.wav and so on. Ogg does as well.</summary>
	private List<AudioStream> Variants(string name)
	{
		if (_files.TryGetValue(name, out var found))
			return found;
		found = [];
		if (Load(name) is { } single)
			found.Add(single);
		else
			while (Load($"{name}_{found.Count + 1}") is { } next)
				found.Add(next);
		if (found.Count == 0)
			Miss(name);
		return _files[name] = found;
	}

	/// <summary>A file as a loop of its own, so that playing it once elsewhere still comes to an end.</summary>
	private AudioStream Endless(string name)
	{
		if (_endless.TryGetValue(name, out var loop))
			return loop;
		loop = Load(name)?.Duplicate() as AudioStream;
		if (loop is AudioStreamOggVorbis ogg)
			(ogg.Loop, ogg.ResourceName) = (true, name);
		else
			Miss(name);
		return _endless[name] = loop;
	}

	private static AudioStream Load(string file)
	{
		foreach (var path in new[] { Folder + file + ".wav", Folder + file + ".ogg" })
			if (ResourceLoader.Exists(path))
				return GD.Load<AudioStream>(path);
		return null;
	}

	private void Miss(string name)
	{
		if (_missing.Add(name))
			GD.PushWarning($"There is no sound called \"{name}\".");
	}
}
