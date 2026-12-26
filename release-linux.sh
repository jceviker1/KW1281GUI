#!/usr/bin/env bash
# Build, package and publish the Linux/ChromeOS build to GitHub with Velopack.
# Run INSIDE the ChromeOS Linux (Crostini) container, from the repo root.
#
# One-time setup:
#   sudo apt install squashfs-tools
#   dotnet tool install -g vpk
#   export PATH="$HOME/.dotnet/tools:$PATH"   # add to ~/.bashrc
#   export GH_TOKEN="ghp_your_token_here"     # token with 'repo' scope
#
# Each release:
#   ./release-linux.sh 1.0.1
set -euo pipefail

VERSION="${1:?usage: ./release-linux.sh VERSION   (e.g. 1.0.1)}"
REPO_URL="https://github.com/jceviker1/KW1281GUI"
PKG="KW1281Gui"
: "${GH_TOKEN:?set GH_TOKEN to a GitHub token with 'repo' scope}"

echo "1/3  Publishing linux-x64 self-contained build..."
dotnet publish src/KW1281Gui.csproj -c Release -r linux-x64 --self-contained true -p:Version="$VERSION" -o publish-linux

echo "2/3  Packing Velopack release $VERSION..."
vpk pack --packId "$PKG" --packVersion "$VERSION" --packDir publish-linux --mainExe "$PKG"

echo "3/3  Uploading to GitHub Releases..."
vpk upload github --repoUrl "$REPO_URL" --publish --merge \
    --releaseName "$PKG $VERSION" --tag "v$VERSION" --token "$GH_TOKEN"

echo "Done. Linux/ChromeOS installs update to $VERSION on next launch."
