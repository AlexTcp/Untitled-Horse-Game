extends Node
# Seeded RNG autoload. All run-affecting randomness flows through here so the
# same seed replays identically — required for roguelike save/resume and for
# reproducing bug reports from the field.

var rng := RandomNumberGenerator.new()
var _run_seed: int = 0


func seed_run(s: int = 0) -> void:
	if s == 0:
		s = int(Time.get_unix_time_from_system()) ^ Time.get_ticks_usec()
	_run_seed = s
	rng.seed = s


func get_seed() -> int:
	return _run_seed


func randi_range(from: int, to: int) -> int:
	return rng.randi_range(from, to)


func randf() -> float:
	return rng.randf()


func randf_range(from: float, to: float) -> float:
	return rng.randf_range(from, to)


# Forked stream for subsystems that want deterministic replay independent of
# draw order elsewhere (e.g. map generation shouldn't shift when card RNG does).
func fork(salt: int) -> RandomNumberGenerator:
	var r := RandomNumberGenerator.new()
	r.seed = hash([_run_seed, salt])
	return r
