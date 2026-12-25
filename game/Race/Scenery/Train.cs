using Godot;

namespace HorseGame.Race.Scenery;

/// <summary>A goods train that is always somewhere on the viaduct.</summary>
public sealed partial class Train : Node3D
{
	/// <summary>Metres from where it comes into view to where it is gone and comes again, and metres a second.</summary>
	private const float Line = 1300, Speed = 7;

	private const int Cars = 9;
	private const float Car = 12.6f;

	public static Train Make(Vector3 at)
	{
		var train = new Train { Name = "Train", Position = at };
		Color engine = new("2f4a3a"), iron = new("2c2723"), roof = new("4d5560");
		var colours = new[] { new Color("7c3f30"), new Color("5b4a3a"), new Color("8a6a3c"), new Color("465a4a"), new Color("6a5a52") };
		var shapes = new Shapes();
		for (var car = 0; car < Cars; car++)
		{
			var x = -car * Car;
			var paint = colours[car % colours.Length];
			if (car == 0)
				shapes.Box(new Vector3(x - 1.4f, 1.9f, 0), new Vector3(9.4f, 2.3f, 2.5f), engine).Box(new Vector3(x + 2, 2.7f, 0), new Vector3(2.8f, 3.2f, 2.8f), engine)
					.Box(new Vector3(x + 2.1f, 3.4f, 0), new Vector3(2.9f, 0.9f, 2.6f), new Color("8fa3a8")).Drum(new Vector3(x - 3, 3, 0), new Vector3(x - 3, 3.8f, 0), 0.4f, 0.4f, roof);
			else
				shapes.Box(new Vector3(x, 2.3f, 0), new Vector3(11.4f, 2.9f, 2.7f), paint).Box(new Vector3(x, 3.8f, 0), new Vector3(11.7f, 0.2f, 2.9f), roof).Box(new Vector3(x, 2.2f, 0), new Vector3(2.4f, 2.5f, 2.8f), paint.Darkened(0.18f));
			shapes.Box(new Vector3(x, 0.72f, 0), new Vector3(11.8f, 0.3f, 2.3f), iron);
			foreach (var wheel in new[] { -4.2f, -3f, 3f, 4.2f })
				shapes.Drum(new Vector3(x + wheel, 0.45f, -1), new Vector3(x + wheel, 0.45f, 1), 0.45f, 0.45f, iron, 9);
		}
		train.AddChild(shapes.Stand(Vector3.Zero));
		return train;
	}

	public void ShowAt(double time) => Position = Position with { X = Mathf.PosMod((float)time * Speed + 560, Line) - Line / 2 };
}
