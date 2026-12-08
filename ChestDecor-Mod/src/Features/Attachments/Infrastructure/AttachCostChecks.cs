// AttachCostChecks.cs - Checks whether the player can pay a piece, recipe or material cost, through the game's own
// Player methods.

using System;
using ChestDecor.Configuration;
using ChestDecor.Core;
using KydlCore.Common;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Checks whether the player can pay a piece, recipe or material cost, through the game's own Player methods.
/// </summary>
internal static class AttachCostChecks
{
    internal static bool CheckPiece(Player player, AttachEntry entry, out string reason)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostChecks.CheckPiece", RuleLog.StatusSeconds,
                $"AttachCostChecks.CheckPiece(player={player}, entry={entry})");
        }

        reason = null;
        Piece piece = entry.Piece;
        if (piece == null)
        {
            reason = "Not available";
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCostChecks.CheckPiece:166", RuleLog.StatusSeconds,
                        $"AttachCostChecks.CheckPiece: returns false (line 166) - inputs (player={player}, " +
                        $"entry={entry})");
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
                    ModLog.Every("AttachCostChecks.CheckPiece:171", RuleLog.StatusSeconds,
                        $"AttachCostChecks.CheckPiece: returns false (line 171) - inputs (player={player}, " +
                        $"entry={entry})");
                }

                return false;
            }
        }

        // No crafting station is needed: the piece is only an attachment that can't be taken off the chest again.
        if (!HavePiece(player, piece, AttachCost.CanBuildMode))
        {
            reason = "Missing materials";
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCostChecks.CheckPiece:178", RuleLog.StatusSeconds,
                        $"AttachCostChecks.CheckPiece: returns false (line 178) - inputs (player={player}, " +
                        $"entry={entry})");
                }

                return false;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCostChecks.CheckPiece:180", RuleLog.StatusSeconds,
                    $"AttachCostChecks.CheckPiece: returns true (line 180) - inputs (player={player}, entry={entry})");
            }

            return true;
        }
    }

    internal static bool CheckRecipe(Player player, AttachEntry entry, out string reason)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostChecks.CheckRecipe", RuleLog.StatusSeconds,
                $"AttachCostChecks.CheckRecipe(player={player}, entry={entry})");
        }

        reason = null;
        Recipe recipe = entry.Recipe;
        if (recipe == null)
        {
            reason = "Not available";
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCostChecks.CheckRecipe:188", RuleLog.StatusSeconds,
                        $"AttachCostChecks.CheckRecipe: returns false (line 188) - inputs (player={player}, " +
                        $"entry={entry})");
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
                    ModLog.Every("AttachCostChecks.CheckRecipe:193", RuleLog.StatusSeconds,
                        $"AttachCostChecks.CheckRecipe: returns false (line 193) - inputs (player={player}, " +
                        $"entry={entry})");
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
                    ModLog.Every("AttachCostChecks.CheckRecipe:200", RuleLog.StatusSeconds,
                        $"AttachCostChecks.CheckRecipe: returns false (line 200) - inputs (player={player}, " +
                        $"entry={entry})");
                }

                return false;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCostChecks.CheckRecipe:202", RuleLog.StatusSeconds,
                    $"AttachCostChecks.CheckRecipe: returns true (line 202) - inputs (player={player}, entry={entry})");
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
            ModLog.Every("AttachCostChecks.IsRecipeKnown", RuleLog.StatusSeconds,
                $"AttachCostChecks.IsRecipeKnown(player={player}, sharedName={sharedName})");
        }

        if (AttachCost.RecipeKnownM == null)
        {
#pragma warning disable S4055 // D-030: a log text, not a UI string
            WarnOnce("Player.IsRecipeKnown was not found, so 'Require Known Recipe' treats every recipe as unknown.");
#pragma warning restore S4055
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCostChecks.IsRecipeKnown:215", RuleLog.StatusSeconds,
                        $"AttachCostChecks.IsRecipeKnown: returns false (line 215) - inputs (player={player}, " +
                        $"sharedName={sharedName})");
                }

                return false;
            }
        }

        try
        {
            {
                bool returnedAt218 = (bool)AttachCost.RecipeKnownM.Invoke(player, new object[] { sharedName });
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCostChecks.IsRecipeKnown:218", RuleLog.StatusSeconds,
                        $"AttachCostChecks.IsRecipeKnown: returns {returnedAt218} (line 218)");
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
                    ModLog.Every("AttachCostChecks.IsRecipeKnown:222", RuleLog.StatusSeconds,
                        $"AttachCostChecks.IsRecipeKnown: returns false (line 222) - inputs (player={player}, " +
                        $"sharedName={sharedName})");
                }

                return false;
            }
        }
    }

    internal static void WarnOnce(string message)
    {
        if (AttachCost.Warned.Add(message))
        {
            ModLog.Warn(message);
        }
    }

    internal static bool HaveRecipeItems(Player player, Recipe recipe, bool skipIgnored = true)
    {
        if (AttachCost.HaveRecipeItemsM != null)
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
                    bool returnedAt239 = (bool)AttachCost.HaveRecipeItemsM.Invoke(player,
                        AttachCostReflection.BuildArgs(AttachCost.HaveRecipeItemsM, recipe));
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("AttachCostChecks.HaveRecipeItems:239", RuleLog.StatusSeconds,
                            $"AttachCostChecks.HaveRecipeItems: returns {returnedAt239} (line 239)");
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
                ModLog.Every("AttachCostChecks.HaveRecipeItems:243", RuleLog.StatusSeconds,
                    $"AttachCostChecks.HaveRecipeItems: returns {returnedAt243} (line 243)");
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
        bool canBuildMode = mode == AttachCost.CanBuildMode;
        bool have;

        // The game can't be asked: materials fall back to an inventory count, but "is it known" must not pass by
        // default, so that check answers no.
        if (AttachCost.HavePieceM == null)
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
            ModLog.Every("AttachCostChecks.HavePiece", RuleLog.StatusSeconds,
                $"AttachCostChecks.HavePiece: returns {have} - piece={piece.name}, mode={mode}, game method " +
                $"{AttachCost.HavePieceM != null}");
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
            have = (bool)AttachCost.HavePieceM.Invoke(player,
                AttachCostReflection.BuildArgs(AttachCost.HavePieceM, piece, mode));
        }
        catch (Exception e)
        {
            ModLog.Verbose(
                $"AttachCostChecks.AskGameForPiece: {e.GetType().FullName}: {e.Message} in HaveRequirements " +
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

        ModLog.Verbose($"AttachCostChecks.AskGameForPiece: returns {have} - piece={piece.name}, mode={mode}");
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
                if (Counts(req, skipIgnored) &&
                    AttachCost.Count(player, req.m_resItem.m_itemData.m_shared.m_name) < req.m_amount)
                {
                    missing = req.m_resItem.name;
                    break;
                }
            }
        }

        bool have = missing == null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostChecks.HaveByHand", RuleLog.StatusSeconds,
                $"AttachCostChecks.HaveByHand: returns {have} - missing {missing ?? "<none>"}, " +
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
            ModLog.Every("AttachCostChecks.Counts", RuleLog.StatusSeconds,
                $"AttachCostChecks.Counts: returns {counts} - item {(req != null ? req.m_resItem : null)}");
        }

        return counts;
    }
}
