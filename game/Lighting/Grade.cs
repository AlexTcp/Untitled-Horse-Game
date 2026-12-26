using Godot;

namespace HorseGame.Lighting;

/// <summary>
/// The finish that everything drawn in 3D shares, so that the track, the barn and the pictures of the horses look printed
/// on the same press: strong colours, deep shade that leans to green and blue, light that leans to cream.
/// </summary>
public static class Grade
{
	private const int Steps = 48;

	/// <summary>How far down the light is taken before it goes into the table, so that there is room for what is brighter than paper.</summary>
	private const float Room = 0.4f;

	/// <summary>Up to here light is shown as it is. Brighter than this it eases toward the white of the paper.</summary>
	private const float Shoulder = 0.55f;

	private static ImageTexture3D _table;

	/// <summary>Gives a scene the finish. The table does the work of a tone curve too.</summary>
	public static Environment Finish(this Environment air)
	{
		(air.TonemapMode, air.TonemapExposure) = (Environment.ToneMapper.Linear, Room);
		(air.AdjustmentEnabled, air.AdjustmentColorCorrection) = (true, _table ??= Table());
		// A little light spills over from what shines.
		(air.GlowEnabled, air.GlowIntensity, air.GlowStrength, air.GlowBloom, air.GlowHdrThreshold, air.GlowBlendMode) = (true, 0.30f, 1.0f, 0, 1.25f, Environment.GlowBlendModeEnum.Additive);
		return air;
	}

	private static ImageTexture3D Table()
	{
		var slices = new Godot.Collections.Array<Image>();
		for (var b = 0; b < Steps; b++)
		{
			var slice = Image.CreateEmpty(Steps, Steps, false, Image.Format.Rgbah);
			for (var g = 0; g < Steps; g++)
				for (var r = 0; r < Steps; r++)
					slice.SetPixel(r, g, Printed(new Color((r + 0.5f) / Steps, (g + 0.5f) / Steps, (b + 0.5f) / Steps).SrgbToLinear() / Room));
			slices.Add(slice);
		}
		var table = new ImageTexture3D();
		table.Create(Image.Format.Rgbah, Steps, Steps, Steps, false, slices);
		return table;
	}

	/// <summary>Each colour by itself, so that sunlit yellow stays yellow and sunlit white turns warm, not yellow.</summary>
	private static float Ease(float light) => light <= Shoulder ? light : Shoulder + (1 - Shoulder) * (1 - Mathf.Exp(-(light - Shoulder) / (1 - Shoulder)));

	/// <summary>What the paper shows for the light of a scene.</summary>
	private static Color Printed(Color scene)
	{
		var c = new Color(Ease(scene.R), Ease(scene.G), Ease(scene.B)).LinearToSrgb();
		var (r, g, b) = (c.R, c.G, c.B);
		var tone = 0.30f * r + 0.59f * g + 0.11f * b;
		// A gentle S: shade goes down, light goes up, the middle stays.
		var bent = Mathf.Lerp(tone, tone * tone * (3 - 2 * tone), 0.42f);
		// Pale colours gain more strength than those that have it already.
		var (high, low) = (Mathf.Max(r, Mathf.Max(g, b)), Mathf.Min(r, Mathf.Min(g, b)));
		var gain = 1.22f - 0.16f * (high > 0.001f ? (high - low) / high : 0);
		var (dark, bright) = ((1 - bent) * (1 - bent) * bent * 4, bent * bent);
		return new Color(
			Press(bent + (r - tone) * gain - 0.014f * dark + 0.010f * bright),
			Press(bent + (g - tone) * gain + 0.004f * dark + 0.004f * bright),
			Press(bent + (b - tone) * gain + 0.012f * dark - 0.026f * bright));
	}

	/// <summary>Ink is never quite black.</summary>
	private static float Press(float value) => Mathf.Clamp(0.022f + 0.978f * value, 0, 1);
}
