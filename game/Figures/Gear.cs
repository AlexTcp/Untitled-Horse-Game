using Godot;
using HorseGame.Core.Horses;

namespace HorseGame.Figures;

/// <summary>
/// What one horse wears besides saddle and bridle. Its looks decide it, so it wears the same all its life, in the colours of
/// whoever has it now. Only the blinkers mean anything to the game.
/// </summary>
public sealed record Gear
{
	/// <summary>Colours, or none where the horse goes without: a sheepskin roll on the nose, bandages before and behind.</summary>
	public Color? Roll, Front, Hind;
	public Color Bridle = Leather, Hood = new("#14281c"), Trim = new("#a5602c");
	public bool Blinkers;

	public static readonly Color Leather = new("#5b341f"), White = new("#ece7da"), Black = new("#1b1a1c");

	public static Gear Of(HorseLook look, Silks silks, bool blinkers = false)
	{
		var own = Coats.Own(look);
		var (main, second) = (new Color(silks.Main), new Color(silks.Second));
		var bandage = own.X < 0.45f ? White : own.X < 0.80f ? main : second;
		return new Gear
		{
			Roll = own.W < 0.30f ? (own.Z < 0.65f ? White : own.Z < 0.85f ? second : Black) : null,
			Front = own.Y is > 0.52f ? bandage : null,
			Hind = own.Y is > 0.28f and < 0.86f ? bandage : null,
			Bridle = own.Z < 0.62f ? Leather : own.Z < 0.78f ? White : own.Z < 0.90f ? Black : main,
			Hood = main, Trim = second, Blinkers = blinkers,
		};
	}
}
