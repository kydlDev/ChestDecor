// FoodSources.cs - part of the attachment catalog (split from CatalogSources, Sonar S1200 / S3776): uncooked food

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using UnityEngine;
using static ChestDecor.Features.Attachments.Infrastructure.AttachCatalog;
using static ChestDecor.Features.Attachments.Infrastructure.CatalogEntries;
using static ChestDecor.Features.Attachments.Infrastructure.CatalogSources;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Part of the attachment catalog (split from CatalogSources): which items count as uncooked / food preparation
///     items, and which cooking station inputs are casts (their result is a weapon or armor, not food).
/// </summary>
internal static class FoodSources
{
    private const string PrepWord = "prep";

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
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        castItems = new Dictionary<string, CastInfo>(StringComparer.OrdinalIgnoreCase);

        // what cooking stations make: cooked food is not an uncooked ingredient, even when a recipe uses it
        var cooked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int stations = CollectCookingStations(result, castItems, cooked);

        int preparationRecipes = 0;
        if (db != null && db.m_recipes != null)
        {
            foreach (Recipe recipe in db.m_recipes)
            {
                preparationRecipes += AddPreparationRecipe(result, recipe, cooked) ? 1 : 0;
                AddFoodRecipeIngredients(result, recipe, cooked);
            }
        }

        // for the catalog dump: tells "the table makes nothing" from "the table was not recognised"
        if (db != null && preparationRecipes == 0)
        {
            Excluded.Add(
                "food preparation table: no enabled recipe found at a crafting station whose prefab or shown name " +
                "contains 'prep'");
        }

        ModLog.Verbose($"FoodSources.CollectRawFood: returns {result.Count} uncooked item(s), {castItems.Count} " +
                       $"cast(s) - {stations} cooking station(s), {cooked.Count} cooked result(s), " +
                       $"{preparationRecipes} preparation recipe(s)");
        return result;
    }

    /// <summary>
    ///     Reads every cooking station's conversions: the inputs are uncooked food (or casts when the result is not
    ///     food), the results go to <paramref name="cooked" />. Expected outcome: returns the stations read.
    /// </summary>
    private static int CollectCookingStations(Dictionary<string, string> result, Dictionary<string, CastInfo> castItems,
        HashSet<string> cooked)
    {
        int stations = 0;
        ZNetScene scene = ZNetScene.instance;
        if (scene == null || scene.m_prefabs == null)
        {
            ModLog.Verbose($"FoodSources.CollectCookingStations: returns 0 - scene ready {scene != null}");
            return 0;
        }

        foreach (GameObject prefab in scene.m_prefabs)
        {
            CookingStation station = prefab != null ? prefab.GetComponentInChildren<CookingStation>(true) : null;
            if (station == null || station.m_conversion == null)
            {
                continue;
            }

            stations++;
            foreach (CookingStation.ItemConversion conversion in station.m_conversion)
            {
                AddConversion(result, castItems, cooked, conversion, prefab.name);
            }
        }

        ModLog.Verbose($"FoodSources.CollectCookingStations: returns {stations}");
        return stations;
    }

    /// <summary>
    ///     One cooking station conversion. Expected outcome: returns whether its input was listed (as food or a cast).
    /// </summary>
    private static bool AddConversion(Dictionary<string, string> result, Dictionary<string, CastInfo> castItems,
        HashSet<string> cooked, CookingStation.ItemConversion conversion, string stationName)
    {
        if (conversion == null)
        {
            ModLog.Verbose($"FoodSources.AddConversion: returns false - an empty conversion at {stationName}");
            return false;
        }

        if (conversion.m_to != null)
        {
            cooked.Add(conversion.m_to.gameObject.name);
        }

        if (conversion.m_from == null)
        {
            ModLog.Verbose($"FoodSources.AddConversion: returns false - no input at {stationName}");
            return false;
        }

        string fromName = conversion.m_from.gameObject.name;
        AttachCategory castCategory = CastCategory(conversion.m_to);
        if (castCategory == AttachCategory.None)
        {
            AddRawFood(result, fromName, "cooked at " + stationName);
        }
        else if (!castItems.ContainsKey(fromName))
        {
            // the station makes a weapon, armor or other non-food item: its input is a cast, not food
            castItems[fromName] = new CastInfo { Category = castCategory, Why = "cast at " + stationName };
        }
        else
        {
            // the cast is already known from another station
        }

        ModLog.Verbose($"FoodSources.AddConversion: returns true - {fromName} at {stationName}, cast {castCategory}");
        return true;
    }

    /// <summary>
    ///     The food preparation table is checked first and on its own: every enabled recipe it offers counts, whatever
    ///     the recipe costs, so nothing the table makes is lost because of the extra checks that IsCraftable does for
    ///     weapons and armor (an icon, a non-ignored ingredient, an enabled station piece). What the table uses is
    ///     preparation food too (dough is not edible, so the food-recipe rule would never reach its ingredients).
    ///     Expected outcome: returns whether the recipe is a preparation recipe.
    /// </summary>
    private static bool AddPreparationRecipe(Dictionary<string, string> result, Recipe recipe, HashSet<string> cooked)
    {
        if (!IsPreparationRecipe(recipe))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("FoodSources.AddPreparationRecipe", RuleLog.StatusSeconds,
                    $"FoodSources.AddPreparationRecipe: returns false - {recipe} is no preparation recipe");
            }

            return false;
        }

        string madeName = recipe.m_item.gameObject.name;
        AddRawFood(result, madeName, "made at the food preparation table");
        int added = AddIngredients(result, recipe.m_resources, cooked,
            "ingredient of " + madeName + " at the food preparation table");
        ModLog.Verbose($"FoodSources.AddPreparationRecipe: returns true - {madeName}, {added} ingredient(s)");
        return true;
    }

    /// <summary>
    ///     The ingredients of a craftable recipe whose result feeds you. Expected outcome: returns how many ingredients
    ///     were added.
    /// </summary>
    private static int AddFoodRecipeIngredients(Dictionary<string, string> result, Recipe recipe,
        HashSet<string> cooked)
    {
        // IsCraftable has already made sure the result and its item data exist
        if (!IsCraftable(recipe) || !HasFoodStats(recipe.m_item.m_itemData.m_shared))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("FoodSources.AddFoodRecipeIngredients", RuleLog.StatusSeconds,
                    $"FoodSources.AddFoodRecipeIngredients: returns 0 - {recipe} is no craftable food recipe");
            }

            return 0;
        }

        int added = AddIngredients(result, recipe.m_resources, cooked,
            "ingredient of " + recipe.m_item.gameObject.name);
        ModLog.Verbose($"FoodSources.AddFoodRecipeIngredients: returns {added} - {recipe.m_item.gameObject.name}");
        return added;
    }

    /// <summary>
    ///     Adds every real ingredient that no cooking station makes. Expected outcome: returns how many were checked.
    /// </summary>
    private static int AddIngredients(Dictionary<string, string> result, Piece.Requirement[] requirements,
        HashSet<string> cooked, string why)
    {
        int checkedCount = 0;
        if (requirements != null)
        {
            foreach (Piece.Requirement req in requirements)
            {
                if (req == null || req.m_resItem == null || req.m_amount <= 0)
                {
                    continue;
                }

                string ingredient = req.m_resItem.gameObject.name;
                if (!cooked.Contains(ingredient))
                {
                    AddRawFood(result, ingredient, why);
                    checkedCount++;
                }
            }
        }

        ModLog.Verbose($"FoodSources.AddIngredients: returns {checkedCount} - {why}");
        return checkedCount;
    }

    /// <summary>
    ///     Where the input of a cooking station conversion is listed when the conversion makes
    ///     <paramref name="result" />. None when it makes food (the input is uncooked food, as before, or the result is
    ///     unknown). Armor when the result is armor, otherwise Weapons (a weapon, or another non-food item such as a
    ///     key).
    /// </summary>
    internal static AttachCategory CastCategory(ItemDrop result)
    {
        ItemDrop.ItemData.SharedData shared = result != null && result.m_itemData != null
            ? result.m_itemData.m_shared
            : null;
        AttachCategory category = AttachCategory.None;
        if (shared != null && !IsFood(result.gameObject.name, shared))
        {
            category = ArmorTypes.Contains(shared.m_itemType.ToString()) ? AttachCategory.Armor : AttachCategory.Weapon;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("FoodSources.CastCategory", RuleLog.StatusSeconds,
                $"FoodSources.CastCategory: returns {category} - result={result}, item data {shared != null}");
        }

        return category;
    }

    /// <summary>Lists <paramref name="name" /> as uncooked food (the first reason found stays).</summary>
    internal static void AddRawFood(Dictionary<string, string> result, string name, string why)
    {
        bool add = !string.IsNullOrEmpty(name) && !result.ContainsKey(name);
        if (add)
        {
            result[name] = why;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("FoodSources.AddRawFood", RuleLog.StatusSeconds,
                $"FoodSources.AddRawFood: {name} added {add} - why={why}");
        }
    }

    /// <summary>
    ///     An enabled recipe made at the food preparation table whose result is a real item. Nothing else is asked of
    ///     it (no icon, ingredient or station-piece check): everything the table offers counts as preparation food.
    /// </summary>
    internal static bool IsPreparationRecipe(Recipe recipe)
    {
        bool enabled = recipe != null && recipe.m_enabled && recipe.m_item != null;
        bool real = enabled && recipe.m_item.m_itemData?.m_shared != null;
        bool prep = real && IsPreparationTable(recipe.m_craftingStation);
        if (RuleLog.IsOn())
        {
            ModLog.Every("FoodSources.IsPreparationRecipe", RuleLog.StatusSeconds,
                $"FoodSources.IsPreparationRecipe: returns {prep} - recipe={recipe}, real item {real}");
        }

        return prep;
    }

    /// <summary>The food preparation table (prefab name or shown name contains "prep").</summary>
    internal static bool IsPreparationTable(CraftingStation station)
    {
        bool prep = station != null &&
                    (Normalize(station.gameObject.name).Contains(PrepWord) ||
                     Normalize(station.m_name).Contains(PrepWord));
        if (RuleLog.IsOn())
        {
            ModLog.Every("FoodSources.IsPreparationTable", RuleLog.StatusSeconds,
                $"FoodSources.IsPreparationTable: returns {prep} - station={station}");
        }

        return prep;
    }
}
