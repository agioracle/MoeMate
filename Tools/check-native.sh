#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
mkdir -p Evidence
xcrun clang -Wall -fobjc-arc -fblocks -weak_framework ScreenCaptureKit -framework CoreAudio -framework CoreMedia -framework CoreVideo -framework CoreText -framework ImageIO -framework Carbon -framework Cocoa -framework QuartzCore -framework ServiceManagement -framework UniformTypeIdentifiers Native/macOS/TestDesktop.m -o Evidence/TestDesktop
Evidence/TestDesktop
