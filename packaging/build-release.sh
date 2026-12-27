#!/usr/bin/env bash
# Build every release file for Windows, Linux (Intel/AMD) and Linux (ARM) into ./release.
# Runs on Linux. Needs the .NET 8 SDK, squashfs-tools, unzip, and: dotnet tool install -g vpk --version 1.2.161
#
# usage: packaging/build-release.sh VERSION [KW1281TEST_VERSION]
set -euo pipefail
VERSION=${1:?usage: packaging/build-release.sh VERSION [KW1281TEST_VERSION]}
TOOL_VERSION=${2:-1.0.18}
[[ $VERSION =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || { echo "VERSION must look like 1.0.1" >&2; exit 1; }
cd "$(dirname "$0")/.."
export PATH="$PATH:$HOME/.dotnet/tools"
WORK=$(mktemp -d); trap 'rm -rf "$WORK"' EXIT
rm -rf release; mkdir release

# The channel names decide which update each installed copy looks for. Do not rename them.
pack() { # runtime channel main-exe [vpk platform directive]
  dotnet publish src/KW1281Gui.csproj -c Release -r "$1" --self-contained true -p:Version="$VERSION" -o "$WORK/$1"
  vpk ${4:+"$4"} pack --packId KW1281Gui --packVersion "$VERSION" --packDir "$WORK/$1" --mainExe "$3" \
      -r "$1" --channel "$2" -o "$WORK/out-$1"
  cp "$WORK/out-$1"/*.nupkg "$WORK/out-$1/releases.$2.json" release/
}
pack win-x64     win         KW1281Gui.exe "[win]"
pack linux-x64   linux       KW1281Gui
pack linux-arm64 linux-arm64 KW1281Gui
cp "$WORK"/out-win-x64/*Setup.exe "$WORK"/out-linux-*/*.AppImage release/

deb() { # deb-arch appimage kw1281test-asset
  curl -fsSL --retry 3 -o "$WORK/$1.zip" \
    "https://github.com/gmenounos/kw1281test/releases/download/v$TOOL_VERSION/kw1281test_${TOOL_VERSION}_$3.zip"
  unzip -q "$WORK/$1.zip" -d "$WORK/tool-$1"
  packaging/build-deb.sh "$VERSION" "$1" "$2" "$WORK/tool-$1/kw1281test" release
}
deb amd64 release/KW1281Gui.AppImage             Linux-x64
deb arm64 release/KW1281Gui-linux-arm64.AppImage Linux-Arm64
ls -l release
