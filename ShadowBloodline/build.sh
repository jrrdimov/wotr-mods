#!/bin/bash
# Build with mono's mcs. Needs a publicized Assembly-CSharp.dll (all types/members made public, e.g. with a publicizer tool) at $PUB.
# The DLL is still loaded against the game's normal Assembly-CSharp; SkipVerification in Main.cs makes that work.
cd "$(dirname "$0")"
G="${GAME_DIR:-$HOME/.steam/steam/steamapps/common/Pathfinder Second Adventure}"; M="$G/Wrath_Data/Managed"; PUB="${PUB:?set PUB to a publicized Assembly-CSharp.dll}"; refs=()
for d in "$M"/*.dll; do [ "$(basename "$d")" = Assembly-CSharp.dll ] && d="$PUB"; refs+=("-r:$d"); done
mcs -nologo -unsafe -target:library -nostdlib -noconfig "${refs[@]}" "-r:$M/UnityModManager/UnityModManager.dll" "-r:$G/Mods/TabletopTweaks-Core/TabletopTweaks-Core.dll" -out:ShadowBloodline.dll Main.cs 2>&1 | grep -v "warning CS"
