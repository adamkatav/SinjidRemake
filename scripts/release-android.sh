#!/usr/bin/env bash
# Build, verify and publish the Android APK as a pre-release on the fork.
#
# Usage: scripts/release-android.sh [--no-publish]
#   SINJID_RELEASE_REPO  GitHub repo for the release (default adamkatav/SinjidRemake)
# Needs the same license and signing environment as build-android.sh, plus an authenticated gh.
set -euo pipefail

PROJECT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
REPO="${SINJID_RELEASE_REPO:-adamkatav/SinjidRemake}"
IMAGE="${SINJID_UNITY_IMAGE:-unityci/editor:ubuntu-6000.2.6f2-android-4.0.0}"
PUBLISH=1; [ "${1:-}" = --no-publish ] && PUBLISH=0

"$PROJECT/scripts/build-android.sh"

VERSION="$(sed -n 's/^  bundleVersion: //p' "$PROJECT/ProjectSettings/ProjectSettings.asset" | tr -d '\r')"
APK_REL="Builds/Android/SinjidRemake-$VERSION.apk"
TAG="v$VERSION-android"

# apksigner and aapt2 from the Android SDK in the Unity image (or on PATH if installed).
android_tool() {
  local tool=$1; shift
  if command -v "$tool" >/dev/null 2>&1; then (cd "$PROJECT" && "$tool" "$@"); return; fi
  local runtime; runtime="$(command -v podman || command -v docker)"
  "$runtime" run --rm --security-opt label=disable -v "$PROJECT:/project:ro" -w /project "$IMAGE" bash -c '
    A=/opt/unity/Editor/Data/PlaybackEngines/AndroidPlayer
    export JAVA_HOME=$A/OpenJDK PATH=$A/OpenJDK/bin:$PATH
    BT=$(ls -d $A/SDK/build-tools/* | sort -V | tail -1)
    exec "$BT/$0" "$@"' "$tool" "$@"
}

echo "== Signature"
android_tool apksigner verify --print-certs "$APK_REL" | tee "$PROJECT/Builds/apksigner.txt"
echo "== Badging"
android_tool aapt2 dump badging "$APK_REL" | grep -E "^(package|native-code|sdkVersion|targetSdkVersion|application-label):" | tee "$PROJECT/Builds/badging.txt"

if [ "$PUBLISH" -eq 0 ]; then echo "Not publishing (--no-publish)."; exit 0; fi

git -C "$PROJECT" push -u origin android-build
NOTES="$(mktemp)"
cat > "$NOTES" <<NOTES_EOF
Unofficial Android build of SinjidRemake $VERSION (arm64-v8a, Android 6.0 / API 23 or newer).

## Changes for Android
- The windowed resolution option is skipped and hidden on mobile; the game runs full screen.
- Package name \`$(sed -n "s/^package: name='\([^']*\)'.*/\1/p" "$PROJECT/Builds/badging.txt")\`, signed with a release key.
- One-command build: \`scripts/build-android.sh\` (see "Building for Android" in the README).

## Install (sideload)
1. Download \`SinjidRemake-$VERSION.apk\` from this release on the phone.
2. Open it and allow "Install unknown apps" for your browser or file manager when Android asks.
3. Or from a computer: \`adb install -r SinjidRemake-$VERSION.apk\`.

Known gaps: the touch controls cover moving, talking, potions, the inventory and the skill tree,
but the hardware or gesture Back button does nothing yet.

Source: https://github.com/$REPO/tree/android-build (GPL-3.0).
NOTES_EOF
gh release create "$TAG" "$PROJECT/$APK_REL" --repo "$REPO" --target android-build --prerelease \
  --title "SinjidRemake $VERSION (Android)" --notes-file "$NOTES"
rm -f "$NOTES"
gh release view "$TAG" --repo "$REPO" --json url -q .url
