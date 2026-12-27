#!/bin/bash
# Launcher installed as /usr/bin/kw1281gui.
# The app and KW1281Test are copied to the user's home on first start: the app must be
# writable to update itself, and KW1281Test saves its dump files next to itself.
set -u
SRC=/opt/kw1281gui
APPDIR="${XDG_DATA_HOME:-$HOME/.local/share}/kw1281gui"
APP="$APPDIR/KW1281Gui.AppImage"
TOOLDIR="$HOME/KW1281"
TOOL="$TOOLDIR/kw1281test"

mkdir -p "$APPDIR" "$TOOLDIR"
# Copy again only when a different .deb was installed, so a self-updated app is kept.
if [ ! -x "$APP" ] || [ ! -x "$TOOL" ] || ! cmp -s "$SRC/version" "$APPDIR/installed-from"; then
  cp "$SRC/KW1281Gui.AppImage" "$APP.new" && chmod +x "$APP.new" && mv -f "$APP.new" "$APP"
  cp "$SRC/kw1281test" "$TOOL.new" && chmod +x "$TOOL.new" && mv -f "$TOOL.new" "$TOOL"
  cp "$SRC/LICENSE-KW1281Test.txt" "$TOOLDIR/"
  cp "$SRC/version" "$APPDIR/installed-from"
fi

CFG="${XDG_CONFIG_HOME:-$HOME/.config}/KW1281Gui"
if [ ! -f "$CFG/kw1281gui.settings" ]; then
  mkdir -p "$CFG"
  ui=en; case "${LANG:-}" in de*) ui=de;; esac
  printf 'exe=%s\nport=/dev/ttyUSB0\nbaud=10400\nlang=%s\n' "$TOOL" "$ui" > "$CFG/kw1281gui.settings"
fi

# Without FUSE an AppImage can still run by unpacking itself first.
if [ ! -w /dev/fuse ] || ! { command -v fusermount3 || command -v fusermount; } >/dev/null; then
  export APPIMAGE_EXTRACT_AND_RUN=1
fi

# Serial ports belong to the dialout group; join it without needing a restart.
if ! id -nG | grep -qw dialout && id -nG "$(id -un)" | grep -qw dialout; then
  exec sg dialout -c "'$APP'"
fi
exec "$APP"
