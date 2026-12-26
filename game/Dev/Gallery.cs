using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Ui;

namespace HorseGame.Dev;

/// <summary>
/// The pictures of many horses of a season side by side, to judge the studio's work: `demo=Gallery week=9 shot=Head
/// wide=300 high=375 from=0`.
/// </summary>
public partial class Gallery : Control
{
	public static Gallery Of(Shot shot, int wide, int high, int from)
	{
		var gallery = new Gallery();
		gallery.Cover().AddChild(new ColorRect { Color = Skin.Paper }.Cover());
		var rows = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore }.Cover();
		foreach (var horse in Game.S.Horses.Skip(from).Take(60))
			rows.AddChild(HorsePicture.Of(horse, wide, high, shot));
		gallery.AddChild(rows);
		return gallery;
	}
}
