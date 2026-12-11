// CatalogSources.cs - part of the attachment catalog (split from AttachCatalog, class-size rule): reads the game's ...

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;
using static ChestDecor.Features.Attachments.Infrastructure.AttachCatalog;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Part of the attachment catalog (split from AttachCatalog, class-size rule): reads the game's data the catalog is
///     built from - trader prices, mob drops, craftable recipes, build pieces, uncooked / food preparation items and
///     casts.
/// </summary>
internal static class CatalogSources
{
    // ------------------------------------------------------------------------------------------------ Collecting
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    ///     Item prefab name -> price (coins) for one unit, over every trader in the game (Haldor, Hildir, the Bog
    ///     Witch, ...). <paramref name="sellers" /> gets the names of the traders that sell each item. Trade entries
    ///     that are not physical items are skipped: entries without a prefab, and the Wider / Deeper Pockets inventory
    ///     upgrades.
    /// </summary>
    internal static Dictionary<string, int> CollectTraderPrices(out NameLists sellers)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        sellers = new NameLists();
        int traders = 0;
        ZNetScene scene = ZNetScene.instance;
        if (scene != null && scene.m_prefabs != null)
        {
            foreach (GameObject prefab in scene.m_prefabs)
            {
                Trader trader = prefab != null ? prefab.GetComponentInChildren<Trader>(true) : null;
                if (trader == null || trader.m_items == null)
                {
                    continue;
                }

                traders++;
                foreach (Trader.TradeItem item in trader.m_items)
                {
                    AddTradeItem(result, sellers, item, prefab.name);
                }
            }
        }

        ModLog.Verbose($"CatalogSources.CollectTraderPrices: returns {result.Count} price(s) - {traders} trader(s), " +
                       $"scene ready {scene != null}");
        return result;
    }

    /// <summary>
    ///     One trader entry: its price per unit (the lowest over every trader) and who sells it. Expected outcome:
    ///     returns whether it was listed (a physical item with a prefab).
    /// </summary>
    private static bool AddTradeItem(Dictionary<string, int> result, NameLists sellers,
        Trader.TradeItem item, string traderName)
    {
        if (item == null)
        {
            ModLog.Verbose($"CatalogSources.AddTradeItem: returns false - an empty entry at {traderName}");
            return false;
        }

        if (item.m_prefab == null)
        {
            Excluded.Add($"{traderName} sells '{item.m_name}': not an item (no prefab)");
            ModLog.Verbose($"CatalogSources.AddTradeItem: returns false - '{item.m_name}' has no prefab");
            return false;
        }

        string name = item.m_prefab.gameObject.name;
        if (IsNonPhysicalTradeItem(item, name))
        {
            Excluded.Add($"{name} (sold by {traderName}): not a physical item (inventory upgrade)");
            ModLog.Verbose($"CatalogSources.AddTradeItem: returns false - {name} is not a physical item");
            return false;
        }

        int unit = Mathf.Max(1, Mathf.CeilToInt(item.m_price / (float)Mathf.Max(1, item.m_stack)));
        if (!result.TryGetValue(name, out int known) || unit < known)
        {
            result[name] = unit;
        }

        AddOnce(sellers, name, traderName);
        ModLog.Verbose($"CatalogSources.AddTradeItem: returns true - {name} {unit} coin(s) per unit at {traderName}");
        return true;
    }

    /// <summary>Adds <paramref name="who" /> to the list of <paramref name="key" /> once.</summary>
    private static void AddOnce(NameLists lists, string key, string who)
    {
        if (!lists.TryGetValue(key, out List<string> list))
        {
            lists[key] = list = new List<string>();
        }

        bool added = !list.Contains(who);
        if (added)
        {
            list.Add(who);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.AddOnce", RuleLog.StatusSeconds,
                $"CatalogSources.AddOnce: {key} <- {who}, added {added}, {list.Count} now");
        }
    }

    internal static bool IsNonPhysicalTradeItem(Trader.TradeItem item, string prefabName)
    {
        bool byName = AttachText.Normalize(item.m_name).Contains(NonPhysicalWord) ||
                      AttachText.Normalize(prefabName).Contains(NonPhysicalWord);
        bool nonPhysical = byName || SharedNameIsNonPhysical(item, prefabName);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.IsNonPhysicalTradeItem", RuleLog.StatusSeconds,
                $"CatalogSources.IsNonPhysicalTradeItem: returns {nonPhysical} - item={item.m_name}, " +
                $"prefab={prefabName}, by name {byName}");
        }

        return nonPhysical;
    }

    /// <summary>The item's own shown name says it is an inventory upgrade (Wider / Deeper Pockets).</summary>
    private static bool SharedNameIsNonPhysical(Trader.TradeItem item, string prefabName)
    {
        bool nonPhysical = false;
        try
        {
            ItemDrop.ItemData.SharedData shared =
                item.m_prefab.m_itemData != null ? item.m_prefab.m_itemData.m_shared : null;
            nonPhysical = shared != null && AttachText.Normalize(shared.m_name).Contains(NonPhysicalWord);
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"CatalogSources.SharedNameIsNonPhysical: {ex.GetType().FullName}: {ex.Message} (item data not " +
                $"ready, prefab={prefabName}) - the names have to do");
        }

        ModLog.Verbose($"CatalogSources.SharedNameIsNonPhysical: returns {nonPhysical} - prefab={prefabName}");
        return nonPhysical;
    }

    /// <summary>
    ///     Item prefab name -> the mobs that drop it when they die. Only real drop-table entries count
    ///     (CharacterDrop.m_drops with a chance above 0). What a mob only carries or attacks with (default items,
    ///     random weapons / armor / shields, attack items, the FW_ / SP_ loadout copies) is not in a drop table, so it
    ///     never shows up here.
    /// </summary>
    internal static NameLists CollectMobDrops()
    {
        var result = new NameLists();
        ZNetScene scene = ZNetScene.instance;
        if (scene != null && scene.m_prefabs != null)
        {
            foreach (GameObject prefab in scene.m_prefabs)
            {
                AddDropTable(result, prefab);
            }
        }

        ModLog.Verbose($"CatalogSources.CollectMobDrops: returns {result.Count} dropped item(s), scene ready " +
                       $"{scene != null}");
        return result;
    }

    /// <summary>
    ///     The items <paramref name="prefab" /> drops, noted under its name. Expected outcome: returns how many.
    /// </summary>
    private static int AddDropTable(NameLists result, GameObject prefab)
    {
        CharacterDrop table = prefab != null ? prefab.GetComponentInChildren<CharacterDrop>(true) : null;
        int added = 0;
        if (table != null && table.m_drops != null)
        {
            foreach (CharacterDrop.Drop drop in table.m_drops)
            {
                if (CanDropItem(drop))
                {
                    AddOnce(result, drop.m_prefab.name, prefab.name);
                    added++;
                }
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.AddDropTable", RuleLog.StatusSeconds,
                $"CatalogSources.AddDropTable: returns {added} - prefab={prefab}, drop table {table != null}");
        }

        return added;
    }

    /// <summary>
    ///     A drop-table entry that can really drop an item (chance and amount above 0, the prefab is an item).
    /// </summary>
    private static bool CanDropItem(CharacterDrop.Drop drop)
    {
        bool hasPrefab = drop != null && drop.m_prefab != null;
        bool drops = hasPrefab && drop.m_chance > 0f && drop.m_amountMax > 0;
        bool can = drops && drop.m_prefab.GetComponent<ItemDrop>() != null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.CanDropItem", RuleLog.StatusSeconds,
                $"CatalogSources.CanDropItem: returns {can} - prefab={(drop != null ? drop.m_prefab : null)}");
        }

        return can;
    }

    /// <summary>
    ///     Item prefab name -> the recipe the player follows to craft it. Only craftable recipes are kept.
    /// </summary>
    internal static Dictionary<string, Recipe> CollectRecipes(ObjectDB db)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.CollectRecipes", RuleLog.StatusSeconds,
                $"CatalogSources.CollectRecipes(db={db})");
        }

        var result = new Dictionary<string, Recipe>(StringComparer.OrdinalIgnoreCase);
        if (db.m_recipes == null)
        {
            Dictionary<string, Recipe> collectRecipes = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.CollectRecipes:128", RuleLog.StatusSeconds,
                    $"CatalogSources.CollectRecipes: returns {collectRecipes} (line 128)");
            }

            return collectRecipes;
        }

        foreach (Recipe r in db.m_recipes)
        {
            if (!IsCraftable(r))
            {
                continue;
            }

            string name = r.m_item.gameObject.name;
            if (!result.ContainsKey(name))
            {
                result[name] = r;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.CollectRecipes:returns", RuleLog.StatusSeconds,
                $"CatalogSources.CollectRecipes: returns {result.Count} craftable recipe(s)");
        }

        return result;
    }

    /// <summary>
    ///     A recipe the player can really follow: enabled, makes an item, has at least one real ingredient, the item
    ///     shows in the crafting list (has an icon) and the station it needs is not a disabled piece.
    /// </summary>
    internal static bool IsCraftable(Recipe r)
    {
        bool makesItem = r != null && r.m_enabled && r.m_item != null;
        bool craftable = makesItem && HasIngredients(r.m_resources) && HasIcon(r.m_item) && !StationDisabled(r);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.IsCraftable", RuleLog.StatusSeconds,
                $"CatalogSources.IsCraftable: returns {craftable} - recipe={r}");
        }

        return craftable;
    }

    /// <summary>The item shows in the crafting list: its shared data has at least one icon.</summary>
    private static bool HasIcon(ItemDrop item)
    {
        ItemDrop.ItemData.SharedData shared = item.m_itemData != null ? item.m_itemData.m_shared : null;
        bool hasIcon = shared != null && shared.m_icons != null && shared.m_icons.Length > 0;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.HasIcon", RuleLog.StatusSeconds,
                $"CatalogSources.HasIcon: returns {hasIcon} - item={item}");
        }

        return hasIcon;
    }

    /// <summary>The station the recipe needs is a disabled piece (the player can never build it).</summary>
    private static bool StationDisabled(Recipe r)
    {
        bool disabled = false;
        try
        {
            CraftingStation station = r.GetRequiredStation(1);
            Piece stationPiece = station != null ? station.GetComponent<Piece>() : null;
            disabled = stationPiece != null && !stationPiece.m_enabled;
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"CatalogSources.StationDisabled: {ex.GetType().FullName}: {ex.Message} while reading the crafting " +
                $"station of {r} - treating the recipe as craftable");
        }

        ModLog.Verbose($"CatalogSources.StationDisabled: returns {disabled} - recipe={r}");
        return disabled;
    }

    internal static bool HasIngredients(Piece.Requirement[] requirements)
    {
        bool has = false;
        if (requirements != null)
        {
            foreach (Piece.Requirement req in requirements)
            {
                has |= req != null && req.m_resItem != null && req.m_amount > 0 && !IgnoredIngredients.IsIgnored(req);
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.HasIngredients", RuleLog.StatusSeconds,
                $"CatalogSources.HasIngredients: returns {has} - {requirements?.Length ?? 0} requirement(s)");
        }

        return has;
    }

    /// <summary>
    ///     Every piece found in a build table (hammer, hoe, ...). A piece is Listed when its table belongs to an item
    ///     the player can craft, the piece is enabled and it has real build materials.
    /// </summary>
    internal static Dictionary<string, AttachPieceInfo> CollectBuildPieces(ObjectDB db,
        Dictionary<string, Recipe> recipes)
    {
        Dictionary<PieceTable, bool> tables = UsableTables(db, recipes);
        var result = new Dictionary<string, AttachPieceInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<PieceTable, bool> pair in tables)
        {
            foreach (GameObject pieceGo in pair.Key.m_pieces)
            {
                AddBuildPiece(result, pieceGo, pair.Value);
            }
        }

        ModLog.Verbose($"CatalogSources.CollectBuildPieces: returns {result.Count} piece(s) from {tables.Count} " +
                       $"build table(s)");
        return result;
    }

    /// <summary>
    ///     Every build table (hammer, hoe, ...): usable when at least one item that carries it has a craftable recipe.
    /// </summary>
    private static Dictionary<PieceTable, bool> UsableTables(ObjectDB db, Dictionary<string, Recipe> recipes)
    {
        var tables = new Dictionary<PieceTable, bool>();
        foreach (GameObject go in db.m_items)
        {
            ItemDrop drop = go != null ? go.GetComponent<ItemDrop>() : null;
            PieceTable table = drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null
                ? drop.m_itemData.m_shared.m_buildPieces
                : null;
            if (table == null || table.m_pieces == null)
            {
                continue;
            }

            bool usable = recipes.ContainsKey(go.name);
            tables[table] = tables.TryGetValue(table, out bool before) ? before || usable : usable;
        }

        ModLog.Verbose($"CatalogSources.UsableTables: returns {tables.Count} table(s)");
        return tables;
    }

    /// <summary>
    ///     One piece of a build table. Expected outcome: returns whether it is in the result (an enabled piece).
    /// </summary>
    private static bool AddBuildPiece(Dictionary<string, AttachPieceInfo> result, GameObject pieceGo, bool usableTable)
    {
        Piece piece = pieceGo != null ? pieceGo.GetComponent<Piece>() : null;
        if (piece == null || !piece.m_enabled)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.AddBuildPiece", RuleLog.StatusSeconds,
                    $"CatalogSources.AddBuildPiece: returns false - {pieceGo} is no enabled piece");
            }

            return false;
        }

        bool listed = usableTable && HasIngredients(piece.m_resources);
        // chests, barrels, carts: attaching a container to a chest makes no sense
        bool furniture = piece.m_category.ToString() == "Furniture" &&
                         pieceGo.GetComponentInChildren<Container>(true) == null;

        // Light sources (torches, braziers, lanterns, sconces, fire pits, ...) are decor too, even when the hammer
        // keeps them under another tab. Furniture is decor already, so it isn't checked again.
        bool light = !furniture && LightSources.IsLightPiece(pieceGo, AttachText.Localize(piece.m_name, pieceGo.name));
        if (result.TryGetValue(pieceGo.name, out AttachPieceInfo known))
        {
            known.Listed |= listed;
            known.Furniture |= furniture;
            known.Light |= light;
        }
        else
        {
            result[pieceGo.name] = new AttachPieceInfo
            {
                Object = pieceGo,
                Furniture = furniture,
                Light = light,
                Listed = listed
            };
        }

        ModLog.Verbose($"CatalogSources.AddBuildPiece: returns true - {pieceGo.name} listed {listed}, furniture " +
                       $"{furniture}, light {light}");
        return true;
    }
}
