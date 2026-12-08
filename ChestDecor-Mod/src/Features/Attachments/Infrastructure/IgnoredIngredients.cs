// IgnoredIngredients.cs - ingredients that are left out of every recipe / piece cost in this mod (shown cost, ...

using System;
using System.Collections.Generic;
using System.Linq;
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
    private const int IdolLevels = 7; // Battle / Protection Idols 1 .. 7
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
        string[] tokens = req != null && req.m_resItem != null ? Tokens() : Array.Empty<string>();
        bool ignored = tokens.Length > 0 && NamesOf(req.m_resItem).Any(tokens.Contains);
        if (RuleLog.IsOn())
        {
            ModLog.Every("IgnoredIngredients.IsIgnored", RuleLog.StatusSeconds,
                $"IgnoredIngredients.IsIgnored: returns {ignored} - req={req}, {tokens.Length} token(s)");
        }

        return ignored;
    }

    /// <summary>
    ///     The names an ingredient is matched by: its prefab name, and its shared name with and without the "$item_"
    ///     prefix ("$item_battleidol" -> "battleidol"), all normalised. Names that cannot be read are left out.
    /// </summary>
    private static List<string> NamesOf(ItemDrop item)
    {
        var names = new List<string>();
        string prefab = AttachCatalog.Normalize(item.gameObject != null ? item.gameObject.name : null);
        if (prefab != null)
        {
            names.Add(prefab);
        }

        try
        {
            ItemDrop.ItemData data = item.m_itemData;
            string key = data != null && data.m_shared != null ? data.m_shared.m_name : null;
            string shared = AttachCatalog.Normalize(key);
            if (shared != null)
            {
                names.Add(shared);
                names.Add(AttachCatalog.Normalize(StripKey(key)));
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"IgnoredIngredients: {ex.GetType().FullName}: {ex.Message} (item data not ready, prefab={prefab}) - " +
                $"the prefab name has to do");
        }

        ModLog.Verbose($"IgnoredIngredients.NamesOf: returns {names.Count} name(s) - prefab={prefab}");
        return names;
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
        Piece.Requirement[] kept = requirements;
        if (requirements != null && requirements.Any(IsIgnored))
        {
            kept = requirements.Where(r => !IsIgnored(r)).ToArray();
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("IgnoredIngredients.Filter", RuleLog.StatusSeconds,
                $"IgnoredIngredients.Filter: returns {kept?.Length ?? 0} of {requirements?.Length ?? 0} " +
                $"requirement(s)");
        }

        return kept;
    }

    /// <summary>The ignored names, read once from the config (dropped again by <see cref="Invalidate" />).</summary>
    private static string[] Tokens()
    {
        bool cached = _tokens != null;
        _tokens ??= BuildTokens();
        if (RuleLog.IsOn())
        {
            ModLog.Every("IgnoredIngredients.Tokens", RuleLog.StatusSeconds,
                $"IgnoredIngredients.Tokens: returns {_tokens.Length} token(s), cached {cached}");
        }

        return _tokens;
    }

    /// <summary>
    ///     Always ignored, whatever the config says (a config file keeps the defaults it was first created with): the
    ///     Battle Idols (Upgrader1Weapon .. Upgrader7Weapon) and Protection Idols (Upgrader1Armor .. Upgrader7Armor);
    ///     then every name of the "Ignored Ingredients" setting.
    /// </summary>
    private static string[] BuildTokens()
    {
        var list = new List<string>();
        for (int level = 1; level <= IdolLevels; level++)
        {
            list.Add("upgrader" + level + "weapon");
            list.Add("upgrader" + level + "armor");
        }

        string raw = ModSettings.IgnoredIngredientsSetting != null ? ModSettings.IgnoredIngredientsSetting.Value : "";
        foreach (string token in (raw ?? "").Split(',').Select(AttachCatalog.Normalize))
        {
            if (token.Length > 0 && !list.Contains(token))
            {
                list.Add(token);
            }
        }

        ModLog.Verbose($"IgnoredIngredients.BuildTokens: returns {list.Count} token(s) - setting '{raw}'");
        return list.ToArray();
    }
}
