using System.Collections.Generic;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core;
using HorseGame.Mornings;
using HorseGame.Nature;
using HorseGame.Ui;

namespace HorseGame.Dev;

/// <summary>
/// The scenes of the training cards one by one, for pictures: `demo=Morning seed=5 week=6 card=steady_gallop at=1.6`. The
/// harness goes on with <see cref="Show"/>.
/// </summary>
public partial class MorningDemo : Control
{
	private readonly Dictionary<Where, Place> _places = [];
	private TextureRect _picture;
	private Place _on;
	private string _card, _next;
	private double _time;

	/// <param name="card">Whose scene, and at which second of it.</param>
	public static MorningDemo Of(string card, double at) => new MorningDemo { Name = "MorningDemo", _next = card, _time = at }.Cover();

	public override void _Ready()
	{
		AddChild(_picture = new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, MouseFilter = MouseFilterEnum.Ignore }.Cover());
		// What the barn page covers.
		AddChild(new ColorRect { Color = new Color(Skin.GreenDeep, 0.85f), MouseFilter = MouseFilterEnum.Ignore }.Place(0, 0, 1, 0, 0, 0, 0, 58));
		AddChild(new ColorRect { Color = new Color(Skin.Paper, 0.85f), MouseFilter = MouseFilterEnum.Ignore }.Place(1, 0, 1, 1, -398, 70, -12, -12));
		Show(_next, _time);
	}

	/// <summary>For captures: one card's scene at one moment.</summary>
	public void Show(string card, double at)
	{
		if (card != _card)
		{
			var clock = Time.GetTicksUsec();
			var s = Game.S;
			var meet = Game.Content.Meet(s.Week);
			var where = Scenes.Of(card);
			if (!_places.TryGetValue(where, out var place))
			{
				AddChild(place = _places[where] = Scenes.Build(where, Game.Content.Track(meet.Track), Foliage.Of(meet.Id), YardPlan.Now, BarnView.Mine));
				GD.Print($"the place took {(Time.GetTicksUsec() - clock) / 1000} ms");
				clock = Time.GetTicksUsec();
			}
			var mine = BarnView.Mine;
			place.Play(card, new Party([mine[0]], mine[1..], s.Me.Silks, Rng.Derive(s.Seed, "people")));
			GD.Print($"{card} took {(Time.GetTicksUsec() - clock) / 1000} ms");
			if (_on != null && _on != place)
				_on.Rest();
			(_on, _card) = (place, card);
			_picture.Texture = place.GetTexture();
		}
		_time = at;
		_on.Appear(GetWindow().Size, -(398 + 12) / GetViewportRect().Size.Y);
		_on.ShowAt(at);
	}

	/// <summary>Lets the scene run on by itself.</summary>
	public bool Runs { get; set; }

	public override void _Process(double delta)
	{
		if (Runs)
			_on.ShowAt(_time += delta);
	}
}
