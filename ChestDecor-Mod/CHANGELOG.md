# Changelog

## 2.0.4

### Changed
- The code that starts the mod, adds its F6 page and reads the settings of older versions comes from KydlCore 1.3.0 instead of an own copy. Nothing changes while you play.
- Needs KydlCore 1.3.0 or newer. KydlCore writes `config/ChestDecor/translation/English.json` when the game starts; copy it to `German.json`, `French.json` and so on to translate the mod.
- The settings page (F6) shows every section name, setting name, description and the tab title in your language too.
- The customize key (K) is now tagged "looking at a chest", so KydlCore's key-conflict window only warns about mods that use the same key in the same situation.
- Internal clean-up: no code-analysis suppressions are left.

### Testing
- Unit tests: 132 passed.
- Integration tests: 89 passed.
- Mutation testing (Stryker): 92.3% of the mutants are caught by the tests.
- Static analysis (SonarQube): no Medium or High issues.
- TestLab tests (in game with DrakesTestLab): the full suite of 14 tests per run, run 3 times in a row on the release build, all green (the release requirement).
- Visual tests: the F6 page photographed (f6-shots test).

## 2.0.3

### New
- Grausten chest: its five skulls (one on the lid, four on the corners) are now their own colour part, **Skulls**, so they can get a colour of their own. They share the stone texture with the chest, so the mod finds them by their shape instead (setting *Split Texture Into Parts*). Not yet checked in game.

### Changed
- Code quality pass (no change in what the mod does): the code follows the stricter style and analysis rules of all KydlDev mods. The texture part split (base / trim), the attachment save format and the catalog reading were split into smaller pieces; the split maths now has its own unit tests.
- The short messages at the top of the screen (saved, attached, removed, ...) now come from the mod's English text table like the rest of the window.

### Testing
- Unit tests: 132 passed.
- Integration tests: 80 passed.
- Property-based tests (FsCheck, included in the unit tests above): 18 property checks with generated inputs.
- Coverage of the testable code: 90.8%. Mutation testing (Stryker): 92.3% of the mutants are caught by the tests (every testable file is above 80%).
- Performance benchmarks (BenchmarkDotNet): 4.
- Static analysis (SonarQube): no Medium or High issues.
- TestLab tests (in game with DrakesTestLab): the full suite of 12 tests per run, run 3 times in a row on the release build, all green (the release requirement).
- Visual tests: 0 (the mod has no icons or 3D views of its own to check).

## 2.0.2

### New
- Gamepad support
  - While you look at a chest, hold LT + LB and press Y to open the editor (`[General] Customize Pad`, changeable, `None` = off). The hover hint shows the gamepad buttons while a gamepad is in use.
  - Controller support is offered, but it has not been tested with a real controller yet (only with simulated button presses in the test lab).

### Changed
- The BepInExPack dependency is now 5.4.2360 (the latest on Hexium), the same as KydlCore.
- Needs KydlCore 1.2.3 or newer (it was 1.2.0; the version check on joining a server comes from KydlCore, as before: only when both sides have the mod the versions must match).
- Debug log (`[DebugLog] Enable`): much more detailed. Every step says what it did and with which values, every early stop says why, and frequent lines are throttled so the log stays readable.

### Docs
- The FAQ has 12 questions (new: gamepad); the README lists the gamepad setting.

### Testing
- Unit tests: 96 passed.
- Integration tests: 49 passed.
- Property-based tests (FsCheck, included in the unit tests above): 17 property checks with generated inputs.
- Coverage of the testable code: 100%. Mutation testing (Stryker): 100% of the mutants are caught by the tests.
- Performance benchmarks (BenchmarkDotNet): 1.
- Static analysis (SonarQube): no Medium or High issues.
- TestLab tests (in game with DrakesTestLab): the full suite of 11 tests per run, run 3 times in a row on the release build, all green (the release requirement).
- Visual tests: 0 (the mod has no icons or 3D views of its own to check).

## 2.0.1

- Changed: the menus of this mod take their text sizes, text colours and font from KydlCore. Needs KydlCore 1.1.1 or newer.
- Changed: all the **Enable** switches are now together in `[General]` and have new names: `Enable Mod` (was `EnableAll`) and `Enable Colours`, `Enable Attachments`, `Enable Camera` (each was `Enable` in its own section). The values you had set are taken over; the old entries are removed from your config file.
- Changed: `Enable Mod` is now the first setting of `[General]`, in the F1 menu and in the F6 hub (your value is taken over).
- Changed: `[Camera] Camera Look Sensitivity` is now `[Camera] Camera Turn Sensitivity` (the value is taken over).

### Testing
- Unit tests: 96 passed. Integration tests: 41 passed.
- Property-based tests (FsCheck, included in the unit tests above): 18 property checks with generated inputs.
- Coverage of the testable code: 100%. Mutation testing (Stryker): 100% of the mutants are caught by the tests.
- Performance benchmarks (BenchmarkDotNet): 1.
- Static analysis (SonarQube): no Medium or High issues.
- In game with DrakesTestLab: the full suite of 10 tests per run, run 3 times in a row on the release build, all green (the release requirement).

## 2.0.0

- Tested in game with the full TestLab suite (10 tests): 3 green runs in a row on 2026-11-05, plus the ecosystem run with all 12 KydlDev mods loaded together.
- Internal port to the KydlDev spec (new folder layout, four features in the KydlCore FeatureRegistry, a Settings tab in the KY hub, TestLab suite). Gameplay and config are unchanged. Network level is now `VersionCheckOnly`: players without the mod still join, but if both sides have it the versions must match.
- Checked in game on 2026-11-04 (clean start and quit with all mods loaded, no errors from this mod).
- **Requires KydlCore.** The window look, the input lock, the KY hub and the KY-Items list now come from the KydlCore mod, which has to be installed (the mod manager adds it).
- **Menu moved to the KY hub (F6)**: all ChestDecor settings are on its own page in the hub (the KY hub lists every KydlDev mod). The decorate window itself still opens with the *Customize Hotkey* (K) while you look at a chest.
- **Esc** closes the decorate window through KydlCore (only the front window closes when more than one is open).
- **KY-Items**: the list of items and pieces of other KydlDev mods is read from KydlCore, so a new KydlDev mod with items shows up here without a ChestDecor update.
- **Position items**: *Tilt*, *Turn*, *Roll* and *Size* now have the same clickable dots as the directions, one every 12.5% of the slider (nine dots; before they had three).
- **One switch per part**: new `[Colours] Enable`, `[Attachments] Enable` and `[Camera] Enable` (the old *Free Camera* is now `[Camera] Enable`). A part works only while `[General] EnableAll` and its own switch are on; a switched-off part has no page in the window. *Live Preview*, *Default Colour Mode* and *Split Texture Into Parts* moved from `[General]` to `[Colours]`; your values are kept.
- Saved chests stay as they were; nothing to do when updating from 1.1.0.

## 1.1.0

- **New window look**: the decorate window uses the shared KydlDev menu style (dark panel, gold accents, Norse font), opens 5% from the right edge, can be dragged by its title and scrolls when it does not fit. The character does not move while it is open; Esc closes it.
- **Colours**: the colour wheel is replaced by the shared colour editor (preview, swatches, Red / Green / Blue sliders, hex code) with a Brightness slider. Tint / Full colour, Preview, Save and Revert work as before.
- **Position items**: the sliders have a typed number box; the dots under them still jump to 25% steps (directions) or 0 / 50 / 100% (tilt, turn, roll, size).
- **Placement limits** are measured from the item's middle: at most 10 cm away from the chest and at most 10 cm into it, the same at every tilt, turn, roll and size (a long item standing up could go over 1 m away before, and turning it changed the limit). A standing spear can be pushed half into the lid, like a spike. Older placements that are further out move inside when selected.
- **Camera**: replaced the free-flying camera with one that circles the chest, always aimed at it: A / D and W / S (or arrows, or right mouse drag) circle, mouse wheel or E / Q zoom from 1 m to *Camera Max Distance* away from the chest (1 m is a hard limit: never closer, never inside it). It stops where it would hit a wall, ceiling, floor or the terrain instead of going through.
- **KY-Items**: items and pieces from other KydlDev mods (and anything in the KY-Items build category) can be attached. They show under their normal filter and under a new KY-Items filter, which only appears when at least one such item exists.
- **Config**: new `[General] EnableAll` and `[DebugLog] Enable`. The developer options of the old `[Debug]` section left the player config. Every setting now applies as soon as it is changed, also in an open window.

## 1.0.0

First release. See the README for details.

- **Colours**: HSV wheel, brightness slider and hex code; base and trim parts; Tint or Full colour mode; Preview, Save and Revert.
- **Attach items**: up to 5 per chest (configurable), with filters, search and paging, and the cost shown on every row.
  - Trophies
  - Trader goods and valuables
  - Produce: fruits, vegetables, seeds, plants, bushes and tree saplings
  - Mob drops
  - Food: including uncooked and food preparation table items
  - Arrows and bolts
  - Weapons and armor: including casts
  - Decor: furniture and light sources
- **Position items**: move, tilt, turn, roll and resize with sliders and clickable dots; Save, Revert, Reset and Remove.
- **Refunds**: removing an item or destroying the chest returns the materials that were paid.
- **Free camera**: fly around the chest while editing, no admin rights needed.
- **Multiplayer**: one editor per chest, data stored on the chest, cosmetic only so players without the mod can still join.
- **Config and debug**: hotkey, limits, ignored ingredients, extra decor prefabs, and a catalog dump for checking the item list.
- Requires BepInEx 5.
