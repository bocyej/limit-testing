#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "$0")"

VERSION="$(tr -d '[:space:]' < VERSION)"
APP_NAME="Limit Testing"
EXECUTABLE="LimitTesting"
APP_DIR="build/${APP_NAME}.app"
FONT_DIR="Resources/Fonts"
FONT_SOURCE="https://raw.githubusercontent.com/google/fonts/main/ofl/spacemono"

fetch_font() {
    local name="$1"
    if [[ -s "$FONT_DIR/$name" ]]; then
        return 0
    fi
    if ! curl -fsSL "$FONT_SOURCE/$name" -o "$FONT_DIR/$name"; then
        rm -f "$FONT_DIR/$name"
        echo "Couldn't download $name. The app will use the system monospaced font instead."
    fi
}

mkdir -p "$FONT_DIR"
fetch_font "SpaceMono-Regular.ttf"
fetch_font "SpaceMono-Bold.ttf"
fetch_font "OFL.txt"

if [[ "${UNIVERSAL:-0}" == "1" ]]; then
    ARCH_FLAGS=(--arch arm64 --arch x86_64)
else
    ARCH_FLAGS=()
fi

swift build -c release "${ARCH_FLAGS[@]+"${ARCH_FLAGS[@]}"}"
BIN_DIR="$(swift build -c release "${ARCH_FLAGS[@]+"${ARCH_FLAGS[@]}"}" --show-bin-path)"

rm -rf "$APP_DIR"
mkdir -p "$APP_DIR/Contents/MacOS" "$APP_DIR/Contents/Resources"
cp "$BIN_DIR/$EXECUTABLE" "$APP_DIR/Contents/MacOS/$EXECUTABLE"
sed "s/__VERSION__/${VERSION}/g" Resources/Info.plist > "$APP_DIR/Contents/Info.plist"
plutil -lint "$APP_DIR/Contents/Info.plist" > /dev/null

if compgen -G "$FONT_DIR/*.ttf" > /dev/null; then
    mkdir -p "$APP_DIR/Contents/Resources/Fonts"
    cp "$FONT_DIR"/*.ttf "$APP_DIR/Contents/Resources/Fonts/"
    if [[ -s "$FONT_DIR/OFL.txt" ]]; then
        cp "$FONT_DIR/OFL.txt" "$APP_DIR/Contents/Resources/Fonts/"
    fi
fi

codesign --force --sign "${SIGN_IDENTITY:--}" "$APP_DIR"

echo "Built $APP_DIR (v$VERSION)"
