// ProduceWild.cs - Wild and bush plants found as prefabs: which are worth listing and how they are described.
// kydl:read-only-observer - Character is only checked to skip creature prefabs; nothing is moved.

using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Wild and bush plants found as prefabs: which are worth listing and how they are described.
/// </summary>
internal static class ProduceWild
{
    /// <summary>
    ///     A wild bush (with or without anything to pick) or another wild pickable that gives produce. Items and
    ///     creatures that merely have "bush" in their name are not plants; trees are never plants.
    /// </summary>
    internal static void AddWildPlant(GameObject prefab, ProduceCatalog.Collection run)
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
    private static bool IsWildCandidate(GameObject prefab, ProduceCatalog.Collection run)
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
        bool bush = ProduceItems.Contains(name, "bush") || ProduceItems.Contains(name, "shrub");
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
    private static void AddDecorativeBush(GameObject prefab, ProduceCatalog.Collection run)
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
            ProduceCatalog.AddPlant(run, new PlantInfo
            {
                Object = prefab,
                SharedName = prefab.name.Replace('_', ' '),
                Icon = ProduceItems.IconOf(run.Wood),
                CostItem = run.Wood,
                CostAmount = ProduceCatalog.OneItem,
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
    private static void AddPickablePlant(GameObject prefab, Pickable pick, bool isBush, ProduceCatalog.Collection run)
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
            ProduceCatalog.AddPlant(run, WildInfo(prefab, harvest, plantCost, fruit));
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
        bool wanted = isBush || (gives && !ProduceItems.Contains(harvestName, "mushroom"));
        ModLog.Verbose($"Sapling.WantedWild: returns {wanted} for {harvestName} (gives {gives}, bush {isBush})");
        return wanted;
    }

    /// <summary>True when the harvest is a food item.</summary>
    private static bool IsFruit(GameObject harvest)
    {
        bool fruit = harvest != null && ProduceItems.IsFood(harvest);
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
    private static bool GivesProduce(string harvestName, ProduceCatalog.Collection run)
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
            SharedName = ProduceItems.ItemNameOf(harvest) ?? prefab.name,
            Icon = ProduceItems.FirstIcon(null, harvest, plantCost),
            CostItem = plantCost,
            CostAmount = ProduceCatalog.OneItem,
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
}
