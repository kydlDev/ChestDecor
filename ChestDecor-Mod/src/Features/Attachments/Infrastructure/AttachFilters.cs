// AttachFilters.cs - Which catalog entries are tests or hidden from players.

using System.Linq;
using ChestDecor.Core;
using KydlCore.Common;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Which catalog entries are tests or hidden from players.
/// </summary>
internal static class AttachFilters
{
    /// <summary>
    ///     True for developer / test items ("test" anywhere in the prefab name or the shown name). They are kept in the
    ///     catalog (so an item that is already attached still resolves its name and refund) but are only listed while
    ///     the "Show Test Items" setting is on.
    /// </summary>
    internal static bool IsTestEntry(AttachEntry entry)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachFilters.IsTestEntry", RuleLog.StatusSeconds,
                $"AttachFilters.IsTestEntry(entry={entry})");
        }

        if (entry == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachFilters.IsTestEntry:129", RuleLog.StatusSeconds,
                    $"AttachFilters.IsTestEntry: returns false (line 129) - inputs (entry={entry})");
            }

            return false;
        }

        {
            bool returnedAt130 = AttachCatalog.Contains(entry.Prefab, "test") ||
                                 AttachCatalog.Contains(entry.DisplayName, "test");
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachFilters.IsTestEntry:130", RuleLog.StatusSeconds,
                    $"AttachFilters.IsTestEntry: returns {returnedAt130} (line 130)");
            }

            return returnedAt130;
        }
    }

    /// <summary>
    ///     True for the items that are never listed (see <see cref="HiddenNames" />). Like test items they stay in the
    ///     catalog, so an item that is already attached still resolves its name and refund.
    /// </summary>
    internal static bool IsHiddenEntry(AttachEntry entry)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachFilters.IsHiddenEntry", RuleLog.StatusSeconds,
                $"AttachFilters.IsHiddenEntry(entry={entry})");
        }

        if (entry == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachFilters.IsHiddenEntry:153", RuleLog.StatusSeconds,
                    $"AttachFilters.IsHiddenEntry: returns false (line 153) - inputs (entry={entry})");
            }

            return false;
        }

        string prefab = AttachText.Normalize(entry.Prefab);
        string shown = AttachText.Normalize(entry.DisplayName);
        bool hidden = HiddenTokens().Any(token => prefab.Contains(token) || shown.Contains(token));
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachFilters.IsHiddenEntry:returns", RuleLog.StatusSeconds,
                $"AttachFilters.IsHiddenEntry: returns {hidden} - inputs (entry={entry})");
        }

        return hidden;
    }

    /// <summary>
    ///     The <see cref="HiddenNames" /> normalized once (see <see cref="Normalize" />), empty ones dropped.
    /// </summary>
    private static string[] HiddenTokens()
    {
        AttachCatalog.HiddenTokenCache ??= AttachCatalog.HiddenNames.Select(AttachText.Normalize)
            .Where(token => token.Length > 0).ToArray();
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachFilters.HiddenTokens", RuleLog.StatusSeconds,
                $"AttachFilters.HiddenTokens: returns {AttachCatalog.HiddenTokenCache.Length} token(s)");
        }

        return AttachCatalog.HiddenTokenCache;
    }
}
