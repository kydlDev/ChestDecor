Which items are in the list and why is one missing?

The list can be filtered, searched by name and paged. Each row shows what the item costs, in green when you can pay and red when you can't (with the reason). **Attach** pays and saves immediately; the item appears on top of the chest.

The list holds two kinds of things:
* **Things you can craft or build by following a recipe**: weapons, armor and the hammer's furniture. A recipe counts when it is enabled, has real ingredients and its crafting station is buildable; a piece counts when it is in a hammer-style build table of a craftable tool and has build materials. Mob weapons and attacks are not listed, and items that would show up twice (same name, icon and recipe) are listed once.
* **Items that match an inclusion rule**, with or without a recipe.

Items that have no 3D model to show (so nothing could be attached) are never listed. Two different prefabs that share one shown name (`TrophyDraugr` / `TrophyDraugrFem`, both "Draugr Trophy") are both listed; the prefab name is added in brackets so they can be told apart. An item can be in several filters (a Moose Trophy is a trophy and a mob drop; a Ruby is a valuable, so it is under Trader).

**Filters** (a row of buttons):

* **All**
* **Trophies**: every item prefab whose name contains `trophy` or `carrion`. A trophy is never listed under Food, even though some recipes (fishing bait) use trophies as an ingredient.
* **Trader**: every item any trader (Haldor, Hildir, the Bog Witch, ...) sells, **and the valuables**: every item prefab whose name contains `gem` (the Ancient Gemstones Grimvarn / Solryth / Veydris / Draumyx, and Bloodstone / Iolite / Jade), plus the traders' "List of valuables": Amber, Amber Pearl, Ruby, Silver Necklace and Ancient Coin. Entries that are not physical items (the **Wider Pockets** / **Deeper Pockets** inventory upgrades) are left out.
* **Produce**:
  * *Fruits*: Raspberries, Blueberries, Cloudberries, Lingonberries, Vineberry Cluster.
  * *Vegetables*, including grains and fibre plants: Carrot, Turnip, Onion, Kale, Poteitr, Fiddlehead, Barley, Flax, Oats. Mushrooms count too (Mushroom, Yellow / Blue Mushroom, Smoke Puff, Jotun Puffs, Magecap).
  * *Seeds*: **all** seeds: every crop seed (Carrot, Turnip, Onion, Kale, Poteitr, Oat, Vineberry and Ivy seeds, and any other material whose name says seed) and the seeds, cones and acorns that tree saplings are planted with. Only the Ancient Seed (a boss summoning item, still found under Drops) is not listed here.
  * *Plants, bushes and saplings* (shown as `Name (plant)`): every plant the Cultivator can plant that grows something you can pick, shown full-grown, plus the wild berry bushes (Raspberry, Blueberry, Cloudberry, Lingonberry), Ashvine, Fiddlehead and any other wild pickable that gives produce. Wild mushrooms are not listed as plants (they look like the item); the Cultivator's Jotun Puffs and Magecap are. Any pickable whose prefab name contains `bush` or `shrub` is a bush, **including decorative bushes with nothing to pick** (plain scenery, costing 1 Wood). **Trees are never shown grown**: the *saplings* of trees (small) are listed, planted with the tree's seed, cone or acorn (setting *Include Tree Saplings*, on by default; off = no trees at all).
  * Plants, bushes and saplings are **cosmetic only**: just the meshes are copied, so they never grow, bear fruit, get picked or drop anything.
  * Produce is found from the game's own data (what plants grow into, and what they are planted with), so crops added by the game later or by mods show up by themselves. Seeds and berries are found **only** by this filter's rules, so nothing is listed twice because of its name. Something you can really eat (a berry, a carrot) is still also under Food, because it feeds you.
* **Drops**: every item mobs drop when they die, read from the mobs' drop tables (entries with a drop chance above 0). What a mob only carries or attacks with is not in a drop table, so it is **not** listed: default and random weapons / armor / shields, attack items and the `FW_` / `SP_` loadout copies. If such an item is also in some mob's drop table, it is listed.
* **Food**:
  * items that feed you (food, stamina or eitr value above 0);
  * every item prefab whose name contains `meat`, `mead` or `flour` (raw meat, uncooked meat dishes, mead, and **both kinds of flour**, which have no food value of their own);
  * **every uncooked food item**: anything a cooking station cooks into food (raw meat, raw fish, bread dough, ...);
  * **every food preparation table item**: everything the food preparation table makes (every enabled recipe the table offers, whatever it costs) and every ingredient those recipes use;
  * every ingredient of a food recipe (honey, mushrooms, carrots, ...), except trophies, which are never food.

  Items you craft yourself count too (dough is uncooked food even though it is made). What a cooking station makes (cooked meat, bread, ...) is not uncooked, but is still under Food through its food value. This is read from the game's own data, so food added later or by mods is found by itself. Seeds, berries and grains are under Produce.
* **Ammo**: arrows and bolts that **you can craft** (an enabled recipe at a buildable station). Fishing bait, turret bolts and catapult payloads are not arrows / bolts and are not listed.
* **Weapons**: one-handed, two-handed, bows, shields, atgeirs (craftable ones), plus the **casts** of weapons.
* **Armor**: helmets, chest, legs, capes (craftable ones), plus the **casts** of armor.
* *Casts* (not a filter of their own, they are under Weapons and Armor): A cast is listed under **Armor** when the finished item is armor, and under **Weapons** otherwise (weapons and staffs, and any other non-food result such as a key). It is found from the game's own data, so casts of any mod are included.
* **Decor**: the hammer's *Furniture* pieces (chests / containers excluded), **every light source**, plus anything listed in the *Extra Decorative Prefabs* setting. Furniture and extras are listed as long as they can be crafted or built. Light sources are the ones on the Valheim Wiki's "Light source" page (Blue Standing Brazier, Dverger Circlet, Dvergr Pole / Wall Lantern, Hanging Brazier, Hooded Lantern, Jack-O-Turnip, Lava Lantern, Salvaged Lantern, Snow Lantern, Standing Brazier, Standing Iron / Wood Torch, Torch) and everything else that gives light, found from the game's data: any hammer piece with a fire or a light (torches, sconces, braziers, campfires, fire pits, bonfires, hearths, lanterns, ...) in whatever hammer tab it is, any prefab or shown name containing torch, lantern, brazier or sconce, and held or worn items with a light in their model. Machines that merely glow while working (crafting stations, smelters, cooking stations, portals, wards, doors, beds, containers, ships, carts, turrets) are not light sources. A light **piece** is listed when you can build it; a light **item** is listed even when it has no recipe (its cost is then the trader's price in coins, or one of the item itself). A few light sources are never listed: the Wisp Torch (`piece_groundtorch_mist`, and its item `TorchMist`), the goblins' torches (`GoblinTorch`, `GoblinTorchDeepNorth`) and the Elaking's attack lantern (`Elaking_AttackLantern`). Like every attachment, only the model is copied: an attached torch or lantern does not give off light.
* **KY-Items** (only shown when at least one exists): the items and pieces of the other KydlDev mods you have installed (any mod with a `com.kydldev.` id, listed by KydlCore), plus every hammer piece in the shared **KY-Items** build category. They are also listed under their normal filter when they fit one (a KydlDev food item is under Food too). They cost their recipe or build cost, or one of the item itself, like any other entry.

**Cost**:
* Weapons, armor and other recipe items use their crafting recipe; furniture its build cost.
* Items without a recipe that a trader sells cost the trader's price in **coins**.
* **Plants, bushes and saplings** cost what the game asks to plant them: **one seed** (or the fruit / vegetable, for the plants that are planted from one, such as Seed-carrot or Barley; a cone or acorn for a tree sapling). A wild bush costs **one of its fruit**. A bush that has no seed or fruit, and every decorative bush, costs **1 Wood**.
* Everything else (trophies, gems / valuables, mob drops, seeds and produce items, and food or ammo whose recipe makes several at once) costs **one of the item itself**, taken from your inventory. So attaching a Ruby uses up a Ruby, and attaching one arrow uses one arrow, not a whole 20-arrow batch.
* **No crafting station needs to be nearby**: attachments are only visual and can't be taken off the chest again, so only the materials count. Everything goes through the game's own requirement checks, so crafting-from-storage mods such as **AzuCraftyBoxes** also supply materials from nearby chests.
* Ingredients that recipes list only for upgrades (the Battle and Protection Idols) are left out of every cost; see the *Ignored Ingredients* setting.

Items that are attached to a chest but are no longer listed (for example because the recipe or the mod that provided them is gone) stay on the chest and can still be moved and removed (the refund still works, in the materials that were paid).
