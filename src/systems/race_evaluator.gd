class_name RaceEvaluator extends RefCounted
# Pure, deterministic race sim. No scene interaction, no signals — the caller
# feeds participant snapshots in, gets a packet out, then hands the packet to
# RaceView for animation and to StableManager for claiming-race resolution.
#
# Model:
#   - Race runs for CHECKPOINTS simulated ticks.
#   - Each tick, each horse's velocity weights burst (early), stride (mid),
#     and grit+stamina (late), modified by tactics, fatigue, and RNG jitter.
#   - Winner = horse with the highest cumulative distance.
#   - Splits are normalized against the leader so splits[last] == 1.0 for the
#     winner and < 1.0 for trailers — ready for Path2D tweening.

const CHECKPOINTS := 6


# Input:
#   participants — Array of Dictionary snapshots (see participant_from_*).
#   race         — RaceData.
#   rng          — optional; forked deterministically if null.
#
# Returns a Dictionary packet:
#   {
#     "race_id": StringName,
#     "checkpoints": int,
#     "tracks": [
#       {
#         "horse_id": StringName,
#         "splits": Array[float],   # size CHECKPOINTS, normalized 0..1
#         "finish_time": float,     # lower is better (leader = 1.0)
#         "placement": int,         # 1 = winner
#       },
#       ...
#     ],
#     "beats": [ {"at": float, "text": String}, ... ],
#   }
static func evaluate(participants: Array, race: RaceData, rng: RandomNumberGenerator = null) -> Dictionary:
	if rng == null:
		rng = RunRng.fork(hash("race_" + String(race.id)))

	var tracks: Array = []
	for p in participants:
		tracks.append(_simulate_track(p, rng))

	var leader_total: float = 0.0
	for t in tracks:
		leader_total = maxf(leader_total, t.total_distance)
	if leader_total <= 0.0:
		leader_total = 1.0

	for t in tracks:
		var splits: Array[float] = []
		for d in t.raw_distances:
			splits.append(d / leader_total)
		t["splits"] = splits
		t["finish_time"] = leader_total / maxf(t.total_distance, 1.0)
		t.erase("raw_distances")

	tracks.sort_custom(func(a, b): return a.total_distance > b.total_distance)
	for i in tracks.size():
		tracks[i]["placement"] = i + 1
		tracks[i].erase("total_distance")

	return {
		"race_id": race.id,
		"checkpoints": CHECKPOINTS,
		"tracks": tracks,
		"beats": _extract_beats(tracks),
	}


static func participant_from_horse(h: Horse) -> Dictionary:
	return h.snapshot()


static func participant_from_data(hd: HorseData) -> Dictionary:
	return {
		"id": hd.id,
		"burst": hd.burst,
		"stride": hd.stride,
		"grit": hd.grit,
		"stamina": hd.stamina,
		"fatigue": 0,
		"form": 0,
		"tactics": [],
	}


static func _simulate_track(horse: Dictionary, rng: RandomNumberGenerator) -> Dictionary:
	var burst: int = int(horse.get("burst", 50))
	var stride: int = int(horse.get("stride", 50))
	var grit: int = int(horse.get("grit", 50))
	var stamina: int = int(horse.get("stamina", 50))
	var fatigue: int = int(horse.get("fatigue", 0))
	var tactics: Array = horse.get("tactics", [])

	var pace_bonus := 0
	var push_bonus := 0
	var hold_bonus := 0
	var surge_bonus := 0
	for t in tactics:
		match t.get("intent", &""):
			&"pace":  pace_bonus  += int(t.get("magnitude", 0))
			&"push":  push_bonus  += int(t.get("magnitude", 0))
			&"hold":  hold_bonus  += int(t.get("magnitude", 0))
			&"surge": surge_bonus += int(t.get("magnitude", 0))

	var distances: Array[float] = []
	var cumulative := 0.0
	var stamina_left := float(stamina + pace_bonus) - fatigue * 0.5

	for c in CHECKPOINTS:
		var phase: float = float(c) / float(CHECKPOINTS - 1)  # 0..1
		var early_w: float = maxf(0.0, 1.0 - phase * 2.0)         # 1→0 first half
		var mid_w: float   = 1.0 - absf(phase - 0.5) * 2.0         # peaks at 0.5
		var late_w: float  = maxf(0.0, phase * 2.0 - 1.0)         # 0→1 second half

		var velocity := 0.0
		velocity += (burst + push_bonus) * early_w
		velocity += (stride + pace_bonus) * mid_w
		velocity += (grit + hold_bonus + surge_bonus) * late_w

		# Stamina starvation slows the horse in the back half.
		if stamina_left <= 0.0:
			velocity *= 0.7
		stamina_left -= 1.0

		velocity *= rng.randf_range(0.85, 1.15)
		cumulative += maxf(velocity, 1.0)
		distances.append(cumulative)

	return {
		"horse_id": horse.get("id", &""),
		"raw_distances": distances,
		"total_distance": cumulative,
	}


static func _extract_beats(tracks: Array) -> Array:
	var beats: Array = []
	if tracks.is_empty():
		return beats
	var checkpoints: int = tracks[0].splits.size()
	var current_leader: String = ""
	for c in checkpoints:
		var best := -1.0
		var leader_id := ""
		for t in tracks:
			if t.splits[c] > best:
				best = t.splits[c]
				leader_id = String(t.horse_id)
		if leader_id != current_leader and leader_id != "":
			beats.append({
				"at": float(c) / float(maxi(checkpoints - 1, 1)),
				"text": "%s takes the lead" % leader_id,
			})
			current_leader = leader_id
	return beats
