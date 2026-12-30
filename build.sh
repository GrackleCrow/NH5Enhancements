#!/usr/bin/env bash
# Builds NH5Enhancements.dll (an H5 Core plugin) with Mono's csc against your own copy of the game and H5 Core's Harmony (H5TL.Harmony.dll).
# usage: ./build.sh [output folder]    GAME=<NASCAR Heat 5 folder> when it is not in the default Steam library
#        ACS=<an unmodified Assembly-CSharp.dll> if your game's copy is patched by another mod
set -euo pipefail
HERE="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"
GAME="${GAME:-$HOME/.local/share/Steam/steamapps/common/NASCAR Heat 5}"
M="$GAME/NASCARHeat5_Data/Managed"
ACS="${ACS:-$M/Assembly-CSharp.dll}"
HARMONY="$GAME/H5TrackLoader/H5TL.Harmony.dll"
for f in "$ACS" "$HARMONY"; do [ -f "$f" ] || { echo "not found: $f (set GAME, install H5 Core)" >&2; exit 1; }; done
OUT="${1:-$HERE/build}"
mkdir -p "$OUT"
refs=()
for f in "$M"/UnityEngine*.dll "$M"/TextMeshPro*.dll "$M"/Unity.Postprocessing.Runtime.dll; do [ -f "$f" ] && refs+=("-r:$f"); done
res=(); for f in "$HERE"/src/PitRoad/*.bin; do res+=("-resource:$f,$(basename "$f")"); done
mapfile -t srcs < <(find "$HERE/src" -name '*.cs' | sort)
csc -noconfig -nologo -target:library -optimize -nostdlib -unsafe -out:"$OUT/NH5Enhancements.dll" \
  "${res[@]}" \
  "-r:$M/mscorlib.dll" "-r:$M/System.dll" "-r:$M/System.Core.dll" "-r:$ACS" "-r:$HARMONY" "${refs[@]}" "${srcs[@]}"
sha256sum "$OUT/NH5Enhancements.dll"
