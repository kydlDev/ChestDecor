// AttachCostRecord.cs - What an attachment cost: the materials recorded when it was paid and what is owed back.

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     What an attachment cost: the materials recorded when it was paid and what is owed back.
/// </summary>
internal static class AttachCostRecord
{
    /// <summary>
    ///     The materials <see cref="Pay" /> takes for this entry right now, broken down to base materials (the
    ///     ingredients of a recipe / piece, the coins of a trader item, or the item itself). The caller stores this
    ///     list on the new attachment, so the refund later returns exactly these materials and never a recalculation
    ///     from the then-current recipe, build cost or config.
    /// </summary>
    internal static List<PaidMaterial> CostOf(AttachEntry entry)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostRecord.CostOf", RuleLog.StatusSeconds, $"AttachCostRecord.CostOf(entry={entry})");
        }

        var result = new List<PaidMaterial>();
        if (entry == null)
        {
            List<PaidMaterial> returnedAt166 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCostRecord.CostOf:166", RuleLog.StatusSeconds,
                    $"AttachCostRecord.CostOf: returns {returnedAt166} (line 166)");
            }

            return returnedAt166;
        }

        if (entry.Cost is CostKind.Piece or CostKind.Recipe)
        {
            AddRequirements(result, ListedRequirements(entry));
        }
        else
        {
            AddLooseCost(result, entry);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostRecord.CostOf:190", RuleLog.StatusSeconds,
                $"AttachCostRecord.CostOf: returns {result.Count} material(s) for {entry.Prefab} ({entry.Cost})");
        }

        return result;
    }

    /// <summary>The build cost of a piece entry or the ingredients of a recipe entry (null when it has none).</summary>
    private static Piece.Requirement[] ListedRequirements(AttachEntry entry)
    {
        Piece.Requirement[] build = entry.Piece != null ? entry.Piece.m_resources : null;
        Piece.Requirement[] recipe = entry.Recipe != null ? entry.Recipe.m_resources : null;
        Piece.Requirement[] listed = entry.Cost == CostKind.Piece ? build : recipe;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostRecord.ListedRequirements", RuleLog.StatusSeconds,
                $"AttachCostRecord.ListedRequirements: returns {listed?.Length ?? 0} requirement(s) ({entry.Cost})");
        }

        return listed;
    }

    /// <summary>The coins of a trader item, the cost item of a plant, or the item itself.</summary>
    private static void AddLooseCost(List<PaidMaterial> result, AttachEntry entry)
    {
        switch (entry.Cost)
        {
            case CostKind.Coins:
                AddMaterial(result, AttachPayment.CoinsPrefab, entry.CoinPrice);
                break;
            case CostKind.Material:
                AddMaterial(result, entry.CostItem != null ? entry.CostItem.name : null, entry.CostAmount);
                break;
            default:
                AddMaterial(result, entry.Prefab, 1);
                break;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostRecord.AddLooseCost", RuleLog.StatusSeconds,
                $"AttachCostRecord.AddLooseCost: {entry.Prefab} ({entry.Cost}) -> {result.Count} material(s)");
        }
    }

    internal static void AddRequirements(List<PaidMaterial> list, Piece.Requirement[] requirements)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostRecord.AddRequirements", RuleLog.StatusSeconds,
                $"AttachCostRecord.AddRequirements(list={list}, requirements={requirements})");
        }

        if (requirements == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCostRecord.AddRequirements:196", RuleLog.StatusSeconds,
                    $"AttachCostRecord.AddRequirements: returns (line 196) - inputs (list={list}, " +
                    $"requirements={requirements})");
            }

            return;
        }

        foreach (Piece.Requirement req in IgnoredIngredients.Filter(requirements)) // the same ingredients Pay takes
        {
            if (req == null || req.m_resItem == null || req.m_amount <= 0)
            {
                continue;
            }

            AddMaterial(list, req.m_resItem.gameObject.name, req.m_amount);
        }
    }

    /// <summary>Adds a material, merging it into an earlier entry for the same prefab.</summary>
    internal static void AddMaterial(List<PaidMaterial> list, string prefab, int amount)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostRecord.AddMaterial", RuleLog.StatusSeconds,
                $"AttachCostRecord.AddMaterial(list={list}, prefab={prefab}, amount={amount})");
        }

        if (string.IsNullOrEmpty(prefab) || amount <= 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCostRecord.AddMaterial:209", RuleLog.StatusSeconds,
                    $"AttachCostRecord.AddMaterial: returns (line 209) - inputs (list={list}, prefab={prefab}, " +
                    $"amount={amount})");
            }

            return;
        }

        for (int i = 0; i < list.Count; i++)
        {
            if (!string.Equals(list[i].Prefab, prefab, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            list[i] = new PaidMaterial(list[i].Prefab, list[i].Amount + amount);
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCostRecord.AddMaterial:215", RuleLog.StatusSeconds,
                        $"AttachCostRecord.AddMaterial: returns (line 215) - inputs (list={list}, prefab={prefab}, " +
                        $"amount={amount})");
                }

                return;
            }
        }

        list.Add(new PaidMaterial(prefab, amount));
    }

    /// <summary>
    ///     The materials this attachment is owed back: exactly what is stored on it, never the finished item. The
    ///     attachment's own saved state is the only authority:
    ///     * <see cref="ChestAttachment.Paid" /> false (attached for free) -> nothing, whatever the settings are now.
    ///     * Paid true -> the stored materials, even if Free Attachments (or the no-cost cheat) is switched on later,
    ///     and even if the recipe, build cost, catalog or ignored-ingredients setting has changed since.
    ///     * Paid true but no stored cost (an attachment saved without its cost) -> the only thing left to go on is the
    ///     current catalog entry, so it is rebuilt from that. Mirrors <see cref="Pay" />, so an attach / remove cycle
    ///     can never gain anything.
    /// </summary>
    internal static List<PaidMaterial> OwedMaterials(ChestAttachment attachment)
    {
        if (attachment == null || !attachment.Paid)
        {
            var returnedAt232 = new List<PaidMaterial>();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCostRecord.OwedMaterials:232", RuleLog.StatusSeconds,
                    $"AttachCostRecord.OwedMaterials: returns {returnedAt232} (line 232)");
            }

            return returnedAt232;
        }

        if (attachment.Cost != null)
        {
            var returnedAt233 = new List<PaidMaterial>(attachment.Cost);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCostRecord.OwedMaterials:233", RuleLog.StatusSeconds,
                    $"AttachCostRecord.OwedMaterials: returns {returnedAt233} (line 233)");
            }

            return returnedAt233;
        }

        AttachEntry entry = AttachCatalog.Find(attachment.Prefab);
        if (entry == null)
        {
            ModLog.Warn(
                $"Could not refund attachment '{attachment.Prefab}': its cost was not stored (older save) and it is " +
                $"no longer in the catalog.");
            {
                var returnedAt240 = new List<PaidMaterial>();
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCostRecord.OwedMaterials:240", RuleLog.StatusSeconds,
                        $"AttachCostRecord.OwedMaterials: returns {returnedAt240} (line 240)");
                }

                return returnedAt240;
            }
        }

        {
            List<PaidMaterial> returnedAt242 = CostOf(entry);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCostRecord.OwedMaterials:242", RuleLog.StatusSeconds,
                    $"AttachCostRecord.OwedMaterials: returns {returnedAt242} (line 242)");
            }

            return returnedAt242;
        }
    }
}
