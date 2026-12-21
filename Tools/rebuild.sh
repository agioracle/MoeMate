#!/bin/bash
# For a fresh extracted source tree, with no Editor already using this project.
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p Evidence
bash Tools/native.sh
unity projects open "$PWD" --batchmode --wait --build-target StandaloneOSX --args "-quit -executeMethod MoeMate.Editor.PreviewBuild.CleanMac -logFile \"$PWD/Evidence/clean-editor.log\""
app=Builds/MoeMate.app
test -f "$app/Contents/MacOS/MoeMate"
signature=$(codesign -dv "$app" 2>&1)
if grep -q '^Signature=adhoc$' <<<"$signature";then codesign --force --sign - "$app";fi
python3 Tools/release.py audit "$app"
bash Tools/check-player.sh
