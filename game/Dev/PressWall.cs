using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core.Bots;
using HorseGame.Core.Horses;
using HorseGame.Core.Racing;
using HorseGame.Core.Season;
using HorseGame.Race;
using HorseGame.Ui;

namespace HorseGame.Dev;

/// <summary>
/// The paper's photos of many races side by side, to judge where the photographer stands: `demo=Press seed=5 week=1
/// count=12`. A bot plays the season, and every race one of the barn's horses runs in is a picture. With `again=1` a second
/// one beside it is made from what was written down about the race.
/// </summary>
public partial class PressWall : Control
{
	private readonly List<(TextureRect Place, string Key, RaceShow Show, int Horse)> _wanted = [];

	public static PressWall Of(SeasonBot bot, int count, bool again)
	{
		var wall = new PressWall();
		wall.Cover().AddChild(new ColorRect { Color = Skin.Paper }.Cover());
		var rows = new HFlowContainer { MouseFilter = MouseFilterEnum.Ignore }.Cover();
		wall.AddChild(rows);
		var engine = Game.Engine;
		while (engine.S.Phase != Phase.Over && wall._wanted.Count < count)
		{
			if (engine.S.Phase == Phase.RaceDay)
				foreach (var race in engine.S.ThisWeek.Where(r => r.Entries.Exists(e => engine.S.Horse(e.Horse).Stable == SeasonState.Mine)).ToList())
				{
					var mine = race.Entries.Select(e => engine.S.Horse(e.Horse)).First(h => h.Stable == SeasonState.Mine);
					var outcome = engine.Run(race.Id);
					var line = outcome.Lines.Find(l => l.Finish == outcome.Result.Runners.FindIndex(r => r.Entrant.HorseId == mine.Id) + 1);
					void Hang(string key, RaceShow show, string what)
					{
						var picture = new TextureRect { CustomMinimumSize = new Vector2(392, 245), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.Scale, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
						rows.AddChild(Lay.Column(0, picture, Say.Data(what, 15)));
						wall._wanted.Add((picture, $"{key}:{engine.S.Seed}:{race.Id}", show, mine.Id));
					}
					Hang("wall", RaceShow.From(engine, outcome), $"{engine.S.Week}: {mine.Name}, {line.Finish} of {line.Field}, {Units.ShortMargin(line.Finish == 1 ? outcome.Result.Runners[1].Behind : line.Behind)}, {outcome.Going}");
					if (again)
						Hang("again", Remembered.Of(engine.S, Game.Content, mine, line), "The same from the charts");
				}
			bot.Step();
		}
		return wall;
	}

	public override void _Process(double delta)
	{
		foreach (var (place, key, show, horse) in _wanted)
			place.Texture ??= Studio.Press(key, () => show, horse);
	}
}
