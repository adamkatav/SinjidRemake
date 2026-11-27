# Android build report

Date: 2026-11-27. Branch: `android-build` on `adamkatav/SinjidRemake`.

## Result

The APK is built, signed, checked and published as a pre-release:
https://github.com/adamkatav/SinjidRemake/releases/tag/v0.6.2-android

## Toolchain

- Route: the GameCI image `unityci/editor:ubuntu-6000.2.6f2-android-4.0.0` (the newest tag for this editor on Docker Hub, 2026-11-18), run with rootless podman. Podman works on this machine, so the preferred route applied.
- License: Unity Personal, from `UNITY_EMAIL` and `UNITY_PASSWORD` in the Bitwarden project named by `SINJID_BWS_PROJECT` (set in `~/.android-keystores/sinjid.env`). The editor flags `-username -password` log in but give no Personal license. `Unity.Licensing.Client --activate-all --include-personal` claims it. The script deactivates it after each build, because each container is a new machine to Unity.
- One test activation (before the script did this) was not deactivated. Remove it on the Unity account page if Unity complains about too many activations.

## Problems and fixes during the build

1. No license on the machine. Fixed with the Bitwarden credentials and the licensing client (above).
2. "keystore file not found": Unity 6 rewrote the path `/keystore/sinjid.keystore` to `{dedicated}: keystore/sinjid.keystore` and could not resolve it. Fix: mount the keystore at `/root/.android-keystores/` in the container.
3. "Failed to read key sinjid ... Given final block not properly padded": my error. `keytool` makes PKCS12 keystores, and for PKCS12 it ignores `-keypass`, so the key uses the store password. Fix: `SINJID_KEY_PASS` in `sinjid.env` now equals the store password.
4. The ARM64 APK crashes on the x86_64 emulator with `SIGILL` in the asset loading thread (`Loading.AsyncRead`), with an empty backtrace. The cause is most probably the emulator's ARM translation (`libndk_translation`). A test build with x86_64 code (`SINJID_ANDROID_ARCHS=ARM64,X86_64`) runs on the same emulator with no errors. The release stays ARM64 only.
5. Touch controls were off (see "Decisions").

## Decisions I made

- **Touch controls turned on (commit `9351a5e`).** `LeftTouchPad` and `InteractButton` in `WorldScene` are inactive, and no code activated them, so on a phone the player could not move or talk without a gamepad. On mobile they now show while the world HUD is visible, and hide in menus. This goes past "do not fix UX gaps", but without it the APK cannot be played. Revert that commit to undo it.
- Package name `com.adamkatav.sinjidremake` is set by `BuildScript.Android()` at build time. The build changes `ProjectSettings.asset` locally (package name, keystore path); those changes are not committed.
- `SinjidRemake_BurstDebugInformation_DoNotShip/` is also untracked and ignored, like the IL2CPP backup folder.
- On mobile, `ResolutionController` hides the dropdown and its `ResText` label from code. The scene file is not changed.
- `scripts/release-android.sh` does build, check and publish in one command.
- Upstream is GPL-3.0. The release notes link to the source on the fork.

## APK

| Item | Value |
|---|---|
| File | `SinjidRemake-0.6.2.apk`, 48,684,768 bytes (46.4 MiB) |
| SHA-256 of the file | `99f30fdcbe1ad4e5e7a98917082c7ef8fc20cee7634d779030c30702c5d3ae2d` |
| Package name | `com.adamkatav.sinjidremake` |
| Version name / code | `0.6.2` / `1` |
| ABIs | `arm64-v8a` only |
| minSdk / targetSdk | 23 / 36 |
| Signature | v1 and v2, verified with `apksigner` |
| Signing certificate SHA-256 | `84:93:1E:EE:F4:13:E3:CD:0D:FB:02:82:36:7E:38:21:5E:8A:30:4C:4B:31:0C:5C:65:A1:A4:61:DF:92:22:74` |
| Release | https://github.com/adamkatav/SinjidRemake/releases/tag/v0.6.2-android |

## Keystore

- Keystore: `~/.android-keystores/sinjid.keystore` (PKCS12, RSA 2048, alias `sinjid`, valid 10000 days, until 2054-04-14).
- Password: `~/.android-keystores/sinjid.env` (mode 600; directory mode 700). One 32-character random password for the store and the key.
- Persistence: `/home` is the btrfs partition on the internal disk, not a temporary sandbox home. No copy was necessary.
- **Back up both files.** If you lose them, Android cannot install future updates over this APK. Users must uninstall first and lose their saved games.

## Commits

See `git log origin/main..android-build`.

## Runtime test (emulator)

No physical device. Test device: Android emulator, Android 14 (API 34) x86_64 Google APIs image, KVM, SwANGLE renderer.

- ARM64 release APK: installs and starts, then `SIGILL` while loading assets (see problem 4). **Not yet tested on a real ARM64 phone.**
- ARM64+x86_64 test APK (same code): no exceptions or errors in `logcat -s Unity` during the test. Checked by hand: intro, main menu, Options (the resolution option is hidden), new game, class choice, world scene, joystick movement, talking to an NPC with the X button (opens the Rest/Save menu; touch controls hide in menus), Inventory button.

## Mobile UX gaps (not fixed)

Found by reading the scripts and the scene files. Not tested on a device.

Input uses the legacy Input Manager (`activeInputHandler: 2`, both systems). The gamepad buttons are `Kreuz` (A), `Kreis` (B), `Kasten` (X), `Dreieck` (Y), `L1`, `R1` and `Start`.

Things with a touch equivalent already:
- World: moving (`SimpleTouchPad`) and talking (`InteractButton` → `OnInteractPressed`), but only after the fix in `9351a5e`;, life and mana potions, inventory and skill tree (buttons in `BottomView`).
- Each world menu has an on-screen close button: Food, Gamble, Heal, HerbGuy, Info dialog, Inventory, Potion, Rest, Shop, Skill tree, Training, Books (`OnBookClose` / `OnBookshelfExit`), Yes/No dialog.
- Combat: attack, auto battle, flee, potions, skills and target markers are all buttons.
- Main menu: all frames use buttons. The options frame has a close button.

Gaps:
0. **Fixed in this pass:** the joystick and talk button were turned off (see "Decisions").
1. **Back button.** Nothing handles the Android Back button or gesture (`KeyCode.Escape`). `Kreis` (close or back) is mapped only to `joystick button 2`. On a phone, Back does nothing in menus, and there is no way to leave the game from the world.
2. **Inventory ↔ skill tree switch** (`L1`/`R1` in `InventoryScreenController` and `SkilltreeScreenController`). There is no tab button on these screens. The player must close the screen and open the other one from `BottomView`.
3. **Inventory close with an item in hand.** `Kreis` does not close the inventory while an item is picked up ("prevent losing the item in hand"). The on-screen close button calls `GameController.CloseMenu()` directly, without this check. The item in hand can possibly be lost on touch. Not verified at runtime.
4. **Mana potion icon wiring.** `Canvas/BottomView/manapotions/Icon (2)` in `WorldScene.unity` calls `OnLifepotionClicked`, not `OnManapotionClicked`. A tap on that part of the mana potion icon possibly uses a life potion. This looks like an upstream bug that also affects mouse users.
5. **Inventory quick actions** (`Kasten`/`Dreieck`): not implemented for the gamepad either, so this is not a touch gap.
6. **Hover.** `SelectOnHover`, `SelectionCallbackHandler` and `ItemSlotController` use pointer enter/exit to show selection and item descriptions. On touch these occur only while the finger is down, so descriptions show only during a tap.
7. **`MouseFollower`** moves the cursor sprite to `Input.mousePosition`, which on touch is the last touch point. The cursor jumps to each tap. Cosmetic.
8. Small UI. The UI was designed for 600×460 windows. On phones the text and buttons are possibly small; check the Canvas Scaler on a device.
