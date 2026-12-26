using Godot;

namespace HorseGame.Ui;

/// <summary>A flat picture that is drawn when it is made and then kept, for shaders to lay on wood, paper or slate.</summary>
internal sealed partial class Still : SubViewport
{
	/// <summary>
	/// Frames in which it is drawn. One is not enough: a picture of sixteen cards or more came out empty but for its ground after the
	/// window had changed its size, without a word from the engine (Godot 4.8), and right when it was drawn again.
	/// </summary>
	private int _left = 4;

	/// <param name="size">In points.</param>
	public static Still Of(Vector2 size, Color ground)
	{
		var still = new Still { Size = (Vector2I)size.Ceil(), Disable3D = true, RenderTargetUpdateMode = UpdateMode.Once };
		still.AddChild(new ColorRect { Color = ground, Size = still.Size });
		return still;
	}

	public override void _Process(double delta)
	{
		RenderTargetUpdateMode = UpdateMode.Once;
		SetProcess(--_left > 0);
	}
}
