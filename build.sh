#!/usr/bin/env bash
# build.sh: build, test, measure and run Untitled Horse Game (Godot 4.8 .NET).
#
#   bash build.sh build            compile the game
#   bash build.sh import           import new assets (after adding models, fonts, sounds)
#   bash build.sh unit [filter]    core tests, no engine, all cores
#   bash build.sh smoke            headless Godot: boot, start a season, play a week, save, load
#   bash build.sh test             build + unit + smoke
#   bash build.sh lab ...          the simulation lab (tools/simlab), e.g. `lab distance`, `lab season --seeds 40`
#   bash build.sh run              build, then play
#   bash build.sh export           a Windows build in build/windows (needs the 4.8 .NET export templates)
#
# GODOT overrides the engine (default: `godot` on PATH). Automated runs are always muted.
# On the portfolio machines `godot-build` compiles the game (it queues with other work); elsewhere plain dotnet does.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"
GODOT="${GODOT:-godot}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

build() {
	if command -v godot-build >/dev/null 2>&1; then
		godot-build .
	else
		dotnet build HorseGame.csproj -nologo -v q -clp:ErrorsOnly
	fi
}
import() { timeout 280 "$GODOT" --headless --audio-driver Dummy --path . --import; }
# A fresh copy of the repository has no imported models, fonts and sounds yet.
ready() { [ -d .godot/imported ] || import >/dev/null 2>&1 || true; }
console() { # PROJECT_DIR NAME ARGS...: build a console project in Release, then run it
	local dir="$1" name="$2"
	shift 2
	dotnet build "$dir/$name.csproj" -c Release -nologo -v q -clp:ErrorsOnly
	dotnet "$dir/bin/Release/net10.0/$name.dll" "$@"
}
# Without the language tables of .NET, as the exported game runs (InvariantGlobalization): the engine alone would have them.
smoke() { DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 timeout 240 "$GODOT" --headless --audio-driver Dummy --path . res://tests/smoke/SmokeTest.tscn; }

cmd="${1:-run}"
[ $# -gt 0 ] && shift
case "$cmd" in
	build) build ;;
	import) import ;;
	unit) console tests/core CoreTests "$@" ;;
	smoke) ready; smoke ;;
	test) ready; build; console tests/core CoreTests; smoke ;;
	lab) console tools/simlab SimLab "$@" ;;
	run) ready; build; GODOT_AUDIO=1 "$GODOT" --path . ;; # the portfolio machines start the engine muted unless this is set
	export) ready; mkdir -p build/windows; "$GODOT" --headless --audio-driver Dummy --path . --export-release Windows build/windows/UntitledHorseGame.exe ;;
	*) sed -n '2,14p' "$0"; exit 2 ;;
esac
