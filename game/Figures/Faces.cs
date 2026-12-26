using System.Collections.Generic;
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

	/// <summary>A trainer, dressed as they always come to the races.</summary>
	public static Outfit Trainer(string name) => Known.GetValueOrDefault(name ?? "") ?? Cast.For(Job.Trainer, Rng.Stream(0, "trainer:" + name));
}
