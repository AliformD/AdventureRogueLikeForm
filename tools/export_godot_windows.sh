#!/usr/bin/env bash
# Builds the Godot game as a Windows .exe in build/windows (Phase 6, E6.3).
# Needs Godot 4.8 .NET ("godot" on PATH) and its export templates (4.8.stable.mono) installed.
# The Data folder (spells, enemies, sounds...) ends up inside data_AdventureRogueLikeGodot_windows_x86_64/.
# Share the whole build/windows folder (zip it): the .exe needs the .pck and the data_ folder next to it.
set -euo pipefail
cd "$(dirname "$0")/../godot"
dotnet build
godot --headless --path . --import
mkdir -p ../build/windows
godot --headless --path . --export-release "Windows Desktop" ../build/windows/AdventureRogueLike.exe
echo "Done: build/windows/AdventureRogueLike.exe"
