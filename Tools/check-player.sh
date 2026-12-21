#!/bin/bash
# Run a real, isolated macOS Player and check the GPU mask and native window.
set -euo pipefail
cd "$(dirname "$0")/.."
app=${MOEMATE_APP:-Builds/MoeMate.app}
test -x "$app/Contents/MacOS/MoeMate"
test -f "$app/Contents/PlugIns/MoeDesktop.bundle/Contents/MacOS/MoeDesktop"
mkdir -p Evidence
probe="orbit-$(date +%s)-$$"
log="$PWD/Evidence/$probe.log"
"$app/Contents/MacOS/MoeMate" -logFile "$log" -moeProbe "$probe" "$@"
grep -E 'MoeMate (ready|probe|settings)|[Ee]xception|Import failed|Shader error' "$log" || true
python3 - "$log" <<'PY'
import re,sys
text=open(sys.argv[1]).read()
if "settings roundtrip=True" not in text or "native=True" not in text or any(x in text for x in ('Exception:', 'Import failed','Shader error','DllNotFound','Could not load')): raise SystemExit('Player failed')
m=re.search(r'coverage=(\d+) pass=\d+ opaque=0',text)
if not m or not 50<int(m[1])<192*288: raise SystemExit('No usable transparent silhouette')
PY
