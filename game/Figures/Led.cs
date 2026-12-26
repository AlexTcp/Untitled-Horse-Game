using Godot;
using HorseGame.Race;
using HorseGame.Race.Scenery;

namespace HorseGame.Figures;

/// <summary>A horse at a walk and who leads it, with the shank between them.</summary>
public sealed partial class Led : Node3D
{
	public HorseFigure Horse { get; private set; }
	public Person Leader { get; private set; }
	private Strap _shank;

	public static Led Create(HorseFigure horse, Outfit leader)
	{
		var led = new Led { Horse = horse, Leader = Person.Create(leader), _shank = new Strap() };
		led.AddChild(horse.Lit());
		led.AddChild(led.Leader.Lit());
		led.AddChild(led._shank.Lit());
		return led;
	}

	/// <param name="place">Where the horse is, and which way it goes.</param>
	/// <param name="gone">Metres it has walked: they decide where the feet are.</param>
	/// <param name="clock">Seconds, for what it does besides.</param>
	/// <param name="turn">Where its head turns, in radians, and how far it stretches its neck.</param>
	public void Walk(Transform3D place, double gone, double clock, float turn, float reach)
	{
		Horse.Transform = place;
		Horse.Show(new Moment { Idle = clock, Jump = HorseFigure.JumpLength, Strides = gone / HorseFigure.WalkStride / Horse.Height, Length = (float)HorseFigure.WalkStride, Walk = 1, Reach = reach, Turn = turn });
		// On its left, at the head.
		Leader.Transform = place * new Transform3D(Basis.Identity, new Vector3(0.62f, 0, 1.02f));
		Leader.Show("lead", gone / Person.WalkSpeed / Leader.Outfit.Height);
		_shank.Span(Horse.Bit(true), Leader.Transform * Leader.Limb("Hand.R").Origin, 0.05f);
	}
}
