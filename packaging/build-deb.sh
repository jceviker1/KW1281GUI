#!/usr/bin/env bash
# Wrap a Velopack AppImage and Greg Menounos's KW1281Test into a .deb that a Chromebook
# can install with a double-click. His MIT license is included.
#
# usage: packaging/build-deb.sh VERSION ARCH APPIMAGE KW1281TEST_BINARY OUT_DIR
#        ARCH is amd64 or arm64
set -euo pipefail
VERSION=$1 ARCH=$2 APPIMAGE=$3 TOOL=$4 OUT=$5
HERE=$(cd "$(dirname "$0")" && pwd)
ROOT=$(mktemp -d); trap 'rm -rf "$ROOT"' EXIT
chmod 755 "$ROOT"

install -Dm755 "$APPIMAGE" "$ROOT/opt/kw1281gui/KW1281Gui.AppImage"
install -Dm755 "$TOOL" "$ROOT/opt/kw1281gui/kw1281test"
install -Dm644 "$HERE/../LICENSE-KW1281Test.txt" "$ROOT/opt/kw1281gui/LICENSE-KW1281Test.txt"
install -Dm644 "$HERE/../LICENSE-KW1281Test.txt" "$ROOT/usr/share/doc/kw1281gui/copyright"
printf '\n\nThe licenses of the libraries in the app and in KW1281Test are in the folder licenses.\n' >> "$ROOT/usr/share/doc/kw1281gui/copyright"
install -d "$ROOT/usr/share/doc/kw1281gui/licenses"
install -m644 "$HERE"/../licenses/{shared,desktop,chromebook}/*.txt "$ROOT/usr/share/doc/kw1281gui/licenses/"
install -Dm755 "$HERE/kw1281gui.sh" "$ROOT/usr/bin/kw1281gui"
install -Dm644 "$HERE/icon.png" "$ROOT/usr/share/icons/hicolor/128x128/apps/kw1281gui.png"
echo "$VERSION" > "$ROOT/opt/kw1281gui/version"; chmod 644 "$ROOT/opt/kw1281gui/version"

mkdir -p "$ROOT/usr/share/applications" "$ROOT/DEBIAN"
cat > "$ROOT/usr/share/applications/kw1281gui.desktop" <<E
[Desktop Entry]
Type=Application
Name=KW1281Gui
Comment=Diagnostics for older VW, Audi, Seat and Skoda
Exec=kw1281gui
Icon=kw1281gui
StartupWMClass=KW1281Gui
Categories=Utility;
Terminal=false
E
chmod 644 "$ROOT/usr/share/applications/kw1281gui.desktop"

cat > "$ROOT/DEBIAN/control" <<E
Package: kw1281gui
Version: $VERSION
Architecture: $ARCH
Maintainer: KW1281GUI project <noreply@github.com>
Installed-Size: $(du -sk "$ROOT" | cut -f1)
Depends: libc6, libstdc++6, libfontconfig1, libx11-6, libice6, libsm6, libxext6, libxrandr2, libxi6, libxcursor1, libssl3t64 | libssl3 | libssl1.1, ca-certificates, xterm, fuse3 | fuse, libicu78 | libicu76 | libicu74 | libicu72 | libicu67
Homepage: https://github.com/jceviker1/KW1281GUI
Description: GUI for KW1281Test (VW/Audi/Seat/Skoda diagnostics)
 Includes KW1281Test by Greg Menounos (MIT license, see the copyright file).
E
cat > "$ROOT/DEBIAN/postinst" <<'E'
#!/bin/sh
set -e
# Let the Chromebook's Linux user (uid 1000) open serial cables.
U=$(getent passwd 1000 | cut -d: -f1 || true)
if [ -n "$U" ] && getent group dialout >/dev/null; then usermod -aG dialout "$U" || true; fi
E
chmod 755 "$ROOT/DEBIAN/postinst"
dpkg-deb --root-owner-group -Zxz -z6 --build "$ROOT" "$OUT/KW1281Gui-chromebook-$ARCH.deb"
