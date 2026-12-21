#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
for suite in modules packs voices studio workshop; do
    python3 -B "Tools/check-$suite.py"
done
python3 -B Tools/creator-sdk.py
bash Tools/check-headless.sh "$@"
