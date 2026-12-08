// AttachView.cs - one row of the Attach items list as the view shows it

using System;
using System.Collections.Generic;
using KydlCore.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChestDecor.Ui;

/// <summary>One row of the Attach items list as the view shows it.</summary>
internal sealed class AttachRowData
{
    internal bool Affordable; // cost in green, else red
    internal bool CanAttach; // Attach button enabled
    internal string Cost; // cost text (and the reason it can't be attached, on a second line)
    internal Sprite Icon;
    internal string Name;
}

/// <summary>One category filter button: its id (sent back on a click) and its label.</summary>
internal sealed class AttachFilter
{
    internal AttachFilter(string id, string text)
    {
        Id = id;
        Text = text;
    }

    internal string Id { get; }
    internal string Text { get; }
}

/// <summary>The game side of the Attach page (AttachPage in the mod; a stub in the Unity preview).</summary>
internal interface IAttachActions
{
    void Filter(string id);
    void Search(string text);
    void Page(int delta);
    void Attach(int row);
}

/// <summary>
///     The "Attach items" page: category filter buttons (the KY-Items button only when the game side passes it),
///     search, paging, the rows (icon, name, cost, Attach) and the attached-count line. The rows are made once and
///     filled in place, so a refresh never cuts off a click.
/// </summary>
internal sealed class AttachView
{
    private const int SectionGap = 6;
    private const int BarGap = 8;
    private const int SearchMaxLength = 40;
    private const int PageLabelWidth = 110;
    private const int SearchLabelWidth = 90;
    private const int FilterButtonMinWidth = 108;
    private const int RowRadius = 4;
    private const int RowPadVertical = 4;
    private const int RowPadHorizontal = 6;
    private const int RowGap = 3;
    private const int IconSize = 40;
    private const int IconGap = 8;
    private const int NameWidth = 230;
    private const int AttachButtonWidth = 110;

    private readonly IAttachActions _act;
    private readonly VisualElement _filters, _rowsBox;
    private readonly Label _pageLabel, _status;
    private readonly List<Row> _rows = new();

    private readonly Func<string, string> _text;

    internal AttachView(VisualElement page, Func<string, string> text, IAttachActions act)
    {
        _text = text;
        _act = act;
        _filters = new VisualElement();
        _filters.style.flexShrink = 0;
        _filters.style.marginTop = SectionGap;
        page.Add(_filters);

        SearchField = UiControls.TextField(string.Empty, SearchMaxLength, s => _act.Search(s));
        Button prev = UiControls.Button(text("chestdecor_page_prev"), () => _act.Page(-1));
        Button next = UiControls.Button(text("chestdecor_page_next"), () => _act.Page(1));
        _pageLabel = UiKit.TextLabel(string.Empty, TextRole.Body);
        _pageLabel.style.width = PageLabelWidth;
        _pageLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        _pageLabel.style.flexShrink = 0;
        var bar = new VisualElement();
        bar.style.flexDirection = FlexDirection.Row;
        bar.style.alignItems = Align.Center;
        bar.style.flexShrink = 0;
        bar.style.marginTop = BarGap;
        VisualElement searchRow = UiControls.Row(text("chestdecor_search"), SearchField);
        searchRow.style.flexGrow = 1;
        searchRow.style.flexShrink = 1;
        searchRow.Q<Label>().style.width = SearchLabelWidth;
        bar.Add(searchRow);
        bar.Add(prev);
        bar.Add(_pageLabel);
        bar.Add(next);
        page.Add(bar);

        _rowsBox = new VisualElement();
        _rowsBox.style.flexShrink = 0;
        _rowsBox.style.marginTop = SectionGap;
        page.Add(_rowsBox);
        _status = DecorWindowView.Status(string.Empty);
        page.Add(_status);
        page.Add(DecorWindowView.Notes(text,
            new[] { "chestdecor_note_attach1", "chestdecor_note_attach2", "chestdecor_note_attach3" }));
        UiLog.Verbose("AttachView: built");
    }

    internal TextField SearchField { get; }

    /// The filter buttons in screen order; `current` is highlighted. Expected outcome: one button per filter.
    internal int ShowFilters(IReadOnlyList<AttachFilter> filters, string current)
    {
        _filters.Clear();
        VisualElement line = UiControls.Line();
        foreach (AttachFilter f in filters)
        {
            string id = f.Id;
            Button b = UiControls.Button(f.Text, () => _act.Filter(id), id == current);
            b.style.minWidth = FilterButtonMinWidth;
            line.Add(b);
        }

        _filters.Add(line);
        return line.childCount;
    }

    private Row MakeRow(int index)
    {
        var r = new Row();
        r.Root = new VisualElement();
        r.Root.style.flexDirection = FlexDirection.Row;
        r.Root.style.alignItems = Align.Center;
        r.Root.style.flexShrink = 0;
        r.Root.style.backgroundColor = UiKit.PanelLight;
        UiKit.Radius(r.Root, RowRadius);
        UiKit.Pad(r.Root, RowPadVertical, RowPadHorizontal);
        r.Root.style.marginTop = RowGap;
        r.Icon = new VisualElement();
        r.Icon.pickingMode = PickingMode.Ignore;
        r.Icon.style.width = IconSize;
        r.Icon.style.height = IconSize;
        r.Icon.style.flexShrink = 0;
        r.Icon.style.marginRight = IconGap;
        r.Name = UiKit.TextLabel(string.Empty, TextRole.Body);
        r.Name.style.width = NameWidth;
        r.Name.style.flexShrink = 0;
        r.Name.style.whiteSpace = WhiteSpace.Normal;
        r.Cost = UiKit.TextLabel(string.Empty, TextRole.Small);
        r.Cost.style.flexGrow = 1;
        r.Cost.style.flexShrink = 1;
        r.Cost.style.whiteSpace = WhiteSpace.Normal;
        r.Attach = UiControls.Button(_text("chestdecor_attach"), () => _act.Attach(index), true);
        r.Attach.style.width = AttachButtonWidth;
        r.Root.Add(r.Icon);
        r.Root.Add(r.Name);
        r.Root.Add(r.Cost);
        r.Root.Add(r.Attach);
        _rowsBox.Add(r.Root);
        return r;
    }

    /// Fills the rows (`rows.Count` may be less than `perPage`: the rest are hidden). Expected outcome: returns the
    /// number shown.
    internal int ShowRows(IReadOnlyList<AttachRowData> rows, int perPage)
    {
        while (_rows.Count < perPage)
        {
            _rows.Add(MakeRow(_rows.Count));
        }

        int shown = 0;
        for (int i = 0; i < _rows.Count; i++)
        {
            Row r = _rows[i];
            bool on = i < rows.Count && i < perPage;
            r.Root.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on)
            {
                continue;
            }

            AttachRowData d = rows[i];
            r.Icon.style.backgroundImage =
                d.Icon != null ? new StyleBackground(d.Icon) : new StyleBackground(StyleKeyword.None);
            r.Name.text = d.Name ?? "";
            r.Cost.text = d.Cost ?? "";
            UiKit.Tint(r.Cost, d.Affordable ? TextRole.Good : TextRole.Bad);
            DecorWindowView.SetEnabled(r.Attach, d.CanAttach);
            shown++;
        }

        return shown;
    }

    internal void ShowPage(int page, int pages, bool empty)
    {
        _pageLabel.text = empty
            ? _text("chestdecor_no_items")
            : _text("chestdecor_page").Replace("{0}", (page + 1).ToString()).Replace("{1}", pages.ToString());
    }

    internal void ShowCount(int count, int max)
    {
        bool full = count >= max;
        _status.text = _text(full ? "chestdecor_full" : "chestdecor_attached_count").Replace("{0}", count.ToString())
            .Replace("{1}", max.ToString());
        UiKit.Tint(_status, full ? TextRole.Value : TextRole.Body);
    }

    private sealed class Row
    {
        internal Button Attach;
        internal Label Name, Cost;
        internal VisualElement Root, Icon;
    }
}
