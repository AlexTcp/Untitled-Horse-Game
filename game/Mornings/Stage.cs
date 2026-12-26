using System.Collections.Generic;
using System.Linq;
using Godot;
using HorseGame.App;
using HorseGame.Barn;
using HorseGame.Core;
using HorseGame.Core.Season;
using HorseGame.Nature;

namespace HorseGame.Mornings;

/// <summary>
/// The places the training cards are played in, kept for as long as the stable stays at one track. Building them takes about
/// a second, so it is done while the curtain is down; a scene is set up in one frame after that.
/// </summary>
public sealed partial class Stage : Node
{
	private readonly Dictionary<Where, Place> _places = [];
	private string _meet = "";

	public Stage() => Name = "Stage";

	/// <summary>Whether anything is shown at all. Without a window there is nobody to see it.</summary>
	public static bool Open => Settings.ShowTraining && DisplayServer.GetName() != "headless";

	private static SeasonState S => Game.S;

	/// <summary>Gets everything ready the cards of the stable may need during this meet, and has it drawn once.</summary>
	public void Prepare()
	{
		var meet = Game.Content.Meet(S.Week).Id;
		if (meet != _meet)
			Clear();
		_meet = meet;
		if (!Open)
			return;
		foreach (var where in S.Hand.Concat(S.Draw).Concat(S.Discard).Concat(S.Spent).Select(c => Scenes.Of(c.Def)).Distinct().Where(w => !_places.ContainsKey(w)).ToList())
			At(where).WarmUp(Scenes.Sampler(where), PartyOf([]));
	}

	/// <summary>Whoever has been bought or sold moves in and out in the pictures, too.</summary>
	public void Sync()
	{
		foreach (var place in _places.Values)
			place.Sync(BarnView.Mine);
	}

	/// <summary>Sets the scene of a card, with the horses it was played on.</summary>
	public Place Set(string card, List<int> horses)
	{
		var place = At(Scenes.Of(card));
		place.Play(card, PartyOf(horses));
		return place;
	}

	/// <summary>Everybody goes home for good.</summary>
	public void Clear()
	{
		foreach (var place in _places.Values)
		{
			RemoveChild(place);
			place.QueueFree();
		}
		_places.Clear();
	}

	private Place At(Where where)
	{
		if (_places.TryGetValue(where, out var place))
			return place;
		var meet = Game.Content.Meet(S.Week);
		AddChild(place = _places[where] = Scenes.Build(where, Game.Content.Track(meet.Track), Foliage.Of(meet.Id), YardPlan.Now, BarnView.Mine));
		return place;
	}

	private static Party PartyOf(List<int> horses)
	{
		var mine = BarnView.Mine;
		return new Party([.. mine.Where(l => horses.Contains(l.Id)).OrderBy(l => horses.IndexOf(l.Id))], [.. mine.Where(l => !horses.Contains(l.Id))], S.Me.Silks, Rng.Derive(S.Seed, "people"));
	}
}
