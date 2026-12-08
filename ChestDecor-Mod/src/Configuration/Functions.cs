// Functions.cs - which functionalities of Chest Decor are on (PROJECT_RULES 11, user 2026-10-30)

using ChestDecor.Core;
using KydlCore.Common;

namespace ChestDecor.Configuration;

/// <summary>
///     Which functionalities of Chest Decor are on (PROJECT_RULES 11, user 2026-10-30). Pure: no game types, unit
///     tested. A functionality works only when [General] Enable Mod AND its own [Section] Enable are on. Off = does
///     nothing and its UI is hidden. Functionalities: Colours (page 0), Attachments (pages 1 "Attach items" and 2
///     "Position items"), Camera (the orbit camera in the window).
/// </summary>
internal static class Functions
{
    /// Expected outcome: true only when both switches are on.
    internal static bool IsOn(bool enableAll, bool own)
    {
        bool returnedAt17 = enableAll && own;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Functions.IsOn:17", RuleLog.StatusSeconds, $"Functions.IsOn: returns {returnedAt17}");
        }

        return returnedAt17;
    }

    /// Which of the three window pages are shown: Colours, Attach items, Position items (the last two belong to
    /// Attachments).
    internal static bool[] Pages(bool colours, bool attachments)
    {
        bool[] returnedAt24 = new[] { colours, attachments, attachments };
        if (RuleLog.IsOn())
        {
            ModLog.Every("Functions.Pages:24", RuleLog.StatusSeconds, $"Functions.Pages: returns {returnedAt24}");
        }

        return returnedAt24;
    }

    /// The first page that is shown, or -1 when none is (then the window has nothing to show and is not opened).
    internal static int FirstPage(bool[] pages)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Functions.FirstPage", RuleLog.StatusSeconds, $"Functions.FirstPage(pages={pages})");
        }

        if (pages == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Functions.FirstPage:22", RuleLog.StatusSeconds,
                    $"Functions.FirstPage: returns -1 (line 22) - inputs (pages={pages})");
            }

            return -1;
        }

        for (int i = 0; i < pages.Length; i++)
        {
            if (pages[i])
            {
                int returnedAt23 = i;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Functions.FirstPage:23", RuleLog.StatusSeconds,
                        $"Functions.FirstPage: returns {returnedAt23} (line 23)");
                }

                return returnedAt23;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Functions.FirstPage:24", RuleLog.StatusSeconds,
                    $"Functions.FirstPage: returns -1 (line 24) - inputs (pages={pages})");
            }

            return -1;
        }
    }

    /// True when `page` exists and is shown.
    internal static bool PageShown(bool[] pages, int page)
    {
        bool returnedAt75 = pages != null && page >= 0 && page < pages.Length && pages[page];
        if (RuleLog.IsOn())
        {
            ModLog.Every("Functions.PageShown:75", RuleLog.StatusSeconds,
                $"Functions.PageShown: returns {returnedAt75}");
        }

        return returnedAt75;
    }
}
