// AttachPage.cs - the "Attach items" tab, game side: category filter (KY-Items only while one of the user's own ...

using System;
using System.Collections.Generic;
using System.Linq;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using ChestDecor.Ui;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChestDecor.Presentation.Editor;

/// <summary>
///     The "Attach items" tab, game side: category filter (KY-Items only while one of the user's own items is listed),
///     search, paging, the rows' cost check and the attach action (pay and save). AttachView (Unity project) draws it.
/// </summary>
internal sealed class AttachPage : IAttachActions
{
    internal const string KyFilterId = "kyitems";
    private static AttachPage _page;

    // filter id -> category. Order = order on screen; "kyitems" is appended only when the catalog has KY-Items.
    private static readonly string[] FilterIds =
        { "all", "trophy", "trader", "produce", "drop", "food", "ammo", "weapon", "armor", "decor" };

    private static readonly AttachCategory[] FilterValues =
    {
        AttachCategory.None, AttachCategory.Trophy, AttachCategory.Trader, AttachCategory.Produce, AttachCategory.Drop,
        AttachCategory.Food, AttachCategory.Ammo, AttachCategory.Weapon, AttachCategory.Armor, AttachCategory.Decor
    };

    private readonly List<AttachEntry> _filtered = new();
    private readonly List<AttachEntry> _shown = new();
    private bool _built;
    private string _filter = "all", _search = "";
    private float _nextRefresh;
    private int _pageIndex;

    private AttachView _view;
    private static ChestDecorator Decor => ChestDecorUI.Decor;

    private static int PerPage => ModSettings.AttachRowsPerPage.Value;

    // --- IAttachActions
    // --------------------------------------------------------------------------------------------------------
    public void Filter(string id)
    {
        ModLog.Verbose("AttachPage: filter '" + id + "' chosen");
        _filter = id;
        _pageIndex = 0;
        RefreshList();
    }

    public void Search(string text)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"AttachPage.Search(text={text})");
        }

        _search = text ?? "";
        _pageIndex = 0;
        RefreshList();
    }

    public void Page(int delta)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"AttachPage.Page(delta={delta})");
        }

        _pageIndex += delta;
        RefreshList();
    }

    public void Attach(int row)
    {
        AttachEntry entry = Decor != null && row >= 0 && row < _shown.Count ? _shown[row] : null;
        Player player = Player.m_localPlayer;
        ChestAttachment attachment = null;
        if (entry != null && player != null && MayAttach(entry, player))
        {
            attachment = PayFor(entry, player);
        }

        if (attachment != null)
        {
            Store(entry, player, attachment);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPage.Attach", RuleLog.StatusSeconds,
                $"AttachPage.Attach: row {row}, '{entry?.Prefab}', paid and stored {attachment != null}");
        }
    }

    /// <summary>
    ///     True when the item may be attached now: changes allowed, room on the chest, a model to show and the player
    ///     can pay. Otherwise the player is told why (nothing is paid yet).
    /// </summary>
    private bool MayAttach(AttachEntry entry, Player player)
    {
        ModLog.Verbose("AttachPage: attach '" + entry.Prefab + "' clicked (" + entry.Categories + ", cost " +
                       entry.Cost + ")");
        bool may = false;
        string reason = null;
        if (!EditorGuards.CanChangeAttachments())
        {
            // changes not allowed: CanChangeAttachments already said why
        }
        else if (ChestDecorUI.SavedAtt.Count >= ChestDecorator.MaxAttachments)
        {
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_chest_full"));
        }
        else if (!AttachVisuals.GetModel(entry.Object).Valid)
        {
            ChestDecorUI.Toast(entry.DisplayName + " has no model that can be shown.");
        }
        else if (!AttachCost.Evaluate(player, entry, out reason))
        {
            ChestDecorUI.Toast(string.IsNullOrEmpty(reason) ? "You can't afford that." : reason);
            RefreshRows();
        }
        else
        {
            may = true;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPage.MayAttach", RuleLog.StatusSeconds,
                $"AttachPage.MayAttach: returns {may} - '{entry.Prefab}', reason {reason ?? "<none>"}");
        }

        return may;
    }

    /// <summary>
    ///     Takes the cost and returns the new attachment at its default spot, carrying exactly what was taken (removing
    ///     it later returns these materials even if the recipe, the build cost or the config has changed by then). Null
    ///     when the payment failed.
    /// </summary>
    private ChestAttachment PayFor(AttachEntry entry, Player player)
    {
        bool charged = !AttachCost.IsFree(player); // a free attachment is never refunded later
        List<PaidMaterial> cost = charged ? AttachCostRecord.CostOf(entry) : new List<PaidMaterial>();
        ChestAttachment attachment = null;
        if (AttachPayment.Pay(player, entry))
        {
            attachment = Decor.CreateDefault(entry.Prefab, ChestDecorUI.SavedAtt.Count);
            attachment.Paid = charged;
            attachment.Cost = cost;
        }
        else
        {
            ModLog.Warn("AttachPage: paying for '" + entry.Prefab + "' failed");
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_pay_failed").Replace("{0}", entry.DisplayName));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPage.PayFor", RuleLog.StatusSeconds,
                $"AttachPage.PayFor: returns {attachment} - '{entry.Prefab}', charged {charged}, {cost.Count} " +
                $"material(s)");
        }

        return attachment;
    }

    /// <summary>Saves the paid attachment to the chest; when that fails, undoes it and gives the cost back.</summary>
    private void Store(AttachEntry entry, Player player, ChestAttachment attachment)
    {
        ChestDecorUI.SavedAtt.Add(attachment);
        ChestDecorUI.WorkAtt.Add(attachment.Clone());
        bool saved = Decor.SaveAttachments(ChestDecorUI.SavedAtt);
        if (saved)
        {
            Decor.ShowAttachments(ChestDecorUI.WorkAtt); // keeps any unsaved position edits of the other items
            PositionPage.SelectedIndex = ChestDecorUI.WorkAtt.Count - 1;
            ModLog.Check("AttachPage: attachments on the chest after attaching", ChestDecorUI.SavedAtt.Count,
                ChestDecorUI.WorkAtt.Count, 0, "");
            ModLog.Verbose("AttachPage: attached '" + entry.Prefab + "' (" +
                           (attachment.Paid ? attachment.Cost.Count + " material(s) paid" : "free") + "), now " +
                           ChestDecorUI.SavedAtt.Count + " / " + ChestDecorator.MaxAttachments);
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_attached").Replace("{0}", entry.DisplayName));
        }
        else
        {
            // couldn't write to the chest: undo, and give back exactly what was just paid
            ChestDecorUI.SavedAtt.RemoveAt(ChestDecorUI.SavedAtt.Count - 1);
            ChestDecorUI.WorkAtt.RemoveAt(ChestDecorUI.WorkAtt.Count - 1);
            AttachHandOut.Refund(player, player.transform.position, attachment);
            ModLog.Warn("AttachPage: saving '" + entry.Prefab + "' to the chest failed - payment returned");
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_attach_failed"));
        }

        RefreshRows();
    }

    /// The window is opening: filter, search and paging start fresh. The list itself is built when the tab is first
    /// shown (it is expensive).
    internal static void Open(VisualElement page)
    {
        _page = new AttachPage();
        _page._view = new AttachView(page, ChestDecorUI.T, _page);
        ModLog.Verbose($"AttachPage: opened (list is built when the tab is shown, filter={_page._filter})");
    }

    internal static void Close()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"AttachPage.Close: page open={_page != null}");
        }

        _page = null;
    }

    /// Per-frame hook: keeps the affordable / missing state of the visible rows current.
    internal static void Tick()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPage.Tick", RuleLog.StatusSeconds, $"AttachPage.Tick: page open={_page != null}");
        }

        if (_page == null || !_page._built || ChestDecorUI.Tab != ChestDecorTab.Attach)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPage.Tick:53", RuleLog.StatusSeconds,
                    $"AttachPage.Tick: returns (line 53) - when _page == null || !_page._built || ChestDecorUI.Tab " +
                    $"!= ChestDecorTab.Attach: _page={_page}, ChestDecorUI.Tab={ChestDecorUI.Tab}, " +
                    $"ChestDecorTab.Attach={ChestDecorTab.Attach}");
            }

            return;
        }

        if (Time.unscaledTime < _page._nextRefresh)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPage.Tick:54", RuleLog.StatusSeconds,
                    $"AttachPage.Tick: returns (line 54) - when Time.unscaledTime < _page._nextRefresh: " +
                    $"Time.unscaledTime={Time.unscaledTime}, _page._nextRefresh={_page._nextRefresh}");
            }

            return;
        }

        RefreshRows();
    }

    private static AttachCategory CategoryOf(string id)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPage.CategoryOf", RuleLog.StatusSeconds, $"AttachPage.CategoryOf(id={id})");
        }

        if (id == KyFilterId)
        {
            const AttachCategory returnedAt61 = AttachCategory.KyItems;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPage.CategoryOf:61", RuleLog.StatusSeconds,
                    $"AttachPage.CategoryOf: returns {returnedAt61} (line 61)");
            }

            return returnedAt61;
        }

        int i = Array.IndexOf(FilterIds, id);
        {
            AttachCategory returnedAt63 = i >= 0 ? FilterValues[i] : AttachCategory.None;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPage.CategoryOf:63", RuleLog.StatusSeconds,
                    $"AttachPage.CategoryOf: returns {returnedAt63} (line 63)");
            }

            return returnedAt63;
        }
    }

    /// Filters, search and the page; then the rows. Expected outcome: returns the number of entries that pass the
    /// filter.
    internal static int RefreshList()
    {
        if (_page == null || Decor == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPage.RefreshList:69", RuleLog.StatusSeconds,
                    $"AttachPage.RefreshList: returns 0 (line 69) - when _page == null || Decor == null: " +
                    $"_page={_page}, Decor={Decor}");
            }

            return 0;
        }

        AttachPage p = _page;
        p._built = true;
        bool ky = AttachCatalog.HasKyItems;
        if (p._filter == KyFilterId && !ky)
        {
            ModLog.Verbose(
                $"AttachPage: KY-Items filter gone (no KY-Items listed any more) - back to All (filter " +
                $"was {p._filter})");
            p._filter = "all";
        }

        p._view.ShowFilters(FiltersShown(ky), p._filter);
        AttachCategory cat = CategoryOf(p._filter);
        string search = p._search != null ? p._search.Trim() : "";
        p._filtered.Clear();
        // the catalog already left out the hidden items, and the test items unless they are wanted
        p._filtered.AddRange(AttachCatalog.Entries.Where(e => e.Listed && Passes(e, cat, search)));

        int pages = Mathf.Max(1, Mathf.CeilToInt(p._filtered.Count / (float)PerPage));
        p._pageIndex = Mathf.Clamp(p._pageIndex, 0, pages - 1);
        p._view.ShowPage(p._pageIndex, pages, p._filtered.Count == 0);
        ModLog.Verbose("AttachPage: filter '" + p._filter + "', search '" + search + "' -> " + p._filtered.Count +
                       " entr(ies), page " + (p._pageIndex + 1) + " / " + pages +
                       (ky ? " (KY-Items button shown, " + AttachCatalog.KyListed + " item(s))" : ""));
        RefreshRows();
        {
            int returnedAt96 = p._filtered.Count;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPage.RefreshList:96", RuleLog.StatusSeconds,
                    $"AttachPage.RefreshList: returns {returnedAt96} (line 96)");
            }

            return returnedAt96;
        }
    }

    /// <summary>The filter buttons: the fixed ones, plus KY-Items when any is listed.</summary>
    private static List<AttachFilter> FiltersShown(bool ky)
    {
        var filters =
            FilterIds.Select(id => new AttachFilter(id, ChestDecorUI.T("chestdecor_filter_" + id))).ToList();
        if (ky)
        {
            filters.Add(new AttachFilter(KyFilterId, ChestDecorUI.T("chestdecor_filter_kyitems")));
        }

        ModLog.Verbose($"AttachPage.FiltersShown: returns {filters.Count} filter(s), KY-Items {ky}");
        return filters;
    }

    /// <summary>True when the entry is in the category (None = all) and its name or prefab holds the search.</summary>
    private static bool Passes(AttachEntry entry, AttachCategory cat, string search)
    {
        bool inCategory = cat == AttachCategory.None || (entry.Categories & cat) != 0;
        bool found = search.Length == 0 || Mentions(entry.DisplayName, search) || Mentions(entry.Prefab, search);
        bool passes = inCategory && found;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPage.Passes", RuleLog.StatusSeconds,
                $"AttachPage.Passes: returns {passes} - '{entry.Prefab}', category {inCategory}, search {found}");
        }

        return passes;
    }

    /// <summary>True when <paramref name="text" /> holds <paramref name="search" />, case ignored.</summary>
    private static bool Mentions(string text, string search)
    {
        bool mentions = text.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPage.Mentions", RuleLog.StatusSeconds,
                $"AttachPage.Mentions: returns {mentions} - '{search}' in '{text}'");
        }

        return mentions;
    }

    /// <summary>One list row: the entry, its cost and whether the player can pay and attach it now.</summary>
    private static AttachRowData RowOf(Player player, AttachEntry entry, bool full)
    {
        bool ok = AttachCost.Evaluate(player, entry, out string reason);
        string cost = AttachCostText.Describe(entry);
        var row = new AttachRowData
        {
            Icon = entry.Icon,
            Name = entry.RowLabel ?? entry.DisplayName,
            Cost = ok || string.IsNullOrEmpty(reason) ? cost : cost + "\n" + reason,
            Affordable = ok,
            CanAttach = ok && !full
        };
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPage.RowOf", RuleLog.StatusSeconds,
                $"AttachPage.RowOf: returns '{row.Name}', affordable {ok}, can attach {row.CanAttach}");
        }

        return row;
    }

    /// The rows of the current page with their cost state. Expected outcome: returns the number of rows shown.
    internal static int RefreshRows()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachPage.RefreshRows", RuleLog.StatusSeconds,
                $"AttachPage.RefreshRows: page open={_page != null}, refresh " +
                $"every {ModSettings.AttachRefreshSeconds.Value} s");
        }

        if (_page == null || Decor == null || !_page._built)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPage.RefreshRows:103", RuleLog.StatusSeconds,
                    $"AttachPage.RefreshRows: returns 0 (line 103) - when _page == null || Decor == null || " +
                    $"!_page._built: _page={_page}, Decor={Decor}");
            }

            return 0;
        }

        AttachPage p = _page;
        p._nextRefresh = Time.unscaledTime + ModSettings.AttachRefreshSeconds.Value;
        Player player = Player.m_localPlayer;
        int max = ChestDecorator.MaxAttachments;
        bool full = ChestDecorUI.SavedAtt.Count >= max;
        p._shown.Clear();
        var rows = new List<AttachRowData>();
        for (int i = p._pageIndex * PerPage; i < p._filtered.Count && rows.Count < PerPage; i++)
        {
            rows.Add(RowOf(player, p._filtered[i], full));
            p._shown.Add(p._filtered[i]);
        }

        int shown = p._view.ShowRows(rows, PerPage);
        p._view.ShowCount(ChestDecorUI.SavedAtt.Count, max);
        {
            int returnedAt127 = shown;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachPage.RefreshRows:127", RuleLog.StatusSeconds,
                    $"AttachPage.RefreshRows: returns {returnedAt127} (line 127)");
            }

            return returnedAt127;
        }
    }
}
