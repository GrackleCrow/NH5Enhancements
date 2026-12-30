#!/usr/bin/env bash
# Builds ../../src/PitRoad/Fsr3.bin, the FSR 3 shaders inside the plugin: patch, compile with Microsoft's compiler, pack as an asset bundle for Unity 2017.4.
# You only need this to change the shaders. Needs Mono, Wine, Python with UnityPy, and your own copy of the game.
# usage: ./build.sh <FSR3Unity folder> <d3dcompiler_47.dll>     GAME=<NASCAR Heat 5 folder> when it is not in the default Steam library
#   FSR3Unity: https://github.com/ndepoel/FSR3Unity (MIT). d3dcompiler_47.dll comes with Windows (System32) and is not included here.
set -euo pipefail
[ $# -ge 2 ] || { sed -n '2,5p' "$0"; exit 1; }
T="$(cd "$(dirname "$(readlink -f "$0")")" && pwd)"; SRC="$(readlink -f "$1")"; DLL="$(readlink -f "$2")"; B="$T/build"
rm -rf "$B"; mkdir -p "$B/out"
python3 "$T/patch_shaders.py" "$SRC/Packages/fidelityfx.fsr/Shaders" "$B/shaders" prepare_inputs,luma_pyramid,shading_change_pyramid,shading_change,prepare_reactivity,luma_instability,accumulate,rcas
cp "$T/clear.hlsl" "$B/shaders/"; cp "$DLL" "$B/d3dcompiler_47.dll"
csc -nologo -platform:x64 -out:"$B/compile.exe" "$T/compile.cs"
(cd "$B"; WINEPREFIX="${WINEPREFIX:-$B/wine}" WINEDEBUG=-all WINEDLLOVERRIDES="d3dcompiler_47=n;mshtml=" wine compile.exe shaders out </dev/null)
python3 "$T/make_bundle.py" "$B/out" "$B/fsr3.bundle"
cp "$B/fsr3.bundle" "$T/../../src/PitRoad/Fsr3.bin"
