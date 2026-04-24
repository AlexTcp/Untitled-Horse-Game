class_name Horse extends RefCounted
# Runtime wrapper around HorseData. Holds mutable per-run state (fatigue,
# form, stat mods applied by Training cards). RaceEvaluator reads final_*()
# to compute outcomes.

signal stat_changed(stat: StringName, new_value: int)

var data: HorseData

# Cleared by reset_race_mods() at the start of each Card Prep phase.
var burst_mod: int = 0
var stride_mod: int = 0
var grit_mod: int = 0
var stamina_mod: int = 0

# Tactics accumulated from TacticsCards during Prep. RaceEvaluator reads
# these to shape split-time calculations. Cleared by reset_race_mods().
# Shape: [{"intent": StringName, "magnitude": int}, ...]
var tactics: Array[Dictionary] = []

# Persist across races within a run.
var fatigue: int = 0
var form: int = 0


func _init(horse_data: HorseData) -> void:
	data = horse_data


func final_burst() -> int:  return data.burst + burst_mod
func final_stride() -> int: return data.stride + stride_mod
func final_grit() -> int:   return data.grit + grit_mod
func final_stamina() -> int: return data.stamina + stamina_mod


func apply_mod(stat: StringName, delta: int) -> void:
	match stat:
		&"burst":   burst_mod += delta
		&"stride":  stride_mod += delta
		&"grit":    grit_mod += delta
		&"stamina": stamina_mod += delta
		_:
			push_error("Horse.apply_mod: unknown stat %s" % stat)
			return
	stat_changed.emit(stat, _final_for(stat))


func add_tactic(intent: StringName, magnitude: int) -> void:
	tactics.append({"intent": intent, "magnitude": magnitude})


func snapshot() -> Dictionary:
	return {
		"id": data.id,
		"burst": final_burst(),
		"stride": final_stride(),
		"grit": final_grit(),
		"stamina": final_stamina(),
		"fatigue": fatigue,
		"form": form,
		"tactics": tactics.duplicate(true),
	}


func reset_race_mods() -> void:
	burst_mod = 0
	stride_mod = 0
	grit_mod = 0
	stamina_mod = 0
	tactics.clear()


func _final_for(stat: StringName) -> int:
	match stat:
		&"burst":   return final_burst()
		&"stride":  return final_stride()
		&"grit":    return final_grit()
		&"stamina": return final_stamina()
	return 0
