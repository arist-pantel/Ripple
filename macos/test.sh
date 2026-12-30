#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p dist/build
xcrun swiftc -swift-version 5 -parse-as-library -O Sources/StudioSettings.swift Sources/AudioAnalysis.swift Tests/CoreTests.swift -o dist/build/CoreTests
dist/build/CoreTests
