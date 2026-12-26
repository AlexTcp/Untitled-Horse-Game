using System.Collections.Generic;
using System.Linq;
using Godot;

namespace HorseGame.Figures;

/// <summary>
/// The way a horse's hair lies at every place of its skin, turned smoothly between the places given in
/// assets/models/horse_hair.json. The picture of the hair in horse_relief.png is drawn from the same file.
/// </summary>
public sealed class HairFlow
{
	private readonly List<(Vector2 At, Vector2 Way)> _coat, _long;

	public HairFlow()
	{
		var all = Json.ParseString(FileAccess.GetFileAsString("res://assets/models/horse_hair.json")).AsGodotDictionary();
		(_coat, _long) = (Read(all["coat"]), Read(all["hair"]));
	}

	private static List<(Vector2 At, Vector2 Way)> Read(Variant list) =>
		[.. list.AsGodotArray().Select(entry => entry.AsGodotArray()).Select(pair => (Pair(pair[0]), Pair(pair[1])))];

	private static Vector2 Pair(Variant pair) => new((float)pair.AsGodotArray()[0], (float)pair.AsGodotArray()[1]);

	/// <summary>The way on the model at rest. Piece 1 is mane and tail, everything else the short coat.</summary>
	public Vector3 Way(Vector3 at, int piece)
	{
		var sum = Vector2.Zero;
		foreach (var (place, way) in piece == 1 ? _long : _coat)
		{
			var far = new Vector2(at.Z, at.Y).DistanceSquaredTo(place) + 0.004f;
			sum += way / (far * far);
		}
		sum = sum.Normalized();
		return new Vector3(0, sum.Y, sum.X);
	}
}
