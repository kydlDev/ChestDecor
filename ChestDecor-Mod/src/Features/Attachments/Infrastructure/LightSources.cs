// LightSources.cs - decides what counts as a light source, for the Decor filter

using System;
using System.Collections.Generic;
using System.Linq;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Decides what counts as a light source, for the Decor filter. A light source is found three ways, so vanilla and
///     modded light sources are both caught:
///     * by name: the shown names on the Valheim Wiki's "Light source" page (matched completely), and any
///     prefab / shown name that contains torch, lantern, brazier or sconce;
///     * by what it is made of: it has a Fireplace (campfire, fire pit, braziers, sconces, torches, ...) or a point /
///     spot Light somewhere in its prefab. Lights that only switch on with fuel are switched off in the prefab, so
///     switched-off ones count too;
///     * for items: a held or worn item with a Light in its model (torches, lanterns, the Wisp Torch, the Dverger
///     Circlet, ...). Only held / worn item types are checked this way, otherwise every glowing material (Surtling
///     Core, ...) would count. Machines that merely glow while they work are never light pieces (crafting stations,
///     smelters, cooking stations, portals, wards, doors, beds, containers, ships, carts, turrets, ...).
/// </summary>
internal static class LightSources
{
    // Shown names from the Valheim Wiki "Light source" page. Compared with everything but letters and digits removed,
    // and they must match completely.
    private static readonly string[] WikiNames =
    {
        "Blue Standing Brazier", "Dverger Circlet", "Dvergr Pole Lantern", "Dvergr Wall Lantern", "Hanging Brazier",
        "Hooded Lantern", "Jack-O-Turnip", "Lava Lantern", "Salvaged Lantern", "Snow Lantern", "Standing Brazier",
        "Standing Iron Torch", "Standing Wood Torch", "Torch", "Wisp Torch"
    };

    // Words that make a prefab name or a shown name a light source (already without spaces and symbols).
    private static readonly string[] NameWords = { "torch", "lantern", "brazier", "sconce" };

    // ItemType names (matched as text, like the rest of the catalog) of items that are held or worn and so can carry a
    // light: the torch type, tools, utility items (Wisp Torch), helmets, capes and trinkets.
    private static readonly HashSet<string> CarriedTypes = new()
    {
        "Torch", "Tool", "Utility", "Helmet", "Shoulder", "Trinket"
    };

    private static HashSet<string> _wikiTokens;

    /// <summary>Parts of things that glow while they work but are not light sources (and containers).</summary>
    private static readonly Type[] MachineTypes =
    {
        typeof(CraftingStation), typeof(Smelter), typeof(CookingStation), typeof(Fermenter), typeof(Beehive),
        typeof(TeleportWorld), typeof(PrivateArea), typeof(Incinerator), typeof(Turret), typeof(Door), typeof(Bed),
        typeof(Container), typeof(Ship), typeof(Vagon)
    };

    /// <summary>
    ///     True for an item (an ItemDrop prefab) that is a light source. <paramref name="shownName" /> is its localised
    ///     name.
    /// </summary>
    internal static bool IsLightItem(GameObject item, ItemDrop.ItemData.SharedData shared, string shownName)
    {
        string type = shared != null ? shared.m_itemType.ToString() : "";
        // the torch item type is only ever used for torches
        bool known = item != null && shared != null;
        bool light = known && (NameIsLight(item.name, shownName) || type == "Torch" || CarriedLight(item, type));
        if (RuleLog.IsOn())
        {
            ModLog.Every("LightSources.IsLightItem", RuleLog.StatusSeconds,
                $"LightSources.IsLightItem: returns {light} - item {item}, type {type}, shown '{shownName}'");
        }

        return light;
    }

    /// <summary>True for an item of a carried type (a lantern, ...) that has a light of its own.</summary>
    private static bool CarriedLight(GameObject item, string type)
    {
        bool light = CarriedTypes.Contains(type) && HasLight(item);
        if (RuleLog.IsOn())
        {
            ModLog.Every("LightSources.CarriedLight", RuleLog.StatusSeconds,
                $"LightSources.CarriedLight: returns {light} - {item.name}, type {type}");
        }

        return light;
    }

    /// <summary>
    ///     True for a hammer piece that is a light source. <paramref name="shownName" /> is its localised name.
    /// </summary>
    internal static bool IsLightPiece(GameObject piece, string shownName)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("LightSources.IsLightPiece", RuleLog.StatusSeconds,
                $"LightSources.IsLightPiece(piece={piece}, shownName={shownName})");
        }

        if (piece == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("LightSources.IsLightPiece:69", RuleLog.StatusSeconds,
                    $"LightSources.IsLightPiece: returns false (line 69) - inputs (piece={piece}, " +
                    $"shownName={shownName})");
            }

            return false;
        }

        bool gives = NameIsLight(piece.name, shownName) ||
                     piece.GetComponentInChildren<Fireplace>(true) != null ||
                     HasLight(piece);
        {
            bool returnedAt74 = gives && !IsMachine(piece);
            if (RuleLog.IsOn())
            {
                ModLog.Every("LightSources.IsLightPiece:74", RuleLog.StatusSeconds,
                    $"LightSources.IsLightPiece: returns {returnedAt74} (line 74)");
            }

            return returnedAt74;
        }
    }

    /// <summary>True when the prefab (switched on or off) has a point or spot light that reaches somewhere.</summary>
    private static bool HasLight(GameObject go)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("LightSources.HasLight", RuleLog.StatusSeconds, $"LightSources.HasLight(go={go})");
        }

        foreach (Light light in go.GetComponentsInChildren<Light>(true))
        {
            if (light == null)
            {
                continue;
            }

            if (light.type != LightType.Point && light.type != LightType.Spot)
            {
                continue;
            }

            if (light.range > 0f)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("LightSources.HasLight:85", RuleLog.StatusSeconds,
                        $"LightSources.HasLight: returns true (line 85) - inputs (go={go})");
                }

                return true;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("LightSources.HasLight:87", RuleLog.StatusSeconds,
                    $"LightSources.HasLight: returns false (line 87) - inputs (go={go})");
            }

            return false;
        }
    }

    /// <summary>
    ///     Things that glow while they work but are not light sources (and containers, which are never attached).
    /// </summary>
    private static bool IsMachine(GameObject go)
    {
        Type machine = MachineTypes.FirstOrDefault(t => go.GetComponentInChildren(t, true) != null);
        if (RuleLog.IsOn())
        {
            ModLog.Every("LightSources.IsMachine", RuleLog.StatusSeconds,
                $"LightSources.IsMachine: returns {machine != null} - {go.name} " +
                $"has {machine?.Name ?? "no machine part"}");
        }

        return machine != null;
    }

    private static bool NameIsLight(string prefabName, string shownName)
    {
        _wikiTokens ??= new HashSet<string>(WikiNames.Select(AttachCatalog.Normalize));
        string prefab = AttachCatalog.Normalize(prefabName);
        string shown = AttachCatalog.Normalize(shownName);
        bool wiki = IsWikiName(shown) || IsWikiName(prefab);
        bool light = wiki || NameWords.Any(word => prefab.Contains(word) || shown.Contains(word));
        if (RuleLog.IsOn())
        {
            ModLog.Every("LightSources.NameIsLight", RuleLog.StatusSeconds,
                $"LightSources.NameIsLight: returns {light} - prefab '{prefabName}', shown '{shownName}', wiki {wiki}");
        }

        return light;
    }

    /// <summary>True for a (normalised) name the wiki lists as a light source.</summary>
    private static bool IsWikiName(string name)
    {
        bool wiki = name.Length > 0 && _wikiTokens.Contains(name);
        if (RuleLog.IsOn())
        {
            ModLog.Every("LightSources.IsWikiName", RuleLog.StatusSeconds,
                $"LightSources.IsWikiName: returns {wiki} for '{name}'");
        }

        return wiki;
    }
}
