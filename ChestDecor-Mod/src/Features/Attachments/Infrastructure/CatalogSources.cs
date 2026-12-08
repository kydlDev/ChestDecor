// CatalogSources.cs - part of the attachment catalog (split from AttachCatalog, class-size rule): reads the game's ...

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;
using static ChestDecor.AttachCatalog;
using static ChestDecor.CatalogEntries;

namespace ChestDecor;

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
    internal static Dictionary<string, int> CollectTraderPrices(out Dictionary<string, List<string>> sellers)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.CollectTraderPrices", RuleLog.StatusSeconds,
                $"CatalogSources.CollectTraderPrices: scene={ZNetScene.instance != null}");
        }

        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        sellers = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        ZNetScene scene = ZNetScene.instance;
        if (scene == null || scene.m_prefabs == null)
        {
            Dictionary<string, int> returnedAt38 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.CollectTraderPrices:38", RuleLog.StatusSeconds,
                    $"CatalogSources.CollectTraderPrices: returns {returnedAt38} (line 38)");
            }

            return returnedAt38;
        }

        foreach (GameObject prefab in scene.m_prefabs)
        {
            if (prefab == null)
            {
                continue;
            }

            Trader trader = prefab.GetComponentInChildren<Trader>(true);
            if (trader == null || trader.m_items == null)
            {
                continue;
            }

            foreach (Trader.TradeItem item in trader.m_items)
            {
                if (item == null)
                {
                    continue;
                }

                if (item.m_prefab == null)
                {
                    Excluded.Add($"{prefab.name} sells '{item.m_name}': not an item (no prefab)");
                    continue;
                }

                string name = item.m_prefab.gameObject.name;
                if (IsNonPhysicalTradeItem(item, name))
                {
                    Excluded.Add($"{name} (sold by {prefab.name}): not a physical item (inventory upgrade)");
                    continue;
                }

                int unit = Mathf.Max(1, Mathf.CeilToInt(item.m_price / (float)Mathf.Max(1, item.m_stack)));
                if (!result.TryGetValue(name, out int known) || unit < known)
                {
                    result[name] = unit;
                }

                if (!sellers.TryGetValue(name, out List<string> who))
                {
                    sellers[name] = who = new List<string>();
                }

                if (!who.Contains(prefab.name))
                {
                    who.Add(prefab.name);
                }
            }
        }

        {
            Dictionary<string, int> returnedAt71 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.CollectTraderPrices:71", RuleLog.StatusSeconds,
                    $"CatalogSources.CollectTraderPrices: returns {returnedAt71} (line 71)");
            }

            return returnedAt71;
        }
    }

    internal static bool IsNonPhysicalTradeItem(Trader.TradeItem item, string prefabName)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.IsNonPhysicalTradeItem", RuleLog.StatusSeconds,
                $"CatalogSources.IsNonPhysicalTradeItem(item={item}, prefabName={prefabName})");
        }

        if (Normalize(item.m_name).Contains(NonPhysicalWord))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.IsNonPhysicalTradeItem:77", RuleLog.StatusSeconds,
                    $"CatalogSources.IsNonPhysicalTradeItem: returns true (line 77) - inputs (item={item}, " +
                    $"prefabName={prefabName})");
            }

            return true;
        }

        if (Normalize(prefabName).Contains(NonPhysicalWord))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.IsNonPhysicalTradeItem:78", RuleLog.StatusSeconds,
                    $"CatalogSources.IsNonPhysicalTradeItem: returns true (line 78) - inputs (item={item}, " +
                    $"prefabName={prefabName})");
            }

            return true;
        }

        try
        {
            ItemDrop.ItemData.SharedData shared =
                item.m_prefab.m_itemData != null ? item.m_prefab.m_itemData.m_shared : null;
            if (shared != null && Normalize(shared.m_name).Contains(NonPhysicalWord))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("CatalogSources.IsNonPhysicalTradeItem:83", RuleLog.StatusSeconds,
                        $"CatalogSources.IsNonPhysicalTradeItem: returns true (line 83) - inputs (item={item}, " +
                        $"prefabName={prefabName})");
                }

                return true;
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"CatalogSources.IsNonPhysicalTradeItem: {ex.GetType().FullName}: {ex.Message} (item data not ready, " +
                $"prefab={prefabName}) - the names above have to do");
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.IsNonPhysicalTradeItem:86", RuleLog.StatusSeconds,
                    $"CatalogSources.IsNonPhysicalTradeItem: returns false (line 86) - inputs (item={item}, " +
                    $"prefabName={prefabName})");
            }

            return false;
        }
    }

    /// <summary>
    ///     Item prefab name -> the mobs that drop it when they die. Only real drop-table entries count
    ///     (CharacterDrop.m_drops with a chance above 0). What a mob only carries or attacks with (default items,
    ///     random weapons / armor / shields, attack items, the FW_ / SP_ loadout copies) is not in a drop table, so it
    ///     never shows up here.
    /// </summary>
    internal static Dictionary<string, List<string>> CollectMobDrops()
    {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        ZNetScene scene = ZNetScene.instance;
        if (scene == null || scene.m_prefabs == null)
        {
            return result;
        }

        foreach (GameObject prefab in scene.m_prefabs)
        {
            if (prefab == null)
            {
                continue;
            }

            CharacterDrop table = prefab.GetComponentInChildren<CharacterDrop>(true);
            if (table == null || table.m_drops == null)
            {
                continue;
            }

            foreach (CharacterDrop.Drop drop in table.m_drops)
            {
                if (drop == null || drop.m_prefab == null)
                {
                    continue;
                }

                if (drop.m_chance <= 0f || drop.m_amountMax <= 0)
                {
                    continue; // listed but can never drop
                }

                if (drop.m_prefab.GetComponent<ItemDrop>() == null)
                {
                    continue; // not an item
                }

                string name = drop.m_prefab.name;
                if (!result.TryGetValue(name, out List<string> mobs))
                {
                    result[name] = mobs = new List<string>();
                }

                if (!mobs.Contains(prefab.name))
                {
                    mobs.Add(prefab.name);
                }
            }
        }

        return result;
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
            Dictionary<string, Recipe> returnedAt128 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.CollectRecipes:128", RuleLog.StatusSeconds,
                    $"CatalogSources.CollectRecipes: returns {returnedAt128} (line 128)");
            }

            return returnedAt128;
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

        {
            Dictionary<string, Recipe> returnedAt137 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.CollectRecipes:137", RuleLog.StatusSeconds,
                    $"CatalogSources.CollectRecipes: returns {returnedAt137} (line 137)");
            }

            return returnedAt137;
        }
    }

    /// <summary>
    ///     A recipe the player can really follow: enabled, makes an item, has at least one real ingredient, the item
    ///     shows in the crafting list (has an icon) and the station it needs is not a disabled piece.
    /// </summary>
    internal static bool IsCraftable(Recipe r)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.IsCraftable", RuleLog.StatusSeconds, $"CatalogSources.IsCraftable(r={r})");
        }

        if (r == null || !r.m_enabled || r.m_item == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.IsCraftable:147", RuleLog.StatusSeconds,
                    $"CatalogSources.IsCraftable: returns false (line 147) - inputs (r={r})");
            }

            return false;
        }

        if (!HasIngredients(r.m_resources))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.IsCraftable:148", RuleLog.StatusSeconds,
                    $"CatalogSources.IsCraftable: returns false (line 148) - inputs (r={r})");
            }

            return false;
        }

        ItemDrop.ItemData.SharedData shared = r.m_item.m_itemData != null ? r.m_item.m_itemData.m_shared : null;
        if (shared == null || shared.m_icons == null || shared.m_icons.Length == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.IsCraftable:151", RuleLog.StatusSeconds,
                    $"CatalogSources.IsCraftable: returns false (line 151) - inputs (r={r})");
            }

            return false;
        }

        try
        {
            CraftingStation station = r.GetRequiredStation(1);
            if (station != null)
            {
                Piece stationPiece = station.GetComponent<Piece>();
                if (stationPiece != null && !stationPiece.m_enabled)
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("CatalogSources.IsCraftable:159", RuleLog.StatusSeconds,
                            $"CatalogSources.IsCraftable: returns false (line 159) - inputs (r={r})");
                    }

                    return false;
                }
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"CatalogSources.IsCraftable: {ex.GetType().FullName}: {ex.Message} while reading the crafting " +
                $"station - treating the recipe as craftable");
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.IsCraftable:164", RuleLog.StatusSeconds,
                    $"CatalogSources.IsCraftable: returns true (line 164) - inputs (r={r})");
            }

            return true;
        }
    }

    internal static bool HasIngredients(Piece.Requirement[] requirements)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.HasIngredients", RuleLog.StatusSeconds,
                $"CatalogSources.HasIngredients(requirements={requirements})");
        }

        if (requirements == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.HasIngredients:170", RuleLog.StatusSeconds,
                    $"CatalogSources.HasIngredients: returns false (line 170) - inputs (requirements={requirements})");
            }

            return false;
        }

        foreach (Piece.Requirement req in requirements)
        {
            if (req != null && req.m_resItem != null && req.m_amount > 0 && !IgnoredIngredients.IsIgnored(req))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("CatalogSources.HasIngredients:172", RuleLog.StatusSeconds,
                        $"CatalogSources.HasIngredients: returns true (line 172) - inputs " +
                        $"(requirements={requirements})");
                }

                return true;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.HasIngredients:173", RuleLog.StatusSeconds,
                    $"CatalogSources.HasIngredients: returns false (line 173) - inputs (requirements={requirements})");
            }

            return false;
        }
    }

    /// <summary>
    ///     Every piece found in a build table (hammer, hoe, ...). A piece is Listed when its table belongs to an item
    ///     the player can craft, the piece is enabled and it has real build materials.
    /// </summary>
    internal static Dictionary<string, AttachPieceInfo> CollectBuildPieces(ObjectDB db,
        Dictionary<string, Recipe> recipes)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.CollectBuildPieces", RuleLog.StatusSeconds,
                $"CatalogSources.CollectBuildPieces(db={db}, recipes={recipes})");
        }

        // a table counts as usable when at least one item that carries it has a craftable recipe
        var tables = new Dictionary<PieceTable, bool>();
        foreach (GameObject go in db.m_items)
        {
            if (go == null)
            {
                continue;
            }

            ItemDrop drop = go.GetComponent<ItemDrop>();
            if (drop == null || drop.m_itemData == null || drop.m_itemData.m_shared == null)
            {
                continue;
            }

            PieceTable table = drop.m_itemData.m_shared.m_buildPieces;
            if (table == null || table.m_pieces == null)
            {
                continue;
            }

            bool usable = recipes.ContainsKey(go.name);
            tables[table] = tables.TryGetValue(table, out bool before) ? before || usable : usable;
        }

        var result = new Dictionary<string, AttachPieceInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<PieceTable, bool> pair in tables)
        {
            foreach (GameObject pieceGo in pair.Key.m_pieces)
            {
                if (pieceGo == null)
                {
                    continue;
                }

                Piece piece = pieceGo.GetComponent<Piece>();
                if (piece == null || !piece.m_enabled)
                {
                    continue;
                }

                bool listed = pair.Value && HasIngredients(piece.m_resources);
                // chests, barrels, carts: attaching a container to a chest makes no sense
                bool furniture = piece.m_category.ToString() == "Furniture" &&
                                 pieceGo.GetComponentInChildren<Container>(true) == null;

                // Light sources (torches, braziers, lanterns, sconces, fire pits, ...) are decor too, even when the
                // hammer keeps them under another tab. Furniture is decor already, so it isn't checked again.
                bool light = !furniture && LightSources.IsLightPiece(pieceGo, Localize(piece.m_name, pieceGo.name));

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
            }
        }

        {
            Dictionary<string, AttachPieceInfo> returnedAt229 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.CollectBuildPieces:229", RuleLog.StatusSeconds,
                    $"CatalogSources.CollectBuildPieces: returns {returnedAt229} (line 229)");
            }

            return returnedAt229;
        }
    }

    /// <summary>
    ///     Item prefab name -> why it counts as an uncooked / food preparation item. Read from the game's data, so food
    ///     added later or by mods is found by itself. An item counts when
    ///     * a cooking station cooks it (the "from" side of a cooking station conversion: raw meat, raw fish, bread
    ///     dough, ...), or
    ///     * it is made, or used, by an enabled recipe at the food preparation table (dough and the other prepared, not
    ///     yet cooked, food), whatever that recipe costs, or
    ///     * it is an ingredient of a food recipe (a craftable recipe whose result feeds you: honey, mushrooms,
    ///     carrots, ...), unless a cooking station makes it (cooked food is not uncooked). Items the player crafts by a
    ///     recipe of their own are included: dough is uncooked food even though it is made. Flour has its own name rule
    ///     (see <see cref="FoodWords" />), so it doesn't depend on this. A cooking station that makes something that is
    ///     not food (a casting foundry turning a cast into a weapon or armor) doesn't make its input food: those inputs
    ///     come back in <paramref name="castItems" /> instead.
    /// </summary>
    internal static Dictionary<string, string> CollectRawFood(ObjectDB db, out Dictionary<string, CastInfo> castItems)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogSources.CollectRawFood", RuleLog.StatusSeconds,
                $"CatalogSources.CollectRawFood(db={db})");
        }

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        castItems = new Dictionary<string, CastInfo>(StringComparer.OrdinalIgnoreCase);

        // what cooking stations make: cooked food is not an uncooked ingredient, even when a recipe uses it
        var cooked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        ZNetScene scene = ZNetScene.instance;
        if (scene != null && scene.m_prefabs != null)
        {
            foreach (GameObject prefab in scene.m_prefabs)
            {
                if (prefab == null)
                {
                    continue;
                }

                CookingStation station = prefab.GetComponentInChildren<CookingStation>(true);
                if (station == null || station.m_conversion == null)
                {
                    continue;
                }

                foreach (CookingStation.ItemConversion conversion in station.m_conversion)
                {
                    if (conversion == null)
                    {
                        continue;
                    }

                    if (conversion.m_to != null)
                    {
                        cooked.Add(conversion.m_to.gameObject.name);
                    }

                    if (conversion.m_from == null)
                    {
                        continue;
                    }

                    string fromName = conversion.m_from.gameObject.name;
                    AttachCategory castCategory = CastCategory(conversion.m_to);
                    if (castCategory != AttachCategory.None)
                    {
                        // the station makes a weapon, armor or other non-food item: its input is a cast, not food
                        if (!castItems.ContainsKey(fromName))
                        {
                            castItems[fromName] = new CastInfo
                            {
                                Category = castCategory,
                                Why = "cast at " + prefab.name
                            };
                        }
                    }
                    else
                    {
                        AddRawFood(result, fromName, "cooked at " + prefab.name);
                    }
                }
            }
        }

        int preparationRecipes = 0;
        if (db != null && db.m_recipes != null)
        {
            foreach (Recipe recipe in db.m_recipes)
            {
                // The food preparation table is checked first and on its own: every enabled recipe it offers counts,
                // whatever the recipe costs, so nothing the table makes is lost because of the extra checks that
                // IsCraftable does for weapons and armor (an icon, a non-ignored ingredient, an enabled station piece).
                if (IsPreparationRecipe(recipe))
                {
                    preparationRecipes++;
                    string madeName = recipe.m_item.gameObject.name;
                    AddRawFood(result, madeName, "made at the food preparation table");

                    // what the table uses is preparation food too (dough is not edible, so the food-recipe rule below
                    // would never reach its ingredients). Cooked food stays out, as below.
                    if (recipe.m_resources != null)
                    {
                        foreach (Piece.Requirement req in recipe.m_resources)
                        {
                            if (req == null || req.m_resItem == null || req.m_amount <= 0)
                            {
                                continue;
                            }

                            string ingredient = req.m_resItem.gameObject.name;
                            if (cooked.Contains(ingredient))
                            {
                                continue;
                            }

                            AddRawFood(result, ingredient,
                                "ingredient of " + madeName + " at the food preparation table");
                        }
                    }
                }

                // IsCraftable has already made sure the result and its item data exist
                if (!IsCraftable(recipe))
                {
                    continue;
                }

                if (!HasFoodStats(recipe.m_item.m_itemData.m_shared))
                {
                    continue;
                }

                foreach (Piece.Requirement req in recipe.m_resources)
                {
                    if (req == null || req.m_resItem == null || req.m_amount <= 0)
                    {
                        continue;
                    }

                    string name = req.m_resItem.gameObject.name;
                    if (cooked.Contains(name))
                    {
                        continue;
                    }

                    AddRawFood(result, name, "ingredient of " + recipe.m_item.gameObject.name);
                }
            }
        }

        // for the catalog dump: tells "the table makes nothing" from "the table was not recognised"
        if (db != null && preparationRecipes == 0)
        {
            Excluded.Add(
                "food preparation table: no enabled recipe found at a crafting station whose prefab or shown name " +
                "contains 'prep'");
        }

        {
            Dictionary<string, string> returnedAt335 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogSources.CollectRawFood:335", RuleLog.StatusSeconds,
                    $"CatalogSources.CollectRawFood: returns {returnedAt335} (line 335)");
            }

            return returnedAt335;
        }
    }

    /// <summary>
    ///     Where the input of a cooking station conversion is listed when the conversion makes
    ///     <paramref name="result" />. None when it makes food (the input is uncooked food, as before, or the result is
    ///     unknown). Armor when the result is armor, otherwise Weapons (a weapon, or another non-food item such as a
    ///     key).
    /// </summary>
    internal static AttachCategory CastCategory(ItemDrop result)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CastInfo.CastCategory", RuleLog.StatusSeconds, $"CastInfo.CastCategory(result={result})");
        }

        if (result == null)
        {
            AttachCategory returnedAt353 = AttachCategory.None;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CastInfo.CastCategory:353", RuleLog.StatusSeconds,
                    $"CastInfo.CastCategory: returns {returnedAt353} (line 353)");
            }

            return returnedAt353;
        }

        ItemDrop.ItemData.SharedData shared = result.m_itemData != null ? result.m_itemData.m_shared : null;
        if (shared == null)
        {
            AttachCategory returnedAt356 = AttachCategory.None;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CastInfo.CastCategory:356", RuleLog.StatusSeconds,
                    $"CastInfo.CastCategory: returns {returnedAt356} (line 356)");
            }

            return returnedAt356;
        }

        if (IsFood(result.gameObject.name, shared))
        {
            AttachCategory returnedAt357 = AttachCategory.None;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CastInfo.CastCategory:357", RuleLog.StatusSeconds,
                    $"CastInfo.CastCategory: returns {returnedAt357} (line 357)");
            }

            return returnedAt357;
        }

        {
            AttachCategory returnedAt359 = ArmorTypes.Contains(shared.m_itemType.ToString())
                ? AttachCategory.Armor
                : AttachCategory.Weapon;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CastInfo.CastCategory:359", RuleLog.StatusSeconds,
                    $"CastInfo.CastCategory: returns {returnedAt359} (line 359)");
            }

            return returnedAt359;
        }
    }

    internal static void AddRawFood(Dictionary<string, string> result, string name, string why)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CastInfo.AddRawFood", RuleLog.StatusSeconds,
                $"CastInfo.AddRawFood(result={result}, name={name}, why={why})");
        }

        if (string.IsNullOrEmpty(name) || result.ContainsKey(name))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CastInfo.AddRawFood:365", RuleLog.StatusSeconds,
                    $"CastInfo.AddRawFood: returns (line 365) - inputs (result={result}, name={name}, why={why})");
            }

            return;
        }

        result[name] = why;
    }

    /// <summary>
    ///     An enabled recipe made at the food preparation table whose result is a real item. Nothing else is asked of
    ///     it (no icon, ingredient or station-piece check): everything the table offers counts as preparation food.
    /// </summary>
    internal static bool IsPreparationRecipe(Recipe recipe)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CastInfo.IsPreparationRecipe", RuleLog.StatusSeconds,
                $"CastInfo.IsPreparationRecipe(recipe={recipe})");
        }

        if (recipe == null || !recipe.m_enabled || recipe.m_item == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CastInfo.IsPreparationRecipe:376", RuleLog.StatusSeconds,
                    $"CastInfo.IsPreparationRecipe: returns false (line 376) - inputs (recipe={recipe})");
            }

            return false;
        }

        if (recipe.m_item.m_itemData == null || recipe.m_item.m_itemData.m_shared == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CastInfo.IsPreparationRecipe:377", RuleLog.StatusSeconds,
                    $"CastInfo.IsPreparationRecipe: returns false (line 377) - inputs (recipe={recipe})");
            }

            return false;
        }

        {
            bool returnedAt378 = IsPreparationTable(recipe.m_craftingStation);
            if (RuleLog.IsOn())
            {
                ModLog.Every("CastInfo.IsPreparationRecipe:378", RuleLog.StatusSeconds,
                    $"CastInfo.IsPreparationRecipe: returns {returnedAt378} (line 378)");
            }

            return returnedAt378;
        }
    }

    /// <summary>The food preparation table (prefab name or shown name contains "prep").</summary>
    internal static bool IsPreparationTable(CraftingStation station)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CastInfo.IsPreparationTable", RuleLog.StatusSeconds,
                $"CastInfo.IsPreparationTable(station={station})");
        }

        if (station == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CastInfo.IsPreparationTable:385", RuleLog.StatusSeconds,
                    $"CastInfo.IsPreparationTable: returns false (line 385) - inputs (station={station})");
            }

            return false;
        }

        {
            bool returnedAt386 = Normalize(station.gameObject.name).Contains("prep") ||
                                 Normalize(station.m_name).Contains("prep");
            if (RuleLog.IsOn())
            {
                ModLog.Every("CastInfo.IsPreparationTable:386", RuleLog.StatusSeconds,
                    $"CastInfo.IsPreparationTable: returns {returnedAt386} (line 386)");
            }

            return returnedAt386;
        }
    }

    /// <summary>
    ///     A cast item: what a cooking station "cooks" into something that is not food, and where it is listed.
    /// </summary>
    internal sealed class CastInfo
    {
        public AttachCategory Category;
        public string Why;
    }
}
