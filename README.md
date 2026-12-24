# ChestDecor

Colour your chests and decorate them with trophies, food, plants, weapons, furniture, lights and more. Purely cosmetic, and saved on the chest itself.

*Made on request of people from the Valheim community. Please report any issue you find.*

## How to use
Look at a chest you built and press **K** (gamepad: LT + LB + Y, not tested with a real controller yet). The window has three tabs:

- **Colours:** every part of the chest, such as wood and metal, has its own colour: swatches, sliders or a hex code. **Tint** keeps the original texture; **Full colour** repaints it, which is best for dark chests.
- **Attach items:** up to 5 things per chest from a list you can filter and search: trophies, trader goods, produce, drops, food, ammo, weapons, armor, furniture, light sources and items of other KydlDev mods.
- **Position items:** move, tilt, turn, roll and resize each item; the chest shows it live.

While the window is open, circle the chest with **W/A/S/D** or the right mouse button and zoom with the mouse wheel. **F** goes back to the normal camera, **Esc** closes the window.

## Good to know
- Attaching costs the materials of the item, or one of the item itself (trophies, gems, drops). Removing it or destroying the chest gives back what was paid.
- No crafting station is needed, and materials from **AzuCraftyBoxes** count.
- Only chests you could open and that a player built can be decorated. Both rules are settings.
- An attached torch gives no light, and attached plants do not grow.

What each filter lists, all costs and the refund rules are in the FAQ on the mod page.

## Settings
Press **F6** and pick ChestDecor, or edit `BepInEx/config/com.kydldev.chestdecor.cfg`. Changes apply at once.

| Setting | Default | What it does |
|---|---|---|
| Enable Mod | true | The whole mod; decorated chests keep their look |
| Enable Colours, Enable Attachments, Enable Camera | true | One part of the window each |
| Customize Hotkey, Customize Pad | K, LT + LB + Y | Opens the window |
| Require Chest Access, Only Player Built Chests | true | Which chests can be decorated |
| Max Attachments Per Chest | 5 | 1 to 8 |
| Free Attachments | false | Attaching costs nothing; these items are never refunded |
| Require Known Recipe | true | Only things you have already unlocked |
| Refund On Remove | true | Give back the materials |
| Default Colour Mode, Live Preview | Tint, false | How colouring starts and shows |
| Camera Max Distance, Camera Speed | 5, 3 | The camera around the chest |
| DebugLog / Enable | false | Detailed log lines for bug reports |

The FAQ on the mod page explains every setting and answers the how-to and troubleshooting questions.

## Multiplayer
Players with the mod and KydlCore see the decorations and can edit chests, one player per chest at a time. Players without it can join and see normal chests. If the server has the mod, the versions must match.

---

![KydlDev](https://raw.githubusercontent.com/kydlDev/.github/main/branding/KydlDev-banner-960x240.png)

## Get help and stay in touch
Questions, bug reports, ideas or mod requests? Come say hi in the **KydlDev Discord**: **https://discord.gg/tX2CcTNC4W**
Everyone is welcome, and it is the quickest way to reach me. Source code and issues: https://github.com/kydlDev
