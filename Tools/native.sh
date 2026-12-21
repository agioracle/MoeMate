#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
out=Assets/Plugins/macOS/MoeDesktop.bundle
mkdir -p "$out/Contents/MacOS" "$out/Contents/Resources"
if [[ -f "$out/Contents/Resources/moepack.py" ]]; then unlink "$out/Contents/Resources/moepack.py"; fi
cp Native/macOS/Orbit.png "$out/Contents/Resources/"
cat > "$out/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>org.moemate.desktop.bridge</string>
<key>CFBundleExecutable</key><string>MoeDesktop</string>
<key>CFBundlePackageType</key><string>BNDL</string>
<key>CFBundleVersion</key><string>1</string>
</dict></plist>
PLIST
xcrun clang -fobjc-arc -fblocks -bundle -O2 -arch arm64 -arch x86_64 -mmacosx-version-min=12.0 -weak_framework ScreenCaptureKit -framework CoreAudio -framework CoreMedia -framework CoreVideo -framework CoreText -framework ImageIO -framework Carbon -framework Cocoa -framework QuartzCore -framework ServiceManagement -framework UniformTypeIdentifiers Native/macOS/MoeMateDesktop.m -o "$out/Contents/MacOS/MoeDesktop"
codesign --force -s - "$out"
