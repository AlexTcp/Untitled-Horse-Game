using System.Collections.Generic;
using Godot;

namespace HorseGame.Race.Scenery;

public enum Upstairs { None, Gallery, Terrace }

/// <summary>
/// How the buildings of a track look: brick and iron in the town, white verandas by the lake, limestone and slate in the old
/// park, timber by the sea.
/// </summary>
/// <param name="Stand">Models NAME_mid and NAME_end of the stand.</param>
/// <param name="Tower">Model of the middle section where it is another one, or null.</param>
/// <param name="Upstairs">Where guests stand and sit above the benches.</param>
/// <param name="Wing">How far the end of the stand reaches beyond its last section, in metres.</param>
/// <param name="Name">Where the name of the track stands: its height, and how far behind the front wall. Tall is the height of the letters' board, 0 for letters cut into the wall.</param>
/// <param name="Board">Colour of that board, of its frame and of the letters.</param>
/// <param name="Barns">New colours for the materials of the barns, by name.</param>
/// <param name="Furniture">The same for the tote board, the finish post and the winner's circle.</param>
public sealed record Architecture(string Stand, string Tower, Upstairs Upstairs, float Wing, (float Up, float Back, float Tall) Name, (Color Ground, Color Frame, Color Letters) Board, Dictionary<string, Color> Barns, Dictionary<string, Color> Furniture)
{
	private static readonly Dictionary<string, Color> AsBuilt = [];

	private static readonly Architecture Timber = new("grandstand", null, Upstairs.None, 1, (11.1f, 4.6f, 1.9f), (Ui.Skin.Green, Ui.Skin.Paper, Ui.Skin.Paper), AsBuilt, AsBuilt);

	private static readonly Architecture BrickAndIron = new("cinder", null, Upstairs.None, 4.7f, (10.85f, -1.0f, 1.7f), (new("25292c"), new("d9cbb0"), new("f3e6c6")),
		new() { ["Siding"] = new("a05a45"), ["Roof"] = new("51555c"), ["Door"] = new("363b40"), ["Seat"] = new("4a5054") },
		new() { ["Frame"] = new("2c3134"), ["Trim"] = new("dccfb2"), ["Stone"] = new("9c5340"), ["Roof"] = new("51555c"), ["StripeA"] = new("2a2e31") });

	private static readonly Architecture Verandas = new("alder", null, Upstairs.Terrace, 6, (13.35f, 9.4f, 1.6f), (new("2c4168"), new("fbf7ec"), new("fbf7ec")),
		new() { ["Siding"] = new("ece9dc"), ["Roof"] = new("6e8793"), ["Door"] = new("2c4168"), ["Seat"] = new("6e8793") },
		new() { ["Frame"] = new("2c4168"), ["Trim"] = new("fbf7ec"), ["Roof"] = new("6e8793"), ["StripeA"] = new("2c4168") });

	private static readonly Architecture Limestone = new("meridian", "meridian_tower", Upstairs.Gallery, 6.5f, (12.92f, -1.80f, 0), (Colors.Transparent, Colors.Transparent, new("4a3b2c")),
		new() { ["Siding"] = new("d8c9a6"), ["Roof"] = new("47604f"), ["Door"] = new("7e2230") },
		new() { ["Trim"] = new("dccdac"), ["Roof"] = new("79a592"), ["StripeA"] = new("1f4a33") });

	public static Architecture Of(Setting setting) => setting switch { Setting.Town => BrickAndIron, Setting.Lake => Verandas, Setting.Park => Limestone, _ => Timber };
}
