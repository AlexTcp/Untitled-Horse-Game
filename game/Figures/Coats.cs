using Godot;
using HorseGame.Core.Horses;

namespace HorseGame.Figures;

/// <summary>Turns a horse's look into the colours of horse.gdshader: six coats, each from light to dark.</summary>
public static class Coats
{
	private static readonly Shader Shader = GD.Load<Shader>("res://game/Figures/horse.gdshader");
	private static readonly Texture2D Relief = GD.Load<Texture2D>("res://assets/textures/horse_relief.png");

	/// <summary>The coat itself, a bay's black parts, the nose, mane and tail, and the soft colour inside the legs.</summary>
	private readonly record struct Paint(Color Body, Color Points, Color Muzzle, Color Hair, Color Flank);

	public static ShaderMaterial Material(HorseLook look)
	{
		var shade = (float)look.Shade;
		var paint = PaintOf(look.Coat, shade);
		// How much of the flank's colour shows, how dark the top line goes, how it shines, and white hairs among the others.
		var (flank, sooty, gloss, roan) = look.Coat switch
		{
			Coat.Bay => (0.35f, 0.15f + 0.45f * shade, 0.65f, 0f),
			Coat.DarkBay => (0.65f, 0.5f, 0.75f, 0f),
			Coat.Chestnut => (0.3f, 0.1f, 0.7f, 0f),
			Coat.Grey => (0.3f, 0.25f * shade, 0.45f, 0f),
			Coat.Black => (0.3f, 0f, 1f, 0f),
			_ => (0.2f, 0f, 0.45f, Mathf.Lerp(0.66f, 0.48f, shade)),
		};
		var m = new ShaderMaterial { Shader = Shader };
		m.SetShaderParameter("relief", Relief);
		m.SetShaderParameter("sheen", SheenOf(look.Coat, shade));
		m.SetShaderParameter("body", paint.Body);
		m.SetShaderParameter("points", paint.Points);
		m.SetShaderParameter("muzzle", paint.Muzzle);
		m.SetShaderParameter("hair", paint.Hair);
		m.SetShaderParameter("flank", paint.Flank);
		m.SetShaderParameter("flank_share", flank);
		m.SetShaderParameter("sooty", sooty);
		m.SetShaderParameter("gloss", gloss);
		m.SetShaderParameter("roan", roan);
		var own = Own(look);
		m.SetShaderParameter("own", own);
		m.SetShaderParameter("bloom", look.Coat is Coat.Grey or Coat.Roan ? 0 : 0.35f + 0.65f * own.Z);
		m.SetShaderParameter("flecks", look.Coat == Coat.Grey ? Mathf.SmoothStep(0.45f, 0.1f, shade) * own.W : 0);
		// A sprinter's quarters and shoulder or the long lean lines of a stayer; a heavy crest or a fine one; belly tucked up or not.
		var build = (float)look.Build;
		m.SetShaderParameter("frame", new Vector4(0.020f * build, 0.011f * build, 0.010f * build + 0.010f * (own.X - 0.5f), -0.022f * build + 0.016f * (own.Y - 0.5f)));
		m.SetShaderParameter("profile", 0.020f * (own.W - 0.55f));
		// Dapples show best on a grey of middle age and are lost in a white one.
		m.SetShaderParameter("dapple", (float)look.Dapple * (look.Coat == Coat.Grey ? Mathf.SmoothStep(-0.15f, 0.6f, shade) : 0.6f));
		m.SetShaderParameter("face", (int)look.Face);
		m.SetShaderParameter("face_size", (float)look.FaceSize);
		m.SetShaderParameter("socks", new Vector4((float)look.Socks[0], (float)look.Socks[1], (float)look.Socks[2], (float)look.Socks[3]));
		return m;
	}

	/// <summary>Four numbers from 0 to 1 that are always the same for the same horse, out of what is known of its looks: for everything too small to be kept with it.</summary>
	public static Vector4 Own(HorseLook look) => new(Part(look.Shade * 7919 + look.FaceSize * 104.7), Part(look.FaceSize * 6151 + look.Height * 311), Part(look.Build * 4327 + look.Shade * 97), Part(look.Height * 9973 + look.Build * 53));

	private static float Part(double x) => (float)(x - System.Math.Floor(x));

	/// <summary>The colour of the light a coat throws back: gold from a bay, copper from a chestnut, blue from a black.</summary>
	private static Color SheenOf(Coat coat, float shade) => coat switch
	{
		Coat.Bay => Between("#ffc58a", "#f0a878", shade),
		Coat.DarkBay => Between("#e8b48c", "#c8a898", shade),
		Coat.Chestnut => Between("#ffcf96", "#f0a070", shade),
		Coat.Black => Hex("#a9b4c8"),
		Coat.Grey => Between("#ffffff", "#c8d2de", shade),
		_ => Hex("#f0cdb8"),
	};

	private static Paint PaintOf(Coat coat, float shade)
	{
		switch (coat)
		{
			case Coat.Bay:
				return new Paint(Between("#8a5029", "#4f2513", shade), Hex("#15100d"), Hex("#1b1410"), Hex("#120e0c"), Hex("#8a5a34"));
			case Coat.DarkBay:
				return new Paint(Between("#4f2c1a", "#2a1810", shade), Hex("#0f0c0a"), Hex("#4a3122"), Hex("#0d0a09"), Hex("#7d5230"));
			case Coat.Chestnut:
				// Mane and tail are the coat's own colour. A light chestnut's are flaxen.
				var body = Between("#b56a34", "#702f16", shade);
				var mane = shade < 0.4f ? Between("#d2a870", "#a9683c", shade / 0.4f) : Between("#9a5a30", "#582812", (shade - 0.4f) / 0.6f);
				return new Paint(body, body.Darkened(0.18f), Between("#a8694a", "#5a3022", shade), mane, Hex("#cf8a4a"));
			case Coat.Grey:
				// Born dark and whiter every year: the legs and the nose keep the dark longest.
				var late = Mathf.Sqrt(shade);
				return new Paint(Between("#c9c6bf", "#565c64", shade), Between("#aaa7a3", "#1f2226", late), Between("#4a4748", "#1d1e21", shade), Between("#c4c0b6", "#24272c", late), Between("#b6b2aa", "#474c54", shade));
			case Coat.Black:
				return new Paint(Between("#241c19", "#111114", Mathf.Min(1, shade * 2)), Hex("#0a0a0c"), Hex("#121012"), Hex("#09090b"), Hex("#2b211d"));
			default:
				return new Paint(Between("#a4542f", "#6a2c1a", shade), Hex("#1c1310"), Hex("#2a1c17"), Between("#3a2118", "#17100e", shade), Hex("#9a6a4c"));
		}
	}

	private static Color Hex(string code) => new(code);

	private static Color Between(string light, string dark, float shade) => Hex(light).Lerp(Hex(dark), shade);
}
