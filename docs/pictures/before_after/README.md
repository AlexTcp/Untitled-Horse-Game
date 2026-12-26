# Before and after

One pair for each visual rework: the same view, seed and moment, at the size the game is played at (1600x900).
STEPS are harness steps for `godot-shot --path . --steps "STEPS" --out DIR` ([GAME ARGUMENTS] go after `--`).

- **Real sunlight** (`2026-12-25_01_sunlight_*.jpg`). A low, warm sun with deep shade, clear distance and heaped clouds in place of beige haze; the barn and the horses' pictures share it. Capture: `wait 40; eval get_node('/root/Main').Stage('demo=Race seed=5 week=11 barn=grass plan=turf'); wait 30; eval get_node('/root/Main/SeasonFrame').find_children('RaceView', '', true, false)[0].Seek(25.0); wait 3; shot turf_25_0`
- **Ground you can feel** (`2026-12-25_04_ground_*.jpg`). Harrowed dirt with a relief, hoofprints and clods that stay, dust that trails behind the field in the sun, blades of grass by the rail. Capture: `wait 40; eval get_node('/root/Main').Stage('demo=Race seed=5 week=6'); wait 30; eval get_node('/root/Main/SeasonFrame').find_children('RaceView', '', true, false)[0].Seek(20.0); wait 3; shot dirt_20_0`
- **Rain you can feel** (`2026-12-25_15_rain_*.jpg`). Low dark cloud, long puddles that mirror sky, horses and rails, a splash from every hoof, mud on those who run behind; umbrellas along the rail. Capture: `wait 40; scene res://scenes/dev/race_demo.tscn; wait 60; eval get_tree().current_scene.Seek(24.0); wait 6; shot mud_24 -- seed=7 race=2 track=cinder surface=Dirt furlongs=6 rain sky=Overcast going=Sloppy`
