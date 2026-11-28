# Mobile issues (Android)

Scope: English. The German and Vietnamese texts were checked for fit but are not maintained (about two thirds of the Vietnamese texts are still German).

Found on 2026-11-27 by reading the code and scenes, by editor checks (`Assets/Editor/TextAudit.cs`), and by playing on an Android 14 emulator (Pixel 7 profile, 2400×1080). "Tested" means seen on the emulator. "From code" means read in the code but not reproduced.

Severity: **High** = progress, items or gold can be lost, or the game cannot be played as intended. **Medium** = wrong result or confusing. **Low** = cosmetic or rare.

## Fixed in this pass (text and layout)

| What | Cause | Fix |
|---|---|---|
| Words run together ("PhysicalDmg:13", "LoadGame"), uneven spacing, mixed fonts | Three UI fonts (`1__sans`, `161_Arial`, `Arial Baltic`, 238 uses) were partial Flash extracts with only the characters the Flash game used and a near-zero-width space. Missing characters came from the phone's font (Roboto on Android). | All 238 uses now point to **Sinjid Sans** (`Assets/Fonts/`): Liberation Sans (OFL, Arial widths) with the original fonts' line height. |
| Texts cut off or spilling out of their boxes (class descriptions, item and skill descriptions, training texts, dialog titles, item names, German and Vietnamese labels) | Boxes sized for the narrow fonts and for English | Editor check measured every text in every language on phone and tablet sizes; 42 texts got Best Fit (font shrinks only when needed, at most to 60 %). |
| Intro, ending and book texts cut off at the end (German guide book: 1195 of needed height in a 640 box) | Fixed-height scroll content | The 4 scroll views now size to their text. |
| Paragraphs running together in the intro, ending and books; training info "3 per hitEXP received" | Line breaks saved as a bare CR, which Unity ignores | Bare CRs inside texts changed to line breaks (11 files). |
| Hand-placed line breaks giving odd short lines in the class descriptions | Breaks placed for the old font widths | Removed in the 4 English class descriptions (wrapping does it). |
| German "Schlie�en" (Close) | File saved as Windows-1252 | Saved as UTF-8. |
| Label and number touching ("Gold:75", "Physischer Angriff:13", "Verbleibende Rasten:10", "Cost:15", "Total Gold:120") | Code joins them without a space, or a right-aligned label box ends exactly where a left-aligned number box starts; the old font's tiny space hid it | Space added in the code for joined texts; an editor pass measured all label/number pairs at the design size and moved 35 numbers right to leave about one space. |
| Bars, frames, numbers and buttons apart on wide screens (potion, food, healer, gambler, books, training, skill tree, end screens, combat bars) | The UI was only made and tested at 600×460 (the PC version offers only windows of that shape). On a 20:9 phone, parts anchored to the screen edge drift away from parts anchored to the centre, up to 420 units. | Every full-screen menu keeps the 600:460 design shape (centred, the game world shows at the sides); the combat bars keep full width with their buttons at the design positions; the combat canvas now scales by height like the other scenes. Editor check: 0 drifting pairs. |
| Typos | | EN: Received, assassin, devastating, Decorative. DE: Schatten…, Mysteriöse, Assassine, magische, verfügt, Erfahrungspunkte. |

## Open issues

### High

1. ✅ **Fixed in build 40.** **A crash, dead battery or forced stop can lose the saved game, even after "Save Game".** `SaveAllPrefs()` only calls `PlayerPrefs.SetInt` and never `PlayerPrefs.Save()`. Unity writes to disk only when the app goes to the background or quits normally. *Tested:* after the automatic save the file on disk had 4 of 61 values; after Home it had all 61. Installing an update while the game was open lost a new game. Fix: call `PlayerPrefs.Save()` at the end of `SaveAllPrefs()` (one line).
2. ✅ **Fixed in build 40.** **One tap buys: at the item shop and at the food seller.** `OnShopslotClicked` and `FoodScreenController.OnButtonClicked` take the gold at once. On a PC you read the item first by hovering; on a phone the tap that should show the name, price and effect is the purchase. *Tested at the food seller:* holding a finger on the onigiri showed its price; lifting the finger bought it (75 → 60 gold) although energy was already 48 of 50. Item shop *from code*. Fix: first tap selects and shows the description, a second tap (or a Buy button) buys.
3. ✅ **Fixed in build 40.** **One tap in the skill tree learns the skill.** `SkillTreeButtonController.OnClick` spends a skill point with no confirmation. *Tested:* the description shows only while the finger is down (see 6), so you cannot read a skill before you learn it. Fix as in 2.
4. ✅ **Fixed in build 40.** **An item can be lost from the inventory.** Tapping an item takes it out of its slot "into your hand" (`picketItem`). The B/Circle button refuses to close while you hold an item, but the on-screen EXIT button calls `GameController.CloseMenu()` without that check. The item then lives only in the open scene; after the next fight (scene change) or a restart it is gone, and the automatic save after the fight makes it permanent. The same happens with a just-bought item in the shop (gold gone too). *From code.* Fix: on close, put the held item back into a free slot (or refuse to close).
5. ✅ **Fixed in build 40** (Back closes menus; in the world it asks to return to the main menu; no on-screen pause button). **No Back button.** Nothing handles the Android Back button or gesture (`KeyCode.Escape`); "close/back" is only on gamepad button 2. You must find each screen's EXIT/X button. There is also no way to get back to the main menu from the game. *From code.* Fix: map Escape to the current menu's `Kreis()` (close), and in the world show a pause menu (Save / Main menu / Quit).

### Medium

6. ✅ **Fixed in build 40.** **Item and skill descriptions show only while the finger is down.** `ItemSlotController` and `SelectionCallbackHandler` clear the description on `OnPointerExit`, which Android sends when the finger lifts. *Tested* (inventory, skill tree, food seller). Fix: on touch, keep the last tapped item selected (ignore pointer exit when `Input.touchSupported`).
7. ✅ **Fixed in build 40.** **The gambler can make your gold negative.** `GambleScreen.OnStartClicked` takes 20 gold without checking that you have 20 (every other shop checks). Also on PC. *From code.* Fix: `if (GameController.Gold < 20) return;`.
8. ✅ **Fixed in build 40.** **The small "△ USE" hint next to the mana potion uses a life potion.** `BottomView/manapotions/Icon (2)` calls `OnLifepotionClicked`. Also on PC. *From code.* Fix: change the call to `OnManapotionClicked` in `WorldScene`.
9. **"Delete All Data" has no confirmation.** One tap in Options deletes the saved game (`PlayerPrefs.DeleteAll()`). Fix: Yes/No dialog first.
10. **Potions, food and heals can be wasted at full life/mana/energy.** `UseLifePotion`/`UseManaPotion` take the potion and then clamp the value. On a phone, the HUD potion icons are small and close together, so accidental taps are more likely. Fix: do nothing when already full.

### Low

12. **The X (talk) button can sit partly under the camera hole** on punch-hole phones when held with the camera on the right (`androidRenderOutsideSafeArea` is on; on the Pixel 7 profile the hole covers about 70×70 px of the button's top-right corner). Fix: place the touch controls inside `Screen.safeArea`.
13. **"Load Game" without a save does nothing** (no message). Fix: show an info text, or grey the button out.
14. **The cursor sprite (`MouseFollower`) jumps to each tap.** Cosmetic. Fix: hide it on touch devices.
15. **HUD bar labels are crossed by the bar's bracket** ("L|IFE"). The labels (size 10, about 30 units wide) do not fit the ~20 units between the bracket's tick and the bar. Same in the original layout, so not caused by Android. Fix: smaller labels, or move them left of the bracket.
16. **One English text in every language:** the bonus dialog after reading all books (`GameController.OnAllBooksRead`, "Reading all the books grants you…") is hard-coded. Fix: move it to the text files.
17. **"Continue (Press Space)"** on the dialog button (text 928) tells phone players to press a key. Fix: a text without the key on mobile.
18. **The Options panel has an empty gap** where the (hidden) resolution option was. Cosmetic.
19. **The Inventory and Skill tree screens cannot switch to each other** on touch (L1/R1 on a gamepad). Close one, open the other from the HUD.

## Not checked

- A real ARM64 phone: the emulator's ARM translation crashes while loading assets (see `ANDROID_BUILD_REPORT.md`), so all tests ran on the x86_64 test build of the same code.
- Fights, the shop, the herb guy, the gambler, the healer and the books screen were not played on the emulator; issues there are from code. The text and layout checks cover them.
- Bluetooth gamepads on Android.
- Small phones (16:9) and tablets were checked by the editor tools only (phone 20:9 and tablet 4:3 sizes), not on a device.
