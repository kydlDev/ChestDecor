// AttachText.cs - Texts of catalog entries: localised names, row signatures, normalised and shortened lists.

using System;
using System.Collections.Generic;
using System.Text;
using ChestDecor.Core;
using KydlCore.Common;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Texts of catalog entries: localised names, row signatures, normalised and shortened lists.
/// </summary>
internal static class AttachText
{
    internal static string Localize(string key, string fallback)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachText.Localize", RuleLog.StatusSeconds,
                $"AttachText.Localize(key={key}, fallback={fallback})");
        }

        if (string.IsNullOrEmpty(key))
        {
            string localize = fallback;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachText.Localize:412", RuleLog.StatusSeconds,
                    $"AttachText.Localize: returns {localize} (line 412)");
            }

            return localize;
        }

        try
        {
            string text = Localization.instance.Localize(key);
            {
                string localizeResult = string.IsNullOrEmpty(text) ? fallback : text;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachText.Localize:416", RuleLog.StatusSeconds,
                        $"AttachText.Localize: returns {localizeResult} (line 416)");
                }

                return localizeResult;
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"AttachText.Localize: {ex.GetType().FullName}: {ex.Message} while localising {key} - using the " +
                $"fallback text");
            {
                string fallbackResult = fallback;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachText.Localize:418", RuleLog.StatusSeconds,
                        $"AttachText.Localize: returns {fallbackResult} (line 418)");
                }

                return fallbackResult;
            }
        }
    }

    /// <summary>
    ///     What a row looks like to the player: its name, icon and recipe. Equal signatures are duplicates.
    /// </summary>
    internal static string RowSignature(AttachEntry entry)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachText.RowSignature", RuleLog.StatusSeconds,
                $"AttachText.RowSignature(entry={entry})");
        }

        var sb = new StringBuilder();
        sb.Append(entry.DisplayName).Append('|');
        sb.Append(entry.Icon != null ? entry.Icon.GetInstanceID().ToString() : entry.Prefab).Append('|');

        Piece.Requirement[] reqs = entry.Requirements;
        if (reqs != null)
        {
            foreach (Piece.Requirement req in reqs)
            {
                if (req == null || req.m_resItem == null || req.m_amount <= 0 || IgnoredIngredients.IsIgnored(req))
                {
                    continue;
                }

                sb.Append(req.m_resItem.gameObject.name).Append('x').Append(req.m_amount).Append(',');
            }
        }

        {
            string toString = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachText.RowSignature:437", RuleLog.StatusSeconds,
                    $"AttachText.RowSignature: returns {toString} (line 437)");
            }

            return toString;
        }
    }

    internal static string Normalize(string text)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachText.Normalize", RuleLog.StatusSeconds, $"AttachText.Normalize(text={text})");
        }

        if (string.IsNullOrEmpty(text))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachText.Normalize:443", RuleLog.StatusSeconds,
                    $"AttachText.Normalize: returns \"\" (line 443) - inputs (text={text})");
            }

            return "";
        }

        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }

        {
            string toString = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachText.Normalize:448", RuleLog.StatusSeconds,
                    $"AttachText.Normalize: returns {toString} (line 448)");
            }

            return toString;
        }
    }

    internal static string Shorten(List<string> names, int max)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachText.Shorten", RuleLog.StatusSeconds,
                $"AttachText.Shorten(names={names}, max={max})");
        }

        if (names.Count <= max)
        {
            string join = string.Join(", ", names);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachText.Shorten:454", RuleLog.StatusSeconds,
                    $"AttachText.Shorten: returns {join} (line 454)");
            }

            return join;
        }

        {
            string shorten = string.Join(", ", names.GetRange(0, max)) + $" +{names.Count - max} more";
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachText.Shorten:455", RuleLog.StatusSeconds,
                    $"AttachText.Shorten: returns {shorten} (line 455)");
            }

            return shorten;
        }
    }
}
