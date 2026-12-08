// ProduceItems.cs - Reads names, icons and requirements of items and pieces for the produce catalog.

using System;
using System.Linq;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Reads names, icons and requirements of items and pieces for the produce catalog.
/// </summary>
internal static class ProduceItems
{
    /// <summary>
    ///     The first real ingredient of a piece (what the game asks for when planting a sapling), and its amount.
    /// </summary>
    internal static GameObject FirstRequirement(Piece piece, out int amount)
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
    internal static string FirstName(string pieceName, string plantName, string fallback)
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
    internal static Sprite FirstIcon(Sprite pieceIcon, GameObject harvest, GameObject cost)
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

    internal static string ItemNameOf(GameObject item)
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

    internal static Sprite IconOf(GameObject item)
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
    internal static bool IsFood(GameObject item)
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

    internal static bool Contains(string text, string part)
    {
        bool found = !string.IsNullOrEmpty(text) && text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Sapling.Contains", RuleLog.StatusSeconds,
                $"Sapling.Contains: returns {found} (text={text}, part={part})");
        }

        return found;
    }
}
