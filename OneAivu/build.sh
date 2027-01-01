#!/bin/bash
# usage: build.sh [game folder]
cd "$(dirname "$0")"
G="${1:-$HOME/.steam/debian-installation/steamapps/common/Pathfinder Second Adventure}"; M="$G/Wrath_Data/Managed"; refs=()
for d in "$M"/*.dll; do [ "$(basename "$d")" = 0Harmony.dll ] || refs+=("-r:$d"); done
mcs -nologo -target:library -nostdlib -noconfig "${refs[@]}" "-r:$M/UnityModManager/0Harmony.dll" "-r:$M/UnityModManager/UnityModManager.dll" -out:OneAivu.dll Main.cs 2>&1 | grep -v "warning CS"
