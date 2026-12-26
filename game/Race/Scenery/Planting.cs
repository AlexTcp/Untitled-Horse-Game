using System;
using System.Collections.Generic;
using Godot;
using HorseGame.Core;
using HorseGame.Nature;

namespace HorseGame.Race.Scenery;

/// <summary>What grows around a track: trees in groups and rows, hedges and beds, and the barns of the backside among them.</summary>
public sealed class Planting
{
	private static readonly string[] Broad = ["tree_a", "tree_b", "tree_c"];
	private const string Poplar = Foliage.Poplar;

	private readonly Racetrack _track;
	private readonly Oval _oval;
	private readonly Land _land;
	private readonly Vector3 _toSun;
	private readonly Rng _rng;
	private readonly Dictionary<string, (List<Transform3D> Places, List<Color> Tints)> _trees = [];
	private readonly List<Transform3D> _shades = [], _rounds = [];
	private readonly List<Color> _shed = [];
	private readonly List<(Vector2 Middle, Vector2 Half)> _taken = [];

	public Planting(Racetrack track, Vector3 toSun, string name)
	{
		(_track, _oval, _land, _toSun, _rng) = (track, track.Oval, track.Land, toSun, Rng.Stream(0, "planting:" + name));
		// Nothing grows where the stand is, or before the boards.
		var (half, middle) = Stand.Extent(track);
		Keep(middle, track.StandFront + 2, half + 16, 34);
		Keep(track.ToteAt.X, track.ToteAt.Z + 6, 26, 22);
		Keep(track.Wire + 25, _oval.Radius + _oval.InnerEdge - 12, 12, 12);
		if (_oval.Chute > 0)
			Keep((_oval.Half + _oval.Chute / 2) * _oval.ChuteSide, (-_oval.Radius - _oval.Width / 2) * _oval.ChuteSide, _oval.Chute / 2 + 30, _oval.Width / 2 + 34);
	}

	/// <summary>Reserves a piece of ground.</summary>
	public void Keep(float x, float z, float halfX, float halfZ) => _taken.Add((new Vector2(x, z), new Vector2(halfX, halfZ)));

	/// <summary>Whether nothing else needs this place and so much room around it.</summary>
	public bool Free(float x, float z, float room)
	{
		var out_ = _oval.Out(x, z);
		if (out_ > _oval.InnerEdge - 14 - room && out_ < _oval.Edge + Land.Lane + room || !_land.Dry(x, z))
			return false;
		foreach (var (middle, half) in _taken)
			if (Math.Abs(x - middle.X) < half.X + room && Math.Abs(z - middle.Y) < half.Y + room)
				return false;
		return true;
	}

	public void Tree(string kind, float x, float z, float size)
	{
		if (!Free(x, z, 2.5f * size))
			return;
		if (!_trees.TryGetValue(kind, out var trees))
			_trees[kind] = trees = ([], []);
		// Its colours come from numbers of its own, so that a tree stands in the same place all year.
		var tint = Foliage.Tint(Rng.Stream((ulong)trees.Places.Count, "leaves:" + kind), _track.Year, kind);
		var foot = new Vector3(x, _land.Height(x, z) - 0.05f, z);
		var scale = new Vector3(size, size * (float)_rng.Normal(1, 0.07, 0.85, 1.15), size);
		trees.Places.Add(new Transform3D(new Basis(Vector3.Up, (float)_rng.Range(0, Math.Tau)).Scaled(scale), foot));
		trees.Tints.Add(tint);
		// The shadow falls away from the sun, longer the lower it stands.
		var (tall, wide) = kind == Poplar ? (16f, 2.2f) : (11f, 5f);
		var reach = Math.Min(3f, new Vector2(_toSun.X, _toSun.Z).Length() / _toSun.Y) * tall * size;
		var away = new Vector3(-_toSun.X, 0, -_toSun.Z).Normalized();
		var middle = foot + away * reach * 0.55f;
		_shades.Add(new Transform3D(new Basis(away.Cross(Vector3.Up) * -wide * size, Vector3.Up, away * (reach * 0.5f + wide * size * 0.5f)), new Vector3(middle.X, _land.Height(middle.X, middle.Z) + 0.12f, middle.Z)));
		if (!Foliage.Sheds(_track.Year, tint))
			return;
		// What it has shed lies round its foot, on the slope of the ground.
		var (across, along) = (_land.Height(x + 3, z) - _land.Height(x - 3, z), _land.Height(x, z + 3) - _land.Height(x, z - 3));
		var round = wide * 1.35f * size;
		_rounds.Add(new Transform3D(new Basis(new Vector3(round, across / 6 * round, 0), Vector3.Up, new Vector3(0, along / 6 * round, round)), foot + new Vector3(0, 0.13f, 0)));
		_shed.Add(tint);
	}

	/// <summary>A few trees together, of more than one kind.</summary>
	private void Group(float x, float z, int count, float spread, float size, bool poplars = false)
	{
		for (var i = 0; i < count; i++)
			Tree(poplars && _rng.Chance(0.5) ? Poplar : _rng.Pick(Broad), x + (float)_rng.Normal(0, spread), z + (float)_rng.Normal(0, spread * 0.7), size * (float)_rng.Range(0.75, 1.2));
	}

	public void Build()
	{
		switch (_land.Setting)
		{
			case Setting.Shore:
				Belt(14, 2, 5, 70, 160, 0.62f);
				Infield(5, 3, 0.6f);
				break;
			case Setting.Town:
				// Cherry trees along the back road, for the spring meet.
				Row("tree_b", _oval.Edge + Land.Lane + 6, 12.5f, 0.72f);
				Belt(26, 3, 6, 34, 80, 0.8f);
				Infield(7, 3, 0.75f);
				break;
			case Setting.Lake:
				Row(Poplar, _oval.Edge + Land.Lane + 13, 11, 1);
				Belt(30, 4, 14, 34, 130, 1, true);
				Infield(6, 4, 0.85f);
				break;
			default:
				// An avenue behind the backstretch, planted when the place was new.
				Row("tree_a", _oval.Edge + Land.Lane + 34, 15, 1.35f);
				Row("tree_c", _oval.Edge + Land.Lane + 52, 15, 1.3f);
				Belt(34, 5, 20, 34, 210, 1.15f);
				Infield(9, 4, 1);
				break;
		}
		Behind();
		foreach (var (kind, (places, tints)) in _trees)
			_track.Strew(Foliage.Tree(kind, _track.Year), places, tints, square: 110);
		var shade = new QuadMesh { Orientation = PlaneMesh.OrientationEnum.Y, Size = new Vector2(2, 2) };
		_track.Strew(shade, _shades, material: new ShaderMaterial { Shader = GD.Load<Shader>("res://game/Race/Scenery/shade.gdshader") }, square: 200, shadow: false);
		_track.Strew(shade, _rounds, _shed, Foliage.Carpet(_track.Year), square: 110, seen: 420, shadow: false);
		Barns();
		Garden();
	}

	/// <summary>Groups all round the outside of the course.</summary>
	private void Belt(int groups, int trees, int spread, float from, float to, float size, bool poplars = false)
	{
		for (var i = 0; i < groups; i++)
		{
			var d = _oval.Edge + (float)_rng.Range(from, to);
			var at = _oval.At((i + (float)_rng.Range(0, 0.8)) * _oval.Lap(d) / groups, d).Origin;
			Group(at.X, at.Z, trees + _rng.Int(0, 4), spread, size, poplars);
		}
	}

	/// <summary>One row all along the backstretch and into the turns.</summary>
	private void Row(string kind, float d, float step, float size)
	{
		var lap = _oval.Lap(d);
		var from = 2 * _oval.Half + Mathf.Pi * (_oval.Radius + d) * 0.62f;
		for (var u = from; u < from + 2 * _oval.Half + Mathf.Pi * (_oval.Radius + d) * 0.76f; u += step)
		{
			var at = _oval.At(u % lap, d + (float)_rng.Range(-1, 1)).Origin;
			Tree(kind, at.X, at.Z, size * (float)_rng.Range(0.88, 1.1));
		}
	}

	private void Infield(int groups, int trees, float size)
	{
		var deep = _oval.Radius + _oval.InnerEdge;
		for (var i = 0; i < groups; i++)
			Group((float)_rng.Range(-_oval.Half - deep * 0.5, _oval.Half + deep * 0.5), (float)_rng.Range(-deep * 0.75, deep * 0.30), trees, 5, size);
	}

	/// <summary>Tall trees over the roof of the stand, and at both its ends.</summary>
	private void Behind()
	{
		var (half, middle) = Stand.Extent(_track);
		var size = _land.Setting == Setting.Shore ? 0.7f : 1.1f;
		for (var x = middle - half - 90; x < middle + half + 90; x += (float)_rng.Range(7, 15))
			Tree(_rng.Chance(0.3) ? Poplar : _rng.Pick(Broad), x, _track.StandFront + (float)_rng.Range(41, 62), size * (float)_rng.Range(0.9, 1.35));
	}

	/// <summary>The barns where the horses live, in lines beyond the backstretch.</summary>
	private void Barns()
	{
		const float step = 3.6f;
		var (count, stalls) = _land.Setting switch { Setting.Shore => (2, 10), Setting.Town => (3, 12), Setting.Lake => (2, 12), _ => (4, 14) };
		List<Transform3D> row = [], ends = [];
		var z = -_oval.Radius - _oval.Edge - Land.Lane - (_land.Setting == Setting.Lake ? 14 : 18);
		var length = stalls * step + 24;
		var paints = Architecture.Of(_land.Setting).Barns;
		for (var barn = 0; barn < count; barn++)
		{
			var x = -_oval.Half * 0.75f + barn * length;
			for (var i = 0; i < stalls; i++)
				row.Add(new Transform3D(Basis.Identity, new Vector3(x + (i + 0.5f) * step, 0, z)));
			foreach (var side in new[] { -1, 1 })
			{
				var end = Kit.Piece("barn_end").In(paints);
				(end.Position, end.Scale) = (new Vector3(x + (side < 0 ? 0 : stalls * step), 0, z), new Vector3(side, 1, 1));
				_track.AddChild(end);
			}
		}
		_track.Strew(Kit.Mesh("barn_stall", paints), row, square: 120);
	}

	/// <summary>The front of the infield, kept for the people in the stand: a clipped hedge behind the board, and beds of flowers along the rail.</summary>
	private void Garden()
	{
		var rail = _oval.Radius + _oval.InnerEdge;
		List<Transform3D> hedges = [], beds = [];
		void Hedge(float from, float to, float z)
		{
			for (var x = from + 1; x < to; x += 2)
				hedges.Add(new Transform3D(new Basis(Vector3.Up, _rng.Chance(0.5) ? 0 : Mathf.Pi), new Vector3(x, 0, z)));
		}
		var tote = _track.ToteAt;
		Hedge(tote.X - 44, tote.X + 46, tote.Z - 5);
		for (var i = -3; i <= 3; i++)
			if (i != 0)
				beds.Add(new Transform3D(Basis.FromScale(new Vector3(1.6f, 1.15f, 1.6f)), tote + new Vector3(i * 6.2f, 0, 1.2f)));
		for (var x = _track.Wire - 78; x < _track.Wire + 16; x += 9)
			if (Math.Abs(x - _track.Wire) > 4)
				beds.Add(new Transform3D(Basis.FromScale(new Vector3(1.2f, 1, 1.2f)), new Vector3(x, 0, rail - 3.6f)));
		// Along the outside, between the rail and the lawn before the stand.
		var (half, middle) = Stand.Extent(_track);
		var wing = Architecture.Of(_land.Setting).Wing;
		foreach (var side in new[] { -1, 1 })
			for (var i = 0; i < 12; i++)
				hedges.Add(new Transform3D(Basis.Identity, new Vector3(middle + side * (half + wing + 2 + i * 2), 0, _track.StandFront - 0.5f)));
		_track.Strew(Kit.Mesh("hedge"), hedges, square: 60);
		_track.Strew(Kit.Mesh("flowerbed"), beds, square: 60, seen: 320);
	}
}
