// AttachPayment.cs - paying for an attachment and giving it back (split from AttachCost, class-size rule): Pay ...

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using HarmonyLib;
using KydlCore.Common;
using static ChestDecor.Features.Attachments.Infrastructure.AttachCost;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Paying for an attachment and giving it back (split from AttachCost, class-size rule): Pay takes the cost through
///     the game's own methods; CostOf records exactly what was taken; Refund / Give hand it out again (inventory first,
///     the ground when it is full).
/// </summary>
internal static class AttachPayment
{
    // ------------------------------------------------------------------------------------------------ What was paid,
    // and the refund when an attachment is removed again
    // ------------------------------------------------------------------------------------------------

    internal const string CoinsPrefab = "Coins";

    /// <summary>A refund dropped for a player lands this far in front of them (metres) ...</summary>
    internal const float DropForward = 0.8f;

    /// <summary>... at this height above their feet.</summary>
    internal const float DropHeight = 1.2f;

    /// <summary>Random spread (metres) of stacks dropped at the chest, so they don't overlap.</summary>
    internal const float DropSpread = 0.25f;
    // ------------------------------------------------------------------------------------------------ Paying
    // ------------------------------------------------------------------------------------------------

    internal static bool Pay(Player player, AttachEntry entry)
    {
        if (player == null || entry == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.Pay:25", RuleLog.StatusSeconds,
                    $"AttachPayment.Pay: returns false (line 25) - inputs (player={player}, entry={entry})");
            }

            return false;
        }

        if (IsFree(player))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.Pay:26", RuleLog.StatusSeconds,
                    $"AttachPayment.Pay: returns true (line 26) - inputs (player={player}, entry={entry})");
            }

            return true;
        }

        try
        {
            bool paid = PayCost(player, entry);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.Pay:paid", RuleLog.StatusSeconds,
                    $"AttachPayment.Pay: returns {paid} - {entry.Prefab} ({entry.Cost})");
            }

            return paid;
        }
        catch (Exception e)
        {
            ModLog.Warn($"Paying for '{entry.Prefab}' failed ({e.GetType().FullName}: {e.Message}) in " +
                        "AttachPayment.Pay - nothing is attached.");
            return false;
        }
    }

    /// <summary>
    ///     Takes the entry's cost: its build cost, its recipe, or the loose item (see <see cref="PayLoose" />).
    /// </summary>
    private static bool PayCost(Player player, AttachEntry entry)
    {
        bool paid;
        switch (entry.Cost)
        {
            case CostKind.Piece:
                paid = Consume(player, IgnoredIngredients.Filter(entry.Piece != null ? entry.Piece.m_resources : null));
                break;
            case CostKind.Recipe:
                paid = Consume(player,
                    IgnoredIngredients.Filter(entry.Recipe != null ? entry.Recipe.m_resources : null));
                break;
            default:
                paid = PayLoose(player, entry);
                break;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.PayCost", RuleLog.StatusSeconds,
                $"AttachPayment.PayCost: returns {paid} - {entry.Prefab} ({entry.Cost})");
        }

        return paid;
    }

    /// <summary>
    ///     Coins, a material or the item itself: through the game's consume method when a recipe can be made for it,
    ///     else from the inventory only. Nothing to take counts as paid.
    /// </summary>
    private static bool PayLoose(Player player, AttachEntry entry)
    {
        Recipe loose = LooseRecipe(entry);
        if (loose != null)
        {
            bool consumed = Consume(player, loose.m_resources);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.PayLoose:recipe", RuleLog.StatusSeconds,
                    $"AttachPayment.PayLoose: returns {consumed} - {entry.Prefab} through its recipe");
            }

            return consumed;
        }

        // fallback: inventory only
        string name = LooseName(entry);
        int amount = LooseAmount(entry);
        bool nothing = string.IsNullOrEmpty(name) || amount <= 0;
        bool paid = nothing || TakeAndVerify(player, new Dictionary<string, int> { { name, amount } },
            () => player.GetInventory().RemoveItem(name, amount));
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.PayLoose", RuleLog.StatusSeconds,
                $"AttachPayment.PayLoose: returns {paid} - {amount}x {name} (nothing to take {nothing})");
        }

        return paid;
    }

    internal static bool Consume(Player player, Piece.Requirement[] requirements)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.Consume", RuleLog.StatusSeconds,
                $"AttachPayment.Consume(player={player}, requirements={requirements})");
        }

        if (requirements == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.Consume:61", RuleLog.StatusSeconds,
                    $"AttachPayment.Consume: returns true (line 61) - inputs (player={player}, " +
                    $"requirements={requirements})");
            }

            return true;
        }

        Dictionary<string, int> needed = Needed(requirements);
        if (needed.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.Consume:64", RuleLog.StatusSeconds,
                    $"AttachPayment.Consume: returns true (line 64) - inputs (player={player}, " +
                    $"requirements={requirements})");
            }

            return true;
        } // nothing to take

        bool taken = TakeAndVerify(player, needed, () => TakeRequirements(player, requirements, needed));
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.Consume:taken", RuleLog.StatusSeconds,
                $"AttachPayment.Consume: returns {taken} - {needed.Count} material(s)");
        }

        return taken;
    }

    /// <summary>
    ///     Takes the materials through the game's consume method, or from the inventory when it is missing.
    /// </summary>
    private static void TakeRequirements(Player player, Piece.Requirement[] requirements,
        Dictionary<string, int> needed)
    {
        if (ConsumeM != null)
        {
            ConsumeM.Invoke(player, AttachCostReflection.BuildArgs(ConsumeM, requirements));
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.TakeRequirements:game", RuleLog.StatusSeconds,
                    $"AttachPayment.TakeRequirements: taken by the game's {ConsumeM.Name}, {needed.Count} material(s)");
            }

            return;
        }

        // fallback: inventory only
        foreach (KeyValuePair<string, int> pair in needed)
        {
            player.GetInventory().RemoveItem(pair.Key, pair.Value);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.TakeRequirements", RuleLog.StatusSeconds,
                $"AttachPayment.TakeRequirements: {needed.Count} material(s) removed from the inventory");
        }
    }

    /// <summary>The total amount of every item (by shared name) that a list of requirements asks for.</summary>
    internal static Dictionary<string, int> Needed(Piece.Requirement[] requirements)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.Needed", RuleLog.StatusSeconds,
                $"AttachPayment.Needed(requirements={requirements})");
        }

        var needed = new Dictionary<string, int>();
        if (requirements == null)
        {
            Dictionary<string, int> returnedAt85 = needed;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.Needed:85", RuleLog.StatusSeconds,
                    $"AttachPayment.Needed: returns {returnedAt85} (line 85)");
            }

            return returnedAt85;
        }

        foreach (Piece.Requirement req in requirements)
        {
            if (req == null || req.m_resItem == null || req.m_amount <= 0)
            {
                continue;
            }

            string name = req.m_resItem.m_itemData.m_shared.m_name;
            needed.TryGetValue(name, out int have);
            needed[name] = have + req.m_amount;
        }

        {
            Dictionary<string, int> returnedAt95 = needed;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.Needed:95", RuleLog.StatusSeconds,
                    $"AttachPayment.Needed: returns {returnedAt95} (line 95)");
            }

            return returnedAt95;
        }
    }

    /// <summary>
    ///     Runs <paramref name="take" /> (which takes the materials) and then checks that they really left the player:
    ///     the item attaches only when the payment is confirmed, never just because the take call did not throw.
    /// </summary>
    internal static bool TakeAndVerify(Player player, Dictionary<string, int> needed, Action take)
    {
        var before = new Dictionary<string, int>();
        foreach (string name in needed.Keys)
        {
            before[name] = Count(player, name);
        }

        take();

        bool anyShort = false;
        foreach (KeyValuePair<string, int> pair in needed)
        {
            int taken = before[pair.Key] - Count(player, pair.Key);
            if (taken >= pair.Value)
            {
                continue;
            }

            anyShort = true;
            ModLog.Verbose($"Payment check: {pair.Key} needed {pair.Value}, {taken} left the inventory.");
        }

        if (!anyShort)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.TakeAndVerify:118", RuleLog.StatusSeconds,
                    $"AttachPayment.TakeAndVerify: returns true (line 118) - inputs (player={player}, " +
                    $"needed={needed}, take={take})");
            }

            return true;
        }

        // A crafting-from-storage mod (AzuCraftyBoxes and similar) takes part of the cost from nearby chests, so the
        // inventory alone can legitimately fall short of the full amount. That can't be measured from here, so with
        // such a mod on the game's consume method the game's own result is trusted.
        bool trusted = ConsumeIsPatchedByAnotherMod();
        if (trusted)
        {
            ModLog.Verbose(
                $"Payment check: part of the cost did not come from the inventory; trusting the " +
                $"crafting-from-storage mod (result={trusted}).");
        }
        else
        {
            ModLog.Warn($"The materials were not taken from the player, so nothing is attached (result={trusted}).");
        }

        return trusted;
    }

    internal static bool ConsumeIsPatchedByAnotherMod()
    {
        if (ConsumeM == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.ConsumeIsPatchedByAnotherMod:135", RuleLog.StatusSeconds,
                    $"AttachPayment.ConsumeIsPatchedByAnotherMod: returns false (line 135) - when ConsumeM == null: " +
                    $"ConsumeM={ConsumeM}");
            }

            return false;
        } // the by-hand removal takes exactly from the inventory

        try
        {
            Patches info = Harmony.GetPatchInfo(ConsumeM);
            int patches = info == null
                ? 0
                : info.Prefixes.Count + info.Postfixes.Count + info.Transpilers.Count + info.Finalizers.Count;
            bool patched = patches > 0;
            ModLog.Verbose($"AttachPayment.ConsumeIsPatchedByAnotherMod: returns {patched} ({patches} patch(es))");
            return patched;
        }
        catch (Exception e)
        {
            // can't tell: don't turn a payment the game made into a failure
            const bool assumed = true;
            ModLog.Verbose($"Could not read the patches on ConsumeResources ({e.GetType().FullName}: {e.Message}) " +
                           $"- assuming patched={assumed}.");
            return assumed;
        }
    }
}
