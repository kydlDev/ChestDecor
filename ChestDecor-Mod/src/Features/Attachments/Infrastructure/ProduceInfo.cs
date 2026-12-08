// ProduceInfo.cs - what found: the produce items, the seeds, and the plants / bushes

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using KydlCore.Common;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>What <see cref="ProduceCatalog" /> found: the produce items, the seeds, and the plants / bushes.</summary>
internal sealed class ProduceInfo
{
    // Named "seed" but not something that is planted: the boss summoning item.
    private static readonly HashSet<string> NotProduce = new(StringComparer.OrdinalIgnoreCase) { "AncientSeed" };

    /// <summary>
    ///     Prefab names of fruits, vegetables, grains, fibre plants and mushrooms (and the harvest of seed plants).
    /// </summary>
    internal readonly HashSet<string> Items = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The plants, bushes and (small) tree saplings. Never a full-grown tree.</summary>
    internal readonly List<PlantInfo> Plants = new();

    /// <summary>
    ///     Prefab names of seeds: the seeds of crops, and what tree saplings are planted with (tree seeds, cones,
    ///     acorns). A seed is a seed whatever it grows into; only the grown trees themselves are never listed.
    /// </summary>
    internal readonly HashSet<string> Seeds = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    ///     True when this item belongs in the Produce filter: a fruit, vegetable, mushroom, grain, fibre plant or seed.
    /// </summary>
    internal bool IsProduce(string prefabName, ItemDrop.ItemData.SharedData shared)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ProduceInfo.IsProduce", RuleLog.StatusSeconds,
                $"ProduceInfo.IsProduce(prefabName={prefabName}, shared={shared})");
        }

        bool listed = !string.IsNullOrEmpty(prefabName) && !NotProduce.Contains(prefabName);
        bool produce = listed && (IsKnown(prefabName) || IsOtherSeed(prefabName, shared));
        if (RuleLog.IsOn())
        {
            ModLog.Every("ProduceInfo.IsProduce:result", RuleLog.StatusSeconds,
                $"ProduceInfo.IsProduce: returns {produce} - inputs (prefabName={prefabName}, shared={shared})");
        }

        return produce;
    }

    /// <summary>True for a produce item or seed found by the catalog scan.</summary>
    private bool IsKnown(string prefabName)
    {
        bool known = Items.Contains(prefabName) || Seeds.Contains(prefabName);
        ModLog.Verbose($"ProduceInfo.IsKnown: returns {known} for {prefabName}");
        return known;
    }

    /// <summary>
    ///     Any other seed the game (or a mod) adds: a plain material whose name says seed. This leaves out things like
    ///     the Ancient Seed, which is a boss item, not something that is planted.
    /// </summary>
    private static bool IsOtherSeed(string prefabName, ItemDrop.ItemData.SharedData shared)
    {
        bool seed = shared != null && shared.m_itemType.ToString() == "Material" &&
                    prefabName.IndexOf("seed", StringComparison.OrdinalIgnoreCase) >= 0;
        ModLog.Verbose($"ProduceInfo.IsOtherSeed: returns {seed} for {prefabName}");
        return seed;
    }
}
