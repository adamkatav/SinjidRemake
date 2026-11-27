# SinjidRemake

Remake of the original flash game Sinjid: Shadow of the Warrior (https://armorgames.com/play/316/sinjid-shadow-of-the-warrior)

# Description

​Unity based remake of the original Armor Games flash game Sinjid Shadow of the warrior, an adventure rpg with turn based battles.  Fan project to make it available on multiple platforms and with controller support. Kept the original assets but re-balanced a bit and introduced a few secrets and additional content.

# Play on Windows PC
Download the latest build here
https://github.com/Dominik-M/SinjidRemake/releases/download/v0.6.2/SinjidRemake_v0.6.2.zip
Unzip&Run

# Play in Web Browser
https://dundun2339.itch.io/sinjid-remake

# Android Build
Not released yet

# Building for Android
Requirements: Unity 6000.2.6f2 with Android Build Support, or podman/docker (the script then uses the GameCI image `unityci/editor:ubuntu-6000.2.6f2-android-4.0.0`, which contains the Android SDK, NDK and JDK).

1. Unity license: for the container, put your license file at `~/.local/share/unity3d/Unity/Unity_lic.ulf` (or set `UNITY_LICENSE_FILE`), or set `UNITY_EMAIL` and `UNITY_PASSWORD` (plus `UNITY_SERIAL` for Plus/Pro).
2. Signing (optional): create `~/.android-keystores/sinjid.env` that exports `SINJID_KEYSTORE`, `SINJID_KEYSTORE_PASS`, `SINJID_KEY_ALIAS` and `SINJID_KEY_PASS`. Without it the APK is signed with the debug key.
3. Run:

```sh
scripts/build-android.sh
```

The APK is written to `Builds/Android/SinjidRemake-<version>.apk`, the Unity log to `Builds/android-build.log`. Set `SINJID_UNITY_MODE=local` or `docker` to force a route, `UNITY_PATH` to pick a local editor, and `SINJID_PACKAGE_ID` to change the package name (default `com.adamkatav.sinjidremake`).

`scripts/release-android.sh` runs the build, checks the APK with `apksigner` and `aapt2` from the image, and publishes it as a GitHub pre-release (`--no-publish` to skip that step).

# Controls:

WASD - Move

Space - Talk

Mouse - UI control



On Android (touch):

Drag on the left side of the screen - Move (a joystick appears where you touch)

X button on the right - Talk

Potion icons, Inventory and Skills in the bottom bar - use them by tapping

Menus - tap the buttons; close them with their EXIT / X button (the Android Back button does nothing yet)

A Bluetooth game pad should also work with the buttons below (not tested on Android).



Or with game pad:

Left stick - Move

Cross/A - Talk/Click in UI

Circle/B - Exit in UI

Square/X - Health Potion

Triangle/Y - Mana Potion

Start/Menu - Open Inventory screen

L1/R1/LB/RB - Switch between Skills and Inventory screen
