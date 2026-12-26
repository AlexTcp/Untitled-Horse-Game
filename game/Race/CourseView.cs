using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.Core.Content;
using HorseGame.Core.Racing;

namespace HorseGame.Race;

/// <summary>
/// A racetrack seen from high over its stand, like the bird's-eye views in old programs. The prints of the courses were
/// taken from here (`demo=Prints only=courses/`), so a way that is drawn over one falls on the right ground.
/// </summary>
public static class CourseView
{
	/// <summary>Width of the print for its height.</summary>
	public const float Shape = 1.9f;

	private const float Down = 33, Aside = -9, Fov = 40;

	private static readonly Dictionary<string, View> Views = [];

	/// <summary>Where the easel stands so that everything between the farthest gate and the back of the stand is in the picture.</summary>
	public static View Of(TrackDef track)
	{
		if (Views.TryGetValue(track.Id, out var known))
			return known;
		var ground = new List<Vector3>();
		foreach (var def in track.Courses)
		{
			var course = def.Build();
			var (half, out_) = ((float)course.Straight / 2, (float)(course.TurnRadius + course.Width));
			for (var a = 0; a < 24; a++)
			{
				var (x, z) = (Mathf.Cos(a * Mathf.Tau / 24), Mathf.Sin(a * Mathf.Tau / 24));
				ground.Add(new Vector3(x * out_ + Mathf.Sign(x) * half, 0, z * out_));
			}
			foreach (var furlongs in def.Distances)
			{
				var (x, z, _) = new RacePath(course, furlongs).Place(-RacePath.RunUp, course.Width / 2);
				ground.Add(new Vector3((float)x, 0, (float)z));
			}
		}
		// The stand, and trees and hills behind the backstretch.
		var (front, back) = (ground.Max(p => p.Z), ground.Min(p => p.Z));
		foreach (var x in new[] { -60, 60 })
		{
			ground.Add(new Vector3(x, 0, front + 62));
			ground.Add(new Vector3(x, 0, back - 58));
		}
		var toEye = new Basis(Vector3.Up, Mathf.DegToRad(Aside)) * new Vector3(0, Mathf.Sin(Mathf.DegToRad(Down)), Mathf.Cos(Mathf.DegToRad(Down)));
		var (target, far) = (Vector3.Zero, 900f);
		for (var round = 0; round < 40; round++)
		{
			var view = new View(target + toEye * far, target, Fov);
			var spots = ground.ConvertAll(p => At(view, p));
			var (low, high) = (new Vector2(spots.Min(s => s.X), spots.Min(s => s.Y)), new Vector2(spots.Max(s => s.X), spots.Max(s => s.Y)));
			// The middle of it into the middle of the picture, then as near as it goes.
			var off = (low + high) / 2 - new Vector2(0.5f, 0.5f);
			var high_ = 2 * far * Mathf.Tan(Mathf.DegToRad(Fov) / 2);
			target += new Vector3(off.X * high_ * Shape, 0, off.Y * high_ / Mathf.Sin(Mathf.DegToRad(Down))) * 0.8f;
			far *= Mathf.Lerp(1, Math.Max(high.X - low.X, high.Y - low.Y) / 0.955f, 0.8f);
		}
		return Views[track.Id] = new View(target + toEye * far, target, Fov);
	}

	/// <summary>Where a place in the world is in the picture: 0 to 1 from the left, and from the top.</summary>
	public static Vector2 At(View view, Vector3 place)
	{
		var seen = new Transform3D(Basis.LookingAt(view.Target - view.Eye), view.Eye).AffineInverse() * place;
		var half = Mathf.Tan(Mathf.DegToRad(view.Fov) / 2) * -seen.Z;
		return new Vector2(0.5f + seen.X / (2 * half * Shape), 0.5f - seen.Y / (2 * half));
	}
}
