#!/bin/bash
# EnCopy's synthetic performance measurements. Builds the current checkout
# into a private app and runs one measurement in a temporary home with a
# private pasteboard, then removes both. Never points at real user data.
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/swift-sdk.sh

if [ $# -lt 1 ]; then
    echo "usage: scripts/perf.sh db <1000|10000|50000> | basket <count> | backfill [count] | stress-cache | stress-ocr | clear5000 | migrate-stress | idle <theme> [seconds] | idle-all [seconds] | tick <none|every|skip-still> | hotspots" >&2
    exit 2
fi
MODE="$1"
case "$MODE" in
    db|basket)
        [ $# -eq 2 ] || { echo "usage: scripts/perf.sh $MODE <count>" >&2; exit 2; }
        ;;
    backfill)
        [ $# -le 2 ] || { echo "usage: scripts/perf.sh backfill [count]" >&2; exit 2; }
        ;;
    stress-cache|stress-ocr|clear5000|migrate-stress)
        [ $# -eq 1 ] || { echo "usage: scripts/perf.sh $MODE" >&2; exit 2; }
        ;;
    idle)
        { [ $# -ge 2 ] && [ $# -le 3 ]; } || { echo "usage: scripts/perf.sh idle <theme> [seconds]" >&2; exit 2; }
        ;;
    idle-all)
        [ $# -le 2 ] || { echo "usage: scripts/perf.sh idle-all [seconds]" >&2; exit 2; }
        ;;
    tick)
        [ $# -eq 2 ] || { echo "usage: scripts/perf.sh tick <none|every|skip-still>" >&2; exit 2; }
        ;;
    hotspots)
        [ $# -eq 1 ] || { echo "usage: scripts/perf.sh hotspots" >&2; exit 2; }
        ;;
    *)
        echo "unknown perf mode: $MODE" >&2
        exit 2
        ;;
esac

PERF_DIR="$(mktemp -d "${TMPDIR:-/tmp}/encopy-perf.XXXXXX")"
trap 'rm -rf "$PERF_DIR"' EXIT
PERF_APP="$PWD/build/perf/EnCopy Bench.app"
mkdir -p "$PERF_APP/Contents/MacOS" "$PERF_APP/Contents/Resources" "$PERF_DIR/files" "$PERF_DIR/home"
cp -R Sources/EnCopy/Resources/en.lproj "$PERF_APP/Contents/Resources/"
cat > "$PERF_APP/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>local.encopy.perf</string>
<key>CFBundleName</key><string>EnCopy Bench</string>
<key>CFBundleExecutable</key><string>EnCopy Bench</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>LSUIElement</key><true/>
</dict></plist>
PLIST
SOURCES=()
for name in Line LineView BasketList LinePanel PeggedView GrabArea Share Markup Trim QuickLook Localization ScreenshotWatcher SearchIndex NoteSheet Held Markdown HotKey SearchBar Paste DataFolder History ClipboardWatcher Clearing Motion MenuBarIcon Theme CleanupPanel Updater; do
    SOURCES+=("Sources/EnCopy/$name.swift")
done
BIN="$PERF_APP/Contents/MacOS/EnCopy Bench"
NEED_BUILD=0
if [ ! -x "$BIN" ]; then NEED_BUILD=1; else
    for source in "${SOURCES[@]}" scripts/perf.swift; do
        [ "$source" -nt "$BIN" ] && NEED_BUILD=1 && break
    done
fi
if [ "$NEED_BUILD" = 1 ]; then
    swiftc -module-name EnCopy -target "$(uname -m)-apple-macosx14.0" -parse-as-library "${SOURCES[@]}" scripts/perf.swift \
        -o "$BIN"
fi

run_one() {
    local home="$PERF_DIR/home"
    rm -rf "$home"
    mkdir -p "$home"
    CFFIXED_USER_HOME="$home" "$PERF_APP/Contents/MacOS/EnCopy Bench" "$@"
    rm -rf "$home"
}
if [ "$MODE" = idle-all ]; then
    for theme in paper pixel skeuo minimal neon washi christmas; do
        if [ $# -eq 2 ]; then run_one idle "$theme" "$2"; else run_one idle "$theme"; fi
    done
else
    run_one "$@"
fi
if [ -n "${OUT:-}" ]; then
    sed -i '' -E "s#[^|[:space:]]*/$(basename "$PERF_DIR")/home/##g" "$OUT"
fi
