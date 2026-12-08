// ProduceCatalog.cs - works out what the Produce filter holds

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

// kydl:read-only-observer - Character is only checked to skip creature prefabs; nothing is moved.

namespace ChestDecor;

/// <summary>
///     Works out what the Produce filter holds. Items: fruits, vegetables, grains and fibre plants (barley, flax,
///     oats), mushrooms, and all seeds (crop seeds, and the tree seeds / cones / acorns that saplings are planted
///     with). The vanilla names are listed below, and every plant the Cultivator can grow adds what it yields and what
///     it is planted with, so new or modded crops are picked up by themselves. Not produce: the Ancient Seed (a boss
///     item), herbs, honey, royal jelly. Plants, bushes and saplings (never a full-grown tree):
///     * every plant the Cultivator can plant that grows into something that can be picked. It is shown as the grown
///     plant. Planting cost: the seed or fruit the game asks for when planting it.
///     * every sapling of a tree (when the "Include Tree Saplings" setting is on). Only the small sapling is shown,
///     never the tree it grows into. Planting cost: the seed, cone or acorn the game asks for.
///     * every wild bush (a prefab whose name contains "bush" or "shrub", such as the berry bushes) and every other
///     wild pickable that gives produce (fiddlehead, ashvine, ...). Planting cost: the fruit it gives; a bush that
///     gives no seed or fruit costs 1 Wood.
///     * decorative bushes that have nothing to pick (plain scenery) are listed too, for 1 Wood.
///     * wild mushrooms are not listed as plants (the mushroom item is the same thing to look at); the ones the
///     Cultivator plants are.
/// </summary>
internal static class ProduceCatalog
{
    // Prefab names of the vanilla produce items. A name the game doesn't have is simply never found.
    private static readonly string[] KnownItems =
    {
        // fruits
        "Raspberry", "Blueberries", "Cloudberry", "Lingonberry", "Vineberry",
        // vegetables, grains and fibre plants
        "Carrot", "Turnip", "Onion", "Kale", "Poteitr", "Fiddleheadfern", "Barley", "Flax", "Oat",
        // mushrooms
        "Mushroom", "MushroomYellow", "MushroomBlue", "MushroomSmokePuff", "MushroomJotunPuffs", "MushroomMagecap"
    };

    // Crop seeds, and tree seeds / cones / acorns. All of them are also found by themselves (they are what the saplings
    // are planted with); listed so they are found even when the sapling can't be read.
    private static readonly string[] KnownSeeds =
    {
        "CarrotSeeds", "TurnipSeeds", "OnionSeeds", "KaleSeeds", "PoteitrSeeds", "OatSeeds",
        "VineberrySeeds", "VineGreenSeeds",
        "BeechSeeds", "BirchSeeds", "FirCone", "FirConeFrost", "PineCone", "Acorn"
    };

    public static ProduceInfo Collect(ObjectDB db, List<string> excluded)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.Collect", RuleLog.StatusSeconds, $"Sapling.Collect(db={db}, excluded={excluded})");
        }

        var info = new ProduceInfo();
        foreach (string name in KnownItems)
        {
            info.Items.Add(name);
        }

        foreach (string name in KnownSeeds)
        {
            info.Seeds.Add(name);
        }

        ZNetScene scene = ZNetScene.instance;
        if (scene == null || scene.m_prefabs == null)
        {
            ProduceInfo returnedAt72 = info;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.Collect:72", RuleLog.StatusSeconds,
                    $"Sapling.Collect: returns {returnedAt72} (line 72)");
            }

            return returnedAt72;
        }

        GameObject wood = db != null ? db.GetItemPrefab("Wood") : null;

        // --- 1. what the Cultivator can plant (a tree is never shown grown: only its sapling, if at all)
        bool includeTreeSaplings = ModSettings.IncludeTreeSaplings == null || ModSettings.IncludeTreeSaplings.Value;
        var saplings = new List<Sapling>();
        foreach (GameObject prefab in scene.m_prefabs)
        {
            if (prefab == null)
            {
                continue;
            }

            Plant plant = prefab.GetComponent<Plant>();
            if (plant == null)
            {
                continue;
            }

            Piece piece = prefab.GetComponent<Piece>();
            GameObject cost = FirstRequirement(piece, out int amount);

            GameObject grown = null;
            Pickable pick = null;
            bool tree = false;
            if (plant.m_grownPrefabs != null)
            {
                foreach (GameObject candidate in plant.m_grownPrefabs)
                {
                    if (candidate == null)
                    {
                        continue;
                    }

                    if (candidate.GetComponentInChildren<TreeBase>(true) != null)
                    {
                        tree = true;
                        continue;
                    }

                    Pickable candidatePick = candidate.GetComponentInChildren<Pickable>(true);
                    if (candidatePick != null && grown == null)
                    {
                        grown = candidate;
                        pick = candidatePick;
                    }
                }
            }

            if (tree)
            {
                // what a tree sapling is planted with (a tree seed, cone or acorn) is a seed like any other
                if (cost != null)
                {
                    info.Seeds.Add(cost.name);
                }

                if (!includeTreeSaplings)
                {
                    excluded.Add($"{prefab.name}: sapling of a tree (the 'Include Tree Saplings' setting is off)");
                    continue;
                }

                // only the sapling itself is ever shown, never the tree it grows into
                saplings.Add(new Sapling
                {
                    Prefab = prefab,
                    Plant = plant,
                    Piece = piece,
                    Tree = true,
                    CostItem = cost,
                    CostAmount = amount
                });
                continue;
            }

            if (grown == null)
            {
                excluded.Add($"{prefab.name}: nothing that can be picked grows from it (not produce)");
                continue;
            }

            saplings.Add(new Sapling
            {
                Prefab = prefab,
                Plant = plant,
                Piece = piece,
                Grown = grown,
                Pick = pick,
                CostItem = cost,
                CostAmount = amount
            });
        }

        // what the plants give is produce (or a seed, for the seed plants)
        foreach (Sapling sapling in saplings)
        {
            if (sapling.Pick != null && sapling.Pick.m_itemPrefab != null)
            {
                info.Items.Add(sapling.Pick.m_itemPrefab.name);
            }
        }

        // what they are planted with: a fruit or vegetable (already known as produce), otherwise a seed
        foreach (Sapling sapling in saplings)
        {
            if (sapling.CostItem != null && !info.Items.Contains(sapling.CostItem.name))
            {
                info.Seeds.Add(sapling.CostItem.name);
            }
        }

        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Sapling sapling in saplings)
        {
            GameObject plantCost = sapling.CostItem;
            int plantAmount = sapling.CostAmount;
            string note;
            if (plantCost != null)
            {
                note = "planted with " + plantAmount + "x " + plantCost.name;
            }
            else
            {
                plantCost = wood; // nothing to plant it with: 1 Wood
                plantAmount = 1;
                note = "no seed or fruit to plant it with: 1 Wood";
            }

            // the grown plant looks best; the sapling only when the grown plant has no model to show. A tree is never
            // shown grown: its sapling is all there is.
            GameObject shown = !sapling.Tree && AttachVisuals.GetModel(sapling.Grown).Valid
                ? sapling.Grown
                : sapling.Prefab;
            if (!AttachVisuals.GetModel(shown).Valid)
            {
                excluded.Add($"{sapling.Prefab.name}: no physical model to show (plant)");
                continue;
            }

            GameObject harvest = sapling.Pick != null ? sapling.Pick.m_itemPrefab : null; // none for a tree sapling
            string name = FirstName(sapling.Piece != null ? sapling.Piece.m_name : null, sapling.Plant.m_name,
                ItemNameOf(harvest) ?? shown.name);

            Sprite icon = sapling.Piece != null ? sapling.Piece.m_icon : null;
            if (icon == null)
            {
                icon = IconOf(harvest);
            }

            if (icon == null)
            {
                icon = IconOf(plantCost);
            }

            AddPlant(info, taken, new PlantInfo
            {
                Object = shown,
                SharedName = name,
                Icon = icon,
                CostItem = plantCost,
                CostAmount = plantAmount,
                Source = (sapling.Tree ? "tree sapling " : "sapling ") + sapling.Prefab.name + "; " + note
            });
        }

        // --- 2. wild bushes (with or without anything to pick) and other wild pickables that give produce
        foreach (GameObject prefab in scene.m_prefabs)
        {
            if (prefab == null || taken.Contains(prefab.name))
            {
                continue;
            }

            if (prefab.GetComponent<Plant>() != null)
            {
                continue;
            }

            bool isBush = Contains(prefab.name, "bush") || Contains(prefab.name, "shrub");
            Pickable pick = prefab.GetComponent<Pickable>();
            if (pick == null && isBush)
            {
                pick = prefab.GetComponentInChildren<Pickable>(true); // a bush may keep its pickable on a child
            }

            if (pick == null && !isBush)
            {
                continue;
            }

            if (prefab.GetComponentInChildren<TreeBase>(true) != null)
            {
                continue;
            }

            // A decorative bush: nothing can be picked from it. It is scenery, shown as it stands, and costs 1 Wood.
            // (Items and creatures that merely have "bush" in their name are not plants.)
            if (pick == null)
            {
                if (prefab.GetComponent<ItemDrop>() != null || prefab.GetComponent<Character>() != null)
                {
                    continue;
                }

                if (wood == null)
                {
                    excluded.Add($"{prefab.name}: no Wood to use as the cost (decorative bush)");
                    continue;
                }

                if (!AttachVisuals.GetModel(prefab).Valid)
                {
                    excluded.Add($"{prefab.name}: no physical model to show (decorative bush)");
                    continue;
                }

                AddPlant(info, taken, new PlantInfo
                {
                    Object = prefab,
                    SharedName = prefab.name.Replace('_', ' '),
                    Icon = IconOf(wood),
                    CostItem = wood,
                    CostAmount = 1,
                    Source = "decorative bush, nothing to pick: 1 Wood"
                });
                continue;
            }

            GameObject harvest = pick.m_itemPrefab;
            string harvestName = harvest != null ? harvest.name : null;
            bool gives = harvestName != null &&
                         (info.Items.Contains(harvestName) || info.Seeds.Contains(harvestName));

            // wild mushrooms lie on the ground and look like the item itself: they are items, not plants
            if (gives && !isBush && Contains(harvestName, "mushroom"))
            {
                continue;
            }

            if (!gives && !isBush)
            {
                continue;
            }

            GameObject plantCost;
            int plantAmount = 1;
            string note;
            if (gives || (harvest != null && IsFood(harvest)))
            {
                plantCost = harvest; // the fruit it gives
                note = "wild; planting cost is its fruit, " + harvestName;
            }
            else
            {
                plantCost = wood; // a bush that gives no seed or fruit
                note = "wild bush without a seed or fruit: 1 Wood";
            }

            if (plantCost == null)
            {
                excluded.Add($"{prefab.name}: no seed, fruit or Wood to use as the cost (plant)");
                continue;
            }

            if (!AttachVisuals.GetModel(prefab).Valid)
            {
                excluded.Add($"{prefab.name}: no physical model to show (plant)");
                continue;
            }

            string name = ItemNameOf(harvest) ?? prefab.name;
            Sprite icon = IconOf(harvest) ?? IconOf(plantCost);
            AddPlant(info, taken, new PlantInfo
            {
                Object = prefab,
                SharedName = name,
                Icon = icon,
                CostItem = plantCost,
                CostAmount = plantAmount,
                Source = note
            });
        }

        {
            ProduceInfo returnedAt267 = info;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.Collect:267", RuleLog.StatusSeconds,
                    $"Sapling.Collect: returns {returnedAt267} (line 267)");
            }

            return returnedAt267;
        }
    }

    private static void AddPlant(ProduceInfo info, HashSet<string> taken, PlantInfo plant)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.AddPlant", RuleLog.StatusSeconds,
                $"Sapling.AddPlant(info={info}, taken={taken}, plant={plant})");
        }

        if (plant.Object == null || plant.CostItem == null || plant.CostAmount <= 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.AddPlant:273", RuleLog.StatusSeconds,
                    $"Sapling.AddPlant: returns (line 273) - inputs (info={info}, taken={taken}, plant={plant})");
            }

            return;
        }

        if (!taken.Add(plant.Object.name))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.AddPlant:274", RuleLog.StatusSeconds,
                    $"Sapling.AddPlant: returns (line 274) - inputs (info={info}, taken={taken}, plant={plant})");
            }

            return;
        } // the same prefab is never listed twice

        info.Plants.Add(plant);
    }

    /// <summary>The first real ingredient of a piece (what the game asks for when planting a sapling).</summary>
    private static GameObject FirstRequirement(Piece piece, out int amount)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.FirstRequirement", RuleLog.StatusSeconds, $"Sapling.FirstRequirement(piece={piece})");
        }

        amount = 0;
        if (piece == null || piece.m_resources == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.FirstRequirement:284", RuleLog.StatusSeconds,
                    $"Sapling.FirstRequirement: returns null (line 284) - inputs (piece={piece})");
            }

            return null;
        }

        foreach (Piece.Requirement req in piece.m_resources)
        {
            if (req == null || req.m_resItem == null || req.m_amount <= 0)
            {
                continue;
            }

            if (IgnoredIngredients.IsIgnored(req))
            {
                continue;
            }

            amount = req.m_amount;
            {
                GameObject returnedAt292 = req.m_resItem.gameObject;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Sapling.FirstRequirement:292", RuleLog.StatusSeconds,
                        $"Sapling.FirstRequirement: returns {returnedAt292} (line 292)");
                }

                return returnedAt292;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.FirstRequirement:294", RuleLog.StatusSeconds,
                    $"Sapling.FirstRequirement: returns null (line 294) - inputs (piece={piece})");
            }

            return null;
        }
    }

    /// <summary>The first of the names that is not empty (piece name, then plant name, then the fallback).</summary>
    private static string FirstName(string pieceName, string plantName, string fallback)
    {
        string name = fallback;
        if (!string.IsNullOrEmpty(pieceName))
        {
            name = pieceName;
        }
        else if (!string.IsNullOrEmpty(plantName))
        {
            name = plantName;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.FirstName", RuleLog.StatusSeconds,
                $"Sapling.FirstName: returns {name} - piece={pieceName}, plant={plantName}, fallback={fallback}");
        }

        return name;
    }

    private static string ItemNameOf(GameObject item)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.ItemNameOf", RuleLog.StatusSeconds, $"Sapling.ItemNameOf(item={item})");
        }

        if (item == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.ItemNameOf:300", RuleLog.StatusSeconds,
                    $"Sapling.ItemNameOf: returns null (line 300) - inputs (item={item})");
            }

            return null;
        }

        ItemDrop drop = item.GetComponent<ItemDrop>();
        if (drop == null || drop.m_itemData == null || drop.m_itemData.m_shared == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.ItemNameOf:302", RuleLog.StatusSeconds,
                    $"Sapling.ItemNameOf: returns null (line 302) - inputs (item={item})");
            }

            return null;
        }

        string key = drop.m_itemData.m_shared.m_name;
        {
            string returnedAt304 = string.IsNullOrEmpty(key) ? null : key;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.ItemNameOf:304", RuleLog.StatusSeconds,
                    $"Sapling.ItemNameOf: returns {returnedAt304} (line 304)");
            }

            return returnedAt304;
        }
    }

    private static Sprite IconOf(GameObject item)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.IconOf", RuleLog.StatusSeconds, $"Sapling.IconOf(item={item})");
        }

        if (item == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.IconOf:310", RuleLog.StatusSeconds,
                    $"Sapling.IconOf: returns null (line 310) - inputs (item={item})");
            }

            return null;
        }

        ItemDrop drop = item.GetComponent<ItemDrop>();
        if (drop == null || drop.m_itemData == null || drop.m_itemData.m_shared == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.IconOf:312", RuleLog.StatusSeconds,
                    $"Sapling.IconOf: returns null (line 312) - inputs (item={item})");
            }

            return null;
        }

        Sprite[] icons = drop.m_itemData.m_shared.m_icons;
        {
            Sprite returnedAt314 = icons != null && icons.Length > 0 ? icons[0] : null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.IconOf:314", RuleLog.StatusSeconds,
                    $"Sapling.IconOf: returns {returnedAt314} (line 314)");
            }

            return returnedAt314;
        }
    }

    /// <summary>Food: a consumable that feeds the player.</summary>
    private static bool IsFood(GameObject item)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.IsFood", RuleLog.StatusSeconds, $"Sapling.IsFood(item={item})");
        }

        ItemDrop drop = item.GetComponent<ItemDrop>();
        if (drop == null || drop.m_itemData == null || drop.m_itemData.m_shared == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.IsFood:322", RuleLog.StatusSeconds,
                    $"Sapling.IsFood: returns false (line 322) - inputs (item={item})");
            }

            return false;
        }

        ItemDrop.ItemData.SharedData shared = drop.m_itemData.m_shared;
        return shared.m_itemType.ToString() == "Consumable" &&
               (shared.m_food > 0f || shared.m_foodStamina > 0f || shared.m_foodEitr > 0f);
    }

    private static bool Contains(string text, string part)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.Contains", RuleLog.StatusSeconds, $"Sapling.Contains(text={text}, part={part})");
        }

        {
            bool returnedAt332 = !string.IsNullOrEmpty(text) &&
                                 text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.Contains:332", RuleLog.StatusSeconds,
                    $"Sapling.Contains: returns {returnedAt332} (line 332)");
            }

            return returnedAt332;
        }
    }

    private sealed class Sapling
    {
        public int CostAmount;
        public GameObject CostItem;
        public GameObject Grown; // not a tree: the plant that grows (null for a tree)
        public Pickable Pick; // not a tree: what can be picked from it (null for a tree)
        public Piece Piece;
        public Plant Plant;
        public GameObject Prefab;
        public bool Tree; // grows into a tree: only the sapling itself is ever shown
    }
}
