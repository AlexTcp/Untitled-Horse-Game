using System.Collections.Generic;
using HorseGame.Barn;
using HorseGame.Core.Content;
using HorseGame.Nature;

namespace HorseGame.Mornings;

/// <summary>The places a scene can be in.</summary>
public enum Where { Track, Yard, Paddock }

/// <summary>Where every training card is played, and what is needed to show it.</summary>
public static class Scenes
{
	private static readonly HashSet<string> InYard = ["hand_graze", "massage", "farrier", "vet_scan", "bran_mash", "ice_bandages", "swim", "turnout", "race_routine", "quiet_morning", "favourite_groom", "feed_program", "point_for_race", "pedigree_study", "film_study", "extra_set", "early_start", "bloodstock_agent", "owners_breakfast", "repeat_dose", "rider_up"];

	public static Where Of(string card) => InYard.Contains(card) || card.StartsWith("letters/") && card is not ("letters/track_super" or "letters/clinic") ? Where.Yard : card is "paddock_schooling" or "claim_eye" ? Where.Paddock : Where.Track;

	/// <summary>The card in whose scene there is most of what is ever seen at a place.</summary>
	public static string Sampler(Where where) => where switch { Where.Yard => "extra_set", Where.Paddock => "claim_eye", _ => "gate_schooling" };

	/// <summary>Builds a place as it is during one meet, for one stable.</summary>
	public static Place Build(Where where, TrackDef track, TimeOfYear year, YardPlan yard, List<Lodger> lodgers) => where switch
	{
		Where.Yard => YardPlace.Of(yard, lodgers),
		Where.Paddock => PaddockPlace.Of(track, year),
		_ => TrackPlace.Of(track, year),
	};
}
