// CatalogEntries.cs - part of the attachment catalog: turns a prefab into an AttachEntry (inclusion rules, entries).

using System.Collections.Generic;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Part of the attachment catalog (split from AttachCatalog, class-size rule): turns a prefab into an AttachEntry -
///     the inclusion rules (trophy, trader, ammo, food, light, produce, drop), item / piece / plant entries, the Extra
///     Decorative Prefabs and the KY-Items.
/// </summary>
internal static class CatalogEntries
{
    /// <summary>How many mob names the "dropped by" source text shows before it shortens the list.</summary>
    internal const int MaxDropNames = 8;

    internal static readonly char[] ExtraSeparators = { ',', ';' };

    internal static AttachEntry MakeItemEntry(GameObject go, ItemLookups lookups)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.MakeItemEntry", RuleLog.StatusSeconds,
                $"ItemLookups.MakeItemEntry(go={go}, lookups={lookups})");
        }

        ItemDrop drop = go == null ? null : go.GetComponent<ItemDrop>();
        if (!CatalogRules.HasShared(drop))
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
        CatalogRules.NameRules(go, shared, found);
        CatalogRules.TraderRules(go.name, lookups, found);
        if (CatalogRules.IsCraftableArrowOrBolt(go.name, shared, lookups.Recipes))
        {
            found.Rules |= AttachCategory.Ammo;
        }

        CatalogRules.FoodRules(go.name, shared, lookups, found);
        CatalogRules.DecorRules(go, shared, lookups, found);
        bool qualified = CatalogRules.Qualify(go, found);
        AttachCategory cats = CatalogRules.GearCategory(shared) | found.Rules;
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

    // ------------------------------------------------------------------------------------------- Item rule helpers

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

    // ------------------------------------------------------------------------------- Extras and KY-Items helpers

    /// <summary>An item entry for a prefab with item data, or null when the prefab is not an item.</summary>
    internal static AttachEntry ItemEntry(GameObject go, EntrySet set, AttachCategory cats, bool qualified)
    {
        ItemDrop drop = go.GetComponent<ItemDrop>();
        if (!CatalogRules.HasShared(drop))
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

    internal enum KyOutcome
    {
        Tagged,
        Added,
        LeftOut
    }

    /// <summary>
    ///     What the item rules found for one prefab: the categories, the source texts and the coin price.
    /// </summary>
    internal sealed class RuleHits
    {
        internal readonly List<string> Sources = new();
        internal int Price;
        internal AttachCategory Rules;
    }

    /// <summary>The list being built and the tables the extras and KY-Items read.</summary>
    internal sealed class EntrySet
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
