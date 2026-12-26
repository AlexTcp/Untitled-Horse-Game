using System;
using Godot;
using HorseGame.Figures;

namespace HorseGame.Mornings;

/// <summary>Things that people have in their hands.</summary>
public static class Grip
{
	/// <summary>Gives somebody something to hold. It goes where the limb goes that has it, whenever what comes back is called.</summary>
	/// <param name="clip">What they do with it, and where it is then, seen from where they stand: X to their left, Z before them.</param>
	/// <param name="limb">"Hand.R", "Hand.L", or "Head" for a telephone.</param>
	public static Action<double> On(Person person, Node3D thing, string clip, Func<Person, Transform3D> place, string limb = "Hand.R")
	{
		person.Show(clip, 0);
		var grip = person.Limb(limb).AffineInverse() * place(person);
		person.AddChild(thing);
		return _ => thing.Transform = person.Limb(limb) * grip;
	}

	/// <summary>Something to read, before the chest in both hands. Its top edge leans away from the reader.</summary>
	public static Func<Person, Transform3D> Read(float lean = 48, float up = 0) => person => new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(-lean)), (person.Limb("Hand.L").Origin + person.Limb("Hand.R").Origin) / 2 + new Vector3(0, 0.05f + up, 0.07f));

	/// <summary>A telephone at the right ear. For the clip "phone" and the limb "Head".</summary>
	public static Transform3D Ear(Person person) => person.Limb("Head") * new Transform3D(new Basis(Vector3.Right, -0.42f) * new Basis(Vector3.Up, 0.25f), new Vector3(-0.096f, 0.050f, 0.045f));

	/// <summary>A mug in the right hand, for the clip "cup".</summary>
	public static Transform3D Mug(Person person) => new(Basis.Identity, person.Limb("Hand.R").Origin + new Vector3(0, -0.01f, 0.085f));
}
