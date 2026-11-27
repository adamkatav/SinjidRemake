# Android build report

Date: 2026-11-27. Branch: `android-build` on `adamkatav/SinjidRemake`.

## Result

**The APK is not built yet, and there is no release yet.** This machine has no Unity license: `UNITY_EMAIL`, `UNITY_PASSWORD`, `UNITY_SERIAL` and `UNITY_LICENSE_FILE` are not set, and `~/.local/share/unity3d/Unity/Unity_lic.ulf` does not exist. Unity cannot run in batch mode without a license. Everything else is done and pushed.

To finish, provide a license and run one command from `~/dev/SinjidRemake`:

```sh
export UNITY_EMAIL='you@example.com' UNITY_PASSWORD='...'   # add UNITY_SERIAL for Plus/Pro
scripts/release-android.sh
```

Or put the license file at `~/.local/share/unity3d/Unity/Unity_lic.ulf` (or set `UNITY_LICENSE_FILE`) and run the same script. It builds, checks the APK with `apksigner verify --print-certs` and `aapt2 dump badging`, pushes `android-build`, and creates the pre-release `v0.6.2-android` with the APK and sideload notes. Use `--no-publish` to stop before the push and the release.

I do not know if a Unity **Personal** license activates from `UNITY_EMAIL` and `UNITY_PASSWORD` alone in batch mode. Serial-based (Plus/Pro) activation works that way. If the activation fails for a Personal license, use the license file.

## Toolchain

- Route: the GameCI container image `unityci/editor:ubuntu-6000.2.6f2-android-4.0.0`, run with rootless podman (docker here is the podman shim). `4.0.0` was the newest tag for this editor version on Docker Hub (2026-11-18). The image is pulled (7.4 GB) and contains the Android SDK (platforms 34 to 36, build-tools 34.0.0), the NDK and OpenJDK.
- Why: podman works on this machine, so the preferred route applies. Unity Hub was not installed.
- License method: none was available (see above).
- Checks done without a license: `BuildScript.cs` and the changed `ResolutionController.cs` compile with no errors against the Unity 6000.2.6f2 assemblies, with the Roslyn compiler from the image. `apksigner` and `aapt2` run from the image. `build-android.sh` stops with exit code 3 and a clear message when no license is present.
- Not tested: the Unity import, the IL2CPP compile, the APK, and the runtime behavior on a device.

## Decisions I made

- Package name `com.adamkatav.sinjidremake` is set by `BuildScript.Android()` at build time. `ProjectSettings.asset` is not changed in the repo (the build may save it locally).
- I also untracked and ignored `SinjidRemake_BurstDebugInformation_DoNotShip/`. It is a per-build artifact of the same kind as the IL2CPP backup folder. `Builds/`, `Library/`, `Temp/` and `Logs/` were already ignored.
- On mobile, `ResolutionController` hides the dropdown and its sibling label `ResText` from code (`transform.parent.Find("ResText")`). The scene file is not changed.
- `build-android.sh` passes `-buildTarget Android` too, so Unity imports the project once for Android and not twice.
- The container gets secrets by name (`-e VAR`), never as values on the command line. The output of the activation is sent to a file inside the container. A serial license is returned after the build.
- I added `scripts/release-android.sh` so that the remaining steps are one command.
- The upstream license is GPL-3.0. The release notes link to the source on the fork. The game uses the original Armor Games art; upstream already distributes it in its own releases.

## APK

| Item | Value |
|---|---|
| Package name | `com.adamkatav.sinjidremake` |
| Version name / code | `0.6.2` / `1` (from `ProjectSettings.asset`) |
| ABIs | `arm64-v8a` only (IL2CPP; from the player settings, not yet checked in a built APK) |
| Size | not built yet |
| Signing certificate SHA-256 | `84:93:1E:EE:F4:13:E3:CD:0D:FB:02:82:36:7E:38:21:5E:8A:30:4C:4B:31:0C:5C:65:A1:A4:61:DF:92:22:74` (from the keystore) |
| Release URL | not created yet; it will be `https://github.com/adamkatav/SinjidRemake/releases/tag/v0.6.2-android` |

## Keystore

- Keystore: `~/.android-keystores/sinjid.keystore` (PKCS12, RSA 2048, alias `sinjid`, valid 10000 days, until 2054-04-14).
- Passwords: `~/.android-keystores/sinjid.env` (mode 600; directory mode 700). Both are 32 random characters.
- Persistence: `/home` is the btrfs partition on the internal disk (`/dev/nvme0n1p3`), not a temporary sandbox home. No copy was necessary.
- **Back up both files.** If you lose them, Android cannot install future updates over this APK. Users must uninstall first and lose their saved games.

## Commits

```
26407d1 Add scripts/release-android.sh: build, verify, publish pre-release
a5cebad README: add Building for Android section
664641b Add scripts/build-android.sh one-command build
af2bbcf Add BuildScript.Android() for command line APK builds
f11be11 Untrack IL2CPP backup and Burst debug folders, ignore them
813a6aa Skip windowed Screen.SetResolution on mobile and hide the resolution option
```

(This report is in the next commit.)

## Runtime (logcat)

Not done. `adb devices` showed no device, and there is no APK yet.

## Mobile UX gaps (not fixed)

Found by reading the scripts and the scene files. Not tested on a device.

Input uses the legacy Input Manager (`activeInputHandler: 2`, both systems). The gamepad buttons are `Kreuz` (A), `Kreis` (B), `Kasten` (X), `Dreieck` (Y), `L1`, `R1` and `Start`.

Things with a touch equivalent already:
- World: moving (`SimpleTouchPad`), talking (`InteractButton` → `OnInteractPressed`), life and mana potions, inventory and skill tree (buttons in `BottomView`).
- Each world menu has an on-screen close button: Food, Gamble, Heal, HerbGuy, Info dialog, Inventory, Potion, Rest, Shop, Skill tree, Training, Books (`OnBookClose` / `OnBookshelfExit`), Yes/No dialog.
- Combat: attack, auto battle, flee, potions, skills and target markers are all buttons.
- Main menu: all frames use buttons. The options frame has a close button.

Gaps:
1. **Back button.** Nothing handles the Android Back button or gesture (`KeyCode.Escape`). `Kreis` (close or back) is mapped only to `joystick button 2`. On a phone, Back does nothing in menus, and there is no way to leave the game from the world.
2. **Inventory ↔ skill tree switch** (`L1`/`R1` in `InventoryScreenController` and `SkilltreeScreenController`). There is no tab button on these screens. The player must close the screen and open the other one from `BottomView`.
3. **Inventory close with an item in hand.** `Kreis` does not close the inventory while an item is picked up ("prevent losing the item in hand"). The on-screen close button calls `GameController.CloseMenu()` directly, without this check. The item in hand can possibly be lost on touch. Not verified at runtime.
4. **Mana potion icon wiring.** `Canvas/BottomView/manapotions/Icon (2)` in `WorldScene.unity` calls `OnLifepotionClicked`, not `OnManapotionClicked`. A tap on that part of the mana potion icon possibly uses a life potion. This looks like an upstream bug that also affects mouse users.
5. **Inventory quick actions** (`Kasten`/`Dreieck`): not implemented for the gamepad either, so this is not a touch gap.
6. **Hover.** `SelectOnHover`, `SelectionCallbackHandler` and `ItemSlotController` use pointer enter/exit to show selection and item descriptions. On touch these occur only while the finger is down, so descriptions show only during a tap.
7. **`MouseFollower`** moves the cursor sprite to `Input.mousePosition`, which on touch is the last touch point. The cursor jumps to each tap. Cosmetic.
8. Small UI. The UI was designed for 600×460 windows. On phones the text and buttons are possibly small; check the Canvas Scaler on a device.
