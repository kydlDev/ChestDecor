// AttachCost.cs - checks and takes the cost of an attachment

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using ChestDecor.Presentation.Editor;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Checks and takes the cost of an attachment. Material checks and consumption go through the game's own Player
///     methods (looked up by reflection, because their signatures changed between game versions). That way "craft from
///     nearby containers" mods such as AzuCraftyBoxes, which patch those very methods, apply to attachments too.
/// </summary>
internal static class AttachCost
{
    internal const string CoinsName = "$item_coins";
    private const string FreeKey = "chestdecor_cost_free";
    private const string CanBuildMode = "CanBuild";
    private const int AnyQuality = -1;
    private const string UnknownName = "?"; // a material whose item is gone from the game

    internal static readonly MethodInfo HaveRecipeItemsM = Find(typeof(Player), "HaveRequirementItems", typeof(Recipe));
    internal static readonly MethodInfo HavePieceM = Find(typeof(Player), "HaveRequirements", typeof(Piece));

    internal static readonly MethodInfo
        ConsumeM = Find(typeof(Player), "ConsumeResources", typeof(Piece.Requirement[]));

    internal static readonly MethodInfo NoCostM = Find(typeof(Player), "NoCostCheat", null);
    internal static readonly MethodInfo RecipeKnownM = Find(typeof(Player), "IsRecipeKnown", typeof(string));

    // One-ingredient recipes for costs that are not a real recipe (coins, drop-only items such as trophies), so they
    // are checked and taken through the same game methods as everything else.
    internal static readonly Dictionary<string, Recipe> Loose = new(StringComparer.OrdinalIgnoreCase);

    internal static readonly HashSet<string> Warned = new();

    internal static void ClearCache()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.ClearCache", RuleLog.StatusSeconds,
                $"AttachCost.ClearCache: dropping {Loose.Count} loose recipe(s)");
        }

        foreach (Recipe recipe in Loose.Values)
        {
            if (recipe != null)
            {
                Object.Destroy(recipe);
            }
        }

        Loose.Clear();
    }

    // ------------------------------------------------------------------------------------------------ Can the player
    // pay? ------------------------------------------------------------------------------------------------

    internal static bool Evaluate(Player player, AttachEntry entry, out string reason)
    {
        reason = null;
        bool ok;
        if (player == null || entry == null)
        {
            reason = "Not available";
            ok = false;
        }
        else if (IsFree(player))
        {
            ok = true;
        }
        else if (entry.Cost == CostKind.Piece)
        {
            ok = CheckPiece(player, entry, out reason);
        }
        else if (entry.Cost == CostKind.Recipe)
        {
            ok = CheckRecipe(player, entry, out reason);
        }
        else
        {
            ok = CheckLoose(player, entry, out reason);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.Evaluate", RuleLog.StatusSeconds,
                $"AttachCost.Evaluate: returns {ok} - entry={entry}, cost {entry?.Cost}, reason={reason ?? "<none>"}");
        }

        return ok;
    }

    /// <summary>
    ///     Coins (trader items), the item itself (trophies and other drop-only items), or a set amount of one other
    ///     item (the seed or fruit a plant is planted with, or Wood).
    /// </summary>
    internal static bool CheckLoose(Player player, AttachEntry entry, out string reason)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.CheckLoose", RuleLog.StatusSeconds,
                $"AttachCost.CheckLoose(player={player}, entry={entry})");
        }

        reason = null;
        bool coins = entry.Cost == CostKind.Coins;
        bool material = entry.Cost == CostKind.Material;

        // the game's own check: inventory, plus nearby chests when a crafting-from-storage mod is installed. When it
        // says no, that is the answer: payment goes through the game too, so a plain inventory count must never
        // overrule it.
        Recipe recipe = LooseRecipe(entry);
        if (recipe != null)
        {
            // the one ingredient IS the cost (the item or the coins), so the ignored-ingredients list does not apply:
            // Pay takes it and the refund returns it, and the check must ask for exactly the same
            if (HaveRecipeItems(player, recipe, false))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.CheckLoose:85", RuleLog.StatusSeconds,
                        $"AttachCost.CheckLoose: returns true (line 85) - inputs (player={player}, entry={entry})");
                }

                return true;
            }
        }
        else if (Count(player, LooseName(entry)) >= LooseAmount(entry))
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.CheckLoose:89", RuleLog.StatusSeconds,
                        $"AttachCost.CheckLoose: returns true (line 89) - inputs (player={player}, entry={entry})");
                }

                return true;
            } // no recipe could be made for this item: the inventory count is all there is
        }
        else
        {
            // no recipe and too few in the inventory: the answer below decides
        }

        if (coins)
        {
            reason = "Not enough coins";
        }
        else
        {
            reason = material ? "Missing materials" : "You need this item";
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.CheckLoose:93", RuleLog.StatusSeconds,
                    $"AttachCost.CheckLoose: returns false (line 93) - inputs (player={player}, entry={entry})");
            }

            return false;
        }
    }

    /// <summary>The shared name of the one item a coins / item / material cost takes.</summary>
#pragma warning disable S4055 // D-030: log texts inside this method, not UI strings
    internal static string LooseName(AttachEntry entry)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.LooseName", RuleLog.StatusSeconds, $"AttachCost.LooseName(entry={entry})");
        }

        switch (entry.Cost)
        {
            case CostKind.Coins:
            {
                const string returnedAt102 = CoinsName;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.LooseName:102", RuleLog.StatusSeconds,
                        $"AttachCost.LooseName: returns {returnedAt102} (line 102)");
                }

                return returnedAt102;
            }
            case CostKind.Material:
                ItemDrop drop = entry.CostItem != null ? entry.CostItem.GetComponent<ItemDrop>() : null;
                return drop != null && drop.m_itemData != null && drop.m_itemData.m_shared != null
                    ? drop.m_itemData.m_shared.m_name
                    : null;
            default:
            {
                string returnedAt108 = entry.SharedName;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.LooseName:108", RuleLog.StatusSeconds,
                        $"AttachCost.LooseName: returns {returnedAt108} (line 108)");
                }

                return returnedAt108;
            }
        }
    }

    /// <summary>How many of that item a coins / item / material cost takes.</summary>
    internal static int LooseAmount(AttachEntry entry)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.LooseAmount", RuleLog.StatusSeconds, $"AttachCost.LooseAmount(entry={entry})");
        }

        switch (entry.Cost)
        {
            case CostKind.Coins:
            {
                int returnedAt118 = entry.CoinPrice;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.LooseAmount:118", RuleLog.StatusSeconds,
                        $"AttachCost.LooseAmount: returns {returnedAt118} (line 118)");
                }

                return returnedAt118;
            }
            case CostKind.Material:
            {
                int returnedAt119 = entry.CostAmount;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.LooseAmount:119", RuleLog.StatusSeconds,
                        $"AttachCost.LooseAmount: returns {returnedAt119} (line 119)");
                }

                return returnedAt119;
            }
            default:
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.LooseAmount:120", RuleLog.StatusSeconds,
                        $"AttachCost.LooseAmount: returns 1 (line 120) - inputs (entry={entry})");
                }

                return 1;
            }
        }
    }
#pragma warning restore S4055

    internal static Recipe LooseRecipe(AttachEntry entry)
    {
        if (Loose.TryGetValue(entry.Prefab, out Recipe cached) && cached != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.LooseRecipe", RuleLog.StatusSeconds,
                    $"AttachCost.LooseRecipe: returns the cached {cached.name} - entry={entry.Prefab}");
            }

            return cached;
        }

        GameObject itemObject = LooseItem(entry, out int amount);
        ItemDrop drop = itemObject != null ? itemObject.GetComponent<ItemDrop>() : null;
        Recipe recipe = null;
        if (drop != null && amount > 0)
        {
            recipe = ScriptableObject.CreateInstance<Recipe>();
            recipe.name = "ChestDecor_" + entry.Prefab;
            recipe.hideFlags = HideFlags.HideAndDontSave;
            recipe.m_item = drop;
            recipe.m_enabled = true;
            recipe.m_resources = new[] { new Piece.Requirement { m_resItem = drop, m_amount = amount } };
            Loose[entry.Prefab] = recipe;
        }

        ModLog.Verbose($"AttachCost.LooseRecipe: returns {(recipe != null ? recipe.name : "null")} - entry=" +
                       $"{entry.Prefab}, item {itemObject}, amount {amount}");
        return recipe;
    }

    /// <summary>What a loose cost is paid with: coins, the cost material, or the item itself (and how many).</summary>
    private static GameObject LooseItem(AttachEntry entry, out int amount)
    {
        GameObject itemObject;
        if (entry.Cost == CostKind.Coins)
        {
            itemObject = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab("Coins") : null;
            amount = entry.CoinPrice;
        }
        else if (entry.Cost == CostKind.Material)
        {
            itemObject = entry.CostItem;
            amount = entry.CostAmount;
        }
        else
        {
            itemObject = entry.Object;
            amount = 1;
        }

        ModLog.Verbose($"AttachCost.LooseItem: returns {itemObject} x{amount} - cost {entry.Cost}");
        return itemObject;
    }

    internal static bool CheckPiece(Player player, AttachEntry entry, out string reason)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.CheckPiece", RuleLog.StatusSeconds,
                $"AttachCost.CheckPiece(player={player}, entry={entry})");
        }

        reason = null;
        Piece piece = entry.Piece;
        if (piece == null)
        {
            reason = "Not available";
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.CheckPiece:166", RuleLog.StatusSeconds,
                        $"AttachCost.CheckPiece: returns false (line 166) - inputs (player={player}, entry={entry})");
                }

                return false;
            }
        }

        if (ModSettings.RequireKnown.Value && !HavePiece(player, piece, "IsKnown"))
        {
            reason = "Not discovered yet";
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.CheckPiece:171", RuleLog.StatusSeconds,
                        $"AttachCost.CheckPiece: returns false (line 171) - inputs (player={player}, entry={entry})");
                }

                return false;
            }
        }

        // No crafting station is needed: the piece is only an attachment that can't be taken off the chest again.
        if (!HavePiece(player, piece, CanBuildMode))
        {
            reason = "Missing materials";
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.CheckPiece:178", RuleLog.StatusSeconds,
                        $"AttachCost.CheckPiece: returns false (line 178) - inputs (player={player}, entry={entry})");
                }

                return false;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.CheckPiece:180", RuleLog.StatusSeconds,
                    $"AttachCost.CheckPiece: returns true (line 180) - inputs (player={player}, entry={entry})");
            }

            return true;
        }
    }

    internal static bool CheckRecipe(Player player, AttachEntry entry, out string reason)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.CheckRecipe", RuleLog.StatusSeconds,
                $"AttachCost.CheckRecipe(player={player}, entry={entry})");
        }

        reason = null;
        Recipe recipe = entry.Recipe;
        if (recipe == null)
        {
            reason = "Not available";
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.CheckRecipe:188", RuleLog.StatusSeconds,
                        $"AttachCost.CheckRecipe: returns false (line 188) - inputs (player={player}, entry={entry})");
                }

                return false;
            }
        }

        if (ModSettings.RequireKnown.Value && !IsRecipeKnown(player, entry.SharedName))
        {
            reason = "Recipe not known yet";
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.CheckRecipe:193", RuleLog.StatusSeconds,
                        $"AttachCost.CheckRecipe: returns false (line 193) - inputs (player={player}, entry={entry})");
                }

                return false;
            }
        }

        // No crafting station is needed: the item is only an attachment that can't be taken off the chest again.
        if (!HaveRecipeItems(player, recipe))
        {
            reason = "Missing materials";
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.CheckRecipe:200", RuleLog.StatusSeconds,
                        $"AttachCost.CheckRecipe: returns false (line 200) - inputs (player={player}, entry={entry})");
                }

                return false;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.CheckRecipe:202", RuleLog.StatusSeconds,
                    $"AttachCost.CheckRecipe: returns true (line 202) - inputs (player={player}, entry={entry})");
            }

            return true;
        }
    }

    /// <summary>
    ///     Whether the player knows this recipe. When the game can't be asked (method missing, or it throws) the answer
    ///     is "not known": a requirement the player switched on must never be skipped by accident.
    /// </summary>
    internal static bool IsRecipeKnown(Player player, string sharedName)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.IsRecipeKnown", RuleLog.StatusSeconds,
                $"AttachCost.IsRecipeKnown(player={player}, sharedName={sharedName})");
        }

        if (RecipeKnownM == null)
        {
#pragma warning disable S4055 // D-030: a log text, not a UI string
            WarnOnce("Player.IsRecipeKnown was not found, so 'Require Known Recipe' treats every recipe as unknown.");
#pragma warning restore S4055
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.IsRecipeKnown:215", RuleLog.StatusSeconds,
                        $"AttachCost.IsRecipeKnown: returns false (line 215) - inputs (player={player}, " +
                        $"sharedName={sharedName})");
                }

                return false;
            }
        }

        try
        {
            {
                bool returnedAt218 = (bool)RecipeKnownM.Invoke(player, new object[] { sharedName });
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.IsRecipeKnown:218", RuleLog.StatusSeconds,
                        $"AttachCost.IsRecipeKnown: returns {returnedAt218} (line 218)");
                }

                return returnedAt218;
            }
        }
        catch (Exception e)
        {
            WarnOnce($"Recipe known check failed, treating the recipe as unknown: {e.Message}");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.IsRecipeKnown:222", RuleLog.StatusSeconds,
                        $"AttachCost.IsRecipeKnown: returns false (line 222) - inputs (player={player}, " +
                        $"sharedName={sharedName})");
                }

                return false;
            }
        }
    }

    internal static void WarnOnce(string message)
    {
        if (Warned.Add(message))
        {
            ModLog.Warn(message);
        }
    }

    internal static bool HaveRecipeItems(Player player, Recipe recipe, bool skipIgnored = true)
    {
        if (HaveRecipeItemsM != null)
        {
            Piece.Requirement[] original = recipe.m_resources;
            if (skipIgnored)
            {
                recipe.m_resources =
                    IgnoredIngredients.Filter(original); // the game's check must not see the ignored ones
            }

            try
            {
                {
                    bool returnedAt239 = (bool)HaveRecipeItemsM.Invoke(player, BuildArgs(HaveRecipeItemsM, recipe));
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("AttachCost.HaveRecipeItems:239", RuleLog.StatusSeconds,
                            $"AttachCost.HaveRecipeItems: returns {returnedAt239} (line 239)");
                    }

                    return returnedAt239;
                }
            }
            catch (Exception e)
            {
                ModLog.Verbose($"HaveRequirementItems failed, counting by hand: {e.Message}");
            }
            finally
            {
                recipe.m_resources = original;
            }
        }

        {
            bool returnedAt243 = HaveByHand(player, recipe.m_resources, skipIgnored);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.HaveRecipeItems:243", RuleLog.StatusSeconds,
                    $"AttachCost.HaveRecipeItems: returns {returnedAt243} (line 243)");
            }

            return returnedAt243;
        }
    }

    /// <summary>
    ///     Asks the game whether the player can build / knows a piece. The game's "can build" check also wants the
    ///     piece's crafting station within range, which attachments don't need. So for that check only, the piece's
    ///     station reference is cleared (the game then skips the station test) and put back afterwards. Everything else
    ///     the game checks (materials, including from nearby chests when a crafting-from-storage mod is installed) is
    ///     unchanged. This replaces a Harmony patch on CraftingStation.HaveBuildStationInRange: that method returns a
    ///     CraftingStation in current game versions (a bool in older ones), so a patch against it breaks whenever the
    ///     signature changes. The m_craftingStation field is stable.
    /// </summary>
    internal static bool HavePiece(Player player, Piece piece, string mode)
    {
        bool canBuildMode = mode == CanBuildMode;
        bool have;

        // The game can't be asked: materials fall back to an inventory count, but "is it known" must not pass by
        // default, so that check answers no.
        if (HavePieceM == null)
        {
            if (!canBuildMode)
            {
                WarnOnce(
#pragma warning disable S4055 // D-030: a log text, not a UI string
                    "Player.HaveRequirements was not found, so 'Require Known Recipe' treats every piece as unknown.");
#pragma warning restore S4055
            }

            have = canBuildMode && HaveByHand(player, piece.m_resources);
        }
        else
        {
            have = AskGameForPiece(player, piece, mode, canBuildMode);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.HavePiece", RuleLog.StatusSeconds,
                $"AttachCost.HavePiece: returns {have} - piece={piece.name}, mode={mode}, game method " +
                $"{HavePieceM != null}");
        }

        return have;
    }

    /// <summary>
    ///     Player.HaveRequirements on the piece without the ignored ingredients (and without its station in CanBuild
    ///     mode); the piece is put back as it was afterwards.
    /// </summary>
    private static bool AskGameForPiece(Player player, Piece piece, string mode, bool canBuildMode)
    {
        CraftingStation station = piece.m_craftingStation;
        Piece.Requirement[] resources = piece.m_resources;
        piece.m_resources = IgnoredIngredients.Filter(resources); // the game's check must not see the ignored ones
        if (canBuildMode)
        {
            piece.m_craftingStation = null;
        }

        bool have;
        try
        {
            have = (bool)HavePieceM.Invoke(player, BuildArgs(HavePieceM, piece, mode));
        }
        catch (Exception e)
        {
            ModLog.Verbose($"AttachCost.AskGameForPiece: {e.GetType().FullName}: {e.Message} in HaveRequirements " +
                           $"(piece={piece.name}, mode={mode}) - counting by hand instead");
            if (!canBuildMode)
            {
                WarnOnce($"Known-piece check failed, treating the piece as unknown: {e.Message}");
            }

            have = canBuildMode && HaveByHand(player, piece.m_resources);
        }
        finally
        {
            if (canBuildMode)
            {
                piece.m_craftingStation = station;
            }

            piece.m_resources = resources;
        }

        ModLog.Verbose($"AttachCost.AskGameForPiece: returns {have} - piece={piece.name}, mode={mode}");
        return have;
    }

    /// <summary>Fallback when the game's own check can't be called: look in the player's inventory only.</summary>
    internal static bool HaveByHand(Player player, Piece.Requirement[] requirements, bool skipIgnored = true)
    {
        string missing = null;
        if (requirements != null)
        {
            foreach (Piece.Requirement req in requirements)
            {
                if (Counts(req, skipIgnored) && Count(player, req.m_resItem.m_itemData.m_shared.m_name) < req.m_amount)
                {
                    missing = req.m_resItem.name;
                    break;
                }
            }
        }

        bool have = missing == null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.HaveByHand", RuleLog.StatusSeconds,
                $"AttachCost.HaveByHand: returns {have} - missing {missing ?? "<none>"}, " +
                $"{requirements?.Length ?? 0} requirement(s), skipIgnored={skipIgnored}");
        }

        return have;
    }

    /// <summary>A requirement that has to be paid: a real item, a positive amount, not an ignored ingredient.</summary>
    private static bool Counts(Piece.Requirement req, bool skipIgnored)
    {
        bool paid = req?.m_resItem != null && req.m_amount > 0;
        bool counts = paid && !(skipIgnored && IgnoredIngredients.IsIgnored(req));
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.Counts", RuleLog.StatusSeconds,
                $"AttachCost.Counts: returns {counts} - item {(req != null ? req.m_resItem : null)}");
        }

        return counts;
    }


    // ------------------------------------------------------------------------------------------------ Text
    // ------------------------------------------------------------------------------------------------

    internal static string Describe(AttachEntry entry)
    {
        string text;
        if (entry == null)
        {
            text = string.Empty;
        }
        else if (IsFree(Player.m_localPlayer))
        {
            text = FreeText(); // the setting or the no-cost cheat, like Evaluate / Pay
        }
        else
        {
            text = DescribeCost(entry);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.Describe", RuleLog.StatusSeconds,
                $"AttachCost.Describe: returns '{text}' - entry={entry}, cost kind {entry?.Cost}");
        }

        return text;
    }

    /// <summary>The cost text of an entry that is not free: coins, the item itself, a material or a recipe.</summary>
    private static string DescribeCost(AttachEntry entry)
    {
        string text;
        switch (entry.Cost)
        {
            case CostKind.Coins:
                text = entry.CoinPrice + " " + Loc(CoinsName);
                break;
            case CostKind.Item:
                text = "1x " + entry.DisplayName;
                break;
            case CostKind.Material:
                string name = LooseName(entry);
                text = entry.CostAmount + "x " + (string.IsNullOrEmpty(name) ? UnknownName : Loc(name));
                break;
            default:
                text = DescribeRequirements(entry.Requirements);
                break;
        }

        ModLog.Verbose($"AttachCost.DescribeCost: returns '{text}' - {entry.Cost}");
        return text;
    }

    /// <summary>"2x Wood, 1x Resin" for a recipe or build cost, the free text when it has no real ingredient.</summary>
    private static string DescribeRequirements(Piece.Requirement[] reqs)
    {
        var sb = new StringBuilder();
        if (reqs != null)
        {
            foreach (Piece.Requirement req in reqs)
            {
                if (req == null || req.m_resItem == null || req.m_amount <= 0)
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(req.m_amount).Append("x ").Append(Loc(req.m_resItem.m_itemData.m_shared.m_name));
            }
        }

        string text = sb.Length > 0 ? sb.ToString() : FreeText();
        ModLog.Verbose($"AttachCost.DescribeRequirements: returns '{text}' - {reqs?.Length ?? 0} requirement(s)");
        return text;
    }

    /// <summary>The "Free" cost text, from the mod's English text table.</summary>
    private static string FreeText()
    {
        string text = ChestDecorUI.T(FreeKey);
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.FreeText", RuleLog.StatusSeconds, $"AttachCost.FreeText: returns {text}");
        }

        return text;
    }

    internal static string Loc(string key)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.Loc", RuleLog.StatusSeconds, $"AttachCost.Loc(key={key})");
        }

        try
        {
            {
                string returnedAt339 = Localization.instance.Localize(key);
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.Loc:339", RuleLog.StatusSeconds,
                        $"AttachCost.Loc: returns {returnedAt339} (line 339)");
                }

                return returnedAt339;
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"AttachCost.Loc: {ex.GetType().FullName}: {ex.Message} while localising {key} - using the key as " +
                $"text");
            {
                string returnedAt340 = key;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.Loc:340", RuleLog.StatusSeconds,
                        $"AttachCost.Loc: returns {returnedAt340} (line 340)");
                }

                return returnedAt340;
            }
        }
    }

    // ------------------------------------------------------------------------------------------------ Helpers
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    ///     True when attaching costs nothing for this player (Free Attachments setting or the no-cost cheat).
    /// </summary>
    internal static bool IsFree(Player player)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.IsFree", RuleLog.StatusSeconds, $"AttachCost.IsFree(player={player})");
        }

        if (ModSettings.FreeAttachments.Value)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.IsFree:351", RuleLog.StatusSeconds,
                    $"AttachCost.IsFree: returns true (line 351) - inputs (player={player})");
            }

            return true;
        }

        if (NoCostM == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.IsFree:352", RuleLog.StatusSeconds,
                    $"AttachCost.IsFree: returns false (line 352) - inputs (player={player})");
            }

            return false;
        }

        try
        {
            {
                bool returnedAt353 = (bool)NoCostM.Invoke(player, null);
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.IsFree:353", RuleLog.StatusSeconds,
                        $"AttachCost.IsFree: returns {returnedAt353} (line 353)");
                }

                return returnedAt353;
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"AttachCost.IsFree: {ex.GetType().FullName}: {ex.Message} while asking the player about free " +
                $"crafting - treating as not free");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCost.IsFree:354", RuleLog.StatusSeconds,
                        $"AttachCost.IsFree: returns false (line 354) - inputs (player={player})");
                }

                return false;
            }
        }
    }

    internal static int Count(Player player, string sharedName)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCost.Count", RuleLog.StatusSeconds,
                $"AttachCost.Count(player={player}, sharedName={sharedName})");
        }

        if (string.IsNullOrEmpty(sharedName))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.Count:360", RuleLog.StatusSeconds,
                    $"AttachCost.Count: returns 0 (line 360) - inputs (player={player}, sharedName={sharedName})");
            }

            return 0;
        }

        Inventory inventory = player.GetInventory();
        {
            int returnedAt362 = inventory != null ? inventory.CountItems(sharedName) : 0;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCost.Count:362", RuleLog.StatusSeconds,
                    $"AttachCost.Count: returns {returnedAt362} (line 362)");
            }

            return returnedAt362;
        }
    }

    internal static MethodInfo Find(Type type, string name, Type firstParam)
    {
        MethodInfo found = null;
#pragma warning disable S3011 // D-030: game recipe fields are private
        foreach (MethodInfo m in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
#pragma warning restore S3011
        {
            if (m.Name == name && FirstParamMatches(m.GetParameters(), firstParam))
            {
                found = m;
                break;
            }
        }

        ModLog.Verbose($"AttachCost.Find: returns {(found != null ? found.ToString() : "null")} - {type.Name}.{name}" +
                       $"({firstParam?.Name ?? "no parameters"})");
        return found;
    }

    /// <summary>
    ///     No parameters when <paramref name="firstParam" /> is null, else the first one is of that type.
    /// </summary>
    private static bool FirstParamMatches(ParameterInfo[] ps, Type firstParam)
    {
        bool match = firstParam == null ? ps.Length == 0 : ps.Length > 0 && ps[0].ParameterType == firstParam;
        ModLog.Verbose($"AttachCost.FirstParamMatches: returns {match} - {ps.Length} parameter(s), wanted " +
                       $"{firstParam?.Name ?? "none"}");
        return match;
    }

    /// <summary>
    ///     Arguments for a game method whose exact signature differs between versions: the first one is given, the rest
    ///     are filled in by type / name (quality 1, amount 1, no flags, the requested enum mode).
    /// </summary>
    internal static object[] BuildArgs(MethodInfo method, object first, string enumMode = CanBuildMode)
    {
        ParameterInfo[] ps = method.GetParameters();
        object[] args = new object[ps.Length];
        args[0] = first;
        for (int i = 1; i < ps.Length; i++)
        {
            args[i] = DefaultArg(ps[i], enumMode);
        }

        ModLog.Verbose($"AttachCost.BuildArgs: returns {args.Length} argument(s) for {method.Name}, mode {enumMode}");
        return args;
    }

    /// <summary>
    ///     One filled-in argument: the enum mode, false, quality / amount 1, the default, or the type's default.
    /// </summary>
    private static object DefaultArg(ParameterInfo p, string enumMode)
    {
        Type t = p.ParameterType;
        object value;
        if (t.IsEnum)
        {
            value = Enum.Parse(t, enumMode);
        }
        else if (t == typeof(bool))
        {
            value = false;
        }
        else if (t == typeof(int))
        {
            bool itemQuality = p.Name != null && p.Name.IndexOf("itemQuality", StringComparison.OrdinalIgnoreCase) >= 0;
            value = IntArg(p, itemQuality);
        }
        else if (p.HasDefaultValue)
        {
            value = p.DefaultValue;
        }
        else
        {
            value = t.IsValueType ? Activator.CreateInstance(t) : null;
        }

        ModLog.Verbose($"AttachCost.DefaultArg: returns {value ?? "null"} for {p.Name} ({t.Name})");
        return value;
    }

    /// <summary>itemQuality: its default (or -1 = any); qualityLevel, amount, multiplier: 1.</summary>
    private static object IntArg(ParameterInfo p, bool itemQuality)
    {
        object value = 1;
        if (itemQuality)
        {
            value = p.HasDefaultValue ? p.DefaultValue : AnyQuality;
        }

        ModLog.Verbose($"AttachCost.IntArg: returns {value} for {p.Name}");
        return value;
    }
}
