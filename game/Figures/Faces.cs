using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using HorseGame.Core;

namespace HorseGame.Figures;

/// <summary>What the people with a name look like, from data/faces.json. All of them are made up: nobody is drawn after a real person.</summary>
public static class Faces
{
	private static readonly Dictionary<string, Outfit> Known = JsonSerializer.Deserialize<Dictionary<string, Outfit>>(FileAccess.GetFileAsString("res://data/faces.json"), new JsonSerializerOptions { PropertyNameCaseInsensitive = true, Converters = { new JsonStringEnumConverter() } });
	private static readonly Dictionary<string, Outfit> Others = [];

	/// <summary>Always the same for the same name.</summary>
	public static Outfit Of(string name)
	{
		if (Known.TryGetValue(name ?? "", out var face) || Others.TryGetValue(name ?? "", out face))
			return face;
		return Others[name ?? ""] = Cast.For(Job.Groom, Rng.Stream(0, "face:" + name));
	}

	/// <summary>
	/// What the file with somebody's portrait is called. The crew is known by first names, so that everybody who may apply for a
	/// job has a face: "Agnes Dunmore" is in agnes.webp.
	/// </summary>
	public static string File(string name)
	{
		if (!Known.ContainsKey(name))
			name = name.Split(' ')[0];
		return string.Concat(name.ToLowerInvariant().Select(Plain).Where(c => c is >= 'a' and <= 'z' or ' ')).Replace(' ', '_');
	}

	/// <summary>
	/// A letter without its accent: "ñ" is an n. string.Normalize cannot do this here: the exported game runs without the language
	/// tables of .NET and would leave the letter as it is.
	/// </summary>
	private static char Plain(char letter)
	{
		const string marked = "áàâäãåçéèêëíìîïñóòôöõøúùûüýÿ", plain = "aaaaaaceeeeiiiinoooooouuuuyy";
		var at = marked.IndexOf(letter);
		return at < 0 ? letter : plain[at];
	}

	/// <summary>Everybody who has a portrait.</summary>
	public static IEnumerable<string> All => Known.Keys;

	/// <summary>A trainer, dressed as they always come to the races.</summary>
	public static Outfit Trainer(string name) => Known.GetValueOrDefault(name ?? "") ?? Cast.For(Job.Trainer, Rng.Stream(0, "trainer:" + name));
}
