using System;
using System.Collections.Generic;
using ChestDecor.Ui;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.UIElements;
using ChestDecor.Core;

namespace ChestDecor;

/// <summary>
/// The "Attach items" tab, game side: category filter (KY-Items only while one of the user's own items is listed), search, paging, the
/// rows' cost check and the attach action (pay and save). AttachView (Unity project) draws it.
/// </summary>
internal sealed class AttachPage : IAttachActions
{
    static AttachPage _page;
    static ChestDecorator Decor { get { return ChestDecorUI.Decor; } }

    // filter id -> category. Order = order on screen; "kyitems" is appended only when the catalog has KY-Items.
    static readonly string[] FilterIds = { "all", "trophy", "trader", "produce", "drop", "food", "ammo", "weapon", "armor", "decor" };
    static readonly AttachCategory[] FilterValues =
    {
        AttachCategory.None, AttachCategory.Trophy, AttachCategory.Trader, AttachCategory.Produce, AttachCategory.Drop,
        AttachCategory.Food, AttachCategory.Ammo, AttachCategory.Weapon, AttachCategory.Armor, AttachCategory.Decor
    };
    internal const string KyFilterId = "kyitems";

    AttachView _view;
    readonly List<AttachEntry> _filtered = new List<AttachEntry>();
    readonly List<AttachEntry> _shown = new List<AttachEntry>();
    string _filter = "all", _search = "";
    int _pageIndex;
    float _nextRefresh;
    bool _built;

    static int PerPage { get { return ModSettings.AttachRowsPerPage.Value; } }

    /// The window is opening: filter, search and paging start fresh. The list itself is built when the tab is first shown (it is expensive).
    internal static void Open(VisualElement page)
    {
        _page = new AttachPage();
        _page._view = new AttachView(page, ChestDecorUI.T, _page);
        ModLog.Verbose($"AttachPage: opened (list is built when the tab is shown, filter={_page._filter})");
    }

    internal static void Close() { _page = null; }

    /// Per-frame hook: keeps the affordable / missing state of the visible rows current.
    internal static void Tick()
    {
        if (RuleLog.IsOn()) ModLog.Every("AttachPage.Tick", 2d, $"AttachPage.Tick: page open={(_page != null)}");
        if (_page == null || !_page._built || ChestDecorUI.Tab != ChestDecorTab.Attach) { if (RuleLog.IsOn()) ModLog.Every("AttachPage.Tick:53", 2d, $"AttachPage.Tick: returns (line 53) - when _page == null || !_page._built || ChestDecorUI.Tab != ChestDecorTab.Attach: _page={(_page)}, ChestDecorUI.Tab={(ChestDecorUI.Tab)}, ChestDecorTab.Attach={(ChestDecorTab.Attach)}"); return; }
        if (Time.unscaledTime < _page._nextRefresh) { if (RuleLog.IsOn()) ModLog.Every("AttachPage.Tick:54", 2d, $"AttachPage.Tick: returns (line 54) - when Time.unscaledTime < _page._nextRefresh: Time.unscaledTime={(Time.unscaledTime)}, _page._nextRefresh={(_page._nextRefresh)}"); return; }
        RefreshRows();
    }

    static AttachCategory CategoryOf(string id)
    {
        if (RuleLog.IsOn()) ModLog.Every("AttachPage.CategoryOf", 2d, $"AttachPage.CategoryOf(id={id})");
        if (id == KyFilterId) { var returnedAt61 = AttachCategory.KyItems; if (RuleLog.IsOn()) ModLog.Every("AttachPage.CategoryOf:61", 2d, $"AttachPage.CategoryOf: returns {returnedAt61} (line 61)"); return returnedAt61; }
        int i = Array.IndexOf(FilterIds, id);
        { var returnedAt63 = i >= 0 ? FilterValues[i] : AttachCategory.None; if (RuleLog.IsOn()) ModLog.Every("AttachPage.CategoryOf:63", 2d, $"AttachPage.CategoryOf: returns {returnedAt63} (line 63)"); return returnedAt63; }
    }

    /// Filters, search and the page; then the rows. Expected outcome: returns the number of entries that pass the filter.
    internal static int RefreshList()
    {
        if (_page == null || Decor == null) { if (RuleLog.IsOn()) ModLog.Every("AttachPage.RefreshList:69", 2d, $"AttachPage.RefreshList: returns 0 (line 69) - when _page == null || Decor == null: _page={(_page)}, Decor={(Decor)}"); return 0; }
        var p = _page;
        p._built = true;
        bool ky = AttachCatalog.HasKyItems;
        if (p._filter == KyFilterId && !ky) { ModLog.Verbose($"AttachPage: KY-Items filter gone (no KY-Items listed any more) - back to All (filter was {p._filter})"); p._filter = "all"; }
        var filters = new List<KeyValuePair<string, string>>();
        foreach (var id in FilterIds) filters.Add(new KeyValuePair<string, string>(id, ChestDecorUI.T("chestdecor_filter_" + id)));
        if (ky) filters.Add(new KeyValuePair<string, string>(KyFilterId, ChestDecorUI.T("chestdecor_filter_kyitems")));
        p._view.ShowFilters(filters, p._filter);

        p._filtered.Clear();
        var cat = CategoryOf(p._filter);
        var search = p._search != null ? p._search.Trim() : "";
        foreach (var entry in AttachCatalog.Entries)
        {
            if (!entry.Listed) continue;      // the catalog already left out the hidden items, and the test items unless they are wanted
            if (cat != AttachCategory.None && (entry.Categories & cat) == 0) continue;
            if (search.Length > 0 && entry.DisplayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0 &&
                entry.Prefab.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
            p._filtered.Add(entry);
        }
        int pages = Mathf.Max(1, Mathf.CeilToInt(p._filtered.Count / (float)PerPage));
        p._pageIndex = Mathf.Clamp(p._pageIndex, 0, pages - 1);
        p._view.ShowPage(p._pageIndex, pages, p._filtered.Count == 0);
        ModLog.Verbose("AttachPage: filter '" + p._filter + "', search '" + search + "' -> " + p._filtered.Count + " entr(ies), page " + (p._pageIndex + 1) + " / " + pages +
                       (ky ? " (KY-Items button shown, " + AttachCatalog.KyListed + " item(s))" : ""));
        RefreshRows();
        { var returnedAt96 = p._filtered.Count; if (RuleLog.IsOn()) ModLog.Every("AttachPage.RefreshList:96", 2d, $"AttachPage.RefreshList: returns {returnedAt96} (line 96)"); return returnedAt96; }
    }

    /// The rows of the current page with their cost state. Expected outcome: returns the number of rows shown.
    internal static int RefreshRows()
    {
        if (RuleLog.IsOn()) ModLog.Every("AttachPage.RefreshRows", 2d, $"AttachPage.RefreshRows: page open={(_page != null)}, refresh every {ModSettings.AttachRefreshSeconds.Value} s");
        if (_page == null || Decor == null || !_page._built) { if (RuleLog.IsOn()) ModLog.Every("AttachPage.RefreshRows:103", 2d, $"AttachPage.RefreshRows: returns 0 (line 103) - when _page == null || Decor == null || !_page._built: _page={(_page)}, Decor={(Decor)}"); return 0; }
        var p = _page;
        p._nextRefresh = Time.unscaledTime + ModSettings.AttachRefreshSeconds.Value;
        var player = Player.m_localPlayer;
        int max = Decor.MaxAttachments;
        bool full = ChestDecorUI.SavedAtt.Count >= max;
        p._shown.Clear();
        var rows = new List<AttachRowData>();
        for (int i = p._pageIndex * PerPage; i < p._filtered.Count && rows.Count < PerPage; i++)
        {
            var entry = p._filtered[i];
            string reason;
            bool ok = AttachCost.Evaluate(player, entry, out reason);
            var cost = AttachCost.Describe(entry);
            rows.Add(new AttachRowData
            {
                Icon = entry.Icon, Name = entry.RowLabel ?? entry.DisplayName,
                Cost = ok || string.IsNullOrEmpty(reason) ? cost : cost + "\n" + reason,
                Affordable = ok, CanAttach = ok && !full
            });
            p._shown.Add(entry);
        }
        int shown = p._view.ShowRows(rows, PerPage);
        p._view.ShowCount(ChestDecorUI.SavedAtt.Count, max);
        { var returnedAt127 = shown; if (RuleLog.IsOn()) ModLog.Every("AttachPage.RefreshRows:127", 2d, $"AttachPage.RefreshRows: returns {returnedAt127} (line 127)"); return returnedAt127; }
    }

    // --- IAttachActions --------------------------------------------------------------------------------------------------------
    public void Filter(string id)
    {
        ModLog.Verbose("AttachPage: filter '" + id + "' chosen");
        _filter = id; _pageIndex = 0;
        RefreshList();
    }

    public void Search(string text)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"AttachPage.Search(text={text})");
        _search = text ?? ""; _pageIndex = 0;
        RefreshList();
    }

    public void Page(int delta)
    {
        if (RuleLog.IsOn()) ModLog.Verbose($"AttachPage.Page(delta={delta})");
        _pageIndex += delta;
        RefreshList();
    }

    public void Attach(int row)
    {
        if (Decor == null || row < 0 || row >= _shown.Count) { if (RuleLog.IsOn()) ModLog.Every("AttachPage.Attach:154", 2d, $"AttachPage.Attach: returns (line 154) - inputs (row={row})"); return; }
        var entry = _shown[row];
        var player = Player.m_localPlayer;
        if (entry == null || player == null) { if (RuleLog.IsOn()) ModLog.Every("AttachPage.Attach:157", 2d, $"AttachPage.Attach: returns (line 157) - inputs (row={row})"); return; }
        ModLog.Verbose("AttachPage: attach '" + entry.Prefab + "' clicked (" + entry.Categories + ", cost " + entry.Cost + ")");
        if (!ChestDecorUI.CanChangeAttachments()) return;      // before anything is paid

        if (ChestDecorUI.SavedAtt.Count >= Decor.MaxAttachments) { ChestDecorUI.Toast("This chest can't hold more attachments."); { if (RuleLog.IsOn()) ModLog.Every("AttachPage.Attach:161", 2d, $"AttachPage.Attach: returns (line 161) - inputs (row={row})"); return; } }
        if (!AttachVisuals.GetModel(entry.Object).Valid) { ChestDecorUI.Toast(entry.DisplayName + " has no model that can be shown."); { if (RuleLog.IsOn()) ModLog.Every("AttachPage.Attach:162", 2d, $"AttachPage.Attach: returns (line 162) - inputs (row={row})"); return; } }
        string reason;
        if (!AttachCost.Evaluate(player, entry, out reason))
        {
            ChestDecorUI.Toast(string.IsNullOrEmpty(reason) ? "You can't afford that." : reason);
            RefreshRows();
            { if (RuleLog.IsOn()) ModLog.Every("AttachPage.Attach:168", 2d, $"AttachPage.Attach: returns (line 168) - inputs (row={row})"); return; }
        }

        var charged = !AttachCost.IsFree(player);     // a free attachment is never refunded later
        // Exactly what is taken now. It is stored on the attachment, so removing it later returns these materials
        // even if the recipe, the build cost or the config has changed by then.
        var cost = charged ? AttachPayment.CostOf(entry) : new List<PaidMaterial>();
        if (!AttachPayment.Pay(player, entry)) { ModLog.Warn("AttachPage: paying for '" + entry.Prefab + "' failed"); ChestDecorUI.Toast("Could not pay for " + entry.DisplayName + "."); return; }

        var attachment = Decor.CreateDefault(entry.Prefab, ChestDecorUI.SavedAtt.Count);
        attachment.Paid = charged;
        attachment.Cost = cost;
        ChestDecorUI.SavedAtt.Add(attachment);
        ChestDecorUI.WorkAtt.Add(attachment.Clone());

        if (!Decor.SaveAttachments(ChestDecorUI.SavedAtt))
        {
            // couldn't write to the chest: undo, and give the cost back
            ChestDecorUI.SavedAtt.RemoveAt(ChestDecorUI.SavedAtt.Count - 1);
            ChestDecorUI.WorkAtt.RemoveAt(ChestDecorUI.WorkAtt.Count - 1);
            AttachPayment.Refund(player, player.transform.position, attachment);   // gives back exactly what was just paid
            ModLog.Warn("AttachPage: saving '" + entry.Prefab + "' to the chest failed - payment returned");
            ChestDecorUI.Toast("Could not attach to the chest.");
            RefreshRows();
            { if (RuleLog.IsOn()) ModLog.Every("AttachPage.Attach:192", 2d, $"AttachPage.Attach: returns (line 192) - inputs (row={row})"); return; }
        }

        Decor.ShowAttachments(ChestDecorUI.WorkAtt);      // keeps any unsaved position edits of the other items
        PositionPage.SelectedIndex = ChestDecorUI.WorkAtt.Count - 1;
        ModLog.Check("AttachPage: attachments on the chest after attaching", ChestDecorUI.SavedAtt.Count, ChestDecorUI.WorkAtt.Count, 0, "");
        ModLog.Verbose("AttachPage: attached '" + entry.Prefab + "' (" + (charged ? cost.Count + " material(s) paid" : "free") + "), now " + ChestDecorUI.SavedAtt.Count + " / " + Decor.MaxAttachments);
        ChestDecorUI.Toast("Attached " + entry.DisplayName);
        RefreshRows();
    }
}
