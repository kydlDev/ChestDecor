What does each setting do?

Press **F6** to change them in the game. The names below are the ones in the config file.

**Attachments**

| Setting | Default | What it does |
|---|---|---|
| Max Attachments Per Chest | 5 | How many items can be attached to one chest (1 to 8). |
| Free Attachments | false | Attaching costs nothing. Mostly useful for admins / testing. Items attached while this is on are remembered as free and are never refunded, even after you turn it off. Items that were paid for are still refunded (exactly what was paid) when removed. |
| Require Known Recipe | true | Only allow attaching things whose recipe / piece you have already unlocked. |
| Refund On Remove | true | Removing an attachment drops the materials it cost at your feet: crafted items and furniture are broken down into their ingredients, trader goods give back the coins. The finished item is never returned. Each attachment remembers exactly what was paid, so recipe or config changes made afterwards do not change the refund. |
| Extra Decorative Prefabs | empty | Comma separated prefab names (items or pieces) to list under 'Decor' in addition to the hammer's Furniture category, e.g. 'Cloudberry,Pickable_Mushroom'. Takes effect immediately. |
| Include Tree Saplings | true | List the small saplings of trees (Beech, Birch, Oak, Fir, Pine, ...) under 'Produce', planted with the tree's seed, cone or acorn. Only the sapling is ever shown, never the grown tree. Off: no trees at all (the seeds, cones and acorns stay listed). Takes effect immediately. |
| Ignored Ingredients | BattleIdol,ProtectionIdol | Comma separated ingredient names that are left out of every attachment cost, e.g. items some recipes list only for upgrading. The Battle / Protection Idols (Upgrader1..7Weapon / Armor) are always left out. Matches the prefab or item name, ignoring case, spaces and symbols. Takes effect immediately. |

**Camera**

| Setting | Default | What it does |
|---|---|---|
| Camera Max Distance | 5 | Furthest the camera may zoom out from the chest, in metres (closest is always 1 m from it) (3 to 10). |
| Camera Speed | 3 | How fast the keys circle (x 30 degrees per second) and zoom (metres per second); hold Shift for 3x (0.5 to 20). |
| Camera Turn Sensitivity | 0.2 | How far the camera circles per pixel of mouse movement (right mouse drag), in degrees (0.02 to 1). |

**Colours**

| Setting | Default | What it does |
|---|---|---|
| Live Preview | false | Apply colour changes to the chest immediately while editing, instead of only when pressing Preview. |
| Default Colour Mode | Tint | Colour mode used for parts that have no colour yet. Tint multiplies the chest's existing texture (dark textures stay dark). Full repaints the texture so dark chests change colour too. You can still switch per part in the editor. |
| Split Texture Into Parts | true | Most chests use one material and one texture for both wood and metal. When enabled, the texture is analysed and split into two colour regions (base / trim) that can be coloured separately. Decorations that share the body's texture (the skulls of the Grausten chest) become their own part too. Disable to colour each material as a single part. |

**DebugLog**

| Setting | Default | What it does |
|---|---|---|
| Enable | false | Writes detailed lines about everything the mod does to the BepInEx log (for bug reports). Leave off while playing normally. |

**General**

| Setting | Default | What it does |
|---|---|---|
| Enable Mod | true | Switches Chest Decor on / off while playing. Off: no hotkey, no hover hint and no window; decorated chests keep their look. |
| Customize Hotkey | K | Look at a chest and press this key to open the decorate window (colours, attachments, positions). |
| Customize Pad | LT + LB + Y | Gamepad combo (hold LT + LB, press Y): look at a chest and open the decorate window (same as the Customize Hotkey). on a gamepad: hold the first buttons and press the last one (game button names joined with '+', default LT + LB + Y). None = no gamepad combo. Controller support has not been tested with a real controller. |
| Require Chest Access | true | Only allow decorating chests you could also open (private chests, wards). |
| Only Player Built Chests | true | Only allow decorating chests that players built (not world-generated loot chests). |
| Show Hover Hint | true | Add a '[key] Decorate chest' line to the chest hover text. |
| Enable Colours | true | The Colours page of the decorate window (colour the parts of a chest). Off: the page is hidden. Needs EnableMod to be on as well. |
| Enable Attachments | true | The Attach items and Position items pages of the decorate window (attach decorations to a chest). Off: the pages are hidden; attachments already on chests stay visible. Needs EnableMod to be on as well. |
| Enable Camera | true | While the decorate window is open, let the camera circle the chest (WASD / arrows or hold right mouse to circle, mouse wheel or E / Q to zoom, F to go back to the normal camera). Needs no admin rights. |
