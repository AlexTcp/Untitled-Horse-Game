# Before and after

One pair for each visual rework: the same view, seed and moment, at the size the game is played at (1600x900).
STEPS are harness steps for `godot-shot --path . --steps "STEPS" --out DIR` ([GAME ARGUMENTS] go after `--`).

- **Real sunlight** (`2026-12-25_01_sunlight_*.jpg`). A low, warm sun with deep shade, clear distance and heaped clouds in place of beige haze; the barn and the horses' pictures share it. Capture: `wait 40; eval get_node('/root/Main').Stage('demo=Race seed=5 week=11 barn=grass plan=turf'); wait 30; eval get_node('/root/Main/SeasonFrame').find_children('RaceView', '', true, false)[0].Seek(25.0); wait 3; shot turf_25_0`
