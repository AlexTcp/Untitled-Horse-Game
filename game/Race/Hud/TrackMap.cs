using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core.Racing;
using HorseGame.Ui;

namespace HorseGame.Race.Hud;

/// <summary>The course from above with every runner on it. The home stretch is at the bottom, as seen from the stand.</summary>
public partial class TrackMap : Control
{
	private RaceShow _show;
	private Vector2[] _line, _chute, _wire;
	private Vector2 _middle;
	private float _scale;
	private readonly List<(Vector2 At, int Runner)> _dots = [];

	public static TrackMap Create(RaceShow show, Vector2 size)
	{
		var path = show.Recording.Path;
		var middleOfTrack = path.Course.Width / 2;
		var points = new List<Vector2>();
		// Once round, from the start of the last turn through the wire to the end of the backstretch, and the way from the
		// gate, which may stand in a chute.
		var turn = path.StretchStart - Math.PI * (path.Course.TurnRadius + RacePath.MeasuredOff);
		for (double s = 0; s <= Units.Metres(path.Course.Furlongs) + 1; s += 12)
			points.Add(At(path, turn + s, middleOfTrack));
		var chute = new List<Vector2>();
		if (path.Chute > 0)
			for (double s = -RacePath.RunUp; s <= path.Chute; s += 12)
				chute.Add(At(path, s, middleOfTrack));
		var box = new Rect2(points[0], Vector2.Zero);
		foreach (var p in points)
			box = box.Expand(p);
		foreach (var p in chute)
			box = box.Expand(p);
		var map = new TrackMap { _show = show, CustomMinimumSize = size, Size = size, MouseFilter = MouseFilterEnum.Ignore };
		map._scale = Mathf.Min((size.X - 34) / box.Size.X, (size.Y - 34) / box.Size.Y);
		map._middle = box.GetCenter();
		map._line = [.. points.ConvertAll(map.ToMap)];
		map._chute = [.. chute.ConvertAll(map.ToMap)];
		map._wire = [map.ToMap(At(path, path.Distance, -6)), map.ToMap(At(path, path.Distance, path.Course.Width + 6))];
		return map;
	}

	private static Vector2 At(RacePath path, double s, double d)
	{
		var (x, z, _) = path.Place(s, d);
		return new Vector2((float)x, (float)z);
	}

	private Vector2 ToMap(Vector2 world) => (world - _middle) * _scale + CustomMinimumSize / 2;

	public void Update(Stance[] now)
	{
		_dots.Clear();
		for (var i = 0; i < now.Length; i++)
			_dots.Add((ToMap(At(_show.Recording.Path, now[i].Along, now[i].Across)), i));
		QueueRedraw();
	}

	public override void _Draw()
	{
		DrawStyleBox(Skin.Box(new Color(Skin.Paper, 0.94f), 4, Skin.PaperEdge, 1, 0, 8), new Rect2(Vector2.Zero, Size));
		var ground = _show.Recording.Path.Course.Surface switch { Surface.Turf => new Color("6c9149"), Surface.Dirt => new Color("a47c56"), _ => new Color("8c8175") };
		foreach (var (colour, wide) in new[] { (Skin.PaperEdge, 13f), (ground, 10f) })
			foreach (var line in new[] { _chute, _line })
				if (line.Length > 1)
				{
					DrawPolyline(line, colour, wide, true);
					DrawCircle(line[0], wide / 2, colour, antialiased: true);
				}
		DrawLine(_wire[0], _wire[1], Skin.Burgundy, 2.5f, true);
		foreach (var own in new[] { false, true })
			foreach (var (at, runner) in _dots)
			{
				if (_show.Runners[runner].Mine != own)
					continue;
				var (cloth, _) = Skin.Cloth(_show.Runners[runner].Number);
				DrawCircle(at, own ? 6.5f : 4.6f, own ? Skin.Ink : new Color(0, 0, 0, 0.55f), antialiased: true);
				DrawCircle(at, own ? 5 : 3.6f, cloth, antialiased: true);
			}
	}
}
