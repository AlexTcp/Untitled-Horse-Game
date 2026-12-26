# Untitled Horse Game

You train a handful of thoroughbreds through one racing season. A deck of training cards is what your crew can do with
them this week; the condition book is where they can run; and on Saturday you watch what your decisions were worth.

This branch, `horse-game-reimagined`, is a new game made from scratch. `main` holds the earlier prototype.

![The barn on a Monday morning](docs/pictures/barn.jpg)

![The first strides of a six-furlong race at Cinder Creek](docs/pictures/race.jpg)

## Play

You need [Godot 4.8 .NET](https://godotengine.org/download) and the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
bash build.sh run
```

or open the folder in the Godot editor and press F5. The first start imports the models, which takes a minute.

`bash build.sh export` makes a Windows version in `build/windows` that needs neither (with the 4.8 .NET export templates
installed).

A season is 24 weeks, by estimate two to three hours. It is saved after everything you do. The foreman shows you round
during the first weeks. Everything is done with the mouse; the number keys pick a card, the arrow keys a horse, F1 to F5
the pages, Escape the menu.

**You win** by being leading trainer of the Fall Meet (most wins there), or by winning a Cup race in week 24.

To look at a later part of the game without playing up to it, let a bot play the weeks before. Nothing is saved then.

```bash
godot --path . -- demo=Barn seed=5 week=9 barn=star            # also Condition_Book, Sales, Standings
godot --path . -- demo=Race_Day seed=5 week=6 phase=RaceDay    # a Saturday with your horses entered
godot --path . -- demo=Race seed=5 week=6                      # straight to the gate, with one of your horses in the race
godot --path . -- demo=Between_Meets seed=5 week=8 phase=Break
```

The Windows version takes the same words: `UntitledHorseGame.exe -- demo=Race seed=5 week=6`.

## What is in here

| | |
|---|---|
| [`GAME_DESIGN.md`](GAME_DESIGN.md) | What the game is and why |
| [`IMPLEMENTATION_PLAN.md`](IMPLEMENTATION_PLAN.md) | How it is built |
| [`DEVELOPMENT_PROGRESS.md`](DEVELOPMENT_PROGRESS.md) | Where it stands and what is left |
| [`docs/VALIDATION.md`](docs/VALIDATION.md) | Experiments with the race simulation and the balance of the season |
| [`docs/RESEARCH.md`](docs/RESEARCH.md) | Racing facts behind the rules, with sources |
| [`docs/ART.md`](docs/ART.md) | The look, and the contract between models and game |

`core/` holds the rules as plain C# with no engine in it, `game/` the screens, the barn and the race, `data/` the content.

## Checks

```bash
bash build.sh test                      # compile, core tests, and a headless walk through a whole season on screen
bash build.sh lab distance              # one experiment with the race simulation
bash build.sh lab plans --seeds 20      # season bots with different plans, compared
godot-shot --path . --steps tests/visual/pages.txt --sheet      # every page once (moments.txt: rarer ones)
```

Models, sounds and music are made for this game by the scripts in `tools/`. Fonts are under the SIL Open Font License
(`assets/fonts`). Tracks, horses, people, stables and races are all invented.
