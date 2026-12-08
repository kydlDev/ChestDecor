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
            string returnedAt412 = fallback;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachText.Localize:412", RuleLog.StatusSeconds,
                    $"AttachText.Localize: returns {returnedAt412} (line 412)");
            }

            return returnedAt412;
        }

        try
        {
            string text = Localization.instance.Localize(key);
            {
                string returnedAt416 = string.IsNullOrEmpty(text) ? fallback : text;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachText.Localize:416", RuleLog.StatusSeconds,
                        $"AttachText.Localize: returns {returnedAt416} (line 416)");
                }

                return returnedAt416;
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"AttachText.Localize: {ex.GetType().FullName}: {ex.Message} while localising {key} - using the " +
                $"fallback text");
            {
                string returnedAt418 = fallback;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachText.Localize:418", RuleLog.StatusSeconds,
                        $"AttachText.Localize: returns {returnedAt418} (line 418)");
                }

                return returnedAt418;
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
            string returnedAt437 = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachText.RowSignature:437", RuleLog.StatusSeconds,
                    $"AttachText.RowSignature: returns {returnedAt437} (line 437)");
            }

            return returnedAt437;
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
            string returnedAt448 = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachText.Normalize:448", RuleLog.StatusSeconds,
                    $"AttachText.Normalize: returns {returnedAt448} (line 448)");
            }

            return returnedAt448;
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
            string returnedAt454 = string.Join(", ", names);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachText.Shorten:454", RuleLog.StatusSeconds,
                    $"AttachText.Shorten: returns {returnedAt454} (line 454)");
            }

            return returnedAt454;
        }

        {
            string returnedAt455 = string.Join(", ", names.GetRange(0, max)) + $" +{names.Count - max} more";
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachText.Shorten:455", RuleLog.StatusSeconds,
                    $"AttachText.Shorten: returns {returnedAt455} (line 455)");
            }

            return returnedAt455;
        }
    }
}
