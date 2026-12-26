using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using HorseGame.Core.Horses;

namespace HorseGame.Core.Content;

/// <summary>
/// Everything read from data/*.json. The caller hands over the text of each file, because core never touches files:
/// the game reads res://data, tests and the lab read the folder.
/// </summary>
public sealed class GameContent
{
	public List<CardDef> Cards { get; private init; } = [];
	public List<StaffDef> Staff { get; private init; } = [];
	public List<QuirkDef> Quirks { get; private init; } = [];
	public List<SireDef> Sires { get; private init; } = [];
	public List<TrackDef> Tracks { get; private init; } = [];
	public List<MeetDef> Meets { get; private init; } = [];
	public List<StakesDef> Stakes { get; private init; } = [];
	public List<TrainerDef> Trainers { get; private init; } = [];
	public List<JockeyDef> Jockeys { get; private init; } = [];
	public List<BarnDef> Barns { get; private init; } = [];
	public List<EventDef> Events { get; private init; } = [];
	public List<TermDef> Terms { get; private init; } = [];
	public List<NoticeDef> Notices { get; private init; } = [];
	public NamesDef Names { get; private init; } = new();

	private Dictionary<string, CardDef> _cards;
	private Dictionary<string, StaffDef> _staff;
	private Dictionary<string, QuirkDef> _quirks;
	private Dictionary<string, SireDef> _sires;

	public static readonly JsonSerializerOptions Json = new()
	{
		PropertyNameCaseInsensitive = true,
		ReadCommentHandling = JsonCommentHandling.Skip,
		AllowTrailingCommas = true,
		Converters = { new JsonStringEnumConverter() },
	};

	/// <param name="read">Returns the text of a file in data/, given its name without the extension.</param>
	public static GameContent Load(Func<string, string> read)
	{
		var content = new GameContent
		{
			Cards = List<CardDef>("cards"),
			Staff = List<StaffDef>("staff"),
			Quirks = List<QuirkDef>("quirks"),
			Sires = List<SireDef>("sires"),
			Tracks = List<TrackDef>("tracks"),
			Meets = List<MeetDef>("meets"),
			Stakes = List<StakesDef>("stakes"),
			Trainers = List<TrainerDef>("trainers"),
			Jockeys = List<JockeyDef>("jockeys"),
			Barns = List<BarnDef>("barns"),
			Events = List<EventDef>("events"),
			Terms = List<TermDef>("terms"),
			Notices = List<NoticeDef>("notices"),
			Names = JsonSerializer.Deserialize<NamesDef>(read("names"), Json),
		};
		content._cards = content.Cards.ToDictionary(c => c.Id);
		content._staff = content.Staff.ToDictionary(s => s.Id);
		content._quirks = content.Quirks.ToDictionary(q => q.Id);
		content._sires = content.Sires.ToDictionary(s => s.Name);
		return content;

		List<T> List<T>(string name)
		{
			try
			{
				return JsonSerializer.Deserialize<List<T>>(read(name), Json);
			}
			catch (JsonException e)
			{
				throw new InvalidOperationException($"data/{name}.json: {e.Message}", e);
			}
		}
	}

	public CardDef Card(string id) => _cards.TryGetValue(id, out var card) ? card : throw new KeyNotFoundException($"no card '{id}'");

	public StaffDef StaffMember(string id) => _staff[id];

	public QuirkDef Quirk(string id) => _quirks[id];

	public SireDef Sire(string name) => _sires.GetValueOrDefault(name);

	public TrackDef Track(string id) => Tracks.First(t => t.Id == id);

	/// <summary>The meet a week belongs to. Weeks before the season are the winter meet.</summary>
	public MeetDef Meet(int week) => Meets.First(m => week >= m.FirstWeek && week <= m.LastWeek);

	/// <summary>One number over all of a horse's quirks, added to (or for a base of 1, scaled from) the starting value.</summary>
	public double QuirkSum(Horse horse, string effect, double start = 0)
	{
		foreach (var id in horse.Quirks)
			if (_quirks[id].Effects.TryGetValue(effect, out var amount))
				start += amount * (1 - horse.Taught.GetValueOrDefault(id));
		return start;
	}
}
