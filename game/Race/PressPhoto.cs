using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using HorseGame.Figures;
using HorseGame.Mornings;
using HorseGame.Race.Scenery;

namespace HorseGame.Race;

/// <summary>
/// The photo of a race in the evening's paper. Somebody stood by the track with a long lens for the horse the story is
/// about: at the wire when it won or only just lost, somewhere in the stretch when it did not. Everybody is where they were.
/// </summary>
public sealed partial class PressPhoto : RacePlace
{
	/// <summary>How wide a picture is for its height, and its size in points.</summary>
	public const float Shape = 1.6f;
	public static readonly Vector2I Print = new(1280, 800);

	/// <summary>Which runner it is about.</summary>
	private int _who;

	private (double Time, View View, float Around) _best;

	/// <param name="pause">Waits until the game has drawn a picture. All at once this would hold it up.</param>
	public static async Task<PressPhoto> Of(RaceShow show, int horse, Func<Task> pause)
	{
		var photo = new PressPhoto { Name = "Press", _who = show.Runners.FindIndex(r => r.Id == horse) };
		foreach (var _ in photo.Build(show, bare: true))
			await pause();
		// Only arithmetic: that can be done beside the game.
		photo._best = await Task.Run(photo.Find);
		photo.SetUp();
		photo.Play("", null);
		return photo;
	}

	protected override Scene Make(string card, Party party)
	{
		var (time, view, around) = _best;
		var scene = new Scene { Still = time, Camera = _ => view, Mist = 0.35f, Fill = around < 0 ? 1.7f : 0.8f };
		scene.Acts.Add(Hold);
		var here = Field.At(time, _who).Along;
		Rail(here, around < 0 ? Width + 0.4 : -0.4, 90);
		var far = view.Eye.DistanceTo(At(here, Field.At(time, _who).Across, 1.4));
		// The others of the trade step out of the picture, and no paper flies between.
		Track.Spare(inside: around < 0);
		foreach (var person in Life.GetChildren().OfType<Person>())
			person.Visible = person.Position.DistanceTo(view.Eye) > far + 1.5f;
		Eye.Attributes = new CameraAttributesPractical { DofBlurFarEnabled = true, DofBlurFarDistance = far + 6, DofBlurFarTransition = 26, DofBlurAmount = 0.05f };
		return scene;
	}

	/// <summary>When a horse comes to a place on the course.</summary>
	private double When(int runner, double along)
	{
		var (early, late) = (0.0, Field.End);
		while (late - early > 0.01)
		{
			var middle = (early + late) / 2;
			(early, late) = Field.At(middle, runner).Along < along ? (middle, late) : (early, middle);
		}
		return late;
	}

	/// <summary>The moment and the place to stand that show the horse best.</summary>
	private (double Time, View View, float Around) Find()
	{
		var runners = Enumerable.Range(0, Field.Now.Length).ToList();
		var wire = When(_who, Path.Distance);
		var others = runners.Where(i => i != _who).Select(i => When(i, Path.Distance)).ToList();
		// Won, or beaten by less than a length: then the wire has to be in it.
		var atTheWire = others.All(t => t > wire) || wire - others.Min() < 0.16;
		var (from, to) = atTheWire ? (wire - 0.34, wire + 0.10) : (When(_who, Path.Distance - 160), wire);
		var (best, found) = (double.MinValue, (0.0, default(View), 0f));
		for (var time = from; time <= to; time += atTheWire ? 0.04 : 0.12)
		{
			var field = runners.Select(i => Field.At(time, i)).ToList();
			var me = field[_who];
			// Stretched out, with the forelegs reaching, or in the air with all four under it. Between the two it seems to stand.
			var stride = 0.45 * Math.Cos(4 * Math.PI * (me.Moment.Strides - 0.29));
			foreach (var side in new[] { -1, 1 })
				foreach (var turn in new[] { 26, 36, 47, 58, 70 })
					foreach (var wide in new[] { 5.8f, 6.6f, 7.6f })
						foreach (var behind in new[] { 0, 1.4, 2.8 })
						{
							var view = From(me.Along - behind, me.Across, side * turn, 15, 1.35f, wide, Shape, 0.36f);
							// From the infield one sees the stand behind them.
							var worth = Worth(view, field) + stride + (atTheWire && side < 0 ? 0.6 : 0);
							if (worth > best)
								(best, found) = (worth, (time, view, side * turn));
						}
		}
		return found;
	}

	/// <summary>How good a photo is. The horse it is about has to be whole, large and in front of whatever else is in it.</summary>
	private double Worth(View view, List<Stance> field)
	{
		var on = On(view, Shape);
		if (In(on, field[_who]) is not { Whole: true } me || me.Cap > 0.97f || me.Feet < -0.99f)
			return -100;
		var worth = 3 - 7 * Math.Abs(me.Size - 0.64) - 0.8 * Math.Abs(me.Middle);
		// The post makes a good edge, but not in front of the horse. Neither does the table the cup stands on.
		foreach (var (place, wide) in new[] { (Track.WireAt(-1.6f), 0.35f), (Track.WireAt(CupDay.CupOff) + new Vector3(CupDay.CupAt, 0, 0), Show.Occasion > 1 ? 1.7f : 0) })
		{
			var (there, far) = on(place + Vector3.Up);
			var half = wide / (far * Mathf.Tan(Mathf.DegToRad(view.Fov) / 2) * Shape);
			if (wide > 0 && far > 0 && far < me.Far && there.X + half > me.Left - 0.08f && there.X - half < me.Right + 0.08f)
				worth -= 6;
		}
		for (var i = 0; i < field.Count; i++)
		{
			if (i == _who || In(on, field[i]) is not { } seat)
				continue;
			var shared = Math.Max(0, Math.Min(seat.Right, me.Right) - Math.Max(seat.Left, me.Left)) / (me.Right - me.Left);
			if (seat.Far < me.Far)
				// Nearer than the horse: in the way, or cut off by the edge.
				worth -= 5 * shared + (seat.Whole ? 0 : 1.6 * seat.Size);
			else
				worth += (seat.Whole ? 0.9 : 0.15) * Math.Min(1, seat.Size / 0.45) * (1 - 0.8 * shared);
		}
		return worth;
	}
}
