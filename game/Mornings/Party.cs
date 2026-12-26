using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Barn;
using HorseGame.Core;
using HorseGame.Core.Horses;
using HorseGame.Figures;
using HorseGame.Race;

namespace HorseGame.Mornings;

/// <summary>Who is out this morning: the horses a card is for, then the others of the barn, in the colours of the stable.</summary>
/// <param name="Horses">Those the card was played on.</param>
/// <param name="Others">The rest of the barn, for company.</param>
/// <param name="People">The number from which the people of the season's barn come.</param>
public sealed record Party(List<Lodger> Horses, List<Lodger> Others, Silks Silks, ulong People)
{
	/// <summary>A horse of the party by its place. When there are not so many, a stranger from the next barn makes up the number.</summary>
	public Lodger this[int place] => place < Horses.Count ? Horses[place] : place - Horses.Count < Others.Count ? Others[place - Horses.Count] : new Lodger(0, "Company " + place, Strangers[place % Strangers.Length], false, 0);

	private static readonly HorseLook[] Strangers =
	[
		new() { Coat = Coat.Bay, Shade = 0.45, Face = FaceMark.Star, Socks = [0, 0, 0.4, 0] }, new() { Coat = Coat.Chestnut, Shade = 0.5, Face = FaceMark.Strip }, new() { Coat = Coat.DarkBay, Shade = 0.6 }, new() { Coat = Coat.Grey, Shade = 0.4, Dapple = 0.6 },
	];

	private static readonly string[] Shirts = ["#8d929a", "#5e6d84", "#a9a08c", "#7d4a42", "#59685a", "#c4b9a1"];

	/// <summary>
	/// What a rider of the barn wears in the mornings: a safety vest in the darker of the stable's two colours over a plain
	/// shirt, and a cover in its colours on the helmet.
	/// </summary>
	public Silks Working(int rider)
	{
		var shirt = Shirts[(rider + (int)(People % 7)) % Shirts.Length];
		var (dark, light) = new Color(Silks.Main).Luminance <= new Color(Silks.Second).Luminance ? (Silks.Main, Silks.Second) : (Silks.Second, Silks.Main);
		return new Silks { Pattern = SilksPattern.Plain, Main = dark, Second = light, Sleeves = SleevePattern.Plain, SleeveMain = shirt, SleeveSecond = shirt, Cap = CapPattern.Quarters, CapMain = dark, CapSecond = light };
	}

	/// <summary>A horse of the party in its halter, with the bandages it wears when it rests.</summary>
	public HorseFigure InHand(int horse, bool wrapped = false)
	{
		var figure = HorseFigure.Create(this[horse].Look);
		var white = new Color("f1ece0");
		figure.Halter(wrapped ? new Gear { Front = white, Hind = white } : null);
		return figure;
	}

	/// <summary>A horse of the party tacked up, with a rider of the barn on it unless there is none.</summary>
	public HorseFigure Saddled(int horse, int rider)
	{
		var figure = HorseFigure.Create(this[horse].Look);
		figure.Tack(0, Gear.Of(this[horse].Look, Silks));
		if (rider >= 0)
			figure.Ride(Working(rider), Rider(rider), Riding.Work);
		return figure;
	}

	/// <summary>A horse of the party with only its bridle on, on its way to the races.</summary>
	public HorseFigure Bridled(int horse)
	{
		var figure = HorseFigure.Create(this[horse].Look);
		figure.Bridle(Gear.Of(this[horse].Look, Silks));
		return figure;
	}

	/// <summary>A horse of somebody else.</summary>
	public HorseFigure Stranger(int which)
	{
		var figure = HorseFigure.Create(Strangers[(which + (int)(People % 4)) % 4]);
		figure.Halter();
		return figure;
	}

	/// <summary>A rider of the barn on foot, dressed for work.</summary>
	public Outfit Afoot(int rider)
	{
		var face = Faces.Of(Rider(rider));
		return face with { Height = face.Woman ? 0.97f : 0.92f, Silks = Working(rider), Hat = Hat.Jockey, Cut = face.Woman ? HairCut.Bun : HairCut.Short, Weave = Weave.Silks, Vest = false, Legs = "#3a4660", Boots = true, Shoes = "#1b1310" };
	}

	/// <summary>The riders who come in the mornings, always the same ones in a season.</summary>
	private string Rider(int rider) => $"morning rider {(People + (ulong)rider) % 11}";

	/// <summary>One of them who is a woman.</summary>
	public int Horsewoman => Enumerable.Range(0, 11).FirstOrDefault(i => Faces.Of(Rider(i)).Woman);

	/// <summary>The groom who looks after your horses, the same as in the yard.</summary>
	public Outfit Groom => Cast.Groom(People, Silks);

	/// <summary>Somebody else who has work here.</summary>
	/// <param name="who">Another number, another person.</param>
	public Outfit Hand(Job job, string who) => Cast.For(job, Rng.Stream(People, who));

	/// <summary>A horse with a rider of the barn, as the field of a race takes them.</summary>
	public ShowRunner Out(int horse, int rider, bool blinkers = false) => new() { Id = this[horse].Id, Horse = this[horse].Name, Jockey = Rider(rider), Stable = "", Look = this[horse].Look, Silks = Working(rider), Number = 0, Mine = true, Blinkers = blinkers };
}
