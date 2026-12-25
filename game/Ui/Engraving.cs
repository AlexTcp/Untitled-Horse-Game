using Godot;
using HorseGame.Barn;

namespace HorseGame.Ui;

/// <summary>One of the scenes of <see cref="Press"/>, printed in an ink. The place stays empty until it is cut.</summary>
public partial class Engraving : TextureRect
{
	private string _scene;

	public static Engraving Of(string scene, float height, Color ink) => new()
	{
		_scene = scene, Modulate = ink, ExpandMode = ExpandModeEnum.IgnoreSize, StretchMode = StretchModeEnum.KeepAspectCentered, CustomMinimumSize = new Vector2(height * Press.Plate.X / Press.Plate.Y, height), MouseFilter = MouseFilterEnum.Ignore,
	};

	public override void _Process(double delta)
	{
		if (Press.Scene(_scene) is not { } plate)
			return;
		Texture = plate;
		SetProcess(false);
	}
}
