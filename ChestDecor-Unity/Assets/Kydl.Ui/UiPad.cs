using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;

namespace KydlCore.Ui;

/// <summary>
/// SHARED (KydlCore D-176, user 2026-11-28: everything in the KY hub and its windows usable with a gamepad). Marks the controls the gamepad can
/// focus and what A (submit) and left / right (adjust) do on them; draws the gold focus ring; scrolls a focused control into view. The controls of
/// <see cref="UiControls"/>, <see cref="UiSlider"/> and the hub tabs mark themselves, so every page built from them works on a gamepad; a mod's own
/// element can call <see cref="Mark{T}"/>. Plain UI Toolkit (no game types): the Unity preview compiles it too. The game side (reading the
/// controller) is KydlCore's HubPad. Controller support has not been tested with a real controller.
/// </summary>
public static class UiPad
{
    /// <summary>The class every gamepad-focusable control carries.</summary>
    public const string PadClass = "kydl-pad";

    sealed class Actions
    {
        public Action Submit;
        public Action<int> Adjust;
        public Func<string> Describe;
    }

    static readonly ConditionalWeakTable<VisualElement, Actions> Table = new ConditionalWeakTable<VisualElement, Actions>();
    static VisualElement _ring;

    /// <summary>
    /// Makes <paramref name="element"/> focusable by the gamepad: A runs <paramref name="submit"/>, left / right run <paramref name="adjust"/> with -1 / +1
    /// (null = left / right move the focus), <paramref name="describe"/> says what it is for logs and tests. Returns the element.
    /// </summary>
    public static T Mark<T>(T element, Action submit, Action<int> adjust = null, Func<string> describe = null) where T : VisualElement
    {
        if (UiLog.On) UiLog.Verbose($"Actions.Mark(element={element}, submit={submit}, adjust={adjust}, describe={describe})");
        if (element == null) { var returnedAt38 = element; if (UiLog.On) UiLog.Verbose($"Actions.Mark: returns {returnedAt38} (line 38)"); return returnedAt38; }
        element.AddToClassList(PadClass);
        Table.Remove(element);
        Table.Add(element, new Actions { Submit = submit, Adjust = adjust, Describe = describe });
        { var returnedAt42 = element; if (UiLog.On) UiLog.Verbose($"Actions.Mark: returns {returnedAt42} (line 42)"); return returnedAt42; }
    }

    /// <summary>Does left / right change this control (a slider, a choice) instead of moving the focus?</summary>
    public static bool CanAdjust(VisualElement element) => element != null && Table.TryGetValue(element, out Actions a) && a.Adjust != null;

    /// <summary>A on the control: its own action, else a click on a plain Button, else the keyboard focus for a text field. Returns whether something ran.</summary>
    public static bool Submit(VisualElement element)
    {
        bool ran = false;
        if (element == null) { var returnedAt52 = ran; if (UiLog.On) UiLog.Verbose($"Actions.Submit: returns {returnedAt52} (line 52)"); return returnedAt52; }
        if (Table.TryGetValue(element, out Actions a) && a.Submit != null) { a.Submit(); ran = true; }
        else if (element is Button b)
        {
            using (NavigationSubmitEvent ev = NavigationSubmitEvent.GetPooled())
            {
                ev.target = b;
                b.SendEvent(ev);
            }
            ran = true;
        }
        else if (element is TextField f) { f.Focus(); ran = f.focusController != null; }
        UiLog.Verbose($"UiPad: A on {Describe(element)} - {(ran ? "done" : "nothing to do")}");
        return ran;
    }

    /// <summary>Left (-1) / right (+1) on an adjustable control. Returns whether it changed something.</summary>
    public static bool Adjust(VisualElement element, int dir)
    {
        bool ran = element != null && Table.TryGetValue(element, out Actions a) && a.Adjust != null;
        if (ran && Table.TryGetValue(element, out Actions act)) act.Adjust(dir < 0 ? -1 : 1);
        UiLog.Verbose($"UiPad: {(dir < 0 ? "left" : "right")} on {Describe(element)} - {(ran ? "adjusted" : "not adjustable")}");
        return ran;
    }

    /// <summary>What the control is ("Toggle 'Enable Mod' on", "Button 'X'"): its own description, else its type and text.</summary>
    public static string Describe(VisualElement element)
    {
        if (UiLog.On) UiLog.Verbose($"Actions.Describe(element={element})");
        if (element == null) { if (UiLog.On) UiLog.Verbose($"Actions.Describe: returns \"nothing\" (line 81) - inputs (element={element})"); return "nothing"; }
        if (Table.TryGetValue(element, out Actions a) && a.Describe != null) { var returnedAt82 = a.Describe(); if (UiLog.On) UiLog.Verbose($"Actions.Describe: returns {returnedAt82} (line 82)"); return returnedAt82; }
        string text = element is TextElement t ? t.text : element is TextField f ? f.value : element.name;
        { var returnedAt84 = $"{element.GetType().Name} '{text}'"; if (UiLog.On) UiLog.Verbose($"Actions.Describe: returns {returnedAt84} (line 84)"); return returnedAt84; }
    }

    /// <summary>The gamepad-focusable controls inside <paramref name="scope"/> that are on screen, in tree order (marked ones and plain Buttons).</summary>
    public static List<VisualElement> Targets(VisualElement scope)
    {
        if (UiLog.On) UiLog.Verbose($"Actions.Targets(scope={scope})");
        var list = new List<VisualElement>();
        if (scope == null) { var returnedAt92 = list; if (UiLog.On) UiLog.Verbose($"Actions.Targets: returns {returnedAt92} (line 92)"); return returnedAt92; }
        scope.Query<VisualElement>().ForEach(e =>
        {
            if ((e.ClassListContains(PadClass) || (e is Button && !Inside(e))) && Shown(e)) list.Add(e);
        });
        { var returnedAt97 = list; if (UiLog.On) UiLog.Verbose($"Actions.Targets: returns {returnedAt97} (line 97)"); return returnedAt97; }
    }

    // a plain Button inside a marked control is part of it (the control's own A action covers it)
    static bool Inside(VisualElement e)
    {
        if (UiLog.On) UiLog.Verbose($"Actions.Inside(e={e})");
        for (VisualElement p = e.parent; p != null; p = p.parent) if (p.ClassListContains(PadClass)) { if (UiLog.On) UiLog.Verbose($"Actions.Inside: returns true (line 104) - inputs (e={e})"); return true; }
        { if (UiLog.On) UiLog.Verbose($"Actions.Inside: returns false (line 105) - inputs (e={e})"); return false; }
    }

    /// <summary>Is the element laid out and visible (it and every parent displayed, visible, enabled, with a size)?</summary>
    public static bool Shown(VisualElement e)
    {
        if (UiLog.On) UiLog.Verbose($"Actions.Shown(e={e})");
        if (e == null || e.panel == null || !e.enabledInHierarchy) { if (UiLog.On) UiLog.Verbose($"Actions.Shown: returns false (line 112) - inputs (e={e})"); return false; }
        Rect r = e.worldBound;
        if (float.IsNaN(r.width) || r.width < 1f || r.height < 1f) { if (UiLog.On) UiLog.Verbose($"Actions.Shown: returns false (line 114) - inputs (e={e})"); return false; }
        for (VisualElement p = e; p != null; p = p.parent)
            if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden || p.resolvedStyle.opacity < 0.05f) { if (UiLog.On) UiLog.Verbose($"Actions.Shown: returns false (line 116) - inputs (e={e})"); return false; }
        { if (UiLog.On) UiLog.Verbose($"Actions.Shown: returns true (line 117) - inputs (e={e})"); return true; }
    }

    /// <summary>Draws the gold focus ring around <paramref name="target"/> (null hides it). Returns whether the ring is shown.</summary>
    public static bool Ring(VisualElement target)
    {
        if (UiLog.On) UiLog.Verbose($"Actions.Ring(target={target})");
        VisualElement root = UiKit.Root;
        if (root == null) { var returnedAt125 = root != null; if (UiLog.On) UiLog.Verbose($"Actions.Ring: returns {returnedAt125} (line 125)"); return returnedAt125; }
        if (_ring == null || _ring.parent != root)
        {
            _ring = new VisualElement { name = "kydl-pad-ring", pickingMode = PickingMode.Ignore };
            _ring.style.position = Position.Absolute;
            UiKit.Borders(_ring, 2, UiKit.Gold);
            UiKit.Radius(_ring, 5);
            root.Add(_ring);
        }
        bool show = target != null && Shown(target);
        _ring.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
        if (!show) { var returnedAt136 = show; if (UiLog.On) UiLog.Verbose($"Actions.Ring: returns {returnedAt136} (line 136)"); return returnedAt136; }
        Rect r = root.WorldToLocal(target.worldBound);
        _ring.style.left = r.x - 3; _ring.style.top = r.y - 3; _ring.style.width = r.width + 6; _ring.style.height = r.height + 6;
        _ring.BringToFront();
        { var returnedAt140 = show; if (UiLog.On) UiLog.Verbose($"Actions.Ring: returns {returnedAt140} (line 140)"); return returnedAt140; }
    }

    /// <summary>Scrolls the hand-made scroll area around <paramref name="target"/> so the control is on screen. Returns whether it is inside one.</summary>
    public static bool Reveal(VisualElement target)
    {
        if (UiLog.On) UiLog.Verbose($"Actions.Reveal(target={target})");
        UiScroll scroll = null;
        for (VisualElement p = target?.parent; p != null && scroll == null; p = p.parent) scroll = p.userData as UiScroll;
        scroll?.Reveal(target);
        { var returnedAt150 = scroll != null; if (UiLog.On) UiLog.Verbose($"Actions.Reveal: returns {returnedAt150} (line 150)"); return returnedAt150; }
    }

    /// <summary>Scrolls the scroll area around <paramref name="target"/> (or the first one in <paramref name="scope"/>) by <paramref name="pixels"/>.</summary>
    public static bool Scroll(VisualElement scope, VisualElement target, float pixels)
    {
        if (UiLog.On) UiLog.Verbose($"Actions.Scroll(scope={scope}, target={target}, pixels={pixels})");
        UiScroll scroll = null;
        for (VisualElement p = target?.parent; p != null && scroll == null; p = p.parent) scroll = p.userData as UiScroll;
        if (scroll == null && scope != null) scroll = scope.Q(name: "kydl-scroll")?.userData as UiScroll;
        scroll?.ScrollBy(pixels);
        { var returnedAt161 = scroll != null; if (UiLog.On) UiLog.Verbose($"Actions.Scroll: returns {returnedAt161} (line 161)"); return returnedAt161; }
    }
}
