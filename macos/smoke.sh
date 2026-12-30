#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p dist/smoke
APP="$PWD/dist/Ripple.app"
"$APP/Contents/MacOS/Ripple" --smoke-test "$PWD/dist/smoke" >dist/smoke/app.log 2>&1 &
PID=$!
for i in {1..35}; do
  if ! kill -0 "$PID" 2>/dev/null; then
    wait "$PID"; cat dist/smoke/app.log; cat dist/smoke/smoke-result.txt
    grep -q '^PASS:' dist/smoke/smoke-result.txt
    exit 0
  fi
  sleep 1
done
kill "$PID" 2>/dev/null || true
cat dist/smoke/app.log
echo "App launch smoke test timed out"; exit 1
