using Godot;

namespace HorseGame;

/// <summary>Entry point: owns the current screen and the running season.</summary>
public partial class Main : Control
{
	public override void _Ready()
	{
		var title = new Label { Text = "Untitled Horse Game", HorizontalAlignment = HorizontalAlignment.Center };
		title.SetAnchorsPreset(LayoutPreset.FullRect);
		title.VerticalAlignment = VerticalAlignment.Center;
		title.AddThemeFontSizeOverride("font_size", 64);
		AddChild(title);
	}
}
