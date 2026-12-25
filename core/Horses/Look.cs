namespace HorseGame.Core.Horses;

public enum Coat { Bay, DarkBay, Chestnut, Grey, Black, Roan }

public enum FaceMark { None, Star, Snip, StarAndSnip, Strip, Blaze }

/// <summary>What a horse looks like. Fixed at birth, and enough to know it again in the barn, on its page and in a race.</summary>
public sealed class HorseLook
{
	public Coat Coat { get; set; }

	/// <summary>0 light to 1 dark within the coat. For a grey: 0 nearly white, 1 steel.</summary>
	public double Shade { get; set; } = 0.5;
	public FaceMark Face { get; set; }

	/// <summary>0 small to 1 large.</summary>
	public double FaceSize { get; set; } = 0.5;

	/// <summary>White on each leg from the hoof up, 0 none to 1 at the knee or hock: left fore, right fore, left hind, right hind.</summary>
	public double[] Socks { get; set; } = [0, 0, 0, 0];

	/// <summary>Dapples, 0 to 1. Mostly greys.</summary>
	public double Dapple { get; set; }

	/// <summary>Height against an average horse, 0.96 to 1.05.</summary>
	public double Height { get; set; } = 1;

	/// <summary>-1 light and rangy to 1 powerful.</summary>
	public double Build { get; set; }
}

public enum SilksPattern { Plain, Hoops, Stripes, Sash, Chevron, Diamonds, Quarters, Halves, Star, CrossBelts, Spots, Yoke, Band, Braces }

public enum SleevePattern { Plain, Hoops, Armband, Chevrons, Seams }

public enum CapPattern { Plain, Quarters, Hoops, Star }

/// <summary>A stable's racing colours. Colours are HTML hex, like #1F3D2B.</summary>
public sealed class Silks
{
	public SilksPattern Pattern { get; set; }
	public string Main { get; set; } = "#1F3D2B";
	public string Second { get; set; } = "#F3E9D2";
	public SleevePattern Sleeves { get; set; }
	public string SleeveMain { get; set; } = "#1F3D2B";
	public string SleeveSecond { get; set; } = "#F3E9D2";
	public CapPattern Cap { get; set; }
	public string CapMain { get; set; } = "#1F3D2B";
	public string CapSecond { get; set; } = "#F3E9D2";
}
