#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
out=${1:-Evidence/runtime-tools}
mkdir -p "$out"
xcrun clang -O2 -fobjc-arc -framework Foundation -framework IOKit Tools/metal-stats.m -o "$out/metal"
xcrun clang -O2 Tools/player-stats.c -o "$out/stats"
for tool in window alpha; do
    xcrun clang -O2 -fobjc-arc -framework Cocoa "$([[ $tool == window ]] && echo Tools/owned-window.m || echo Tools/bench-alpha.m)" -o "$out/$tool"
done
xcrun clang -O2 -fobjc-arc -framework Cocoa Tools/window-probe.m -o "$out/probe"
