using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core;
using HorseGame.Core.Content;
using HorseGame.Core.Horses;
using HorseGame.Core.Season;
using HorseGame.Ui;

namespace HorseGame.Screens;

/// <summary>
/// A horse's family in an engraved oak: the horse on the trunk, its sire on one side, its dam and her sire on the other, each
/// cut in copper with the name on a ribbon. Beside the trunk stands who else of this blood is racing this season.
/// </summary>
public sealed partial class FamilyTree : Control
{
	/// <summary>The page the oak was drawn for, and the middle and half size of its frames: `PLACES` in tools/prints/oak.py.</summary>
	private static readonly Vector2 Page = new(700, 742);
	private static readonly Rect2 Own = Oval(350, 566, 62, 76), Sire = Oval(158, 222, 74, 91), Dam = Oval(546, 356, 62, 76), DamSire = Oval(532, 128, 58, 71);

	/// <summary>What is free on both sides of the trunk.</summary>
	private static readonly Rect2 Left = new(2, 434, 236, 268), Right = new(466, 492, 232, 210);

	private readonly List<(Control What, Rect2 Where)> _parts = [];
	private Horse _horse;

	/// <summary>Opens the page of a relative.</summary>
	public Action<int> Visit { get; private init; }

	private static Rect2 Oval(float x, float y, float a, float b) => new(x - a, y - b, a * 2, b * 2);

	/// <param name="slim">The page is small: fewer relatives, and what they have won only in the hint.</param>
	public static FamilyTree Of(Horse horse, Action<int> visit, bool slim)
	{
		var tree = new FamilyTree { _horse = horse, Visit = visit, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
		var sire = Game.Content.Sire(horse.Sire);
		var dam = LookOfDam(horse, sire);
		foreach (var (name, look, where, turned) in new[]
		{
			(horse.Name, horse.Look, Own, false), (horse.Sire, LookOf(horse.Sire, sire?.Coat), Sire, false), (horse.Dam, dam, Dam, true), (horse.DamSire, LookOf(horse.DamSire, dam.Coat is Coat.Grey or Coat.Roan ? dam.Coat : null), DamSire, true),
		})
			tree.Hang(CutHead.Of(name, look, turned), where);
		tree.Hang(Lay.Column(5, sire is { Text: not "" } ? Say.Quote($"{horse.Sire}: {sire.Text}", slim ? 15 : 16) : null, Others($"Also by {horse.Sire}", h => h.Sire == horse.Sire)), Left);
		tree.Hang(Lay.Column(5, Others($"Also from a {horse.DamSire} mare", h => h.DamSire == horse.DamSire)), Right);
		return tree;

		Control Others(string head, Func<Horse, bool> kin)
		{
			var s = Game.S;
			var others = s.Horses.Where(h => h.Id != horse.Id && kin(h)).OrderByDescending(h => h.Career().Earnings).Take(slim ? 4 : 5).ToList();
			if (others.Count == 0)
				return null;
			var rows = Lay.Column(0, Say.Head(head, size: slim ? 13 : 15));
			foreach (var other in others)
			{
				var row = Lay.Row(6, Badge.Of(s.Stables[other.Stable].Silks, 22), Say.Cell(other.Name, 60, 17, other.Stable == SeasonState.Mine ? Skin.Green : null, bold: true).Wide(), slim ? null : Say.Data(Words.Record(other).Split(',')[0], 15, Skin.InkSoft));
				rows.AddChild(Pick.Row(row, false, () => visit(other.Id), slim: true, printed: true).Hint($"{Words.Kind(other)}, {s.Stables[other.Stable].Name}. {Words.Record(other)}"));
			}
			return rows;
		}
	}

	private void Hang(Control what, Rect2 where)
	{
		AddChild(what);
		_parts.Add((what, where));
	}

	/// <summary>What a horse of old looked like. The coat of a sire that is still at stud is known.</summary>
	private static HorseLook LookOf(string name, Coat? coat)
	{
		var rng = Rng.Stream(0, "ancestor:" + name);
		var drawn = rng.Pick([Coat.Bay, Coat.Bay, Coat.Bay, Coat.DarkBay, Coat.Chestnut, Coat.Chestnut, Coat.Black]);
		return new HorseLook { Coat = coat ?? drawn, Shade = rng.Range(0.2, 0.8), Face = rng.Pick([FaceMark.None, FaceMark.Star, FaceMark.Star, FaceMark.Strip, FaceMark.Blaze, FaceMark.Snip]), FaceSize = rng.Next(), Height = rng.Normal(1.01, 0.015, 0.97, 1.05), Build = rng.Normal(0.35, 0.3, -0.5, 1) };
	}

	/// <summary>A mare that can have had such a foal by such a sire: a grey has a grey parent, and two chestnuts have nothing but chestnuts.</summary>
	private static HorseLook LookOfDam(Horse horse, SireDef sire)
	{
		var look = LookOf(horse.Dam, null);
		if (horse.Look.Coat is Coat.Grey or Coat.Roan && sire?.Coat != horse.Look.Coat)
			look.Coat = horse.Look.Coat;
		else if (look.Coat == Coat.Chestnut && sire?.Coat == Coat.Chestnut && horse.Look.Coat != Coat.Chestnut)
			look.Coat = Coat.Bay;
		(look.Build, look.Height) = (look.Build - 0.9, 0.97);
		return look;
	}

	private float Share => Mathf.Min(Size.X / Page.X, Size.Y / Page.Y);

	/// <summary>Where the page begins when there is more room than it needs.</summary>
	private Vector2 Corner => ((Size - Page * Share) / 2).Round();

	public override void _Notification(int what)
	{
		if (what != NotificationResized)
			return;
		foreach (var (part, where) in _parts)
			(part.Position, part.Size) = (Corner + where.Position * Share, where.Size * Share);
		QueueRedraw();
	}

	public override void _Draw()
	{
		DrawTextureRect(Ornament.Get("oak"), new Rect2(Corner, Page * Share), false, Skin.Ink);
		Ribbon(Own, _horse.Name, 25, "");
		Ribbon(Sire, _horse.Sire, 21, "SIRE");
		Ribbon(Dam, _horse.Dam, 19, "DAM");
		Ribbon(DamSire, _horse.DamSire, 19, "DAM'S SIRE");
	}

	/// <summary>A name on a ribbon laid over the lower edge of a frame, and what it is to the horse.</summary>
	private void Ribbon(Rect2 frame, string name, int size, string kin)
	{
		var k = Share;
		var (font, points) = (Skin.Title, Mathf.RoundToInt(size * k));
		var at = Corner + new Vector2(frame.GetCenter().X, frame.End.Y + 9) * k;
		var (half, high) = (font.GetStringSize(name, HorizontalAlignment.Left, -1, points).X / 2 + 15 * k, points * 0.80f);
		var radius = half * half / (2 * 7 * k);                 // the middle stands seven points over the ends
		Vector2 On(float x, float down) => at + new Vector2(x, x * x / (2 * radius) + down);
		var (paper, ink) = (new Color("fbf5e6"), Skin.Ink);
		if (kin != "")
		{
			var small = Mathf.RoundToInt(13 * k);
			var wide = Skin.Heading.GetStringSize(kin, HorizontalAlignment.Left, -1, small).X + 14 * k;
			var tag = new Rect2(at.X - wide / 2, at.Y + high - k, wide, small * 1.55f);
			DrawStyleBox(Skin.Box(paper, 2, ink, 1), tag);
			DrawString(Skin.Heading, new Vector2(tag.Position.X, tag.End.Y - small * 0.38f), kin, HorizontalAlignment.Center, wide, small, Skin.Burgundy);
		}
		foreach (var side in new[] { -1, 1 })
		{
			// The end comes out from behind the band, a little lower, and is notched.
			Vector2 Tail(float x, float down) => On(side * x, down + 8 * k);
			var (from, to) = (half - 13 * k, half + 20 * k);
			Vector2[] tail = [Tail(from, -high), Tail(to, -high), Tail(to - 9 * k, 0), Tail(to, high), Tail(from, high)];
			DrawColoredPolygon(tail, paper.Darkened(0.05f));
			DrawPolyline([.. tail, tail[0]], ink, 1.3f, true);
			// In the shade of the band.
			for (var i = 0; i < 7; i++)
				DrawLine(Tail(half + (i - 1) * 1.8f * k, -high * (0.9f - i * 0.10f)), Tail(half + (i - 1) * 1.8f * k, high * 0.94f), new Color(ink, 0.75f - i * 0.08f), 0.9f, true);
			Vector2[] fold = [On(side * half, high), Tail(from, high), On(side * from, high)];
			DrawColoredPolygon(fold, ink);
		}
		const int parts = 18;
		var band = new List<Vector2>();
		for (var i = 0; i <= parts; i++)
			band.Add(On(half * (2f * i / parts - 1), -high));
		for (var i = parts; i >= 0; i--)
			band.Add(On(half * (2f * i / parts - 1), high));
		DrawColoredPolygon([.. band], paper);
		DrawPolyline([.. band, band[0]], ink, 1.4f, true);
		// Strokes toward both ends, where it bends back.
		foreach (var side in new[] { -1, 1 })
			for (var i = 0; i < 6; i++)
				DrawLine(On(side * (half - (2 + i * 1.7f) * k), high * (0.95f - i * 0.10f)), On(side * (half - (2 + i * 1.7f) * k), -high * (0.5f - i * 0.16f)), new Color(ink, 0.60f - i * 0.08f), 0.8f, true);
		var x = -half + 15 * k;
		for (var i = 0; i < name.Length; i++)
		{
			// Letter for letter along the band. What is set so far says where each stands.
			var letter = name[i].ToString();
			var (before, with) = (font.GetStringSize(name[..i], HorizontalAlignment.Left, -1, points).X, font.GetStringSize(name[..(i + 1)], HorizontalAlignment.Left, -1, points).X);
			var middle = x + (before + with) / 2;
			DrawSetTransform(On(middle, 0), Mathf.Atan(middle / radius));
			DrawString(font, new Vector2(-(with - before) / 2, points * 0.345f), letter, HorizontalAlignment.Left, -1, points, ink);
		}
		DrawSetTransform(Vector2.Zero);
	}
}

/// <summary>One of the heads in the frames. It is empty until the engraver is done.</summary>
public sealed partial class CutHead : Control
{
	private string _name;
	private HorseLook _look;
	private Texture2D _cut;
	private float _shown;

	public static CutHead Of(string name, HorseLook look, bool turned)
	{
		var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Ui/cut_head.gdshader") };
		material.SetShaderParameter("turned", turned);
		material.SetShaderParameter("ink", Skin.Ink);
		return new CutHead { _name = name, _look = look, Material = material, MouseFilter = MouseFilterEnum.Ignore, TextureFilter = TextureFilterEnum.LinearWithMipmaps };
	}

	public override void _Ready()
	{
		_cut = Studio.Cut(_name, _look);
		_shown = _cut != null ? 1 : 0;
		SetProcess(_cut == null);
		((ShaderMaterial)Material).SetShaderParameter("shown", _shown);
	}

	public override void _Process(double delta)
	{
		_cut ??= Studio.Cut(_name, _look);
		if (_cut == null)
			return;
		_shown = Mathf.Min(1, _shown + (float)delta / 0.4f);
		((ShaderMaterial)Material).SetShaderParameter("shown", _shown);
		SetProcess(_shown < 1);
		QueueRedraw();
	}

	public override void _Notification(int what)
	{
		if (what == NotificationResized)
			QueueRedraw();
	}

	public override void _Draw()
	{
		if (_cut != null)
			DrawTextureRect(_cut, new Rect2(Vector2.Zero, Size), false);
	}
}
