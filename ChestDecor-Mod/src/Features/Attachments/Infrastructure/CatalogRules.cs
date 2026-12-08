// CatalogRules.cs - The rules that put a game item into the catalog categories (name, trader, food, decor, gear).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using UnityEngine;
using static ChestDecor.Features.Attachments.Infrastructure.AttachCatalog;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     The rules that put a game item into the catalog categories (name, trader, food, decor, gear).
/// </summary>
internal static class CatalogRules
{
    /// <summary>
    ///     One of the wiki's "List of valuables": matched on the prefab name or the shown name, completely.
    /// </summary>
    internal static bool IsTraderValuable(GameObject go, ItemDrop.ItemData.SharedData shared)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ItemLookups.IsTraderValuable", RuleLog.StatusSeconds,
                $"CatalogEntries.ItemLookups.IsTraderValuable(go={go}, shared={shared})");
        }

        bool valuable = ValuableNames.Contains(AttachText.Normalize(go.name)) ||
                        ValuableNames.Contains(AttachText.Normalize(AttachText.Localize(shared.m_name, "")));
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ItemLookups.IsTraderValuable:returns", RuleLog.StatusSeconds,
                $"CatalogEntries.ItemLookups.IsTraderValuable: returns {valuable}");
        }

        return valuable;
    }

    /// <summary>An arrow or bolt the player can craft (an enabled recipe at a station that can be built).</summary>
    internal static bool IsCraftableArrowOrBolt(string name, ItemDrop.ItemData.SharedData shared,
        Dictionary<string, Recipe> recipes)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ItemLookups.IsCraftableArrowOrBolt", RuleLog.StatusSeconds,
                $"CatalogEntries.ItemLookups.IsCraftableArrowOrBolt(name={name}, shared={shared}, recipes={recipes})");
        }

        // "Ammo" is what bows and crossbows load. Turret bolts and catapult payloads are AmmoNonEquipable.
        bool craftableAmmo = shared.m_itemType.ToString() == "Ammo" && recipes.ContainsKey(name);
        bool arrowOrBolt = IsArrowOrBoltType(shared.m_ammoType) || IsArrowOrBoltName(name);
        bool result = craftableAmmo && arrowOrBolt;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ItemLookups.IsCraftableArrowOrBolt:returns", RuleLog.StatusSeconds,
                $"CatalogEntries.ItemLookups.IsCraftableArrowOrBolt: returns {result}");
        }

        return result;
    }

    /// <summary>
    ///     Food (it feeds the player) or a prefab whose name contains one of the <see cref="FoodWords" />.
    /// </summary>
    internal static bool IsFood(string name, ItemDrop.ItemData.SharedData shared)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ItemLookups.IsFood", RuleLog.StatusSeconds,
                $"CatalogEntries.ItemLookups.IsFood(name={name}, shared={shared})");
        }

        // "Meadows" in a name (Skeleton_Bow_Meadows) is the biome, not the "mead" drink
        string text = Regex.Replace(name, "meadows", "", RegexOptions.IgnoreCase);
        bool named = FoodWords.Any(word => Contains(text, word));
        bool result = named || HasFoodStats(shared);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ItemLookups.IsFood:returns", RuleLog.StatusSeconds,
                $"CatalogEntries.ItemLookups.IsFood: returns {result}");
        }

        return result;
    }

    /// <summary>A consumable that feeds the player (food, stamina or eitr value above 0).</summary>
    internal static bool HasFoodStats(ItemDrop.ItemData.SharedData shared)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ItemLookups.HasFoodStats", RuleLog.StatusSeconds,
                $"CatalogEntries.ItemLookups.HasFoodStats(shared={shared})");
        }

        bool consumable = shared != null && shared.m_itemType.ToString() == "Consumable";
        bool feeds = consumable && Feeds(shared);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ItemLookups.HasFoodStats:returns", RuleLog.StatusSeconds,
                $"CatalogEntries.ItemLookups.HasFoodStats: returns {feeds} (consumable {consumable})");
        }

        return feeds;
    }

    /// <summary>Trophies (by name, carrion included) and valuables (gems, what traders buy).</summary>
    internal static void NameRules(GameObject go, ItemDrop.ItemData.SharedData shared, CatalogEntries.RuleHits found)
    {
        if (Contains(go.name, "carrion") || Contains(go.name, "trophy"))
        {
            found.Rules |= AttachCategory.Trophy;
        }

        // gems and the items traders buy are valuables, which are listed under Trader together with what traders sell
        if (Contains(go.name, "gem") || IsTraderValuable(go, shared))
        {
            found.Rules |= AttachCategory.Trader;
            found.Sources.Add("valuable");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogRules.NameRules", RuleLog.StatusSeconds,
                $"CatalogRules.NameRules: {go.name} -> {found.Rules}");
        }
    }

    /// <summary>What a trader sells: listed under Trader with its coin price and who sells it.</summary>
    internal static void TraderRules(string name, CatalogEntries.ItemLookups lookups, CatalogEntries.RuleHits found)
    {
        bool priced = lookups.Prices.TryGetValue(name, out int price);
        found.Price = price;
        if (!priced)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogRules.TraderRules:unpriced", RuleLog.StatusSeconds,
                    $"CatalogRules.TraderRules: {name} has no trader price");
            }

            return;
        }

        found.Rules |= AttachCategory.Trader;
        if (lookups.Sellers.TryGetValue(name, out List<string> who))
        {
            found.Sources.Add("sold by " + string.Join("/", who));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogRules.TraderRules", RuleLog.StatusSeconds,
                $"CatalogRules.TraderRules: {name} costs {price} coins, sellers {who?.Count ?? 0}");
        }
    }

    /// <summary>
    ///     Casts and food. A cast (a mold or blank that a cooking station "cooks" into a weapon, armor or other
    ///     non-food item) is listed under Armor or Weapons, never under Food. Food feeds you, has a food word in its
    ///     name (meat, mead, flour), or is an uncooked base food item; a trophy is never food, even when a recipe
    ///     (fishing bait) uses it as an ingredient.
    /// </summary>
    internal static void FoodRules(string name, ItemDrop.ItemData.SharedData shared, CatalogEntries.ItemLookups lookups,
        CatalogEntries.RuleHits found)
    {
        bool isCast = ApplyCast(name, lookups, found);
        bool notFood = (found.Rules & AttachCategory.Trophy) != 0 || isCast;
        if (notFood)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogRules.FoodRules:notFood", RuleLog.StatusSeconds,
                    $"CatalogRules.FoodRules: {name} is never food (cast {isCast}, rules {found.Rules})");
            }

            return;
        }

        string rawFoodWhy = null;
        bool uncookedBase = lookups.RawFood != null && lookups.RawFood.TryGetValue(name, out rawFoodWhy);
        if (uncookedBase || IsFood(name, shared))
        {
            found.Rules |= AttachCategory.Food;
        }

        if (uncookedBase)
        {
            found.Sources.Add("uncooked base food (" + rawFoodWhy + ")");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogRules.FoodRules", RuleLog.StatusSeconds,
                $"CatalogRules.FoodRules: {name} -> {found.Rules} (uncooked base {uncookedBase})");
        }
    }

    /// <summary>
    ///     Adds the category of a cast item (armor, weapon, ...) to the hits. Expected outcome: true when cast.
    /// </summary>
    private static bool ApplyCast(string name, CatalogEntries.ItemLookups lookups, CatalogEntries.RuleHits found)
    {
        CastInfo castInfo = null;
        bool isCast = lookups.CastItems != null && lookups.CastItems.TryGetValue(name, out castInfo);
        if (isCast)
        {
            found.Rules |= castInfo.Category;
            found.Sources.Add("cast item (" + castInfo.Why + ")");
        }

        ModLog.Verbose($"CatalogRules.ApplyCast: returns {isCast} for {name}");
        return isCast;
    }

    /// <summary>Light sources (decor), produce and mob drops.</summary>
    internal static void DecorRules(GameObject go, ItemDrop.ItemData.SharedData shared,
        CatalogEntries.ItemLookups lookups,
        CatalogEntries.RuleHits found)
    {
        // every light source is decor (torches, lanterns, the Dverger Circlet, ...); the ones in HiddenNames are never
        // listed
        if (LightSources.IsLightItem(go, shared, AttachText.Localize(shared.m_name, "")))
        {
            found.Rules |= AttachCategory.Decor;
            found.Sources.Add("light source");
        }

        if (lookups.Produce != null && lookups.Produce.IsProduce(go.name, shared))
        {
            found.Rules |= AttachCategory.Produce;
        }

        if (lookups.MobDrops.TryGetValue(go.name, out List<string> mobs))
        {
            found.Rules |= AttachCategory.Drop;
            found.Sources.Add("dropped by " + AttachText.Shorten(mobs, CatalogEntries.MaxDropNames));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogRules.DecorRules", RuleLog.StatusSeconds,
                $"CatalogRules.DecorRules: {go.name} -> {found.Rules}");
        }
    }

    /// <summary>
    ///     Something that can't be shown (no mesh) can't be attached: left out of every rule. Expected outcome: true
    ///     when a rule matched and the prefab has a model.
    /// </summary>
    internal static bool Qualify(GameObject go, CatalogEntries.RuleHits found)
    {
        if (found.Rules == AttachCategory.None)
        {
            bool matched = found.Rules != AttachCategory.None;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogEntries.ItemLookups.Qualify:noRule", RuleLog.StatusSeconds,
                    $"CatalogEntries.ItemLookups.Qualify: returns {matched}, no rule matched (go={go})");
            }

            return matched;
        }

        bool shown = AttachVisuals.GetModel(go).Valid;
        if (!shown)
        {
            Excluded.Add($"{go.name}: no physical model to show ({found.Rules})");
            found.Rules = AttachCategory.None;
            found.Sources.Clear();
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ItemLookups.Qualify:returns", RuleLog.StatusSeconds,
                $"CatalogEntries.ItemLookups.Qualify: returns {shown} (go={go})");
        }

        return shown;
    }

    /// <summary>Weapons and armor are listed only when the player can craft them (see BuildItemEntry).</summary>
    internal static AttachCategory GearCategory(ItemDrop.ItemData.SharedData shared)
    {
        string type = shared.m_itemType.ToString();
        AttachCategory armor = ArmorTypes.Contains(type) ? AttachCategory.Armor : AttachCategory.None;
        AttachCategory gear = WeaponTypes.Contains(type) ? AttachCategory.Weapon : armor;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogRules.GearCategory", RuleLog.StatusSeconds,
                $"CatalogRules.GearCategory: returns {gear} (item type {type})");
        }

        return gear;
    }

    internal static bool HasShared(ItemDrop drop)
    {
        bool item = drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogRules.HasShared", RuleLog.StatusSeconds,
                $"CatalogRules.HasShared: returns {item} (drop={drop})");
        }

        return item;
    }

    private static bool IsArrowOrBoltType(string ammoType)
    {
        string type = ammoType ?? "";
        bool match = Contains(type, "arrow") || Contains(type, "bolt");
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogRules.IsArrowOrBoltType", RuleLog.StatusSeconds,
                $"CatalogRules.IsArrowOrBoltType: returns {match} (ammo type '{type}')");
        }

        return match;
    }

    private static bool IsArrowOrBoltName(string name)
    {
        bool match = name.StartsWith("Arrow", StringComparison.OrdinalIgnoreCase) ||
                     name.StartsWith("Bolt", StringComparison.OrdinalIgnoreCase);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogRules.IsArrowOrBoltName", RuleLog.StatusSeconds,
                $"CatalogRules.IsArrowOrBoltName: returns {match} (name {name})");
        }

        return match;
    }

    private static bool Feeds(ItemDrop.ItemData.SharedData shared)
    {
        bool feeds = shared.m_food > 0f || shared.m_foodStamina > 0f || shared.m_foodEitr > 0f;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogRules.Feeds", RuleLog.StatusSeconds,
                $"CatalogRules.Feeds: returns {feeds} (food {shared.m_food}, stamina {shared.m_foodStamina}, " +
                $"eitr {shared.m_foodEitr})");
        }

        return feeds;
    }
}
