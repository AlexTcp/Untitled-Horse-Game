using System.Collections.Generic;
using System.Linq;
using HorseGame.App;
using HorseGame.Core.Horses;
using HorseGame.Ui;

namespace HorseGame.Barn;

/// <summary>A horse behind one of the doors.</summary>
/// <param name="Spirits">How it feels, from -1 tired to 1 fresh.</param>
public readonly record struct Lodger(int Id, string Name, HorseLook Look, bool Resting, float Spirits = 0)
{
	/// <summary>Everyone in your barn today.</summary>
	public static List<Lodger> Mine => [.. Game.S.MyHorses.Select(h => new Lodger(h.Id, h.Name, h.Look, h.Off, Words.Spirits(h)))];
}
