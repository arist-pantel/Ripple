#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
if [[ "$(uname -s)" != "Darwin" ]]; then echo "This build requires a Mac with Xcode command line tools."; exit 1; fi
SDK="$(xcrun --sdk macosx --show-sdk-path)"
OUT="$PWD/dist"
BUILD="$OUT/build"
APP="$OUT/Ripple.app"
mkdir -p "$BUILD" "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp Resources/Info.plist "$APP/Contents/Info.plist"
for ARCH in arm64 x86_64; do
  xcrun swiftc -swift-version 5 -parse-as-library -O -sdk "$SDK" -target "$ARCH-apple-macosx14.2" \
    Sources/*.swift -framework AppKit -framework SwiftUI -framework CoreAudio -framework AudioToolbox -framework ServiceManagement \
    -o "$BUILD/Ripple-$ARCH"
done
lipo -create "$BUILD/Ripple-arm64" "$BUILD/Ripple-x86_64" -output "$APP/Contents/MacOS/Ripple"
chmod +x "$APP/Contents/MacOS/Ripple"
ICONSET="$BUILD/Ripple.iconset"
mkdir -p "$ICONSET"
for SIZE in 16 32 128 256 512; do
  sips -z "$SIZE" "$SIZE" Resources/RippleIcon.png --out "$ICONSET/icon_${SIZE}x${SIZE}.png" >/dev/null
  DOUBLE=$((SIZE*2))
  sips -z "$DOUBLE" "$DOUBLE" Resources/RippleIcon.png --out "$ICONSET/icon_${SIZE}x${SIZE}@2x.png" >/dev/null
done
iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/Ripple.icns"
plutil -lint "$APP/Contents/Info.plist"
codesign --force --sign - --timestamp=none "$APP"
codesign --verify --deep --strict "$APP"
lipo -verify_arch arm64 x86_64 "$APP/Contents/MacOS/Ripple"
lipo -info "$APP/Contents/MacOS/Ripple"
ditto -c -k --sequesterRsrc --keepParent "$APP" "$OUT/Ripple-macOS-Universal.zip"
echo "Built ad-hoc signed universal Mac test app: $OUT/Ripple-macOS-Universal.zip"
