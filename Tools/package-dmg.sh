#!/bin/bash
# Package an already built and audited app. Signing/notarization are separate release gates.
set -euo pipefail
cd "$(dirname "$0")/.."
app=${1:?Usage: package-dmg.sh /path/to/MoeMate.app /path/to/output.dmg}
output=${2:?Usage: package-dmg.sh /path/to/MoeMate.app /path/to/output.dmg}
test -d "$app"
test ! -e "$output"
test ! -e "$app/Contents/Resources/Data/StreamingAssets/LocalDefault"
python3 Tools/release.py audit "$app"
version=$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$app/Contents/Info.plist")
stage=$(mktemp -d "${TMPDIR:-/tmp}/moemate-dmg.XXXXXX")
trap 'rm -rf "$stage"' EXIT
ditto "$app" "$stage/MoeMate.app"
ln -s /Applications "$stage/Applications"
cat > "$stage/Install.txt" <<'TEXT'
MoeMate

Drag MoeMate.app to Applications, then eject this disk image.
Requires macOS 12 or later. Supports Apple Silicon and Intel Macs.
System-audio capture requires macOS 14.2 or later.

将 MoeMate.app 拖到 Applications，然后推出此磁盘映像。
需要 macOS 12 或更新版本，支持 Apple Silicon 和 Intel Mac。
系统音频采集需要 macOS 14.2 或更新版本。

Source, documentation and support: https://github.com/agioracle/MoeMate
TEXT
mkdir -p "$(dirname "$output")"
hdiutil create -volname "MoeMate $version" -srcfolder "$stage" -fs HFS+ -format UDZO "$output"
hdiutil verify "$output"
shasum -a 256 "$output" > "$output.sha256"
