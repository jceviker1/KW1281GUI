#!/usr/bin/env bash
# Build the signed Android app into ./release.
# Needs the .NET 10 SDK with the android workload, Java 17 or 21, and the Android SDK (platform 36,
# build-tools 36.0.0) in ANDROID_HOME.
#
# ANDROID_KEYSTORE       file with the signing key (alias kw1281). Every version must use the same one,
#                        or phones refuse the update.
# ANDROID_KEYSTORE_PASS  its password
#
# usage: packaging/build-android.sh VERSION
set -euo pipefail
VERSION=${1:?usage: packaging/build-android.sh VERSION}
[[ $VERSION =~ ^[0-9]+\.[0-9]{1,2}\.[0-9]{1,2}$ ]] || { echo "VERSION must look like 1.0.1, with at most two digits after each dot" >&2; exit 1; }
: "${ANDROID_HOME:?}" "${ANDROID_KEYSTORE:?}" "${ANDROID_KEYSTORE_PASS:?}"
export ANDROID_KEYSTORE_PASS
cd "$(dirname "$0")/.."
TOOLS=$ANDROID_HOME/build-tools/36.0.0
WORK=$(mktemp -d); trap 'rm -rf "$WORK"' EXIT
mkdir -p release

# From inside mobile, because global.json there picks the .NET version.
(cd mobile && dotnet publish App.Android -c Release -p:MobileVersion="$VERSION" -p:AndroidSdkDirectory="$ANDROID_HOME" -o "$WORK/out")
"$TOOLS/zipalign" -P 16 4 "$WORK/out/io.github.jceviker1.kw1281mobile.apk" "$WORK/aligned.apk"
# Installed copies look for this file name. Do not rename it.
"$TOOLS/apksigner" sign --ks "$ANDROID_KEYSTORE" --ks-key-alias kw1281 --ks-pass env:ANDROID_KEYSTORE_PASS \
  --out release/KW1281-Car-Check.apk "$WORK/aligned.apk"
rm -f release/KW1281-Car-Check.apk.idsig

# A different key would leave every installed copy without updates, so check before publishing.
"$TOOLS/apksigner" verify --print-certs release/KW1281-Car-Check.apk |
  grep -q "SHA-256 digest: e851048b04c2547ebb046ecda1ec652db9e45acc2ec3f89be22f59d019324788" ||
  { echo "This is not the key the installed apps were signed with." >&2; rm release/KW1281-Car-Check.apk; exit 1; }
ls -l release/KW1281-Car-Check.apk
