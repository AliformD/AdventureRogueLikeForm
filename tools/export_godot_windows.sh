#!/usr/bin/env bash
# Builds the Godot game as a Windows .exe in build/windows (Phase 6, E6.3).
# Needs Godot 4.8 .NET ("godot" on PATH) and its export templates (4.8.stable.mono) installed.
# The Data folder (spells, enemies, sounds...) ends up inside data_AdventureRogueLikeGodot_windows_x86_64/.
# Share the whole build/windows folder (zip it): the .exe needs the .pck and the data_ folder next to it.
#
# Optional: pass a version (for example v1.0.0-beta) and it is written into the game's settings
# (application/config/version), so the game knows which version it is. The release workflow
# (.github/workflows/release.yml) does this for you.
set -euo pipefail
cd "$(dirname "$0")/../godot"
VERSION="${1:-}"
if [ -n "$VERSION" ]; then
    if grep -q '^config/version=' project.godot; then
        sed -i "s|^config/version=.*|config/version=\"${VERSION}\"|" project.godot
    else
        sed -i "s|^config/name=\(.*\)$|config/name=\1\nconfig/version=\"${VERSION}\"|" project.godot
    fi
    echo "Version: ${VERSION}"
fi
dotnet build
godot --headless --path . --import
mkdir -p ../build/windows
godot --headless --path . --export-release "Windows Desktop" ../build/windows/AdventureRogueLike.exe
echo "Done: build/windows/AdventureRogueLike.exe"
