// CatalogEntries.cs - part of the attachment catalog (split from AttachCatalog, class-size rule): turns a prefab ...

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;
using static ChestDecor.AttachCatalog;
using static ChestDecor.CatalogSources;

namespace ChestDecor;

/// <summary>
///     Part of the attachment catalog (split from AttachCatalog, class-size rule): turns a prefab into an AttachEntry -
///     the inclusion rules (trophy, trader, ammo, food, light, produce, drop), item / piece / plant entries, the Extra
///     Decorative Prefabs and the KY-Items.
/// </summary>
internal static class CatalogEntries
{
    internal static AttachEntry MakeItemEntry(GameObject go, ItemLookups lookups)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.MakeItemEntry", RuleLog.StatusSeconds,
                $"ItemLookups.MakeItemEntry(go={go}, lookups={lookups})");
        }

        if (go == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.MakeItemEntry:36", RuleLog.StatusSeconds,
                    $"ItemLookups.MakeItemEntry: returns null (line 36) - inputs (go={go}, lookups={lookups})");
            }

            return null;
        }

        Dictionary<string, int> prices = lookups.Prices;
        Dictionary<string, Recipe> recipes = lookups.Recipes;
        Dictionary<string, List<string>> mobDrops = lookups.MobDrops;
        Dictionary<string, List<string>> sellers = lookups.Sellers;
        ProduceInfo produce = lookups.Produce;
        Dictionary<string, string> rawFood = lookups.RawFood;
        Dictionary<string, CastInfo> castItems = lookups.CastItems;

        ItemDrop drop = go.GetComponent<ItemDrop>();
        if (drop == null || drop.m_itemData == null || drop.m_itemData.m_shared == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.MakeItemEntry:46", RuleLog.StatusSeconds,
                    $"ItemLookups.MakeItemEntry: returns null (line 46) - inputs (go={go}, lookups={lookups})");
            }

            return null;
        }

        ItemDrop.ItemData.SharedData shared = drop.m_itemData.m_shared;
        AttachCategory cats = AttachCategory.None;

        // Weapons and armor are listed only when the player can craft them (see BuildItemEntry).
        string type = shared.m_itemType.ToString();
        if (WeaponTypes.Contains(type))
        {
            cats |= AttachCategory.Weapon;
        }
        else if (ArmorTypes.Contains(type))
        {
            cats |= AttachCategory.Armor;
        }

        // The inclusion rules: items that are listed whether or not they have a recipe.
        AttachCategory rules = AttachCategory.None;
        var sources = new List<string>();

        if (Contains(go.name, "carrion"))
        {
            rules |= AttachCategory.Trophy;
        }

        if (Contains(go.name, "trophy"))
        {
            rules |= AttachCategory.Trophy;
        }

        // gems and the items traders buy are valuables, which are listed under Trader together with what traders sell
        if (Contains(go.name, "gem") || IsTraderValuable(go, shared))
        {
            rules |= AttachCategory.Trader;
            sources.Add("valuable");
        }

        int price = 0;
        if (prices.TryGetValue(go.name, out price))
        {
            rules |= AttachCategory.Trader;
            if (sellers.TryGetValue(go.name, out List<string> who))
            {
                sources.Add("sold by " + string.Join("/", who));
            }
        }

        if (IsCraftableArrowOrBolt(go.name, shared, recipes))
        {
            rules |= AttachCategory.Ammo;
        }

        // food: it feeds you, has a food word in its name (meat, mead, flour), or is an uncooked base food item A
        // trophy is never food, even when a recipe (fishing bait) uses it as an ingredient.
        string rawFoodWhy = null;
        bool isTrophy = (rules & AttachCategory.Trophy) != 0;

        // A cast (a mold or blank that a cooking station "cooks" into a weapon, armor or other non-food item) is listed
        // under Armor or Weapons, never under Food.
        CastInfo castInfo = null;
        bool isCast = castItems != null && castItems.TryGetValue(go.name, out castInfo);
        if (isCast)
        {
            rules |= castInfo.Category;
            sources.Add("cast item (" + castInfo.Why + ")");
        }

        bool notFood = isTrophy || isCast;
        bool uncookedBase = !notFood && rawFood != null && rawFood.TryGetValue(go.name, out rawFoodWhy);
        if (!notFood && (uncookedBase || IsFood(go.name, shared)))
        {
            rules |= AttachCategory.Food;
        }

        if (uncookedBase)
        {
            sources.Add("uncooked base food (" + rawFoodWhy + ")");
        }

        // every light source is decor (torches, lanterns, the Dverger Circlet, ...); the ones in HiddenNames are never
        // listed
        if (LightSources.IsLightItem(go, shared, Localize(shared.m_name, "")))
        {
            rules |= AttachCategory.Decor;
            sources.Add("light source");
        }

        if (produce != null && produce.IsProduce(go.name, shared))
        {
            rules |= AttachCategory.Produce;
        }

        if (mobDrops.TryGetValue(go.name, out List<string> mobs))
        {
            rules |= AttachCategory.Drop;
            sources.Add("dropped by " + Shorten(mobs, 8));
        }

        // Something that can't be shown (no mesh) can't be attached: left out of every rule.
        bool qualified = false;
        if (rules != AttachCategory.None)
        {
            if (AttachVisuals.GetModel(go).Valid)
            {
                qualified = true;
            }
            else
            {
                Excluded.Add($"{go.name}: no physical model to show ({rules})");
                rules = AttachCategory.None;
                sources.Clear();
            }
        }

        cats |= rules;
        if (cats == AttachCategory.None)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.MakeItemEntry:128", RuleLog.StatusSeconds,
                    $"ItemLookups.MakeItemEntry: returns null (line 128) - inputs (go={go}, lookups={lookups})");
            }

            return null;
        }

        AttachEntry entry = BuildItemEntry(go, drop, cats, price, recipes, qualified);
        entry.Sources = string.Join("; ", sources);
        {
            AttachEntry returnedAt132 = entry;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.MakeItemEntry:132", RuleLog.StatusSeconds,
                    $"ItemLookups.MakeItemEntry: returns {returnedAt132} (line 132)");
            }

            return returnedAt132;
        }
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

        if (recipe != null && !batch)
        {
            entry.Recipe = recipe;
            entry.Cost = CostKind.Recipe;
            entry.Listed = true; // the player can craft it
        }
        else if (price > 0)
        {
            entry.Cost = CostKind.Coins;
        }
        else
        {
            entry.Cost = CostKind.Item;
        }

        if (qualified)
        {
            entry.Listed = true;
        }

        return entry;
    }

    // ------------------------------------------------------------------------------------------------ Inclusion rules
    // ------------------------------------------------------------------------------------------------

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

        if (ValuableNames.Contains(Normalize(go.name)))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.IsTraderValuable:184", RuleLog.StatusSeconds,
                    $"ItemLookups.IsTraderValuable: returns true (line 184) - inputs (go={go}, shared={shared})");
            }

            return true;
        }

        {
            bool returnedAt185 = ValuableNames.Contains(Normalize(Localize(shared.m_name, "")));
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.IsTraderValuable:185", RuleLog.StatusSeconds,
                    $"ItemLookups.IsTraderValuable: returns {returnedAt185} (line 185)");
            }

            return returnedAt185;
        }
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
        if (shared.m_itemType.ToString() != "Ammo")
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.IsCraftableArrowOrBolt:193", RuleLog.StatusSeconds,
                    $"ItemLookups.IsCraftableArrowOrBolt: returns false (line 193) - inputs (name={name}, " +
                    $"shared={shared}, recipes={recipes})");
            }

            return false;
        }

        if (!recipes.ContainsKey(name))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.IsCraftableArrowOrBolt:194", RuleLog.StatusSeconds,
                    $"ItemLookups.IsCraftableArrowOrBolt: returns false (line 194) - inputs (name={name}, " +
                    $"shared={shared}, recipes={recipes})");
            }

            return false;
        }

        string ammoType = shared.m_ammoType ?? "";
        if (Contains(ammoType, "arrow") || Contains(ammoType, "bolt"))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.IsCraftableArrowOrBolt:197", RuleLog.StatusSeconds,
                    $"ItemLookups.IsCraftableArrowOrBolt: returns true (line 197) - inputs (name={name}, " +
                    $"shared={shared}, recipes={recipes})");
            }

            return true;
        }

        {
            bool returnedAt198 = name.StartsWith("Arrow", StringComparison.OrdinalIgnoreCase) ||
                                 name.StartsWith("Bolt", StringComparison.OrdinalIgnoreCase);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.IsCraftableArrowOrBolt:198", RuleLog.StatusSeconds,
                    $"ItemLookups.IsCraftableArrowOrBolt: returns {returnedAt198} (line 198)");
            }

            return returnedAt198;
        }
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
        foreach (string word in FoodWords)
        {
            if (Contains(text, word))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("ItemLookups.IsFood:208", RuleLog.StatusSeconds,
                        $"ItemLookups.IsFood: returns true (line 208) - inputs (name={name}, shared={shared})");
                }

                return true;
            }
        }

        {
            bool returnedAt210 = HasFoodStats(shared);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ItemLookups.IsFood:210", RuleLog.StatusSeconds,
                    $"ItemLookups.IsFood: returns {returnedAt210} (line 210)");
            }

            return returnedAt210;
        }
    }

    /// <summary>A consumable that feeds the player (food, stamina or eitr value above 0).</summary>
    internal static bool HasFoodStats(ItemDrop.ItemData.SharedData shared)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ItemLookups.HasFoodStats", RuleLog.StatusSeconds,
                $"ItemLookups.HasFoodStats(shared={shared})");
        }

        return shared != null && shared.m_itemType.ToString() == "Consumable" &&
               (shared.m_food > 0f || shared.m_foodStamina > 0f || shared.m_foodEitr > 0f);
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
                ModLog.Every("ItemLookups.MakePieceEntry:247", RuleLog.StatusSeconds,
                    $"ItemLookups.MakePieceEntry: returns null (line 247) - inputs (go={go}, listed={listed})");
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
            return;
        }

        foreach (string raw in text.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string name = raw.Trim();
            if (name.Length == 0)
            {
                continue;
            }

            if (byName.TryGetValue(name, out AttachEntry existing))
            {
                existing.Categories |= AttachCategory.Decor;
                continue;
            }

            // a piece that is not furniture (so not collected above) but is in a build table
            if (pieces.TryGetValue(name, out AttachPieceInfo info))
            {
                AttachEntry pieceEntry = MakePieceEntry(info.Object, info.Listed);
                if (pieceEntry != null)
                {
                    entries.Add(pieceEntry);
                    byName[pieceEntry.Prefab] = pieceEntry;
                    continue;
                }
            }

            GameObject go = ResolvePrefab(name);
            if (go == null)
            {
                ModLog.Warn($"Extra decor prefab '{name}' was not found.");
                continue;
            }

            AttachEntry entry = null;
            ItemDrop drop = go.GetComponent<ItemDrop>();
            if (drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null)
            {
                prices.TryGetValue(go.name, out int price);
                entry = BuildItemEntry(go, drop, AttachCategory.Decor, price, recipes, false);
            }
            else if (go.GetComponent<Piece>() != null)
            {
                entry = MakePieceEntry(go, false); // not in any build table: the player can't build it
            }

            if (entry == null)
            {
                ModLog.Warn($"Extra decor prefab '{name}' is neither an item nor a piece, ignored.");
                continue;
            }

            entries.Add(entry);
            byName[entry.Prefab] = entry;
        }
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
        Dictionary<string, ModItems.Found> found = ModItems.Collect();
        int tagged = 0, added = 0;
        foreach (KeyValuePair<string, ModItems.Found> pair in found)
        {
            GameObject go = pair.Value.Prefab;
            if (byName.TryGetValue(go.name, out AttachEntry existing))
            {
                existing.Categories |= AttachCategory.KyItems;
                existing.Qualified = true; // asked for by mod: always listed, never merged with a look-alike row
                if (existing.IsPiece && pieces.TryGetValue(go.name, out AttachPieceInfo known))
                {
                    existing.Listed |= known.Listed;
                }
                else if (!existing.IsPiece)
                {
                    existing.Listed = true;
                }

                existing.Sources = Join(existing.Sources, "KY-Items (" + pair.Value.Mod + ")");
                tagged++;
                continue;
            }

            if (!AttachVisuals.GetModel(go).Valid)
            {
                Excluded.Add($"{go.name}: KY-Items from {pair.Value.Mod}, but no physical model to show");
                continue;
            }

            AttachEntry entry = null;
            ItemDrop drop = go.GetComponent<ItemDrop>();
            if (drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null)
            {
                prices.TryGetValue(go.name, out int price);
                entry = BuildItemEntry(go, drop, AttachCategory.KyItems, price, recipes, true);
            }
            else if (go.GetComponent<Piece>() != null)
            {
                bool listed = pieces.TryGetValue(go.name, out AttachPieceInfo info)
                    ? info.Listed
                    : HasIngredients(go.GetComponent<Piece>().m_resources);
                entry = MakePieceEntry(go, listed);
                if (entry != null)
                {
                    entry.Categories = AttachCategory.KyItems;
                    entry.Qualified = true;
                }
            }

            if (entry == null)
            {
                Excluded.Add($"{go.name}: KY-Items from {pair.Value.Mod}, but neither an item nor a piece");
                continue;
            }

            entry.Sources = "KY-Items (" + pair.Value.Mod + ")";
            entries.Add(entry);
            byName[entry.Prefab] = entry;
            added++;
        }

        ModLog.Verbose(
            $"CatalogEntries: KY-Items - {tagged} already listed entr(ies) tagged, {added} " +
            $"added, {found.Count - tagged - added} left out");
        return tagged + added;
    }

    private static string Join(string a, string b)
    {
        string returnedAt590 = string.IsNullOrEmpty(a) ? b : a + "; " + b;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogEntries.Join:590", RuleLog.StatusSeconds,
                $"CatalogEntries.Join: returns {returnedAt590}");
        }

        return returnedAt590;
    }

    /// <summary>The lookup tables the item rules read (built once per catalog build).</summary>
    internal sealed class ItemLookups
    {
        internal Dictionary<string, CastInfo> CastItems;
        internal Dictionary<string, List<string>> MobDrops;
        internal Dictionary<string, int> Prices;
        internal ProduceInfo Produce;
        internal Dictionary<string, string> RawFood;
        internal Dictionary<string, Recipe> Recipes;
        internal Dictionary<string, List<string>> Sellers;
    }
}
