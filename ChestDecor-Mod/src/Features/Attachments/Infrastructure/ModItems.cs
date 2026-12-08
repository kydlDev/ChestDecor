// ModItems.cs - the user's own items (user, 2026-10-26: "if the player has any of my mods installed, have the ...

using System;
using System.Collections.Generic;
using ChestDecor.Bootstrap;
using ChestDecor.Core;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     The user's own items (user, 2026-10-26: "if the player has any of my mods installed, have the items from them
///     show up in the chest decor categories, with a category KY-Items, only visible if any of my mods with items
///     exist"). Since 2.0.0 the list comes from KydlCore's KY-Items registry
///     (<c>KydlCore.Features.Items.Contracts.KyItems</c>: the contributed items / pieces of every "com.kydldev.*" mod,
///     the hammer pieces of the KY-Items build category and what mods registered), so a new mod of the user needs no
///     change here. ChestDecor leaves out its own entries (nothing to attach to itself) and gives the rest the KyItems
///     flag on top of their normal categories (the catalog lists them by rule: always, when they have a model).
/// </summary>
internal static class ModItems
{
    // Stryker disable all : game code (Core's registry holds Unity prefabs) - no unit test can run it; in-game tests
    // CD-05 / CD-06 (TEST_QUALITY.md)
    /// <summary>
    ///     Prefab name -> the user's item / piece, read from Core's registry without ChestDecor's own entries. Expected
    ///     outcome: returns the map (empty when none of the user's mods with items is loaded, or Core has not read the
    ///     game yet).
    /// </summary>
    internal static Dictionary<string, Found> Collect()
    {
        var result = new Dictionary<string, Found>(StringComparer.OrdinalIgnoreCase);
        int own = 0, noPrefab = 0;
        try
        {
            foreach (KyEntry e in KyItems.All)
            {
                if (e == null)
                {
                    continue;
                }

                if (e.PrefabObject == null)
                {
                    noPrefab++;
                    continue;
                }

                if (IsOwnGuid(e.ModGuid))
                {
                    own++;
                    continue;
                }

                if (result.ContainsKey(e.PrefabObject.name))
                {
                    continue;
                }

                result[e.PrefabObject.name] = new Found
                {
                    Prefab = e.PrefabObject,
                    Mod = string.IsNullOrEmpty(e.ModName) ? e.Source : e.ModName,
                    IsPiece = e.Kind == KyKind.Piece
                };
                ModLog.Verbose("ModItems: '" + e.PrefabObject.name + "' (" + e.Kind + ") from " +
                               (e.ModName ?? e.Source));
            }
        }
        catch (Exception ex)
        {
            ModLog.Warn("ModItems: reading the KY-Items registry of KydlCore failed: " + ex.Message);
        }

        ModLog.Verbose("ModItems: " + result.Count + " prefab(s) of the user's other mods (Core registry ready " +
                       KyItems.Ready + ", " + own + " of ChestDecor itself left out, " + noPrefab +
                       " without a prefab)");
        return result;
    }
    // Stryker restore all

    /// Pure rule (unit tested): ChestDecor's own GUID, ignoring case. An empty GUID is not ChestDecor's.
    internal static bool IsOwnGuid(string guid)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Found.IsOwnGuid", RuleLog.StatusSeconds, $"Found.IsOwnGuid(guid={guid})");
        }

        {
            bool returnedAt58 = !string.IsNullOrEmpty(guid) &&
                                string.Equals(guid, Plugin.ModGuid, StringComparison.OrdinalIgnoreCase);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Found.IsOwnGuid:58", RuleLog.StatusSeconds,
                    $"Found.IsOwnGuid: returns {returnedAt58} (line 58)");
            }

            return returnedAt58;
        }
    }

    /// A mod of the user (KydlCore's rule: "com.kydldev.*" ignoring case, a name after the prefix) other than
    /// ChestDecor.
    internal static bool IsUserGuid(string guid)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Found.IsUserGuid(guid={guid})");
        }

        {
            bool returnedAt65 = !IsOwnGuid(guid) && KyItems.IsUserGuid(guid);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Found.IsUserGuid: returns {returnedAt65} (line 65)");
            }

            return returnedAt65;
        }
    }

    /// One of the user's prefabs and the mod it comes from (for the log and the catalog dump).
    internal sealed class Found
    {
        internal bool IsPiece;
        internal string Mod;
        internal GameObject Prefab;
    }
}
