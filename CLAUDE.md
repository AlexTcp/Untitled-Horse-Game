# CLAUDE.md: Untitled Horse Game (branch `horse-game-reimagined`)

Thoroughbred stable-management roguelike with a training deck. Godot 4.8 .NET, C#, Forward+, 1600x900 base.
What the game is: `GAME_DESIGN.md`. How it is built: `IMPLEMENTATION_PLAN.md`. Where it stands: `DEVELOPMENT_PROGRESS.md`.
Look and model contract: `docs/ART.md`. Racing facts and sources: `docs/RESEARCH.md`.

- This branch is a fresh start. `main` holds the abandoned prototype: never merge into it or change it.
- `core/` is plain C#: no Godot types, no file access, no clock, no `System.Random`. `tests/core` compiles it without Godot.
- The race loop uses only + - * / and square root, so results match on every machine. Random numbers come from named
  `Rng` streams.
- `game/` changes the season only through `SeasonEngine` and shows horses only through `Knowledge` (never true attributes).
- Content lives in `data/*.json`. Models are built by scripts in `tools/blender` and never edited by hand.
- Checks: `bash build.sh test` (build, core tests, headless smoke). Captures: `godot-shot --path . ...`, always muted and
  off-screen. Compile the game with `godot-build .`.
- Everything named in the game is fictional: no real tracks, horses, people, stables or races, and nobody's family.
- No betting, no whip, no horse deaths. Rest must always be possible.
