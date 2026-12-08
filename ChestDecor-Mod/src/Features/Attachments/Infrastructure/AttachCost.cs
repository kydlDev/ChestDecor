// AttachCost.cs - checks and takes the cost of an attachment

using System;
using System.Collections.Generic;
using System.Reflection;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Checks and takes the cost of an attachment. Material checks and consumption go through the game's own Player
///     methods (looked up by reflection, because their signatures changed between game versions). That way "craft from
///     nearby containers" mods such as AzuCraftyBoxes, which patch those very methods, apply to attachments too.
/// </summary>
internal static class AttachCost
{
    internal const string CoinsName = "$item_coins";
    internal const string FreeKey = "chestdecor_cost_free";
    internal const string CanBuildMode = "CanBuild";
    internal const int AnyQuality = -1;
    internal const string UnknownName = "?"; // a material whose item is gone from the game

    internal static readonly MethodInfo HaveRecipeItemsM =
        AttachCostReflection.Find(typeof(Player), "HaveRequirementItems", typeof(Recipe));

    internal static readonly MethodInfo HavePieceM =
        AttachCostReflection.Find(typeof(Player), "HaveRequirements", typeof(Piece));

    internal static readonly MethodInfo
        ConsumeM = AttachCostReflection.Find(typeof(Player), "ConsumeResources", typeof(Piece.Requirement[]));

    internal static readonly MethodInfo NoCostM = AttachCostReflection.Find(typeof(Player), "NoCostCheat", null);

    internal static readonly MethodInfo RecipeKnownM =
        AttachCostReflection.Find(typeof(Player), "IsRecipeKnown", typeof(string));

    // One-ingredient recipes for costs that are not a real recipe (coins, drop-only items such as trophies), so they
    // are checked and taken through the same game methods as everything else.
    internal static readonly Dictionary<string, Recipe> Loose = new(StringComparer.OrdinalIgnoreCase);

    internal static readonly HashSet<string> Warned = new();

    internal static void ClearCache()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.ClearCache", RuleLog.StatusSeconds,
                $"AttachCost.ClearCache: dropping {Loose.Count} loose recipe(s)");
        }

        foreach (Recipe recipe in Loose.Values)
        {
            if (recipe != null)
            {
                Object.Destroy(recipe);
            }
        }

        Loose.Clear();
    }

    // ------------------------------------------------------------------------------------------------ Can the player
    // pay? ------------------------------------------------------------------------------------------------

    internal static bool Evaluate(Player player, AttachEntry entry, out string reason)
    {
        reason = null;
        bool ok;
        if (player == null || entry == null)
        {
            reason = "Not available";
            ok = false;
        }
        else if (IsFree(player))
        {
            ok = true;
        }
        else if (entry.Cost == CostKind.Piece)
        {
            ok = AttachCostChecks.CheckPiece(player, entry, out reason);
        }
        else if (entry.Cost == CostKind.Recipe)
        {
            ok = AttachCostChecks.CheckRecipe(player, entry, out reason);
        }
        else
        {
            ok = CheckLoose(player, entry, out reason);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.Evaluate", RuleLog.StatusSeconds,
                $"AttachCost.Evaluate: returns {ok} - entry={entry}, cost {entry?.Cost}, reason={reason ?? "<none>"}");
        }

        return ok;
    }

    /// <summary>
    ///     Coins (trader items), the item itself (trophies and other drop-only items), or a set amount of one other
    ///     item (the seed or fruit a plant is planted with, or Wood).
    /// </summary>
    internal static bool CheckLoose(Player player, AttachEntry entry, out string reason)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.CheckLoose", RuleLog.StatusSeconds,
                $"AttachCost.CheckLoose(player={player}, entry={entry})");
        }

        // the game's own check: inventory, plus nearby chests when a crafting-from-storage mod is installed. When it
        // says no, that is the answer: payment goes through the game too, so a plain inventory count must never
        // overrule it. The one ingredient IS the cost (the item or the coins), so the ignored-ingredients list does not
        // apply: Pay takes it and the refund returns it, and the check must ask for exactly the same. No recipe could
        // be made for this item: the inventory count is all there is.
        Recipe recipe = LooseRecipe(entry);
        bool have = recipe != null
            ? AttachCostChecks.HaveRecipeItems(player, recipe, false)
            : Count(player, LooseName(entry)) >= LooseAmount(entry);
        reason = have ? null : LooseReason(entry);
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.CheckLoose:result", RuleLog.StatusSeconds,
                $"AttachCost.CheckLoose: returns {have} - reason {reason ?? "none"} - inputs " +
                $"(player={player}, entry={entry})");
        }

        return have;
    }

    /// <summary>Why a coins / item / material cost cannot be paid (the text the player sees).</summary>
    private static string LooseReason(AttachEntry entry)
    {
        string reason = "You need this item";
        if (entry.Cost == CostKind.Coins)
        {
            reason = "Not enough coins";
        }
        else if (entry.Cost == CostKind.Material)
        {
            reason = "Missing materials";
        }
        else
        {
            // an item cost keeps the default text
        }

        ModLog.Verbose($"AttachCost.LooseReason: returns '{reason}' for cost {entry.Cost}");
        return reason;
    }

    internal static Recipe LooseRecipe(AttachEntry entry)
    {
        if (Loose.TryGetValue(entry.Prefab, out Recipe cached) && cached != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.LooseRecipe", RuleLog.StatusSeconds,
                    $"AttachCost.LooseRecipe: returns the cached {cached.name} - entry={entry.Prefab}");
            }

            return cached;
        }

        GameObject itemObject = LooseItem(entry, out int amount);
        ItemDrop drop = itemObject != null ? itemObject.GetComponent<ItemDrop>() : null;
        Recipe recipe = null;
        if (drop != null && amount > 0)
        {
            recipe = ScriptableObject.CreateInstance<Recipe>();
            recipe.name = "ChestDecor_" + entry.Prefab;
            recipe.hideFlags = HideFlags.HideAndDontSave;
            recipe.m_item = drop;
            recipe.m_enabled = true;
            recipe.m_resources = new[] { new Piece.Requirement { m_resItem = drop, m_amount = amount } };
            Loose[entry.Prefab] = recipe;
        }

        ModLog.Verbose($"AttachCost.LooseRecipe: returns {(recipe != null ? recipe.name : "null")} - entry=" +
                       $"{entry.Prefab}, item {itemObject}, amount {amount}");
        return recipe;
    }

    /// <summary>What a loose cost is paid with: coins, the cost material, or the item itself (and how many).</summary>
    private static GameObject LooseItem(AttachEntry entry, out int amount)
    {
        GameObject itemObject;
        if (entry.Cost == CostKind.Coins)
        {
            itemObject = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab("Coins") : null;
            amount = entry.CoinPrice;
        }
        else if (entry.Cost == CostKind.Material)
        {
            itemObject = entry.CostItem;
            amount = entry.CostAmount;
        }
        else
        {
            itemObject = entry.Object;
            amount = 1;
        }

        ModLog.Verbose($"AttachCost.LooseItem: returns {itemObject} x{amount} - cost {entry.Cost}");
        return itemObject;
    }

    // ------------------------------------------------------------------------------------------------ Text
    // ------------------------------------------------------------------------------------------------

    // ------------------------------------------------------------------------------------------------ Helpers
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    ///     True when attaching costs nothing for this player (Free Attachments setting or the no-cost cheat).
    /// </summary>
    internal static bool IsFree(Player player)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.IsFree", RuleLog.StatusSeconds, $"AttachCost.IsFree(player={player})");
        }

        if (ModSettings.FreeAttachments.Value)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.IsFree:351", RuleLog.StatusSeconds,
                    $"AttachCost.IsFree: returns true (line 351) - inputs (player={player})");
            }

            return true;
        }

        if (NoCostM == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.IsFree:352", RuleLog.StatusSeconds,
                    $"AttachCost.IsFree: returns false (line 352) - inputs (player={player})");
            }

            return false;
        }

        try
        {
            {
                bool returnedAt353 = (bool)NoCostM.Invoke(player, null);
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.IsFree:353", RuleLog.StatusSeconds,
                        $"AttachCost.IsFree: returns {returnedAt353} (line 353)");
                }

                return returnedAt353;
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"AttachCost.IsFree: {ex.GetType().FullName}: {ex.Message} while asking the player about free " +
                $"crafting - treating as not free");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.IsFree:354", RuleLog.StatusSeconds,
                        $"AttachCost.IsFree: returns false (line 354) - inputs (player={player})");
                }

                return false;
            }
        }
    }

    internal static int Count(Player player, string sharedName)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.Count", RuleLog.StatusSeconds,
                $"AttachCost.Count(player={player}, sharedName={sharedName})");
        }

        if (string.IsNullOrEmpty(sharedName))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.Count:360", RuleLog.StatusSeconds,
                    $"AttachCost.Count: returns 0 (line 360) - inputs (player={player}, sharedName={sharedName})");
            }

            return 0;
        }

        Inventory inventory = player.GetInventory();
        {
            int returnedAt362 = inventory != null ? inventory.CountItems(sharedName) : 0;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.Count:362", RuleLog.StatusSeconds,
                    $"AttachCost.Count: returns {returnedAt362} (line 362)");
            }

            return returnedAt362;
        }
    }

#pragma warning disable S4055 // D-030: log texts inside this method, not UI strings
    /// <summary>The shared name of the one item a coins / item / material cost takes.</summary>
    internal static string LooseName(AttachEntry entry)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.LooseName", RuleLog.StatusSeconds, $"AttachCost.LooseName(entry={entry})");
        }

        switch (entry.Cost)
        {
            case CostKind.Coins:
            {
                const string returnedAt102 = CoinsName;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.LooseName:102", RuleLog.StatusSeconds,
                        $"AttachCost.LooseName: returns {returnedAt102} (line 102)");
                }

                return returnedAt102;
            }
            case CostKind.Material:
                ItemDrop drop = entry.CostItem != null ? entry.CostItem.GetComponent<ItemDrop>() : null;
                return drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null
                    ? drop.m_itemData.m_shared.m_name
                    : null;
            default:
            {
                string returnedAt108 = entry.SharedName;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.LooseName:108", RuleLog.StatusSeconds,
                        $"AttachCost.LooseName: returns {returnedAt108} (line 108)");
                }

                return returnedAt108;
            }
        }
    }

    /// <summary>How many of that item a coins / item / material cost takes.</summary>
    internal static int LooseAmount(AttachEntry entry)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.LooseAmount", RuleLog.StatusSeconds, $"AttachCost.LooseAmount(entry={entry})");
        }

        switch (entry.Cost)
        {
            case CostKind.Coins:
            {
                int returnedAt118 = entry.CoinPrice;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.LooseAmount:118", RuleLog.StatusSeconds,
                        $"AttachCost.LooseAmount: returns {returnedAt118} (line 118)");
                }

                return returnedAt118;
            }
            case CostKind.Material:
            {
                int returnedAt119 = entry.CostAmount;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.LooseAmount:119", RuleLog.StatusSeconds,
                        $"AttachCost.LooseAmount: returns {returnedAt119} (line 119)");
                }

                return returnedAt119;
            }
            default:
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.LooseAmount:120", RuleLog.StatusSeconds,
                        $"AttachCost.LooseAmount: returns 1 (line 120) - inputs (entry={entry})");
                }

                return 1;
            }
        }
    }
#pragma warning restore S4055
}
