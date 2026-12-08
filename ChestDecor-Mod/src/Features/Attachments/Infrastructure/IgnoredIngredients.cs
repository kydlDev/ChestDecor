// IgnoredIngredients.cs - ingredients that are left out of every recipe / piece cost in this mod (shown cost, ...

using System;
using System.Collections.Generic;
using ChestDecor.Configuration;
using ChestDecor.Core;
using KydlCore.Common;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Ingredients that are left out of every recipe / piece cost in this mod (shown cost, can-I-afford check, payment,
///     refund). Some recipes list extra items such as the Battle Idol or Protection Idol that are only needed to
///     upgrade the item, never to craft it, so attachments must not ask for them. The Battle Idols (prefabs
///     Upgrader1Weapon .. Upgrader7Weapon) and Protection Idols (Upgrader1Armor .. Upgrader7Armor) are always ignored;
///     the "Ignored Ingredients" setting adds more. Matching is forgiving about spelling but exact about the name:
///     names are lower-cased and stripped of spaces, underscores and symbols, and an ingredient is ignored when its
///     prefab name or its item name is one of the configured names. A part of a name is not enough, so a short entry
///     can't hide unrelated ingredients. ("BattleIdol" matches the prefab "BattleIdol", the item name
///     "$item_battleidol" and "Battle Idol", but not "BattleIdolUpgrade".)
/// </summary>
internal static class IgnoredIngredients
{
    private static string[] _tokens;

    internal static void Invalidate()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"IgnoredIngredients.Invalidate: token list dropped (was loaded {_tokens != null})");
        }

        _tokens = null;
    }

    /// <summary>True when this ingredient should not count towards the cost.</summary>
    internal static bool IsIgnored(Piece.Requirement req)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("IgnoredIngredients.IsIgnored", RuleLog.StatusSeconds,
                $"IgnoredIngredients.IsIgnored(req={req})");
        }

        if (req == null || req.m_resItem == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("IgnoredIngredients.IsIgnored:33", RuleLog.StatusSeconds,
                    $"IgnoredIngredients.IsIgnored: returns false (line 33) - inputs (req={req})");
            }

            return false;
        }

        string[] tokens = Tokens();
        if (tokens.Length == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("IgnoredIngredients.IsIgnored:36", RuleLog.StatusSeconds,
                    $"IgnoredIngredients.IsIgnored: returns false (line 36) - inputs (req={req})");
            }

            return false;
        }

        string prefab =
            AttachCatalog.Normalize(req.m_resItem.gameObject != null ? req.m_resItem.gameObject.name : null);
        string shared = null;
        string sharedBare = null;
        try
        {
            ItemDrop.ItemData data = req.m_resItem.m_itemData;
            string key = data != null && data.m_shared != null ? data.m_shared.m_name : null;
            shared = AttachCatalog.Normalize(key);
            sharedBare = AttachCatalog.Normalize(StripKey(key)); // "$item_battleidol" -> "battleidol"
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"IgnoredIngredients: {ex.GetType().FullName}: {ex.Message} (item data not ready, prefab={prefab}) - " +
                $"the prefab name has to do");
        }

        foreach (string token in tokens)
        {
            if (prefab == token)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("IgnoredIngredients.IsIgnored:52", RuleLog.StatusSeconds,
                        $"IgnoredIngredients.IsIgnored: returns true (line 52) - inputs (req={req})");
                }

                return true;
            }

            if (shared != null && (shared == token || sharedBare == token))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("IgnoredIngredients.IsIgnored:53", RuleLog.StatusSeconds,
                        $"IgnoredIngredients.IsIgnored: returns true (line 53) - inputs (req={req})");
                }

                return true;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("IgnoredIngredients.IsIgnored:55", RuleLog.StatusSeconds,
                    $"IgnoredIngredients.IsIgnored: returns false (line 55) - inputs (req={req})");
            }

            return false;
        }
    }

    /// <summary>A translation key without its "$" and "item_" prefix.</summary>
    private static string StripKey(string key)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("IgnoredIngredients.StripKey", RuleLog.StatusSeconds,
                $"IgnoredIngredients.StripKey(key={key})");
        }

        if (string.IsNullOrEmpty(key))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("IgnoredIngredients.StripKey:62", RuleLog.StatusSeconds,
                    $"IgnoredIngredients.StripKey: returns \"\" (line 62) - inputs (key={key})");
            }

            return "";
        }

        string text = key.TrimStart('$');
        {
            string returnedAt65 =
                text.StartsWith("item_", StringComparison.OrdinalIgnoreCase) ? text.Substring(5) : text;
            if (RuleLog.IsOn())
            {
                ModLog.Every("IgnoredIngredients.StripKey:65", RuleLog.StatusSeconds,
                    $"IgnoredIngredients.StripKey: returns {returnedAt65} (line 65)");
            }

            return returnedAt65;
        }
    }

    /// <summary>The requirements without the ignored ones. Returns the same array when nothing is ignored.</summary>
    internal static Piece.Requirement[] Filter(Piece.Requirement[] requirements)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("IgnoredIngredients.Filter", RuleLog.StatusSeconds,
                $"IgnoredIngredients.Filter(requirements={requirements})");
        }

        if (requirements == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("IgnoredIngredients.Filter:72", RuleLog.StatusSeconds,
                    $"IgnoredIngredients.Filter: returns null (line 72) - inputs (requirements={requirements})");
            }

            return null;
        }

        bool drop = false;
        foreach (Piece.Requirement req in requirements)
        {
            if (IsIgnored(req))
            {
                drop = true;
                break;
            }
        }

        if (!drop)
        {
            Piece.Requirement[] returnedAt77 = requirements;
            if (RuleLog.IsOn())
            {
                ModLog.Every("IgnoredIngredients.Filter:77", RuleLog.StatusSeconds,
                    $"IgnoredIngredients.Filter: returns {returnedAt77} (line 77)");
            }

            return returnedAt77;
        }

        var kept = new List<Piece.Requirement>(requirements.Length);
        foreach (Piece.Requirement req in requirements)
        {
            if (!IsIgnored(req))
            {
                kept.Add(req);
            }
        }

        {
            Piece.Requirement[] returnedAt82 = kept.ToArray();
            if (RuleLog.IsOn())
            {
                ModLog.Every("IgnoredIngredients.Filter:82", RuleLog.StatusSeconds,
                    $"IgnoredIngredients.Filter: returns {returnedAt82} (line 82)");
            }

            return returnedAt82;
        }
    }

    private static string[] Tokens()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("IgnoredIngredients.Tokens", RuleLog.StatusSeconds,
                $"IgnoredIngredients.Tokens: cached={_tokens != null}");
        }

        if (_tokens != null)
        {
            string[] returnedAt88 = _tokens;
            if (RuleLog.IsOn())
            {
                ModLog.Every("IgnoredIngredients.Tokens:88", RuleLog.StatusSeconds,
                    $"IgnoredIngredients.Tokens: returns {returnedAt88} (line 88)");
            }

            return returnedAt88;
        }

        var list = new List<string>();

        // Always ignored, whatever the config says (a config file keeps the defaults it was first created with): the
        // Battle Idols (Upgrader1Weapon .. Upgrader7Weapon) and Protection Idols (Upgrader1Armor .. Upgrader7Armor).
        for (int level = 1; level <= 7; level++)
        {
            list.Add("upgrader" + level + "weapon");
            list.Add("upgrader" + level + "armor");
        }

        string raw = ModSettings.IgnoredIngredientsSetting != null ? ModSettings.IgnoredIngredientsSetting.Value : "";
        foreach (string part in (raw ?? "").Split(','))
        {
            string token = AttachCatalog.Normalize(part);
            if (token.Length > 0 && !list.Contains(token))
            {
                list.Add(token);
            }
        }

        _tokens = list.ToArray();
        {
            string[] returnedAt108 = _tokens;
            if (RuleLog.IsOn())
            {
                ModLog.Every("IgnoredIngredients.Tokens:108", RuleLog.StatusSeconds,
                    $"IgnoredIngredients.Tokens: returns {returnedAt108} (line 108)");
            }

            return returnedAt108;
        }
    }
}
