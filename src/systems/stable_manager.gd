extends Node
# Run-scoped economy + roster. Autoloaded so card effects, event outcomes,
# and race results can all hit one address for Scrip/horse/jockey changes.
#
# Call reset_for_new_run() at the top of every run — autoloads persist across
# scene changes, so a stale run would otherwise carry over.

signal scrip_changed_local(new_total: int, delta: int)
signal burn_rate_changed(new_rate: int)

# Claiming rule: in a claiming race, placing worse than this threshold means
# the player's horse is claimed (transferred out) and the claim_price is
# credited as consolation scrip. Classic claiming-race dynamics.
const CLAIM_PLACEMENT_THRESHOLD: int = 3

# Purse split for top finishers (classic 60/25/15).
const PURSE_SPLIT: Array[float] = [0.60, 0.25, 0.15]

var scrip: int = 0
var horses: Array[HorseData] = []
var jockeys: Array[JockeyData] = []


func reset_for_new_run(starting_scrip: int = 100) -> void:
	scrip = starting_scrip
	horses.clear()
	jockeys.clear()
	_emit_scrip_changed(0)
	burn_rate_changed.emit(weekly_burn())


# --- Scrip ------------------------------------------------------------------
func add_scrip(delta: int) -> void:
	if delta == 0:
		return
	scrip += delta
	_emit_scrip_changed(delta)


func spend_scrip(amount: int) -> bool:
	if amount <= 0:
		return true
	if scrip < amount:
		return false
	scrip -= amount
	_emit_scrip_changed(-amount)
	return true


func _emit_scrip_changed(delta: int) -> void:
	scrip_changed_local.emit(scrip, delta)
	EventBus.scrip_changed.emit(scrip, delta)


# --- Roster -----------------------------------------------------------------
func add_horse(hd: HorseData) -> void:
	horses.append(hd)
	EventBus.horse_added.emit(hd)
	burn_rate_changed.emit(weekly_burn())


func remove_horse(hd: HorseData, reason: StringName = &"sold") -> void:
	if hd in horses:
		horses.erase(hd)
		EventBus.horse_lost.emit(hd, reason)
		burn_rate_changed.emit(weekly_burn())


func add_jockey(jd: JockeyData) -> void:
	jockeys.append(jd)
	EventBus.jockey_added.emit(jd)
	burn_rate_changed.emit(weekly_burn())


func remove_jockey(jd: JockeyData, reason: StringName = &"fired") -> void:
	if jd in jockeys:
		jockeys.erase(jd)
		EventBus.jockey_lost.emit(jd, reason)
		burn_rate_changed.emit(weekly_burn())


# --- Weekly burn ------------------------------------------------------------
func weekly_burn() -> int:
	var total := 0
	for h in horses:
		total += h.weekly_upkeep
	for j in jockeys:
		total += j.weekly_wage
	return total


func advance_week() -> void:
	add_scrip(-weekly_burn())


# --- Race result processing -------------------------------------------------
# Called by the race screen after RaceEvaluator.evaluate() runs and RaceView
# finishes its animation. Returns a summary the UI can display.
func process_race_result(race: RaceData, packet: Dictionary, player_horse: HorseData) -> Dictionary:
	var summary := {"prize": 0, "claimed": false, "placement": 0}

	var track: Dictionary = {}
	for t in packet.get("tracks", []):
		if t.horse_id == player_horse.id:
			track = t
			break
	if track.is_empty():
		return summary

	summary.placement = int(track.get("placement", 0))

	var share := _purse_share(summary.placement, race.purse)
	if share > 0:
		add_scrip(share)
		summary.prize = share

	if race.is_claiming() and summary.placement > CLAIM_PLACEMENT_THRESHOLD:
		remove_horse(player_horse, &"claimed")
		add_scrip(race.claim_price)
		summary.claimed = true

	return summary


func _purse_share(placement: int, purse: int) -> int:
	if placement < 1 or placement > PURSE_SPLIT.size():
		return 0
	return int(float(purse) * PURSE_SPLIT[placement - 1])
