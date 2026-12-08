// ProduceCatalog.cs - works out what the Produce filter holds

using System;
using System.Collections.Generic;
using System.Linq;
using ChestDecor.Configuration;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

// kydl:read-only-observer - Character is only checked to skip creature prefabs; nothing is moved.

namespace ChestDecor.Features.Attachments.Infrastructure;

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
    /// <summary>
    ///     The cost amount of a wild plant (1 fruit or 1 Wood) and of a plant with nothing to plant it with.
    /// </summary>
    private const int OneItem = 1;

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

    internal static ProduceInfo Collect(ObjectDB db, List<string> excluded)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.Collect", RuleLog.StatusSeconds, $"Sapling.Collect(db={db}, excluded={excluded})");
        }

        var info = new ProduceInfo();
        info.Items.UnionWith(KnownItems);
        info.Seeds.UnionWith(KnownSeeds);
        ZNetScene scene = ZNetScene.instance;
        if (scene == null || scene.m_prefabs == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.Collect:72", RuleLog.StatusSeconds,
                    $"Sapling.Collect: returns the {info.Items.Count} known items only, no scene yet");
            }

            return info;
        }

        var run = new Collection(info, excluded, db != null ? db.GetItemPrefab("Wood") : null);

        // --- 1. what the Cultivator can plant (a tree is never shown grown: only its sapling, if at all)
        var saplings = scene.m_prefabs.Select(prefab => ReadSapling(prefab, run))
            .Where(sapling => sapling != null).ToList();
        NoteHarvests(saplings, info);
        foreach (Sapling sapling in saplings)
        {
            AddSaplingPlant(sapling, run);
        }

        // --- 2. wild bushes (with or without anything to pick) and other wild pickables that give produce
        foreach (GameObject prefab in scene.m_prefabs)
        {
            AddWildPlant(prefab, run);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.Collect:267", RuleLog.StatusSeconds,
                $"Sapling.Collect: returns {info.Plants.Count} plant(s), {info.Items.Count} items, " +
                $"{info.Seeds.Count} seeds");
        }

        return info;
    }

    /// <summary>
    ///     The sapling a Cultivator prefab plants, or null when it is not one (or is left out: a tree sapling while the
    ///     "Include Tree Saplings" setting is off, or a plant that grows nothing that can be picked). What a tree
    ///     sapling is planted with (a tree seed, cone or acorn) is a seed like any other.
    /// </summary>
    private static Sapling ReadSapling(GameObject prefab, Collection run)
    {
        Plant plant = prefab != null ? prefab.GetComponent<Plant>() : null;
        if (plant == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.ReadSapling:noPlant", RuleLog.StatusSeconds,
                    $"Sapling.ReadSapling: returns null, {prefab} is not a plant");
            }

            return null;
        }

        Piece piece = prefab.GetComponent<Piece>();
        GameObject cost = FirstRequirement(piece, out int amount);
        var sapling = new Sapling
        {
            Prefab = prefab,
            Plant = plant,
            Piece = piece,
            CostItem = cost,
            CostAmount = amount
        };
        FindGrown(plant, sapling);
        string leftOut = LeftOut(sapling, run);
        if (leftOut != null)
        {
            run.Excluded.Add($"{prefab.name}: {leftOut}");
        }

        Sapling kept = leftOut == null ? sapling : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.ReadSapling", RuleLog.StatusSeconds,
                $"Sapling.ReadSapling: returns {kept?.Prefab.name ?? "null"} (tree {sapling.Tree}, " +
                $"left out: {leftOut ?? "no"})");
        }

        return kept;
    }

    /// <summary>
    ///     Why a sapling is left out (null = it is kept). Notes the seed of a tree sapling on the way, and drops what a
    ///     tree sapling grows: only the sapling itself is ever shown, never the tree it grows into.
    /// </summary>
    private static string LeftOut(Sapling sapling, Collection run)
    {
        string reason = null;
        if (sapling.Tree)
        {
            if (sapling.CostItem != null)
            {
                run.Info.Seeds.Add(sapling.CostItem.name);
            }

            sapling.Grown = null;
            sapling.Pick = null;
            reason = run.IncludeTreeSaplings
                ? null
                : "sapling of a tree (the 'Include Tree Saplings' setting is off)";
        }
        else if (sapling.Grown == null)
        {
            reason = "nothing that can be picked grows from it (not produce)";
        }
        else
        {
            // a plant that grows something to pick: kept
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.LeftOut", RuleLog.StatusSeconds,
                $"Sapling.LeftOut: returns '{reason ?? "<kept>"}' for {sapling.Prefab.name}");
        }

        return reason;
    }

    /// <summary>
    ///     What the plant grows into: Tree when any grown prefab is a tree, else the first grown prefab with something
    ///     to pick (Grown / Pick).
    /// </summary>
    private static void FindGrown(Plant plant, Sapling sapling)
    {
        foreach (GameObject candidate in plant.m_grownPrefabs ?? Array.Empty<GameObject>())
        {
            if (candidate == null)
            {
                continue;
            }

            bool isTree = candidate.GetComponentInChildren<TreeBase>(true) != null;
            sapling.Tree |= isTree;
            Pickable candidatePick = isTree ? null : candidate.GetComponentInChildren<Pickable>(true);
            if (candidatePick != null && sapling.Grown == null)
            {
                sapling.Grown = candidate;
                sapling.Pick = candidatePick;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.FindGrown", RuleLog.StatusSeconds,
                $"Sapling.FindGrown: {sapling.Prefab.name} -> tree {sapling.Tree}, grown {sapling.Grown}");
        }
    }

    /// <summary>
    ///     What the plants give is produce (or a seed, for the seed plants); what they are planted with is a fruit or
    ///     vegetable (already known as produce), otherwise a seed.
    /// </summary>
    private static void NoteHarvests(List<Sapling> saplings, ProduceInfo info)
    {
        foreach (Sapling sapling in saplings.Where(s => s.Pick != null && s.Pick.m_itemPrefab != null))
        {
            info.Items.Add(sapling.Pick.m_itemPrefab.name);
        }

        foreach (Sapling sapling in saplings.Where(s => s.CostItem != null && !info.Items.Contains(s.CostItem.name)))
        {
            info.Seeds.Add(sapling.CostItem.name);
        }

        ModLog.Verbose($"Sapling.NoteHarvests: {info.Items.Count} items, {info.Seeds.Count} seeds known");
    }

    /// <summary>
    ///     Lists a Cultivator plant. The grown plant looks best; the sapling only when the grown plant has no model to
    ///     show. A tree is never shown grown: its sapling is all there is. Nothing to plant it with: 1 Wood.
    /// </summary>
    private static void AddSaplingPlant(Sapling sapling, Collection run)
    {
        bool planted = sapling.CostItem != null;
        GameObject plantCost = planted ? sapling.CostItem : run.Wood;
        int plantAmount = planted ? sapling.CostAmount : OneItem;
        string note = planted
            ? "planted with " + plantAmount + "x " + plantCost.name
            : "no seed or fruit to plant it with: 1 Wood";
        GameObject shown = !sapling.Tree && AttachVisuals.GetModel(sapling.Grown).Valid
            ? sapling.Grown
            : sapling.Prefab;
        bool visible = AttachVisuals.GetModel(shown).Valid;
        if (visible)
        {
            PlantInfo info = SaplingInfo(sapling, shown, plantCost, note);
            info.CostAmount = plantAmount;
            AddPlant(run, info);
        }
        else
        {
            run.Excluded.Add($"{sapling.Prefab.name}: no physical model to show (plant)");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.AddSaplingPlant", RuleLog.StatusSeconds,
                $"Sapling.AddSaplingPlant: {sapling.Prefab.name} shown as {shown} (visible {visible}, {note})");
        }
    }

    /// <summary>
    ///     The listing of a Cultivator plant shown as <paramref name="shown" /> (cost amount set by the caller).
    /// </summary>
    private static PlantInfo SaplingInfo(Sapling sapling, GameObject shown, GameObject plantCost, string note)
    {
        GameObject harvest = sapling.Pick != null ? sapling.Pick.m_itemPrefab : null; // none for a tree sapling
        Piece piece = sapling.Piece;
        var info = new PlantInfo
        {
            Object = shown,
            SharedName = FirstName(piece != null ? piece.m_name : null, sapling.Plant.m_name,
                ItemNameOf(harvest) ?? shown.name),
            Icon = FirstIcon(piece != null ? piece.m_icon : null, harvest, plantCost),
            CostItem = plantCost,
            Source = (sapling.Tree ? "tree sapling " : "sapling ") + sapling.Prefab.name + "; " + note
        };
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.SaplingInfo", RuleLog.StatusSeconds,
                $"Sapling.SaplingInfo: returns '{info.SharedName}' for {sapling.Prefab.name}");
        }

        return info;
    }

    /// <summary>
    ///     A wild bush (with or without anything to pick) or another wild pickable that gives produce. Items and
    ///     creatures that merely have "bush" in their name are not plants; trees are never plants.
    /// </summary>
    private static void AddWildPlant(GameObject prefab, Collection run)
    {
        bool candidate = IsWildCandidate(prefab, run);
        bool isBush = candidate && IsBushName(prefab.name);
        Pickable pick = candidate ? WildPick(prefab, isBush) : null;
        bool plant = IsWildPlant(prefab, pick, isBush);
        if (plant && pick == null)
        {
            AddDecorativeBush(prefab, run);
        }
        else if (plant)
        {
            AddPickablePlant(prefab, pick, isBush, run);
        }
        else
        {
            // not a wild plant: nothing to list
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.AddWildPlant", RuleLog.StatusSeconds,
                $"Sapling.AddWildPlant: {prefab} -> plant {plant} (bush {isBush}, pickable {pick != null})");
        }
    }

    /// <summary>True for a prefab that is not listed yet and is not a cultivated Plant.</summary>
    private static bool IsWildCandidate(GameObject prefab, Collection run)
    {
        bool candidate = prefab != null && !run.Taken.Contains(prefab.name) && prefab.GetComponent<Plant>() == null;
        ModLog.Verbose($"Sapling.IsWildCandidate: returns {candidate} for {prefab}");
        return candidate;
    }

    /// <summary>True when a bush or pickable prefab is a plant (trees never are).</summary>
    private static bool IsWildPlant(GameObject prefab, Pickable pick, bool isBush)
    {
        bool plant = (pick != null || isBush) && prefab.GetComponentInChildren<TreeBase>(true) == null;
        ModLog.Verbose($"Sapling.IsWildPlant: returns {plant} for {prefab} (pickable {pick != null}, bush {isBush})");
        return plant;
    }

    /// <summary>True for a prefab name that says bush or shrub.</summary>
    private static bool IsBushName(string name)
    {
        bool bush = Contains(name, "bush") || Contains(name, "shrub");
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.IsBushName", RuleLog.StatusSeconds, $"Sapling.IsBushName: returns {bush} for {name}");
        }

        return bush;
    }

    /// <summary>The prefab's pickable; a bush may keep its pickable on a child.</summary>
    private static Pickable WildPick(GameObject prefab, bool isBush)
    {
        Pickable pick = prefab.GetComponent<Pickable>();
        if (pick == null && isBush)
        {
            pick = prefab.GetComponentInChildren<Pickable>(true);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.WildPick", RuleLog.StatusSeconds,
                $"Sapling.WildPick: returns {pick} for {prefab.name} (bush {isBush})");
        }

        return pick;
    }

    /// <summary>
    ///     A decorative bush: nothing can be picked from it. It is scenery, shown as it stands, and costs 1 Wood.
    /// </summary>
    private static void AddDecorativeBush(GameObject prefab, Collection run)
    {
        bool notPlant = prefab.GetComponent<ItemDrop>() != null || prefab.GetComponent<Character>() != null;
        if (notPlant)
        {
            // an item or a creature with "bush" in its name
        }
        else if (run.Wood == null)
        {
            run.Excluded.Add($"{prefab.name}: no Wood to use as the cost (decorative bush)");
        }
        else if (!AttachVisuals.GetModel(prefab).Valid)
        {
            run.Excluded.Add($"{prefab.name}: no physical model to show (decorative bush)");
        }
        else
        {
            AddPlant(run, new PlantInfo
            {
                Object = prefab,
                SharedName = prefab.name.Replace('_', ' '),
                Icon = IconOf(run.Wood),
                CostItem = run.Wood,
                CostAmount = OneItem,
                Source = "decorative bush, nothing to pick: 1 Wood"
            });
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.AddDecorativeBush", RuleLog.StatusSeconds,
                $"Sapling.AddDecorativeBush: {prefab.name} (item or creature {notPlant})");
        }
    }

    /// <summary>
    ///     A wild pickable. Wild mushrooms lie on the ground and look like the item itself: they are items, not plants.
    ///     The planting cost is the fruit it gives; a bush that gives no seed or fruit costs 1 Wood.
    /// </summary>
    private static void AddPickablePlant(GameObject prefab, Pickable pick, bool isBush, Collection run)
    {
        GameObject harvest = pick.m_itemPrefab;
        string harvestName = harvest != null ? harvest.name : null;
        bool gives = GivesProduce(harvestName, run);
        bool wanted = WantedWild(harvestName, gives, isBush);
        bool fruit = gives || IsFruit(harvest);
        GameObject plantCost = fruit ? harvest : run.Wood;
        string excluded = wanted ? WildExclusion(prefab, plantCost) : null;
        if (excluded != null)
        {
            run.Excluded.Add(excluded);
        }
        else if (wanted)
        {
            AddPlant(run, WildInfo(prefab, harvest, plantCost, fruit));
        }
        else
        {
            // a wild mushroom, or a pickable that gives nothing known as produce
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.AddPickablePlant", RuleLog.StatusSeconds,
                $"Sapling.AddPickablePlant: {prefab.name} gives {harvestName} (wanted {wanted}, fruit {fruit})");
        }
    }

    /// <summary>True for a wild pickable worth listing: produce (but no wild mushroom), or any bush.</summary>
    private static bool WantedWild(string harvestName, bool gives, bool isBush)
    {
        bool wanted = isBush || (gives && !Contains(harvestName, "mushroom"));
        ModLog.Verbose($"Sapling.WantedWild: returns {wanted} for {harvestName} (gives {gives}, bush {isBush})");
        return wanted;
    }

    /// <summary>True when the harvest is a food item.</summary>
    private static bool IsFruit(GameObject harvest)
    {
        bool fruit = harvest != null && IsFood(harvest);
        ModLog.Verbose($"Sapling.IsFruit: returns {fruit} for {harvest}");
        return fruit;
    }

    /// <summary>Why a wanted wild plant cannot be listed (no cost item, no model), or null when it can.</summary>
    private static string WildExclusion(GameObject prefab, GameObject plantCost)
    {
        string reason = null;
        if (plantCost == null)
        {
            reason = $"{prefab.name}: no seed, fruit or Wood to use as the cost (plant)";
        }
        else if (!AttachVisuals.GetModel(prefab).Valid)
        {
            reason = $"{prefab.name}: no physical model to show (plant)";
        }
        else
        {
            // listed: a cost item and a model exist
        }

        ModLog.Verbose($"Sapling.WildExclusion: returns {reason ?? "none"} for {prefab.name}");
        return reason;
    }

    /// <summary>True when the harvest is a known produce item or seed.</summary>
    private static bool GivesProduce(string harvestName, Collection run)
    {
        bool gives = harvestName != null &&
                     (run.Info.Items.Contains(harvestName) || run.Info.Seeds.Contains(harvestName));
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.GivesProduce", RuleLog.StatusSeconds,
                $"Sapling.GivesProduce: returns {gives} for {harvestName}");
        }

        return gives;
    }

    /// <summary>The listing of a wild pickable: its fruit as the cost, or 1 Wood.</summary>
    private static PlantInfo WildInfo(GameObject prefab, GameObject harvest, GameObject plantCost, bool fruit)
    {
        var info = new PlantInfo
        {
            Object = prefab,
            SharedName = ItemNameOf(harvest) ?? prefab.name,
            Icon = FirstIcon(null, harvest, plantCost),
            CostItem = plantCost,
            CostAmount = OneItem,
            Source = fruit
                ? "wild; planting cost is its fruit, " + harvest.name
                : "wild bush without a seed or fruit: 1 Wood"
        };
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.WildInfo", RuleLog.StatusSeconds,
                $"Sapling.WildInfo: returns '{info.SharedName}' for {prefab.name}");
        }

        return info;
    }

    /// <summary>The same prefab is never listed twice; a plant without a model or a cost is not listed.</summary>
    private static void AddPlant(Collection run, PlantInfo plant)
    {
        bool complete = plant.Object != null && plant.CostItem != null && plant.CostAmount > 0;
        bool added = complete && run.Taken.Add(plant.Object.name);
        if (added)
        {
            run.Info.Plants.Add(plant);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.AddPlant", RuleLog.StatusSeconds,
                $"Sapling.AddPlant: {plant.Object} added {added} (complete {complete})");
        }
    }

    /// <summary>
    ///     The first real ingredient of a piece (what the game asks for when planting a sapling), and its amount.
    /// </summary>
    private static GameObject FirstRequirement(Piece piece, out int amount)
    {
        Piece.Requirement first = piece != null && piece.m_resources != null
            ? piece.m_resources.FirstOrDefault(IsRealRequirement)
            : null;
        amount = first != null ? first.m_amount : 0;
        GameObject item = first != null ? first.m_resItem.gameObject : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.FirstRequirement", RuleLog.StatusSeconds,
                $"Sapling.FirstRequirement: returns {item} x{amount} (piece={piece})");
        }

        return item;
    }

    /// <summary>A requirement with an item and an amount that is not in the ignored ingredients.</summary>
    private static bool IsRealRequirement(Piece.Requirement req)
    {
        bool real = req != null && req.m_resItem != null && req.m_amount > 0 && !IgnoredIngredients.IsIgnored(req);
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.IsRealRequirement", RuleLog.StatusSeconds,
                $"Sapling.IsRealRequirement: returns {real} ({req?.m_resItem})");
        }

        return real;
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
        else
        {
            // neither has a name: the fallback stays
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.FirstName", RuleLog.StatusSeconds,
                $"Sapling.FirstName: returns {name} - piece={pieceName}, plant={plantName}, fallback={fallback}");
        }

        return name;
    }

    /// <summary>The first icon there is: the piece's own, then the harvest's, then the cost item's.</summary>
    private static Sprite FirstIcon(Sprite pieceIcon, GameObject harvest, GameObject cost)
    {
        Sprite icon = pieceIcon;
        if (icon == null)
        {
            icon = IconOf(harvest);
        }

        if (icon == null)
        {
            icon = IconOf(cost);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.FirstIcon", RuleLog.StatusSeconds,
                $"Sapling.FirstIcon: returns {icon} (harvest {harvest}, cost {cost})");
        }

        return icon;
    }

    /// <summary>The item data of an item prefab, or null when it is not an item.</summary>
    private static ItemDrop.ItemData.SharedData SharedOf(GameObject item)
    {
        ItemDrop drop = item != null ? item.GetComponent<ItemDrop>() : null;
        ItemDrop.ItemData.SharedData shared = drop != null && drop.m_itemData != null ? drop.m_itemData.m_shared : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.SharedOf", RuleLog.StatusSeconds,
                $"Sapling.SharedOf: returns {shared?.m_name ?? "null"} for {item}");
        }

        return shared;
    }

    private static string ItemNameOf(GameObject item)
    {
        string key = SharedOf(item)?.m_name;
        string name = string.IsNullOrEmpty(key) ? null : key;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.ItemNameOf", RuleLog.StatusSeconds,
                $"Sapling.ItemNameOf: returns {name} for {item}");
        }

        return name;
    }

    private static Sprite IconOf(GameObject item)
    {
        Sprite[] icons = SharedOf(item)?.m_icons;
        Sprite icon = icons != null && icons.Length > 0 ? icons[0] : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.IconOf", RuleLog.StatusSeconds, $"Sapling.IconOf: returns {icon} for {item}");
        }

        return icon;
    }

    /// <summary>Food: a consumable that feeds the player.</summary>
    private static bool IsFood(GameObject item)
    {
        ItemDrop.ItemData.SharedData shared = SharedOf(item);
        bool consumable = shared != null && shared.m_itemType.ToString() == "Consumable";
        bool food = consumable && (shared.m_food > 0f || shared.m_foodStamina > 0f || shared.m_foodEitr > 0f);
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.IsFood", RuleLog.StatusSeconds,
                $"Sapling.IsFood: returns {food} for {item} (consumable {consumable})");
        }

        return food;
    }

    private static bool Contains(string text, string part)
    {
        bool found = !string.IsNullOrEmpty(text) && text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.Contains", RuleLog.StatusSeconds,
                $"Sapling.Contains: returns {found} (text={text}, part={part})");
        }

        return found;
    }

    /// <summary>
    ///     One produce collection: what is known so far, what was left out and why, and the Wood cost item.
    /// </summary>
    private sealed class Collection
    {
        internal readonly List<string> Excluded;
        internal readonly bool IncludeTreeSaplings;
        internal readonly ProduceInfo Info;
        internal readonly HashSet<string> Taken = new(StringComparer.OrdinalIgnoreCase);
        internal readonly GameObject Wood;

        internal Collection(ProduceInfo info, List<string> excluded, GameObject wood)
        {
            Info = info;
            Excluded = excluded;
            Wood = wood;
            IncludeTreeSaplings = ModSettings.IncludeTreeSaplings == null || ModSettings.IncludeTreeSaplings.Value;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Sapling.Collection", RuleLog.StatusSeconds,
                    $"Sapling.Collection: wood {wood}, tree saplings {IncludeTreeSaplings}");
            }
        }
    }

    private sealed class Sapling
    {
        internal int CostAmount;
        internal GameObject CostItem;
        internal GameObject Grown; // not a tree: the plant that grows (null for a tree)
        internal Pickable Pick; // not a tree: what can be picked from it (null for a tree)
        internal Piece Piece;
        internal Plant Plant;
        internal GameObject Prefab;
        internal bool Tree; // grows into a tree: only the sapling itself is ever shown
    }
}
