// AttachPayment.cs - paying for an attachment and giving it back (split from AttachCost, class-size rule): Pay ...

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using static ChestDecor.Features.Attachments.Infrastructure.AttachCost;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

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
    private const float DropForward = 0.8f;

    /// <summary>... at this height above their feet.</summary>
    private const float DropHeight = 1.2f;

    /// <summary>Random spread (metres) of stacks dropped at the chest, so they don't overlap.</summary>
    private const float DropSpread = 0.25f;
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
            ModLog.Every("AttachPayment.CostOf", RuleLog.StatusSeconds, $"AttachPayment.CostOf(entry={entry})");
        }

        var result = new List<PaidMaterial>();
        if (entry == null)
        {
            List<PaidMaterial> returnedAt166 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.CostOf:166", RuleLog.StatusSeconds,
                    $"AttachPayment.CostOf: returns {returnedAt166} (line 166)");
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
            ModLog.Every("AttachPayment.CostOf:190", RuleLog.StatusSeconds,
                $"AttachPayment.CostOf: returns {result.Count} material(s) for {entry.Prefab} ({entry.Cost})");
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
            ModLog.Every("AttachPayment.ListedRequirements", RuleLog.StatusSeconds,
                $"AttachPayment.ListedRequirements: returns {listed?.Length ?? 0} requirement(s) ({entry.Cost})");
        }

        return listed;
    }

    /// <summary>The coins of a trader item, the cost item of a plant, or the item itself.</summary>
    private static void AddLooseCost(List<PaidMaterial> result, AttachEntry entry)
    {
        switch (entry.Cost)
        {
            case CostKind.Coins:
                AddMaterial(result, CoinsPrefab, entry.CoinPrice);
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
            ModLog.Every("AttachPayment.AddLooseCost", RuleLog.StatusSeconds,
                $"AttachPayment.AddLooseCost: {entry.Prefab} ({entry.Cost}) -> {result.Count} material(s)");
        }
    }

    internal static void AddRequirements(List<PaidMaterial> list, Piece.Requirement[] requirements)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.AddRequirements", RuleLog.StatusSeconds,
                $"AttachPayment.AddRequirements(list={list}, requirements={requirements})");
        }

        if (requirements == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.AddRequirements:196", RuleLog.StatusSeconds,
                    $"AttachPayment.AddRequirements: returns (line 196) - inputs (list={list}, " +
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
            ModLog.Every("AttachPayment.AddMaterial", RuleLog.StatusSeconds,
                $"AttachPayment.AddMaterial(list={list}, prefab={prefab}, amount={amount})");
        }

        if (string.IsNullOrEmpty(prefab) || amount <= 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.AddMaterial:209", RuleLog.StatusSeconds,
                    $"AttachPayment.AddMaterial: returns (line 209) - inputs (list={list}, prefab={prefab}, " +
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
                    ModLog.Every("AttachPayment.AddMaterial:215", RuleLog.StatusSeconds,
                        $"AttachPayment.AddMaterial: returns (line 215) - inputs (list={list}, prefab={prefab}, " +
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
                ModLog.Every("AttachPayment.OwedMaterials:232", RuleLog.StatusSeconds,
                    $"AttachPayment.OwedMaterials: returns {returnedAt232} (line 232)");
            }

            return returnedAt232;
        }

        if (attachment.Cost != null)
        {
            var returnedAt233 = new List<PaidMaterial>(attachment.Cost);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.OwedMaterials:233", RuleLog.StatusSeconds,
                    $"AttachPayment.OwedMaterials: returns {returnedAt233} (line 233)");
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
                    ModLog.Every("AttachPayment.OwedMaterials:240", RuleLog.StatusSeconds,
                        $"AttachPayment.OwedMaterials: returns {returnedAt240} (line 240)");
                }

                return returnedAt240;
            }
        }

        {
            List<PaidMaterial> returnedAt242 = CostOf(entry);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.OwedMaterials:242", RuleLog.StatusSeconds,
                    $"AttachPayment.OwedMaterials: returns {returnedAt242} (line 242)");
            }

            return returnedAt242;
        }
    }

    /// <summary>
    ///     Gives back what was paid for this attachment (see <see cref="OwedMaterials" />) to
    ///     <paramref name="player" />, at their feet, or on the ground at <paramref name="position" /> when there is no
    ///     player. Returns the materials that could NOT be returned because something went wrong while handing them out
    ///     (empty = all done), so the caller can keep them for another attempt instead of losing them.
    /// </summary>
    internal static List<PaidMaterial> Refund(Player player, Vector3 position, ChestAttachment attachment)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.Refund", RuleLog.StatusSeconds,
                $"AttachPayment.Refund(player={player}, position={position}, attachment={attachment})");
        }

        if (attachment == null)
        {
            var returnedAt254 = new List<PaidMaterial>();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.Refund:254", RuleLog.StatusSeconds,
                    $"AttachPayment.Refund: returns {returnedAt254} (line 254)");
            }

            return returnedAt254;
        }

        {
            List<PaidMaterial> returnedAt255 = Give(attachment.Prefab, OwedMaterials(attachment), player, position);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.Refund:255", RuleLog.StatusSeconds,
                    $"AttachPayment.Refund: returns {returnedAt255} (line 255)");
            }

            return returnedAt255;
        }
    }

    /// <summary>
    ///     Hands out materials: at the player's feet, or on the ground at <paramref name="position" /> when
    ///     <paramref name="player" /> is null. A material that failed part-way is tried once more right away. Returns
    ///     what is still outstanding after that. A material whose item no longer exists in the game is logged and not
    ///     reported as outstanding, because trying again can never succeed. Never throws.
    /// </summary>
    internal static List<PaidMaterial> Give(string label, IList<PaidMaterial> owed, Player player, Vector3 position)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.Give", RuleLog.StatusSeconds,
                $"AttachPayment.Give(label={label}, owed={owed}, player={player}, position={position})");
        }

        List<PaidMaterial> outstanding = HandOut(label, owed, player, position);
        if (outstanding.Count > 0)
        {
            outstanding = HandOut(label, outstanding, player, position); // one more try for transient failures
        }

        {
            List<PaidMaterial> returnedAt270 = outstanding;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.Give:270", RuleLog.StatusSeconds,
                    $"AttachPayment.Give: returns {returnedAt270} (line 270)");
            }

            return returnedAt270;
        }
    }

    internal static List<PaidMaterial> HandOut(string label, IList<PaidMaterial> materials, Player player,
        Vector3 position)
    {
        var outstanding = new List<PaidMaterial>();
        if (materials == null)
        {
            List<PaidMaterial> returnedAt276 = outstanding;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.HandOut:276", RuleLog.StatusSeconds,
                    $"AttachPayment.HandOut: returns {returnedAt276} (line 276)");
            }

            return returnedAt276;
        }

        foreach (PaidMaterial material in materials)
        {
            if (string.IsNullOrEmpty(material.Prefab) || material.Amount <= 0)
            {
                continue;
            }

            GameObject prefab = null;
            try
            {
                prefab = ResolveItemPrefab(material.Prefab);
            }
            catch (Exception e)
            {
                // could not even look it up: that can be temporary, so keep it outstanding
                ModLog.Warn($"Refunding '{label}': looking up '{material.Prefab}' failed: {e.Message}");
                outstanding.Add(material);
                continue;
            }

            if (prefab == null)
            {
                ModLog.Warn(
                    $"Refunding '{label}': the paid material '{material.Prefab}' no longer " +
                    $"exists, {material.Amount}x could not be returned.");
                continue;
            }

            int given = SpawnDrop(label, player, position, prefab, material.Amount);
            if (given < material.Amount)
            {
                outstanding.Add(new PaidMaterial(material.Prefab, material.Amount - given));
            }
        }

        {
            List<PaidMaterial> returnedAt303 = outstanding;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.HandOut:303", RuleLog.StatusSeconds,
                    $"AttachPayment.HandOut: returns {returnedAt303} (line 303)");
            }

            return returnedAt303;
        }
    }

    /// <summary>
    ///     Finds the item prefab for a stored material name. Only real items are returned, never other prefabs.
    /// </summary>
    internal static GameObject ResolveItemPrefab(string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.ResolveItemPrefab", RuleLog.StatusSeconds,
                $"AttachPayment.ResolveItemPrefab(name={name})");
        }

        GameObject prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(name) : null;
        if (prefab == null)
        {
            prefab = AttachCatalog.ResolvePrefab(name);
        }

        {
            GameObject returnedAt312 = prefab != null && prefab.GetComponent<ItemDrop>() != null ? prefab : null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.ResolveItemPrefab:312", RuleLog.StatusSeconds,
                    $"AttachPayment.ResolveItemPrefab: returns {returnedAt312} (line 312)");
            }

            return returnedAt312;
        }
    }

    /// <summary>How many of the item fit in one stack (at least 1).</summary>
    private static int MaxStack(GameObject prefab)
    {
        ItemDrop probe = prefab.GetComponent<ItemDrop>();
        bool known = probe != null && probe.m_itemData != null && probe.m_itemData.m_shared != null;
        int maxStack = known ? Mathf.Max(1, probe.m_itemData.m_shared.m_maxStackSize) : 1;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.MaxStack", RuleLog.StatusSeconds,
                $"AttachPayment.MaxStack: returns {maxStack} for {prefab.name} (item data {known})");
        }

        return maxStack;
    }

    /// <summary>
    ///     In front of the player at chest height, or (no player) just above <paramref name="center" /> with a little
    ///     spread so stacks don't overlap.
    /// </summary>
    private static Vector3 DropPosition(Player player, Vector3 center)
    {
        Vector3 pos = player != null
            ? player.transform.position + player.transform.forward * DropForward + Vector3.up * DropHeight
            : center + Vector3.up + Random.insideUnitSphere * DropSpread;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPayment.DropPosition", RuleLog.StatusSeconds,
                $"AttachPayment.DropPosition: returns {pos} (player {player != null})");
        }

        return pos;
    }

    /// <summary>
    ///     Spawns up to <paramref name="amount" /> of an item, at the player's feet or (no player) on the ground around
    ///     <paramref name="center" />. Returns how many were really spawned, so a failure part-way is known exactly.
    /// </summary>
    internal static int SpawnDrop(string label, Player player, Vector3 center, GameObject prefab, int amount)
    {
        if (prefab == null || amount <= 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.SpawnDrop:321", RuleLog.StatusSeconds,
                    $"AttachPayment.SpawnDrop: returns 0 (line 321) - inputs (label={label}, player={player}, " +
                    $"center={center}, prefab={prefab}, amount={amount})");
            }

            return 0;
        }

        int spawned = 0;
        try
        {
            int maxStack = MaxStack(prefab);
            int remaining = amount;
            while (remaining > 0)
            {
                int stack = Mathf.Min(remaining, maxStack);
                GameObject go = Object.Instantiate(prefab, DropPosition(player, center), Quaternion.identity);
                remaining -= stack;
                spawned += stack;

                ItemDrop drop = go.GetComponent<ItemDrop>();
                if (drop != null && stack > 1)
                {
                    drop.SetStack(stack);
                }
            }
        }
        catch (Exception e)
        {
            ModLog.Warn($"Refunding '{label}': handing out '{prefab.name}' failed after {spawned} of {amount} " +
                        $"({e.GetType().FullName}: {e.Message}) in AttachPayment.SpawnDrop - the rest stays owed.");
        }

        {
            int returnedAt354 = spawned;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPayment.SpawnDrop:354", RuleLog.StatusSeconds,
                    $"AttachPayment.SpawnDrop: returns {returnedAt354} (line 354)");
            }

            return returnedAt354;
        }
    }
}
