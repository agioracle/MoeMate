#!/bin/bash
# Generates files only. Does not play audio or change system volume.
set -euo pipefail
cd "$(dirname "$0")/.."
out=${1:-Evidence/system-tools}
mkdir -p "$out"
xcrun clang -fobjc-arc -Wno-incompatible-pointer-types -framework Cocoa Native/macOS/TestSystemTools.m -o "$out/check"
"$out/check"
