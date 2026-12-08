// DecorWindowView.cs - the decorate window (shared KydlCore.Ui look): title, the chest's name, a tab bar (Colours ...

using System;
using System.Collections.Generic;
using KydlCore.Ui;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChestDecor.Ui;

/// <summary>
///     The decorate window (shared KydlCore.Ui look): title, the chest's name, a tab bar (Colours / Attach items /
///     Position items) under the title, and one scrolled body that holds the three pages (only the chosen one is
///     shown). Compiled into the mod AND shown by the Unity preview: no game types here; the game side (ChestDecorUI)
///     passes text and callbacks in.
/// </summary>
internal sealed class DecorWindowView
{
    private const int HeaderPadVertical = 8;
    private const int HeaderPadHorizontal = 18;
    private const int HeaderNameGap = 6;
    private const int StatusGap = 8;
    private const int ActionsGap = 12;
    private const int ActionButtonHeight = 44;
    private const int RowButtonHeight = 38;
    private const int SwatchIndent = 46;
    private const int SwatchLeft = 8;
    private const int SwatchTop = 7;
    private const int SwatchWidth = 28;
    private const int SwatchHeight = 22;
    private const int SwatchRadius = 3;
    private const float DisabledOpacity = 0.45f;
    private const int NotesGap = 10;

    internal const int TabCount = 3;

    private static readonly string[] TabKeys =
        { "chestdecor_tab_colors", "chestdecor_tab_attach", "chestdecor_tab_position" };

    internal readonly UiScroll Body;
    internal readonly VisualElement[] Pages = new VisualElement[TabCount];

    internal readonly VisualElement Window;
    private readonly Action<int> _onTab;

    private readonly bool[]
        _shown =
        {
            true, true, true
        }; // which pages exist for the player (a switched-off functionality hides its pages)

    private readonly VisualElement _tabs;
    private readonly Func<string, string> _text;

    /// `pagesShown`: which of the three pages are offered (null = all). A hidden page gets no tab button and is never
    /// chosen.
    internal DecorWindowView(Func<string, string> text, string chestName, Action onClose, Action<int> onTab,
        bool[] pagesShown = null, bool cameraOn = true)
    {
        _text = text;
        _onTab = onTab;
        if (pagesShown != null)
        {
            for (int i = 0; i < TabCount && i < pagesShown.Length; i++)
            {
                _shown[i] = pagesShown[i];
            }
        }

        int first = Array.IndexOf(_shown, true);
        if (first < 0)
        {
            first = 0;
        }

        Window = UiKit.Window(text("chestdecor_title"),
            text(cameraOn ? "chestdecor_footer" : "chestdecor_footer_nocam"), onClose,
            out Body); // no camera hint while the camera is off
        Window.name = "chestdecor-window";

        var top = new VisualElement();
        top.style.flexShrink = 0;
        UiKit.Pad(top, HeaderPadVertical, HeaderPadHorizontal);
        top.style.borderBottomWidth = 1;
        top.style.borderBottomColor = UiKit.Border;
        Label name = UiKit.TextLabel(chestName ?? "", TextRole.Body);
        name.style.unityTextAlign = TextAnchor.MiddleCenter;
        name.style.marginBottom = HeaderNameGap;
        top.Add(name);
        _tabs = new VisualElement();
        _tabs.style.flexDirection = FlexDirection.Row;
        _tabs.style.flexShrink = 0;
        top.Add(_tabs);
        Window.Insert(1, top); // between the title bar and the scrolled body

        for (int i = 0; i < TabCount; i++)
        {
            var p = new VisualElement { name = "chestdecor-page-" + i };
            p.style.flexShrink = 0;
            Pages[i] = p;
            Body.Content.Add(p);
        }

        ShowTab(first, false);
        UiLog.Verbose("DecorWindowView: built for '" + chestName + "', first page " + first);
    }

    internal int Tab { get; private set; }

    /// Shows page `tab` (0 colours, 1 attach, 2 position). `notify` calls the game's onTab. Expected outcome: Tab ==
    /// tab.
    internal bool ShowTab(int tab, bool notify)
    {
        Tab = Mathf.Clamp(tab, 0, TabCount - 1);
        if (!_shown[Tab])
        {
            int other = Array.IndexOf(_shown, true);
            if (other >= 0)
            {
                Tab = other;
            }
        } // a hidden page is never chosen

        for (int i = 0; i < TabCount; i++)
        {
            Pages[i].style.display = i == Tab ? DisplayStyle.Flex : DisplayStyle.None;
        }

        _tabs.Clear();
        for (int i = 0; i < TabCount; i++)
        {
            if (!_shown[i])
            {
                continue;
            }

            int idx = i;
            Button b = UiControls.Button(_text(TabKeys[i]), () => ShowTab(idx, true), i == Tab);
            b.style.flexGrow = 1;
            _tabs.Add(b);
        }

        Body.ScrollTo(0f);
        if (notify)
        {
            UiLog.Verbose("DecorWindowView: tab " + Tab + " chosen");
            _onTab?.Invoke(Tab);
        }

        return Tab == tab;
    }

    // --- small builders shared by the three page views
    // --------------------------------------------------------------------------
    internal static Label Status(string text)
    {
        Label l = UiKit.TextLabel(text, TextRole.Body);
        l.style.unityTextAlign = TextAnchor.MiddleCenter;
        l.style.marginTop = StatusGap;
        l.style.flexShrink = 0;
        return l;
    }

    internal static void SetStatus(Label l, bool dirty, Func<string, string> text)
    {
        l.text = text(dirty ? "chestdecor_unsaved" : "chestdecor_saved");
        UiKit.Tint(l, dirty ? TextRole.Value : TextRole.Note);
    }

    /// A row of equal buttons (Preview / Save / Revert).
    internal static VisualElement Actions(params Button[] buttons)
    {
        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        r.style.flexShrink = 0;
        r.style.marginTop = ActionsGap;
        foreach (Button b in buttons)
        {
            b.style.flexGrow = 1;
            b.style.height = ActionButtonHeight;
            UiKit.Size(b, TextRole.Body);
            r.Add(b);
        }

        return r;
    }

    /// A flat selectable row button (part / attached item) with an optional colour swatch on the left.
    internal static Button RowButton(string text, bool selected, Color? swatch, Action onClick)
    {
        Button b = UiControls.Button(text, onClick, selected);
        b.style.flexGrow = 1;
        b.style.unityTextAlign = TextAnchor.MiddleLeft;
        b.style.height = RowButtonHeight;
        if (swatch.HasValue)
        {
            b.style.paddingLeft = SwatchIndent;
            var sw = new VisualElement();
            sw.pickingMode = PickingMode.Ignore;
            sw.style.position = Position.Absolute;
            sw.style.left = SwatchLeft;
            sw.style.top = SwatchTop;
            sw.style.width = SwatchWidth;
            sw.style.height = SwatchHeight;
            sw.style.backgroundColor = swatch.Value;
            UiKit.Radius(sw, SwatchRadius);
            UiKit.Borders(sw, 1, UiKit.OnDark);
            b.Add(sw);
        }

        return b;
    }

    internal static void SetEnabled(Button b, bool on)
    {
        b.SetEnabled(on);
        b.style.opacity = on ? 1f : DisabledOpacity;
    }

    internal static VisualElement Notes(Func<string, string> text, IEnumerable<string> keys)
    {
        var box = new VisualElement();
        box.style.flexShrink = 0;
        box.style.marginTop = NotesGap;
        foreach (string k in keys)
        {
            box.Add(UiControls.Note(text(k)));
        }

        return box;
    }
}
