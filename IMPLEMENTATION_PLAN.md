# Implementation plan

Design: [`GAME_DESIGN.md`](GAME_DESIGN.md). Status and next steps: [`DEVELOPMENT_PROGRESS.md`](DEVELOPMENT_PROGRESS.md).

## Shape of the code

```
core/        Rules. Plain C#, no Godot types, no file access, no clock. Everything here runs in a console.
  Util/      Rng, deterministic maths, ids
  Content/   Definitions loaded from data/*.json
  Horses/    Horse, attributes, condition, knowledge, generation, development
  Racing/    Tracks, race path, simulation, recording, analysis
  Training/  Cards, effects, deck, staff
  Season/    Season state, engine (all player commands), calendar, eligibility, rivals, economy, save format
data/        JSON content: horses' names, bloodlines, quirks, cards, staff, tracks, barns, rivals, events, tuning
game/        Godot layer: screens, 3D race and barn, audio, settings. Reads core state, sends commands to the engine
scenes/      Main scene and small scenes
assets/      Models (built by scripts), fonts (OFL), audio (generated), textures
tests/core/  Console test runner that compiles core/ directly, so a Godot reference in core/ breaks the build
tests/smoke/ Headless Godot smoke test
tools/simlab/   Console lab: controlled race experiments, season bots, balance tables
tools/blender/  Build scripts for models. The .glb files are their output
tools/audio/    Scripts that generate the sounds
```

### Rules that keep it sound

- **Core knows nothing of the screen.** `game/` may read core objects but only changes them through `SeasonEngine`.
- **One race simulator.** The player's races, rivals' races, tests and balance runs all use `RaceSim` with the same step.
  The screen plays a `RaceRecording`. Nothing decides a result anywhere else.
- **Determinism.** `Rng` streams are derived from the run seed plus a purpose and an id (`week:7:race:3`), so adding a
  roll in one place does not disturb another. The race loop uses only + - * / and square root on doubles, so results
  match between machines. A golden test pins this on Windows x64 and the Mac (arm64).
- **Hidden means hidden.** The interface asks `Knowledge` for estimates. It never reads true attributes.
- **Content is data.** A new card, quirk, sire or track is a JSON entry. Effects are a small vocabulary interpreted by core.
- **Saves** are one versioned JSON document of `SeasonState`, written at the start of each phase.

### The seam between simulation and rendering

`RaceSim` steps at 10 Hz of race time and writes a `RaceRecording`: for every step and horse the distance along the path,
offset from the rail, speed, lead leg, effort, reserve and flags (blocked, bumped, asked, tiring), plus an event list
(break, bump, blocked, opening, move, lead change, finish). `RacePath` turns (distance, offset) into a world position and
heading. The 3D view, the track map, the caller and the chart all read the recording. Replacing the models touches none
of this.

## Milestones

| | Delivers | Done when |
|---|---|---|
| 1 Foundation | Project, content loading, horse generation, season state, barn screen | A generated stable can be browsed in the game |
| 2 Racing | Simulation, analysis, 3D race with playback controls | Experiments in "Validation" pass; a race can be watched and explained |
| 3 Training | Deck, cards, routines, development, knowledge | A week can be played; choices change the race |
| 4 Season | Calendar, entries, claiming, economy, rivals, rewards, endings | A bot and a person can both play 24 weeks to an ending |
| 5 Depth | Six barns, staff, refinements, events, class levels | Different barns are won in different ways |
| 6 Presentation | Models, animation, cameras, sound, tutorial, save and load | Looked at in captures at play size, not assumed |
| 7 Validation | Regression tests, season sims, performance, independent reviews | Findings fixed or listed honestly |

The game stays runnable: every merge to `horse-game-reimagined` passes `bash build.sh test`.

## Who does what

Work that can run apart is given to separate agents, each on its own branch and worktree (`reimagined-<name>`, under
`G:/UHTG-wt/`), merged into `horse-game-reimagined` and then deleted. `main` is never touched.

| Area | Owns | Starts when |
|---|---|---|
| Core (lead) | `core/`, `data/`, `tests/core/` | now |
| Models | `tools/blender/`, `assets/models/` | now: needs only the art brief |
| Race view | `game/Race/` | `RaceRecording` exists |
| Screens | `game/Ui/`, `game/Barn/` | `SeasonEngine` exists |
| Lab | `tools/simlab/`, `docs/VALIDATION.md` | simulation runs |
| Review | reads everything, edits nothing | the season is playable |

## Checks

| Command | What | Time |
|---|---|---|
| `bash build.sh build` | Compile the game | seconds |
| `bash build.sh unit` | Core tests, in parallel | under a minute |
| `bash build.sh smoke` | Headless Godot: boots, starts a season, plays a week, saves, loads | under a minute |
| `bash build.sh test` | All of the above | about a minute |
| `bash build.sh lab <experiment>` | One controlled experiment, or `season` for bot seasons. Shards run side by side | about a minute each |
| `godot-shot` | Off-screen captures for looking at the game | per run |

Automated runs are muted, use a scratch `user://`, and go through the machine's shared job queue.

## Validation

Each claim in the brief has an experiment with many seeds and an interval, not a single race:

1. Distance: a sprinter and a stayer of equal class trade places as the trip grows.
2. Early pace: the same front-runner alone, and with two or three rivals for the lead.
3. Closers: win rate of the same closer against slow, fair and hot pace.
4. Ground: the same horse held to path one and to path four.
5. Condition: rested and sharp, against tired, unfit or dull.
6. Strength: win rate by ability gap. The best horse is favoured but beatable.
7. Style: rivals run where their style says.
8. Determinism: same seed and decisions, same bytes.
9. Strategies: bots for each plan (star, big barn, youngsters, sprint, route, turf, claiming) over many seasons, compared
   with a careless bot and with one that overworks its horses.

Results and what was changed because of them are written in `docs/VALIDATION.md`.

## Risks

| Risk | Answer |
|---|---|
| Horses that look wrong in motion | Gait built from footfall timing, checked in frame strips; playback speed tied to ground speed |
| Traffic that jams or overlaps | Overlap, speed and acceleration limits are asserted on every step of thousands of races |
| A best strategy that beats everything | Bots built to exploit; findings fixed in the rules, not hidden with noise |
| Too much on one screen | Captures at play size reviewed by someone who has not seen the code |
| Shared machine | Heavy jobs are queued; console tests need no engine |
