// CatalogEntries.cs - part of the attachment catalog: turns a prefab into an AttachEntry (inclusion rules, entries).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using UnityEngine;
using static ChestDecor.Features.Attachments.Infrastructure.AttachCatalog;
using static ChestDecor.Features.Attachments.Infrastructure.CatalogSources;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Part of the attachment catalog (split from AttachCatalog, class-size rule): turns a prefab into an AttachEntry -
///     the inclusion rules (trophy, trader, ammo, food, light, produce, drop), item / piece / plant entries, the Extra
///     Decorative Prefabs and the KY-Items.
/// </summary>
internal static class CatalogEntries
{
    /// <summary>How many mob names the "dropped by" source text shows before it shortens the list.</summary>
    private const int MaxDropNames = 8;

    private static readonly char[] ExtraSeparators = { ',', ';' };

    internal static AttachEntry MakeItemEntry(GameObject go, ItemLookups lookups)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.MakeItemEntry", RuleLog.StatusSeconds,
                $"ItemLookups.MakeItemEntry(go={go}, lookups={lookups})");
        }

        ItemDrop drop = go == null ? null : go.GetComponent<ItemDrop>();
        if (!HasShared(drop))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.MakeItemEntry:noItem", RuleLog.StatusSeconds,
                    $"ItemLookups.MakeItemEntry: returns null, not an item (go={go})");
            }

            return null;
        }

        ItemDrop.ItemData.SharedData shared = drop.m_itemData.m_shared;
        var found = new RuleHits();
        NameRules(go, shared, found);
        TraderRules(go.name, lookups, found);
        if (IsCraftableArrowOrBolt(go.name, shared, lookups.Recipes))
        {
            found.Rules |= AttachCategory.Ammo;
        }

        FoodRules(go.name, shared, lookups, found);
        DecorRules(go, shared, lookups, found);
        bool qualified = Qualify(go, found);
        AttachCategory cats = GearCategory(shared) | found.Rules;
        if (cats == AttachCategory.None)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.MakeItemEntry:noRule", RuleLog.StatusSeconds,
                    $"ItemLookups.MakeItemEntry: returns null, no rule matched (go={go})");
            }

            return null;
        }

        AttachEntry entry = BuildItemEntry(go, drop, cats, found.Price, lookups.Recipes, qualified);
        entry.Sources = string.Join("; ", found.Sources);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.MakeItemEntry:returns", RuleLog.StatusSeconds,
                $"ItemLookups.MakeItemEntry: returns {entry}");
        }

        return entry;
    }

    internal static AttachEntry BuildItemEntry(GameObject go, ItemDrop drop, AttachCategory cats, int price,
        Dictionary<string, Recipe> recipes, bool qualified)
    {
        ItemDrop.ItemData.SharedData shared = drop.m_itemData.m_shared;
        var entry = new AttachEntry
        {
            Prefab = go.name,
            Object = go,
            Categories = cats,
            SharedName = shared.m_name,
            Icon = shared.m_icons != null && shared.m_icons.Length > 0 ? shared.m_icons[0] : null,
            IsPiece = false,
            CoinPrice = price,
            Qualified = qualified
        };

        recipes.TryGetValue(go.name, out Recipe recipe);

        // A recipe that makes several items at once (20 arrows) would make one attachment cost the whole batch, so for
        // rule-based entries the cost is then the item itself (or coins) instead.
        bool batch = qualified && recipe != null && recipe.m_amount > 1;
        bool crafted = recipe != null && !batch;
        entry.Cost = CostOf(crafted, price);
        entry.Recipe = crafted ? recipe : null;
        entry.Listed = crafted || qualified; // the player can craft it, or a rule lists it
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.BuildItemEntry", RuleLog.StatusSeconds,
                $"CatalogEntries.BuildItemEntry: returns {entry.Prefab} (cost {entry.Cost}, listed {entry.Listed}, " +
                $"batch {batch}, qualified {qualified})");
        }

        return entry;
    }

    // ------------------------------------------------------------------------------------------------ Inclusion rules

    /// <summary>
    ///     One of the wiki's "List of valuables": matched on the prefab name or the shown name, completely.
    /// </summary>
    internal static bool IsTraderValuable(GameObject go, ItemDrop.ItemData.SharedData shared)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.IsTraderValuable", RuleLog.StatusSeconds,
                $"ItemLookups.IsTraderValuable(go={go}, shared={shared})");
        }

        bool valuable = ValuableNames.Contains(Normalize(go.name)) ||
                        ValuableNames.Contains(Normalize(Localize(shared.m_name, "")));
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.IsTraderValuable:returns", RuleLog.StatusSeconds,
                $"ItemLookups.IsTraderValuable: returns {valuable}");
        }

        return valuable;
    }

    /// <summary>An arrow or bolt the player can craft (an enabled recipe at a station that can be built).</summary>
    internal static bool IsCraftableArrowOrBolt(string name, ItemDrop.ItemData.SharedData shared,
        Dictionary<string, Recipe> recipes)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.IsCraftableArrowOrBolt", RuleLog.StatusSeconds,
                $"ItemLookups.IsCraftableArrowOrBolt(name={name}, shared={shared}, recipes={recipes})");
        }

        // "Ammo" is what bows and crossbows load. Turret bolts and catapult payloads are AmmoNonEquipable.
        bool craftableAmmo = shared.m_itemType.ToString() == "Ammo" && recipes.ContainsKey(name);
        bool arrowOrBolt = IsArrowOrBoltType(shared.m_ammoType) || IsArrowOrBoltName(name);
        bool result = craftableAmmo && arrowOrBolt;
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.IsCraftableArrowOrBolt:returns", RuleLog.StatusSeconds,
                $"ItemLookups.IsCraftableArrowOrBolt: returns {result}");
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
            ModLog.Every("ItemLookups.IsFood", RuleLog.StatusSeconds,
                $"ItemLookups.IsFood(name={name}, shared={shared})");
        }

        // "Meadows" in a name (Skeleton_Bow_Meadows) is the biome, not the "mead" drink
        string text = Regex.Replace(name, "meadows", "", RegexOptions.IgnoreCase);
        bool named = FoodWords.Any(word => Contains(text, word));
        bool result = named || HasFoodStats(shared);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.IsFood:returns", RuleLog.StatusSeconds,
                $"ItemLookups.IsFood: returns {result}");
        }

        return result;
    }

    /// <summary>A consumable that feeds the player (food, stamina or eitr value above 0).</summary>
    internal static bool HasFoodStats(ItemDrop.ItemData.SharedData shared)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.HasFoodStats", RuleLog.StatusSeconds,
                $"ItemLookups.HasFoodStats(shared={shared})");
        }

        bool consumable = shared != null && shared.m_itemType.ToString() == "Consumable";
        bool feeds = consumable && Feeds(shared);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.HasFoodStats:returns", RuleLog.StatusSeconds,
                $"ItemLookups.HasFoodStats: returns {feeds} (consumable {consumable})");
        }

        return feeds;
    }

    /// <summary>
    ///     A plant or bush from the produce rules: shown from its own prefab, paid with a seed, a fruit or Wood.
    /// </summary>
    internal static AttachEntry MakePlantEntry(PlantInfo plant)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.MakePlantEntry", RuleLog.StatusSeconds,
                $"ItemLookups.MakePlantEntry(plant={plant})");
        }

        return new AttachEntry
        {
            Prefab = plant.Object.name,
            Object = plant.Object,
            Categories = AttachCategory.Produce,
            SharedName = plant.SharedName,
            Icon = plant.Icon,
            IsPiece = false,
            IsPlant = true,
            Cost = CostKind.Material,
            CostItem = plant.CostItem,
            CostAmount = plant.CostAmount,
            Qualified = true, // listed by rule, never merged with look-alike rows
            Listed = true,
            Sources = plant.Source
        };
    }

    internal static AttachEntry MakePieceEntry(GameObject go, bool listed)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.MakePieceEntry", RuleLog.StatusSeconds,
                $"ItemLookups.MakePieceEntry(go={go}, listed={listed})");
        }

        Piece piece = go.GetComponent<Piece>();
        if (piece == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.MakePieceEntry:noPiece", RuleLog.StatusSeconds,
                    $"ItemLookups.MakePieceEntry: returns null, no Piece (go={go})");
            }

            return null;
        }

        return new AttachEntry
        {
            Prefab = go.name,
            Object = go,
            Categories = AttachCategory.Decor,
            SharedName = piece.m_name,
            Icon = piece.m_icon,
            IsPiece = true,
            Piece = piece,
            Cost = CostKind.Piece,
            Listed = listed
        };
    }

    internal static void AddExtras(List<AttachEntry> entries, Dictionary<string, AttachEntry> byName,
        Dictionary<string, int> prices, Dictionary<string, Recipe> recipes, Dictionary<string, AttachPieceInfo> pieces)
    {
        string text = ModSettings.ExtraDecorPrefabs.Value;
        if (string.IsNullOrWhiteSpace(text))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogEntries.AddExtras:none", RuleLog.StatusSeconds,
                    $"CatalogEntries.AddExtras: nothing to add (Extra Decorative Prefabs = '{text}')");
            }

            return;
        }

        var set = new EntrySet(entries, byName, prices, recipes, pieces);
        foreach (string raw in text.Split(ExtraSeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            string name = raw.Trim();
            if (name.Length > 0)
            {
                AddExtra(name, set);
            }
        }

        ModLog.Verbose($"CatalogEntries: Extra Decorative Prefabs '{text}' - {entries.Count} entr(ies) now");
    }

    /// <summary>
    ///     The user's own items and pieces (see <see cref="ModItems" />): an entry that is already in the list (it
    ///     matched a normal rule) gets the KyItems flag on top; any other one is added with KyItems as its category,
    ///     listed by rule (an item costs its recipe, or the item itself; a piece its build cost). Expected outcome:
    ///     returns how many entries carry the KyItems flag afterwards.
    /// </summary>
    internal static int AddKyItems(List<AttachEntry> entries, Dictionary<string, AttachEntry> byName,
        Dictionary<string, int> prices, Dictionary<string, Recipe> recipes, Dictionary<string, AttachPieceInfo> pieces)
    {
        var set = new EntrySet(entries, byName, prices, recipes, pieces);
        Dictionary<string, ModItems.Found> found = ModItems.Collect();
        int tagged = 0, added = 0;
        foreach (KeyValuePair<string, ModItems.Found> pair in found)
        {
            KyOutcome outcome = AddKyItem(pair.Value, set);
            tagged += outcome == KyOutcome.Tagged ? 1 : 0;
            added += outcome == KyOutcome.Added ? 1 : 0;
        }

        ModLog.Verbose(
            $"CatalogEntries: KY-Items - {tagged} already listed entr(ies) tagged, {added} " +
            $"added, {found.Count - tagged - added} left out");
        return tagged + added;
    }

    // ------------------------------------------------------------------------------------------- Item rule helpers

    /// <summary>Trophies (by name, carrion included) and valuables (gems, what traders buy).</summary>
    private static void NameRules(GameObject go, ItemDrop.ItemData.SharedData shared, RuleHits found)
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
            ModLog.Every("CatalogEntries.NameRules", RuleLog.StatusSeconds,
                $"CatalogEntries.NameRules: {go.name} -> {found.Rules}");
        }
    }

    /// <summary>What a trader sells: listed under Trader with its coin price and who sells it.</summary>
    private static void TraderRules(string name, ItemLookups lookups, RuleHits found)
    {
        bool priced = lookups.Prices.TryGetValue(name, out int price);
        found.Price = price;
        if (!priced)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogEntries.TraderRules:unpriced", RuleLog.StatusSeconds,
                    $"CatalogEntries.TraderRules: {name} has no trader price");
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
            ModLog.Every("CatalogEntries.TraderRules", RuleLog.StatusSeconds,
                $"CatalogEntries.TraderRules: {name} costs {price} coins, sellers {who?.Count ?? 0}");
        }
    }

    /// <summary>
    ///     Casts and food. A cast (a mold or blank that a cooking station "cooks" into a weapon, armor or other
    ///     non-food item) is listed under Armor or Weapons, never under Food. Food feeds you, has a food word in its
    ///     name (meat, mead, flour), or is an uncooked base food item; a trophy is never food, even when a recipe
    ///     (fishing bait) uses it as an ingredient.
    /// </summary>
    private static void FoodRules(string name, ItemDrop.ItemData.SharedData shared, ItemLookups lookups,
        RuleHits found)
    {
        bool isCast = ApplyCast(name, lookups, found);
        bool notFood = (found.Rules & AttachCategory.Trophy) != 0 || isCast;
        if (notFood)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogEntries.FoodRules:notFood", RuleLog.StatusSeconds,
                    $"CatalogEntries.FoodRules: {name} is never food (cast {isCast}, rules {found.Rules})");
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
            ModLog.Every("CatalogEntries.FoodRules", RuleLog.StatusSeconds,
                $"CatalogEntries.FoodRules: {name} -> {found.Rules} (uncooked base {uncookedBase})");
        }
    }

    /// <summary>
    ///     Adds the category of a cast item (armor, weapon, ...) to the hits. Expected outcome: true when cast.
    /// </summary>
    private static bool ApplyCast(string name, ItemLookups lookups, RuleHits found)
    {
        CastInfo castInfo = null;
        bool isCast = lookups.CastItems != null && lookups.CastItems.TryGetValue(name, out castInfo);
        if (isCast)
        {
            found.Rules |= castInfo.Category;
            found.Sources.Add("cast item (" + castInfo.Why + ")");
        }

        ModLog.Verbose($"CatalogEntries.ApplyCast: returns {isCast} for {name}");
        return isCast;
    }

    /// <summary>Light sources (decor), produce and mob drops.</summary>
    private static void DecorRules(GameObject go, ItemDrop.ItemData.SharedData shared, ItemLookups lookups,
        RuleHits found)
    {
        // every light source is decor (torches, lanterns, the Dverger Circlet, ...); the ones in HiddenNames are never
        // listed
        if (LightSources.IsLightItem(go, shared, Localize(shared.m_name, "")))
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
            found.Sources.Add("dropped by " + Shorten(mobs, MaxDropNames));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.DecorRules", RuleLog.StatusSeconds,
                $"CatalogEntries.DecorRules: {go.name} -> {found.Rules}");
        }
    }

    /// <summary>
    ///     Something that can't be shown (no mesh) can't be attached: left out of every rule. Expected outcome: true
    ///     when a rule matched and the prefab has a model.
    /// </summary>
    private static bool Qualify(GameObject go, RuleHits found)
    {
        if (found.Rules == AttachCategory.None)
        {
            bool matched = found.Rules != AttachCategory.None;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.Qualify:noRule", RuleLog.StatusSeconds,
                    $"ItemLookups.Qualify: returns {matched}, no rule matched (go={go})");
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
            ModLog.Every("ItemLookups.Qualify:returns", RuleLog.StatusSeconds,
                $"ItemLookups.Qualify: returns {shown} (go={go})");
        }

        return shown;
    }

    /// <summary>Weapons and armor are listed only when the player can craft them (see BuildItemEntry).</summary>
    private static AttachCategory GearCategory(ItemDrop.ItemData.SharedData shared)
    {
        string type = shared.m_itemType.ToString();
        AttachCategory armor = ArmorTypes.Contains(type) ? AttachCategory.Armor : AttachCategory.None;
        AttachCategory gear = WeaponTypes.Contains(type) ? AttachCategory.Weapon : armor;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.GearCategory", RuleLog.StatusSeconds,
                $"CatalogEntries.GearCategory: returns {gear} (item type {type})");
        }

        return gear;
    }

    private static CostKind CostOf(bool crafted, int price)
    {
        CostKind bought = price > 0 ? CostKind.Coins : CostKind.Item;
        CostKind cost = crafted ? CostKind.Recipe : bought;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.CostOf", RuleLog.StatusSeconds,
                $"CatalogEntries.CostOf: returns {cost} (crafted {crafted}, price {price})");
        }

        return cost;
    }

    private static bool HasShared(ItemDrop drop)
    {
        bool item = drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.HasShared", RuleLog.StatusSeconds,
                $"CatalogEntries.HasShared: returns {item} (drop={drop})");
        }

        return item;
    }

    private static bool IsArrowOrBoltType(string ammoType)
    {
        string type = ammoType ?? "";
        bool match = Contains(type, "arrow") || Contains(type, "bolt");
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.IsArrowOrBoltType", RuleLog.StatusSeconds,
                $"CatalogEntries.IsArrowOrBoltType: returns {match} (ammo type '{type}')");
        }

        return match;
    }

    private static bool IsArrowOrBoltName(string name)
    {
        bool match = name.StartsWith("Arrow", StringComparison.OrdinalIgnoreCase) ||
                     name.StartsWith("Bolt", StringComparison.OrdinalIgnoreCase);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.IsArrowOrBoltName", RuleLog.StatusSeconds,
                $"CatalogEntries.IsArrowOrBoltName: returns {match} (name {name})");
        }

        return match;
    }

    private static bool Feeds(ItemDrop.ItemData.SharedData shared)
    {
        bool feeds = shared.m_food > 0f || shared.m_foodStamina > 0f || shared.m_foodEitr > 0f;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.Feeds", RuleLog.StatusSeconds,
                $"CatalogEntries.Feeds: returns {feeds} (food {shared.m_food}, stamina {shared.m_foodStamina}, " +
                $"eitr {shared.m_foodEitr})");
        }

        return feeds;
    }

    // ------------------------------------------------------------------------------- Extras and KY-Items helpers

    private static void AddExtra(string name, EntrySet set)
    {
        if (set.ByName.TryGetValue(name, out AttachEntry existing))
        {
            existing.Categories |= AttachCategory.Decor;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogEntries.AddExtra:listed", RuleLog.StatusSeconds,
                    $"CatalogEntries.AddExtra: {name} already listed, Decor added ({existing.Categories})");
            }

            return;
        }

        // a piece that is not furniture (so not collected above) but is in a build table
        AttachEntry entry = ExtraPiece(name, set.Pieces) ?? ExtraPrefab(name, set);
        if (entry != null)
        {
            set.Add(entry);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.AddExtra", RuleLog.StatusSeconds,
                $"CatalogEntries.AddExtra: {name} -> {entry?.Prefab ?? "not added"}");
        }
    }

    private static AttachEntry ExtraPiece(string name, Dictionary<string, AttachPieceInfo> pieces)
    {
        bool known = pieces.TryGetValue(name, out AttachPieceInfo info);
        AttachEntry entry = known ? MakePieceEntry(info.Object, info.Listed) : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ExtraPiece", RuleLog.StatusSeconds,
                $"CatalogEntries.ExtraPiece: returns {entry?.Prefab ?? "null"} (in a build table {known})");
        }

        return entry;
    }

    private static AttachEntry ExtraPrefab(string name, EntrySet set)
    {
        GameObject go = ResolvePrefab(name);
        if (go == null)
        {
            ModLog.Warn($"Extra decor prefab '{name}' was not found.");
            return null;
        }

        // a piece that is not in any build table: the player can't build it
        AttachEntry entry = ItemEntry(go, set, AttachCategory.Decor, false) ?? MakePieceEntry(go, false);
        if (entry == null)
        {
            ModLog.Warn($"Extra decor prefab '{name}' is neither an item nor a piece, ignored.");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ExtraPrefab", RuleLog.StatusSeconds,
                $"CatalogEntries.ExtraPrefab: returns {entry?.Prefab ?? "null"} for '{name}'");
        }

        return entry;
    }

    /// <summary>An item entry for a prefab with item data, or null when the prefab is not an item.</summary>
    private static AttachEntry ItemEntry(GameObject go, EntrySet set, AttachCategory cats, bool qualified)
    {
        ItemDrop drop = go.GetComponent<ItemDrop>();
        if (!HasShared(drop))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogEntries.ItemEntry:noItem", RuleLog.StatusSeconds,
                    $"CatalogEntries.ItemEntry: returns null, {go.name} is not an item");
            }

            return null;
        }

        set.Prices.TryGetValue(go.name, out int price);
        AttachEntry entry = BuildItemEntry(go, drop, cats, price, set.Recipes, qualified);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.ItemEntry", RuleLog.StatusSeconds,
                $"CatalogEntries.ItemEntry: returns {entry.Prefab} ({cats}, price {price})");
        }

        return entry;
    }

    private static KyOutcome AddKyItem(ModItems.Found item, EntrySet set)
    {
        GameObject go = item.Prefab;
        string source = "KY-Items (" + item.Mod + ")";
        if (set.ByName.TryGetValue(go.name, out AttachEntry existing))
        {
            TagKyItem(existing, go.name, set.Pieces, source);
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogEntries.AddKyItem:tagged", RuleLog.StatusSeconds,
                    $"CatalogEntries.AddKyItem: {go.name} already listed, tagged ({existing.Categories})");
            }

            return KyOutcome.Tagged;
        }

        if (!AttachVisuals.GetModel(go).Valid)
        {
            Excluded.Add($"{go.name}: KY-Items from {item.Mod}, but no physical model to show");
            ModLog.Verbose($"CatalogEntries.AddKyItem: {go.name} from {item.Mod} left out, no physical model");
            return KyOutcome.LeftOut;
        }

        AttachEntry entry = ItemEntry(go, set, AttachCategory.KyItems, true) ?? KyPieceEntry(go, set.Pieces);
        if (entry == null)
        {
            Excluded.Add($"{go.name}: KY-Items from {item.Mod}, but neither an item nor a piece");
            ModLog.Verbose($"CatalogEntries.AddKyItem: {go.name} from {item.Mod} left out, neither item nor piece");
            return KyOutcome.LeftOut;
        }

        entry.Sources = source;
        set.Add(entry);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.AddKyItem:added", RuleLog.StatusSeconds,
                $"CatalogEntries.AddKyItem: {go.name} added (cost {entry.Cost}, listed {entry.Listed})");
        }

        return KyOutcome.Added;
    }

    /// <summary>
    ///     An entry a normal rule already listed gets the KyItems flag on top: asked for by mod, so always listed (a
    ///     piece only when its build table lists it) and never merged with a look-alike row.
    /// </summary>
    private static void TagKyItem(AttachEntry existing, string name, Dictionary<string, AttachPieceInfo> pieces,
        string source)
    {
        existing.Categories |= AttachCategory.KyItems;
        existing.Qualified = true;
        pieces.TryGetValue(name, out AttachPieceInfo known);
        bool buildable = known != null && known.Listed;
        existing.Listed |= !existing.IsPiece || buildable;
        existing.Sources = Join(existing.Sources, source);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.TagKyItem", RuleLog.StatusSeconds,
                $"CatalogEntries.TagKyItem: {name} listed {existing.Listed} (piece {existing.IsPiece}, " +
                $"buildable {buildable})");
        }
    }

    /// <summary>A KY-Items piece: listed when its build table lists it, or when it has a build cost.</summary>
    private static AttachEntry KyPieceEntry(GameObject go, Dictionary<string, AttachPieceInfo> pieces)
    {
        Piece piece = go.GetComponent<Piece>();
        if (piece == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogEntries.KyPieceEntry:noPiece", RuleLog.StatusSeconds,
                    $"CatalogEntries.KyPieceEntry: returns null, {go.name} has no Piece");
            }

            return null;
        }

        bool known = pieces.TryGetValue(go.name, out AttachPieceInfo info);
        bool listed = known ? info.Listed : HasIngredients(piece.m_resources);
        AttachEntry entry = MakePieceEntry(go, listed);
        entry.Categories = AttachCategory.KyItems;
        entry.Qualified = true;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.KyPieceEntry", RuleLog.StatusSeconds,
                $"CatalogEntries.KyPieceEntry: returns {go.name} (listed {listed}, in a build table {known})");
        }

        return entry;
    }

    private static string Join(string a, string b)
    {
        string result = string.IsNullOrEmpty(a) ? b : a + "; " + b;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.Join:returns", RuleLog.StatusSeconds,
                $"CatalogEntries.Join: returns {result}");
        }

        return result;
    }

    private enum KyOutcome
    {
        Tagged,
        Added,
        LeftOut
    }

    /// <summary>
    ///     What the item rules found for one prefab: the categories, the source texts and the coin price.
    /// </summary>
    private sealed class RuleHits
    {
        internal readonly List<string> Sources = new();
        internal int Price;
        internal AttachCategory Rules;
    }

    /// <summary>The list being built and the tables the extras and KY-Items read.</summary>
    private sealed class EntrySet
    {
        internal readonly Dictionary<string, AttachEntry> ByName;
        internal readonly List<AttachEntry> Entries;
        internal readonly Dictionary<string, AttachPieceInfo> Pieces;
        internal readonly Dictionary<string, int> Prices;
        internal readonly Dictionary<string, Recipe> Recipes;

        internal EntrySet(List<AttachEntry> entries, Dictionary<string, AttachEntry> byName,
            Dictionary<string, int> prices, Dictionary<string, Recipe> recipes,
            Dictionary<string, AttachPieceInfo> pieces)
        {
            Entries = entries;
            ByName = byName;
            Prices = prices;
            Recipes = recipes;
            Pieces = pieces;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogEntries.EntrySet", RuleLog.StatusSeconds,
                    $"CatalogEntries.EntrySet: {entries.Count} entries, {pieces.Count} build-table pieces");
            }
        }

        internal void Add(AttachEntry entry)
        {
            Entries.Add(entry);
            ByName[entry.Prefab] = entry;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogEntries.EntrySet.Add", RuleLog.StatusSeconds,
                    $"CatalogEntries.EntrySet.Add: {entry.Prefab} ({entry.Categories}), {Entries.Count} entries");
            }
        }
    }

    /// <summary>The lookup tables the item rules read (built once per catalog build).</summary>
    internal sealed class ItemLookups
    {
        internal Dictionary<string, CastInfo> CastItems;
        internal NameLists MobDrops;
        internal Dictionary<string, int> Prices;
        internal ProduceInfo Produce;
        internal Dictionary<string, string> RawFood;
        internal Dictionary<string, Recipe> Recipes;
        internal NameLists Sellers;
    }
}
