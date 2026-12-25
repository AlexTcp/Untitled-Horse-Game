using System.Collections.Generic;
using Godot;

namespace HorseGame.Ui;

/// <summary>Small line drawings on a 24 by 24 grid, drawn for this game. White, so that any colour can be given to them.</summary>
public static class Icons
{
	/// <summary>Strokes by name. "F" at the start of a piece means filled.</summary>
	private static readonly Dictionary<string, string[]> Drawings = new()
	{
		// The five families of cards.
		["gallop"] = ["F M5.2 3.4 L8.6 4 C7.2 8.6 7.4 13.2 9.2 15.6 C10.7 17.5 13.3 17.5 14.8 15.6 C16.6 13.2 16.8 8.6 15.4 4 L18.8 3.4 C21 9.6 20.7 15.8 17.6 19 C14.5 22.2 9.5 22.2 6.4 19 C3.3 15.8 3 9.6 5.2 3.4 Z"],
		["work"] = ["M12 21 A7.5 7.5 0 1 0 12 6 A7.5 7.5 0 1 0 12 21 Z", "M12 6 V3", "M9.8 2.6 H14.2", "M17.6 7.4 L19.2 5.8", "M12 13.5 L15.2 10"],
		["school"] = ["M3 21 V7", "M9 21 V7", "M15 21 V7", "M21 21 V7", "M2.4 6.4 H21.6", "M2.4 3.6 H21.6", "M3 15 L9 11.4", "M9 15 L15 11.4", "M15 15 L21 11.4"],
		["care"] = ["M5 9 L6.8 20.4 H17.2 L19 9 Z", "M4.2 9 H19.8", "M5.4 9 C5.4 1.8 18.6 1.8 18.6 9", "M6 14 H18"],
		["office"] = ["M12 6.2 C9.6 4.4 6.4 4 3 4.4 V18.6 C6.4 18.2 9.6 18.6 12 20.4 C14.4 18.6 17.6 18.2 21 18.6 V4.4 C17.6 4 14.4 4.4 12 6.2 Z", "M12 6.2 V20.4", "M5.6 8.4 L9.4 9", "M5.6 12 L9.4 12.6", "M18.4 8.4 L14.6 9", "M18.4 12 L14.6 12.6"],

		// The week.
		["horse"] = ["F M9.6 2.4 L11.2 5 C16.6 5.6 19.6 10.2 19.4 21.6 L9.4 21.6 C9.6 17.4 11.6 15.6 11.8 12.4 C10.4 13.6 8.6 13.8 7.4 13.4 L6 14.6 C4.6 14.8 3.4 13.6 3.6 12.2 C5 10.2 6 8 7.6 6.4 Z"],
		["rest"] = ["F M20.4 14.2 A8.6 8.6 0 1 1 10.2 3.4 A7 7 0 0 0 20.4 14.2 Z"],
		["easy"] = ["M4 20 C4 14.5 6 13.5 9 13.5 C13.5 13.5 15 9.5 20 4", "M14.6 4 H20 V9.4"],
		["coin"] = ["M12 21 A9 9 0 1 0 12 3 A9 9 0 1 0 12 21 Z", "M15 8.6 C14.2 7.4 9.2 6.9 9.2 9.6 C9.2 12.4 15 11.4 15 14.3 C15 17.1 9.6 16.7 8.8 15.2", "M12 5.4 V18.6"],
		["cup"] = ["M7 3.6 H17 V9.4 C17 13 15 15 12 15 C9 15 7 13 7 9.4 Z", "M7 5.4 H3.6 C3.6 9.2 5 11 7.4 11.2", "M17 5.4 H20.4 C20.4 9.2 19 11 16.6 11.2", "M12 15 V18.4", "M8 20.6 H16", "M9.4 18.4 H14.6"],
		["flag"] = ["M5 21.4 V3", "F M5 3.6 C9 1.6 12 6.4 19.4 4 V13 C12 15.4 9 10.6 5 12.6 Z"],
		["stall"] = ["M4 21 V8 L12 3 L20 8 V21", "M8 21 V11 H16 V21", "M8 16 H16", "M8 21 L16 16"],
		["van"] = ["M2.6 6 H14.6 V17 H2.6 Z", "M14.6 9.6 H18.6 L21.4 13 V17 H14.6", "M6.6 19.6 A2 2 0 1 0 6.6 15.6 A2 2 0 1 0 6.6 19.6 Z", "M17.4 19.6 A2 2 0 1 0 17.4 15.6 A2 2 0 1 0 17.4 19.6 Z", "M5.4 9 H11.8"],
		["cap"] = ["F M4 14.6 C4 8.4 7.4 5 12 5 C16.6 5 19.4 8.4 19.4 14 Z", "M19 14.4 C21 14.6 22 15.4 22.2 16.4 C18 15.4 10 15.6 4 16.8 V14.6"],
		["ledger"] = ["M5 3.4 H17.6 V20.6 H5 Z", "M8 3.4 V20.6", "M10.6 8 H15.2", "M10.6 12 H15.2", "M10.6 16 H15.2"],
		["letter"] = ["M3 5.4 H21 V18.6 H3 Z", "M3 6 L12 13 L21 6"],
		["cards"] = ["M8.4 4 L18.6 6 L15.8 20.4 L5.6 18.4 Z", "M5.8 7.4 L3.4 8.6 L6 18.4"],

		// What the crew says.
		["vet"] = ["M9.2 3.6 H14.8 V9.2 H20.4 V14.8 H14.8 V20.4 H9.2 V14.8 H3.6 V9.2 H9.2 Z"],
		["eye"] = ["M2.6 12 C6 6.6 18 6.6 21.4 12 C18 17.4 6 17.4 2.6 12 Z", "M12 15 A3 3 0 1 0 12 9 A3 3 0 1 0 12 15 Z"],
		["glass"] = ["M3.4 17.4 A3.8 3.8 0 1 0 11 17.4 A3.8 3.8 0 1 0 3.4 17.4 Z", "M13 17.4 A3.8 3.8 0 1 0 20.6 17.4 A3.8 3.8 0 1 0 13 17.4 Z", "M11 16.6 H13", "M4 15.4 L6.4 5 H9.8 L10.6 14.8", "M20 15.4 L17.6 5 H14.2 L13.4 14.8"],
		["target"] = ["M12 21 A9 9 0 1 0 12 3 A9 9 0 1 0 12 21 Z", "M12 16.6 A4.6 4.6 0 1 0 12 7.4 A4.6 4.6 0 1 0 12 16.6 Z", "F M12 13.6 A1.6 1.6 0 1 0 12 10.4 A1.6 1.6 0 1 0 12 13.6 Z"],
		["quill"] = ["M20.4 3.6 C12 4 6.6 9.4 5.6 17.4 C13.6 16.8 19.6 12 20.4 3.6 Z", "M3.4 20.6 L13.6 10.4", "M9.4 14.6 L13.8 14.4"],
		["heart"] = ["F M12 20.4 C4.4 15 2.6 11 3.6 7.6 C4.8 3.8 9.8 3.4 12 7.2 C14.2 3.4 19.2 3.8 20.4 7.6 C21.4 11 19.6 15 12 20.4 Z"],
		["bolt"] = ["F M13.4 2.4 L5.4 13.6 H11 L9.8 21.6 L18.6 9.8 H12.6 Z"],
		["leaf"] = ["M4.4 20 C4.4 9 11 4.2 20.2 4.2 C20.6 13.6 15 19.4 7.4 17.6", "M4.4 20 C7 14.4 10.6 11.4 14.6 9.4"],
		["wave"] = ["M2.6 9 C5 5.8 7.4 5.8 9.6 9 C11.8 12.2 14.2 12.2 16.4 9 C18 6.8 19.6 6.2 21.4 7.6", "M2.6 16 C5 12.8 7.4 12.8 9.6 16 C11.8 19.2 14.2 19.2 16.4 16 C18 13.8 19.6 13.2 21.4 14.6"],
		["ice"] = ["M12 2.8 V21.2", "M4 7.4 L20 16.6", "M20 7.4 L4 16.6", "M9.6 4.6 L12 7 L14.4 4.6", "M9.6 19.4 L12 17 L14.4 19.4"],
		["group"] = ["M8.4 10.4 A3.2 3.2 0 1 0 8.4 4 A3.2 3.2 0 1 0 8.4 10.4 Z", "M2.8 20 C2.8 15.4 5 13.4 8.4 13.4 C11.8 13.4 14 15.4 14 20", "M15 10 A2.8 2.8 0 1 0 14.8 4.6", "M16.6 13.4 C19.4 13.8 21.2 15.8 21.2 20"],

		// Weather.
		["sun"] = ["M12 16.4 A4.4 4.4 0 1 0 12 7.6 A4.4 4.4 0 1 0 12 16.4 Z", "M12 2.4 V4.6", "M12 19.4 V21.6", "M2.4 12 H4.6", "M19.4 12 H21.6", "M5.2 5.2 L6.8 6.8", "M17.2 17.2 L18.8 18.8", "M18.8 5.2 L17.2 6.8", "M6.8 17.2 L5.2 18.8"],
		["cloud"] = ["M7 18.6 C3.4 18.6 2 16.4 2.4 14.2 C2.8 12.2 4.6 11.2 6.2 11.4 C6.6 7.8 9.2 6 12 6 C15 6 17.2 8 17.6 10.8 C20 10.8 21.8 12.4 21.6 14.8 C21.4 17.2 19.6 18.6 17 18.6 Z"],
		["rain"] = ["M7 14.6 C3.4 14.6 2 12.4 2.4 10.2 C2.8 8.2 4.6 7.2 6.2 7.4 C6.6 3.8 9.2 2.4 12 2.4 C15 2.4 17.2 4 17.6 6.8 C20 6.8 21.8 8.4 21.6 10.8 C21.4 13.2 19.6 14.6 17 14.6 Z", "M8 17.4 L6.8 21", "M12.4 17.4 L11.2 21", "M16.8 17.4 L15.6 21"],

		// Signs.
		["check"] = ["M4 12.6 L9.6 18 L20 6.4"],
		["cross"] = ["M5.4 5.4 L18.6 18.6", "M18.6 5.4 L5.4 18.6"],
		["lock"] = ["M5.4 10.6 H18.6 V20.6 H5.4 Z", "M8 10.6 V7.4 C8 2.4 16 2.4 16 7.4 V10.6", "M12 14.4 V17"],
		["star"] = ["F M12 2.6 L14.8 9 L21.6 9.6 L16.4 14.2 L18 21 L12 17.4 L6 21 L7.6 14.2 L2.4 9.6 L9.2 9 Z"],
		["left"] = ["M15.4 4.6 L8 12 L15.4 19.4"],
		["right"] = ["M8.6 4.6 L16 12 L8.6 19.4"],
		["gear"] = ["M12 15.4 A3.4 3.4 0 1 0 12 8.6 A3.4 3.4 0 1 0 12 15.4 Z", "M10.3 2.8 H13.7 L14.4 5.6 L16.9 7 L19.6 6.1 L21.3 9.1 L19.3 11.1 V12.9 L21.3 14.9 L19.6 17.9 L16.9 17 L14.4 18.4 L13.7 21.2 H10.3 L9.6 18.4 L7.1 17 L4.4 17.9 L2.7 14.9 L4.7 12.9 V11.1 L2.7 9.1 L4.4 6.1 L7.1 7 L9.6 5.6 Z"],
		["question"] = ["M8 8.6 C8 3.2 16.4 3.4 16.2 8.4 C16 11.6 12.2 11.6 12.2 15.2", "F M12.2 20.4 A1.3 1.3 0 1 0 12.2 17.8 A1.3 1.3 0 1 0 12.2 20.4 Z"],
		["pen"] = ["M4 20 L5 15.4 L16.2 4.2 L19.8 7.8 L8.6 19 Z", "M14 6.4 L17.6 10"],
		["trash"] = ["M5 6.6 H19", "M9 6.6 V4 H15 V6.6", "M6.6 6.6 L7.6 20.6 H16.4 L17.4 6.6", "M10.4 10.4 V17", "M13.6 10.4 V17"],
		["up"] = ["M12 20 V5", "M5.6 11.2 L12 4.6 L18.4 11.2"],
		["down"] = ["M12 4 V19", "M5.6 12.8 L12 19.4 L18.4 12.8"],
		["play"] = ["F M6.4 3.6 L19.6 12 L6.4 20.4 Z"],
	};

	private static readonly Dictionary<string, Texture2D> Made = [];

	/// <summary>Drawn once at five times the grid, so it stays sharp on a large screen.</summary>
	public static Texture2D Get(string name)
	{
		if (Made.TryGetValue(name, out var texture))
			return texture;
		var image = new Image();
		image.LoadSvgFromString(Svg(Drawings[name]), 5);
		image.GenerateMipmaps();
		return Made[name] = ImageTexture.CreateFromImage(image);
	}

	public static bool Has(string name) => Drawings.ContainsKey(name);

	private static string Svg(string[] pieces)
	{
		var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.7\" stroke-linecap=\"round\" stroke-linejoin=\"round\">";
		foreach (var piece in pieces)
			svg += piece[0] == 'F' ? $"<path fill=\"#fff\" stroke-width=\"0.8\" d=\"{piece[2..]}\"/>" : $"<path d=\"{piece}\"/>";
		return svg + "</svg>";
	}

	/// <summary>An icon as a control, in a colour.</summary>
	public static TextureRect Icon(string name, float size, Color color) => new()
	{
		Texture = Get(name), CustomMinimumSize = new Vector2(size, size), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
		Modulate = color, TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps, MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
	};
}
