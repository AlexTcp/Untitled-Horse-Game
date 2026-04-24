extends Node
# Central signal bus. Systems emit/subscribe here instead of holding direct
# refs to each other, so any subsystem can be swapped or mocked in isolation.

# --- Run lifecycle ---
signal run_started(seed_value: int)
signal run_ended(result: StringName)  # &"victory" | &"bust"

# --- Cards ---
signal card_drawn(card)
signal card_played(card, target)
signal card_resolved(card, success: bool, inverted: bool)
signal rebel_triggered(card, jockey)

# --- Map ---
signal season_started(season)
signal node_entered(map_node)
signal season_ended

# --- Race ---
signal race_evaluated(result_packet: Dictionary)
signal race_animation_finished(result_packet: Dictionary)

# --- Economy / stable ---
signal scrip_changed(new_total: int, delta: int)
signal horse_added(horse)
signal horse_lost(horse, reason: StringName)  # &"claimed" | &"sold" | &"retired"
signal jockey_added(jockey)
signal jockey_lost(jockey, reason: StringName)

# --- Jockey meters (forwarded from Jockey instances for UI convenience) ---
signal jockey_trust_changed(jockey, new_value: int, delta: int)
signal jockey_respect_changed(jockey, new_value: int, delta: int)
