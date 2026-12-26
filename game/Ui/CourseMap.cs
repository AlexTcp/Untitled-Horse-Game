using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Content;
using HorseGame.Core.Racing;
using HorseGame.Race;

namespace HorseGame.Ui;

/// <summary>The track from above as an old print, with the way of one race drawn on it in red: from the gate, round, to the wire.</summary>
public partial class CourseMap : Control
{
	private TrackDef _track;
	private RacePath _path;
	private View _view;

	public static CourseMap Of(TrackDef track, Surface surface, double furlongs, float width) => new()
	{
		_track = track, _path = new RacePath(track.Courses.First(c => c.Surface == surface).Build(), furlongs), _view = CourseView.Of(track),
		CustomMinimumSize = new Vector2(width, Mathf.Round(width / CourseView.Shape)), MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps,
	};

	public override void _Draw()
	{
		// As large as there is room for, in the middle of it.
		var size = new Vector2(Math.Min(Size.X, Size.Y * CourseView.Shape), 0);
		size.Y = size.X / CourseView.Shape;
		var corner = (Size - size) / 2;
		DrawTextureRect(Prints.Of("courses/" + _track.Id), new Rect2(corner, size), false);
		var wide = _path.Course.Width;
		Vector2 At(double along, double across)
		{
			var (x, z, _) = _path.Place(along, across);
			return corner + CourseView.At(_view, new Vector3((float)x, 0, (float)z)) * size;
		}

		// Where the way comes past a place a second time it runs a little farther in, so that both lines are seen.
		var lap = 2 * _path.Course.Straight + Math.Tau * (_path.Course.TurnRadius + RacePath.MeasuredOff);
		var twice = _path.Distance > lap - 150;
		var way = new List<Vector2>();
		for (var s = -RacePath.RunUp; s < _path.Distance; s += 9)
			way.Add(At(s, wide * (twice ? Mathf.Lerp(0.80f, 0.28f, (float)Math.Clamp(s / (lap * 0.8), 0, 1)) : 0.5)));
		var wire = At(_path.Distance, wide * (twice ? 0.28 : 0.5));
		way.Add(wire);
		var line = way.ToArray();
		DrawPolyline(line, new Color(Skin.Paper, 0.75f), 5.5f, true);
		DrawPolyline(line, Skin.Burgundy, 2.8f, true);

		// Which way round.
		foreach (var share in _path.Distance > 1300 ? new[] { 0.16f, 0.46f, 0.76f } : [0.30f, 0.70f])
		{
			var i = Math.Clamp((int)(share * line.Length), 1, line.Length - 2);
			var on = (line[i + 1] - line[i - 1]).Normalized();
			var side = new Vector2(-on.Y, on.X);
			Vector2[] head = [line[i] + on * 8, line[i] - on * 4.5f + side * 6, line[i] - on * 2, line[i] - on * 4.5f - side * 6];
			DrawPolyline([.. head, head[0]], new Color(Skin.Paper, 0.9f), 2.5f, true);
			DrawColoredPolygon(head, Skin.Burgundy);
		}

		// The gate stands across the course, and the wire, with its flag.
		var (inside, outside) = (At(-RacePath.RunUp, -wide * 0.35), At(-RacePath.RunUp, wide * 1.35));
		DrawLine(inside, outside, Skin.Paper, 7, true);
		DrawLine(inside, outside, Skin.Ink, 4, true);
		Word("GATE", line[0] + new Vector2(0, line[0].Y > corner.Y + size.Y / 2 ? 19 : -9));
		(inside, outside) = (At(_path.Distance, -wide * 0.3), At(_path.Distance, wide * 1.3));
		DrawLine(inside, outside, Skin.Paper, 5, true);
		DrawLine(inside, outside, Skin.Ink, 2.5f, true);
		Flag(inside);
	}

	/// <summary>The colour of a surface, where only a patch of it is shown.</summary>
	public static Color Ground(Surface surface) => surface switch
	{
		Surface.Turf => Color.FromHtml("#6E9A4E"),
		Surface.Synthetic => Color.FromHtml("#8C8577"),
		_ => Color.FromHtml("#A87B52"),
	};

	/// <summary>A small word that can be read on the picture.</summary>
	private void Word(string text, Vector2 foot)
	{
		var wide = Skin.DataBold.GetStringSize(text, fontSize: 12).X;
		foot.X = Mathf.Clamp(foot.X - wide / 2, 2, Size.X - wide - 2);
		DrawStringOutline(Skin.DataBold, foot, text, HorizontalAlignment.Left, -1, 12, 5, Skin.Paper);
		DrawString(Skin.DataBold, foot, text, HorizontalAlignment.Left, -1, 12, Skin.Ink);
	}

	/// <summary>The chequered flag at the wire.</summary>
	private void Flag(Vector2 foot)
	{
		var top = foot + new Vector2(0, -25);
		DrawLine(foot, top, Skin.Paper, 4, true);
		DrawLine(foot, top, Skin.Ink, 1.8f, true);
		var cloth = new Rect2(top, new Vector2(17, 11));
		DrawRect(cloth.Grow(1), Skin.Ink);
		for (var i = 0; i < 12; i++)
			DrawRect(new Rect2(cloth.Position + new Vector2(i % 4 * 4.25f, i / 4 * 3.667f), new Vector2(4.25f, 3.667f)), (i % 4 + i / 4) % 2 == 0 ? Skin.Paper : Skin.Ink);
	}
}
