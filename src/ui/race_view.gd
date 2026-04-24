class_name RaceView extends Node2D
# Consumes a RaceEvaluator packet and animates one wooden-cutout sprite per
# participant along a shared Path2D — the "Carnival Track."
#
# Scene expectations:
#   - Add a Path2D child named "TrackPath" with a curve drawn in-editor.
#   - Optional: add one Sprite2D or Node2D child named "Cutout_<horse_id>" per
#     horse to use custom art. Missing cutouts get a placeholder created.
#
# play(packet) tweens every cutout through its splits over DURATION seconds
# and emits EventBus.race_animation_finished(packet) when all finish.

const DURATION: float = 4.0  # seconds of track animation

@onready var _track: Path2D = get_node_or_null("TrackPath") as Path2D

var _active_tweens: Array[Tween] = []


func play(packet: Dictionary) -> void:
	if _track == null:
		push_error("RaceView: missing 'TrackPath' Path2D child")
		EventBus.race_animation_finished.emit(packet)
		return

	_clear_tweens()
	var tracks: Array = packet.get("tracks", [])
	for track in tracks:
		var follower := _ensure_follower(track.horse_id)
		_animate_follower(follower, track.splits)

	var finisher := get_tree().create_timer(DURATION)
	finisher.timeout.connect(func(): EventBus.race_animation_finished.emit(packet))


func _ensure_follower(horse_id: StringName) -> PathFollow2D:
	var follower_name := "Follow_" + String(horse_id)
	var existing := _track.get_node_or_null(follower_name)
	if existing is PathFollow2D:
		return existing

	var follower := PathFollow2D.new()
	follower.name = follower_name
	follower.rotates = false
	follower.loop = false
	_track.add_child(follower)

	# Use the user-authored cutout if present; otherwise drop a placeholder.
	var cutout_name := "Cutout_" + String(horse_id)
	var cutout := get_node_or_null(cutout_name)
	if cutout:
		cutout.reparent(follower)
		if cutout is Node2D:
			(cutout as Node2D).position = Vector2.ZERO
	else:
		var placeholder := ColorRect.new()
		placeholder.size = Vector2(40, 24)
		placeholder.position = Vector2(-20, -12)
		placeholder.color = Color.from_hsv(fposmod(float(hash(horse_id)) * 0.123, 1.0), 0.7, 0.9)
		follower.add_child(placeholder)
	return follower


func _animate_follower(follower: PathFollow2D, splits: Array) -> void:
	if splits.is_empty():
		return
	var tween := create_tween()
	tween.set_parallel(false)
	var segment: float = DURATION / float(splits.size())
	follower.progress_ratio = 0.0
	for ratio in splits:
		tween.tween_property(follower, "progress_ratio", float(ratio), segment)
	_active_tweens.append(tween)


func _clear_tweens() -> void:
	for t in _active_tweens:
		if t.is_valid():
			t.kill()
	_active_tweens.clear()
