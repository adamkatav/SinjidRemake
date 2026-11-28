#!/usr/bin/env bash
# Build a signed Android APK of SinjidRemake from the command line.
#
# Usage: scripts/build-android.sh
#
# Environment:
#   SINJID_UNITY_MODE   docker | local | auto (default auto: local editor if found, else the GameCI image)
#   UNITY_PATH          local editor binary (default: unity-editor on PATH, then the Unity Hub install path)
#   SINJID_UNITY_IMAGE  container image (default unityci/editor:ubuntu-6000.2.6f2-android-4.0.0)
#   SINJID_KEYSTORE, SINJID_KEYSTORE_PASS, SINJID_KEY_ALIAS, SINJID_KEY_PASS
#                       release signing; also read from ~/.android-keystores/sinjid.env if present
#   SINJID_EXECUTE_METHOD  run another editor method instead of the build (e.g. TextAudit.Run)
#   SINJID_VERSION_CODE Android versionCode (default: number of git commits, so it grows with every release)
#   SINJID_PACKAGE_ID   package name override (default com.adamkatav.sinjidremake)
#   SINJID_ANDROID_ARCHS  optional ABI list for test builds, e.g. ARM64,X86_64 (the APK name gets a suffix)
#   SINJID_BWS_PROJECT  Bitwarden Secrets Manager project holding UNITY_EMAIL/UNITY_PASSWORD/UNITY_SERIAL
#   License (container mode), first match wins:
#     UNITY_LICENSE_FILE or ~/.local/share/unity3d/Unity/Unity_lic.ulf  mounted into the container
#     UNITY_EMAIL + UNITY_PASSWORD (+ UNITY_SERIAL)                     batchmode activation, GameCI style
set -euo pipefail

UNITY_VERSION=6000.2.6f2
PROJECT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
LOG_REL=Builds/android-build.log
MODE="${SINJID_UNITY_MODE:-auto}"
IMAGE="${SINJID_UNITY_IMAGE:-unityci/editor:ubuntu-${UNITY_VERSION}-android-4.0.0}"

# shellcheck disable=SC1090
[ -f "$HOME/.android-keystores/sinjid.env" ] && . "$HOME/.android-keystores/sinjid.env"
# Optional: read UNITY_EMAIL / UNITY_PASSWORD / UNITY_SERIAL from a Bitwarden Secrets Manager project
# (SINJID_BWS_PROJECT; token from BWS_ACCESS_TOKEN or ~/.config/bws/token). Values are never printed.
if [ -n "${SINJID_BWS_PROJECT:-}" ] && [ -z "${UNITY_EMAIL:-}" ]; then
  BWS="$(command -v bws || echo "$HOME/.local/bin/bws")"
  if [ -z "${BWS_ACCESS_TOKEN:-}" ] && [ -f "$HOME/.config/bws/token" ]; then
    BWS_ACCESS_TOKEN="$(cat "$HOME/.config/bws/token")"; export BWS_ACCESS_TOKEN
  fi
  BWS_PROJECT_ID="$("$BWS" project list 2>/dev/null | jq -r --arg n "$SINJID_BWS_PROJECT" '.[]|select(.name==$n).id' | head -1)"
  if [ -n "$BWS_PROJECT_ID" ]; then
    BWS_JSON="$("$BWS" secret list "$BWS_PROJECT_ID" 2>/dev/null)"
    for k in UNITY_EMAIL UNITY_PASSWORD UNITY_SERIAL; do
      v="$(jq -r --arg k "$k" '.[]|select(.key==$k).value' <<<"$BWS_JSON" 2>/dev/null | head -1)"
      [ -n "$v" ] && export "$k=$v"
    done
    unset BWS_JSON v
    found=""; for k in UNITY_EMAIL UNITY_PASSWORD UNITY_SERIAL; do [ -n "${!k:-}" ] && found="$found $k"; done
    echo "Unity credentials from Bitwarden project $SINJID_BWS_PROJECT:${found:- none}"
  else
    echo "WARNING: Bitwarden project $SINJID_BWS_PROJECT is not readable; skipping." >&2
  fi
fi

if [ -z "${SINJID_KEYSTORE:-}" ] || [ -z "${SINJID_KEYSTORE_PASS:-}" ] || [ -z "${SINJID_KEY_ALIAS:-}" ] || [ -z "${SINJID_KEY_PASS:-}" ]; then
  echo "WARNING: signing variables are not all set; the APK will be signed with the DEBUG key." >&2
fi

find_local_unity() {
  if [ -n "${UNITY_PATH:-}" ]; then echo "$UNITY_PATH"; return; fi
  command -v unity-editor 2>/dev/null && return
  local hub="$HOME/Unity/Hub/Editor/$UNITY_VERSION/Editor/Unity"
  [ -x "$hub" ] && echo "$hub"
}

find_runtime() {
  for r in podman docker; do command -v "$r" >/dev/null 2>&1 && { echo "$r"; return; }; done
}

if [ "$MODE" = auto ]; then
  if [ -n "$(find_local_unity)" ]; then MODE=local
  elif [ -n "$(find_runtime)" ]; then MODE=docker
  else echo "No local Unity $UNITY_VERSION and no podman/docker found." >&2; exit 2; fi
fi

mkdir -p "$PROJECT/Builds"
METHOD="${SINJID_EXECUTE_METHOD:-BuildScript.Android}"
# versionCode must grow with every release: use the number of commits
export SINJID_VERSION_CODE="${SINJID_VERSION_CODE:-$(git -C "$PROJECT" rev-list --count HEAD 2>/dev/null || echo 1)}"
UNITY_ARGS=(-batchmode -nographics -quit -buildTarget Android -executeMethod "$METHOD")
echo "Mode: $MODE. Log: $PROJECT/$LOG_REL (tail -f it to watch the build)."

set +e
case "$MODE" in
  local)
    UNITY="$(find_local_unity)"
    [ -n "$UNITY" ] || { echo "Local Unity not found; set UNITY_PATH." >&2; exit 2; }
    "$UNITY" "${UNITY_ARGS[@]}" -projectPath "$PROJECT" -logFile "$PROJECT/$LOG_REL"
    STATUS=$?
    ;;
  docker)
    RUNTIME="$(find_runtime)"
    [ -n "$RUNTIME" ] || { echo "Neither podman nor docker is installed." >&2; exit 2; }
    RUN=("$RUNTIME" run --rm --security-opt label=disable -v "$PROJECT:/project" -w /project
         -e SINJID_PACKAGE_ID -e SINJID_VERSION_CODE -e SINJID_ANDROID_ARCHS -e UNITY_EMAIL -e UNITY_PASSWORD -e UNITY_SERIAL)

    LICENSE_FILE="${UNITY_LICENSE_FILE:-$HOME/.local/share/unity3d/Unity/Unity_lic.ulf}"
    if [ -f "$LICENSE_FILE" ]; then
      RUN+=(-v "$LICENSE_FILE:/root/.local/share/unity3d/Unity/Unity_lic.ulf:ro")
    elif [ -z "${UNITY_EMAIL:-}" ] || [ -z "${UNITY_PASSWORD:-}" ]; then
      echo "No Unity license: set UNITY_EMAIL and UNITY_PASSWORD (and UNITY_SERIAL for Plus/Pro)," >&2
      echo "or provide ~/.local/share/unity3d/Unity/Unity_lic.ulf or UNITY_LICENSE_FILE." >&2
      exit 3
    fi

    if [ -n "${SINJID_KEYSTORE:-}" ]; then
      RUN+=(-v "$SINJID_KEYSTORE:/root/.android-keystores/sinjid.keystore:ro" -e SINJID_KEYSTORE=/root/.android-keystores/sinjid.keystore
            -e SINJID_KEYSTORE_PASS -e SINJID_KEY_ALIAS -e SINJID_KEY_PASS)
    fi

    # Credentials are passed by name (-e VAR) and expanded only inside the container.
    # Activation output goes to a file inside the container so it never reaches this terminal.
    INNER='
      set -u
      LC=/opt/unity/Editor/Data/Resources/Licensing/Client/Unity.Licensing.Client
      activated=0
      if [ ! -f /root/.local/share/unity3d/Unity/Unity_lic.ulf ] && [ -n "${UNITY_EMAIL:-}" ]; then
        if [ -n "${UNITY_SERIAL:-}" ]; then
          unity-editor -batchmode -nographics -quit -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" -serial "$UNITY_SERIAL" -logFile /tmp/activate.log >/dev/null 2>&1
        else
          # Personal: claim the seat with the licensing client (falls back to Personal Edition).
          "$LC" --activate-all --include-personal --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" >/tmp/activate.log 2>&1
        fi
        a=$?; [ $a -eq 0 ] || { echo "Unity activation failed (exit $a)."; exit $a; }
        "$LC" --showEntitlements 2>/dev/null | grep -q "com.unity.editor.headless" || { echo "Unity activation gave no headless entitlement."; exit 3; }
        echo "Unity license activated."
        activated=1
      fi
      unity-editor "$@" -projectPath /project -logFile /project/'"$LOG_REL"'
      s=$?
      # Each container is a new machine to Unity: give the activation back.
      if [ $activated -eq 1 ]; then
        if [ -n "${UNITY_SERIAL:-}" ]; then
          unity-editor -batchmode -nographics -quit -returnlicense -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" -logFile /tmp/return.log >/dev/null 2>&1
        else
          "$LC" --deactivate-all --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" >/tmp/return.log 2>&1
        fi
      fi
      exit $s'
    "${RUN[@]}" "$IMAGE" bash -c "$INNER" unity "${UNITY_ARGS[@]}"
    STATUS=$?
    ;;
  *) echo "Unknown SINJID_UNITY_MODE: $MODE" >&2; exit 2 ;;
esac
set -e

if [ "$METHOD" != BuildScript.Android ]; then
  echo "$METHOD finished with exit code $STATUS. Log: $PROJECT/$LOG_REL"
  exit "$STATUS"
fi

VERSION="$(sed -n 's/^  bundleVersion: //p' "$PROJECT/ProjectSettings/ProjectSettings.asset" | tr -d '\r')"
SUFFIX=""; [ -n "${SINJID_ANDROID_ARCHS:-}" ] && SUFFIX="-$(echo "$SINJID_ANDROID_ARCHS" | tr -d ' ' | tr ',' '-' | tr '[:upper:]' '[:lower:]')"
APK="$PROJECT/Builds/Android/SinjidRemake-$VERSION$SUFFIX.apk"
if [ "$STATUS" -eq 0 ] && [ -f "$APK" ]; then
  echo "Build succeeded: $APK"
else
  echo "Build failed (Unity exit code $STATUS). See $PROJECT/$LOG_REL" >&2
  [ "$STATUS" -eq 0 ] && STATUS=1
fi
exit "$STATUS"
