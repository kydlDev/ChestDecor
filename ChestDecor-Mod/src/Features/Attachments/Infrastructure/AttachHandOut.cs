// AttachHandOut.cs - Hands materials back: to the player when possible, else dropped on the ground at the chest.

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Hands materials back: to the player when possible, else dropped on the ground at the chest.
/// </summary>
internal static class AttachHandOut
{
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
            ModLog.Every("AttachHandOut.Refund", RuleLog.StatusSeconds,
                $"AttachHandOut.Refund(player={player}, position={position}, attachment={attachment})");
        }

        if (attachment == null)
        {
            var returnedAt254 = new List<PaidMaterial>();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachHandOut.Refund:254", RuleLog.StatusSeconds,
                    $"AttachHandOut.Refund: returns {returnedAt254} (line 254)");
            }

            return returnedAt254;
        }

        {
            List<PaidMaterial> returnedAt255 = Give(attachment.Prefab, AttachCostRecord.OwedMaterials(attachment),
                player, position);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachHandOut.Refund:255", RuleLog.StatusSeconds,
                    $"AttachHandOut.Refund: returns {returnedAt255} (line 255)");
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
            ModLog.Every("AttachHandOut.Give", RuleLog.StatusSeconds,
                $"AttachHandOut.Give(label={label}, owed={owed}, player={player}, position={position})");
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
                ModLog.Every("AttachHandOut.Give:270", RuleLog.StatusSeconds,
                    $"AttachHandOut.Give: returns {returnedAt270} (line 270)");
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
                ModLog.Every("AttachHandOut.HandOut:276", RuleLog.StatusSeconds,
                    $"AttachHandOut.HandOut: returns {returnedAt276} (line 276)");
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
                ModLog.Every("AttachHandOut.HandOut:303", RuleLog.StatusSeconds,
                    $"AttachHandOut.HandOut: returns {returnedAt303} (line 303)");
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
            ModLog.Every("AttachHandOut.ResolveItemPrefab", RuleLog.StatusSeconds,
                $"AttachHandOut.ResolveItemPrefab(name={name})");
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
                ModLog.Every("AttachHandOut.ResolveItemPrefab:312", RuleLog.StatusSeconds,
                    $"AttachHandOut.ResolveItemPrefab: returns {returnedAt312} (line 312)");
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
            ModLog.Every("AttachHandOut.MaxStack", RuleLog.StatusSeconds,
                $"AttachHandOut.MaxStack: returns {maxStack} for {prefab.name} (item data {known})");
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
            ? player.transform.position + player.transform.forward * AttachPayment.DropForward +
              Vector3.up * AttachPayment.DropHeight
            : center + Vector3.up + Random.insideUnitSphere * AttachPayment.DropSpread;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachHandOut.DropPosition", RuleLog.StatusSeconds,
                $"AttachHandOut.DropPosition: returns {pos} (player {player != null})");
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
                ModLog.Every("AttachHandOut.SpawnDrop:321", RuleLog.StatusSeconds,
                    $"AttachHandOut.SpawnDrop: returns 0 (line 321) - inputs (label={label}, player={player}, " +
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
                        $"({e.GetType().FullName}: {e.Message}) in AttachHandOut.SpawnDrop - the rest stays owed.");
        }

        {
            int returnedAt354 = spawned;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachHandOut.SpawnDrop:354", RuleLog.StatusSeconds,
                    $"AttachHandOut.SpawnDrop: returns {returnedAt354} (line 354)");
            }

            return returnedAt354;
        }
    }
}
