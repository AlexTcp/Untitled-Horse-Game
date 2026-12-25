using Godot;
using HorseGame.Core.Racing;
using HorseGame.Race.Scenery;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>The photo of a finish too close to call: what the camera on the wire saw at the moment the winner got there.</summary>
public partial class Photo : PanelContainer
{
	/// <summary>Seconds after the wire when the photo goes up, and when it is read.</summary>
	public const double Up = 1.1, Told = 4;

	private static readonly Vector2I Print = new(600, 340);

	/// <summary>Where on the print the finish line is, from left to right.</summary>
	private const float Line = 0.7f;

	private SubViewport _camera;
	private Label _verdict;

	/// <summary>Only a nose or a head needs one.</summary>
	public static bool Taken(RaceShow show) => show.Result.Runners.Count > 1 && show.Result.Runners[1].Behind < 0.22;

	/// <param name="wire">The place of the finish on the inside rail.</param>
	/// <param name="outside">How far out from the rail the outer one of the first two ran.</param>
	public static Photo Create(RaceShow show, Vector3 wire, float outside)
	{
		var photo = new Photo { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
		photo.AddThemeStyleboxOverride("panel", Skin.Box(Skin.Paper, 3, Skin.Brass, 2, 14, 16));
		photo._camera = new SubViewport { Size = Print, Msaa3D = Viewport.Msaa.Msaa4X, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
		// It stands on the line outside the track and looks straight across, so whatever is on the line is under the hair
		// line of the print. The lens is shifted to have the horses in the picture and not the empty track before them.
		var target = wire + new Vector3(0, 1.3f, outside);
		const float near = 0.2f, high = near * 0.36f;
		var camera = new Camera3D { Projection = Camera3D.ProjectionType.Frustum, Size = high, FrustumOffset = new Vector2((0.5f - Line) * high * Print.X / Print.Y, 0), Near = near, Far = 1800, Current = true };
		photo._camera.AddChild(camera);
		camera.LookAtFromPosition(target + new Vector3(0, 3.0f, 10.5f), target);
		var paper = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Hud/photo.gdshader") };
		paper.SetShaderParameter("line", Line);
		var print = new TextureRect { Texture = photo._camera.GetTexture(), Material = paper, CustomMinimumSize = Print };
		photo._verdict = Skin.Text(" ", Skin.TitleItalic, 24, Skin.Ink, HorizontalAlignment.Center);
		photo.AddChild(Lay.Column(6, Skin.Text("PHOTO", Skin.TitleHeavy, 34, Skin.Burgundy, HorizontalAlignment.Center), print, photo._verdict));
		photo.AddChild(photo._camera);
		var (winner, second) = (show.Result.Runners[0], show.Result.Runners[1]);
		photo._words = second.Behind < 0.01 ? "A dead heat" : $"{show.Runners[winner.Index].Horse}, by {Units.Margin(second.Behind)}";
		return photo;
	}

	private string _words;

	/// <summary>Presses the button.</summary>
	public void Take() => _camera.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;

	/// <param name="after">Seconds since the winner got to the wire.</param>
	public void ShowAt(double after)
	{
		Visible = after >= Up;
		_verdict.Text = after >= Told ? _words : " ";
	}
}
