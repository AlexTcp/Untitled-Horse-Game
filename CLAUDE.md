# CLAUDE.md

**Untitled Horse Game** — roguelike deckbuilder horse management, built in Godot.

## Engine operations — use the `godot` MCP

A Godot MCP server (Coding-Solo/godot-mcp) is configured, pointed at `~/DoT/Godot_v4.6.2-stable_linux.x86_64`. For launching the editor, running the project, capturing debug output, or inspecting scenes, prefer MCP tools over shelling out to `godot --headless` or similar.

## Android

`./run_android.sh` exports a debug APK and `adb install`s it to a connected device. Env overrides documented in the script header.
