// ColorsPage.cs - the "Colours" tab, game side: the saved and working colours of every part, the selected part, ...

using System.Collections.Generic;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Colours.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using ChestDecor.Ui;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChestDecor.Presentation.Editor;

/// <summary>
///     The "Colours" tab, game side: the saved and working colours of every part, the selected part, Tint / Full colour
///     mode and the Preview / Save / Revert actions. ColorsView (Unity project) draws it: part list, shared colour
///     editor with brightness, mode buttons.
/// </summary>
internal sealed class ColorsPage : IColorsActions
{
    private const int MaxRows = 10;
    private static ColorsPage _page;

    private ColorMode
        _pendingMode = ColorMode.Tint; // mode given to a part that has no colour yet (the last mode the player clicked)

    private Dictionary<string, PartColor> _saved = new();
    private int _selected, _count;

    private ColorsView _view;
    private Dictionary<string, PartColor> _working = new();

    private static ChestDecorator Decor => ChestDecorUI.Decor;

    private ChestDecorator.Slot SelectedSlot => Decor.Slots[_selected];

    /// The mode the selected part is (or would be) using.
    private ColorMode CurrentMode
    {
        get
        {
            PartColor part;
            return _count > 0 && _working.TryGetValue(SelectedSlot.Key, out part) ? part.Mode : _pendingMode;
        }
    }

    // --- IColorsActions (clicks from the view)
    // ------------------------------------------------------------------------------------
    public void SelectPart(int index)
    {
        ModLog.Verbose("ColorsPage: part " + index + " selected");
        Select(index);
    }

    public void ResetPart(int index)
    {
        if (Decor == null || index < 0 || index >= _count)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ColorsPage.ResetPart: returns (line 104) - inputs (index={index})");
            }

            return;
        }

        bool removed = _working.Remove(Decor.Slots[index].Key);
        ModLog.Verbose("ColorsPage: part " + index + " reset (" +
                       (removed ? "custom colour dropped" : "had no custom colour") + ")");
        LiveApply("reset");
        if (index == _selected)
        {
            Select(index);
        }
        else
        {
            ShowAll();
        }
    }

    public void ColorPicked(Color c)
    {
        if (Decor == null || _count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ColorsPage.ColorPicked: returns (line 113) - inputs (c={c})");
            }

            return;
        }

        c.a = 1f;
        _working[SelectedSlot.Key] = new PartColor(c, CurrentMode);
        ModLog.Verbose("ColorsPage: part " + _selected + " colour #" + ColorUtility.ToHtmlStringRGB(c) + " (" +
                       CurrentMode + ")");
        ShowAll();
        LiveApply("colour");
    }

    /// Switch the selected part between Tint and Full colour (keeps its colour).
    public void ModeClicked(bool full)
    {
        if (Decor == null || _count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ColorsPage.ModeClicked: returns (line 124) - inputs (full={full})");
            }

            return;
        }

        ColorMode mode = full ? ColorMode.Full : ColorMode.Tint;
        _pendingMode = mode;
        PartColor part;
        string key = SelectedSlot.Key;
        if (_working.TryGetValue(key, out part) && part.Mode != mode)
        {
            part.Mode = mode;
            _working[key] = part;
            LiveApply("mode");
        }

        ModLog.Verbose("ColorsPage: mode " + mode + " for part " + _selected);
        ShowAll();
    }

    /// Give every part that already has a colour the currently shown mode.
    public void ModeToAll()
    {
        if (Decor == null || _count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"ColorsPage.ModeToAll: returns (line 137) - when Decor == null || _count == 0: Decor={Decor}, " +
                    $"_count={_count}");
            }

            return;
        }

        ColorMode mode = CurrentMode;
        _pendingMode = mode;
        foreach (string key in new List<string>(_working.Keys))
        {
            PartColor part = _working[key];
            part.Mode = mode;
            _working[key] = part;
        }

        ModLog.Verbose("ColorsPage: mode " + mode + " given to " + _working.Count + " coloured part(s)");
        LiveApply("mode to all");
        ShowAll();
    }

    /// Show the working colours on the chest without saving them.
    public void Preview()
    {
        if (Decor == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ColorsPage.Preview: returns (line 149) - when Decor == null: Decor={Decor}");
            }

            return;
        }

        Decor.Apply(_working);
        ModLog.Verbose("ColorsPage: preview of " + _working.Count + " colour(s)");
    }

    /// Persist the working colours to the chest (synced to other players).
    public void Save()
    {
        if (Decor == null || !ChestDecorUI.CanWriteToChest())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"ColorsPage.Save: returns (line 157) - when Decor == null || !ChestDecorUI.CanWriteToChest(): " +
                    $"Decor={Decor}");
            }

            return;
        }

        if (Decor.Save(_working))
        {
            _saved = ChestColorData.Clone(_working);
            ModLog.Verbose("ColorsPage: " + _saved.Count + " colour(s) saved");
            ShowAll();
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_colours_saved"));
        }
        else
        {
            ModLog.Warn($"ColorsPage: saving the colours to the chest failed ({_working.Count} working colour(s))");
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_colours_failed"));
        }
    }

    /// Throw away all unsaved edits and go back to the last saved look.
    public void Revert()
    {
        if (Decor == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ColorsPage.Revert: returns (line 175) - when Decor == null: Decor={Decor}");
            }

            return;
        }

        _working = ChestColorData.Clone(_saved);
        Decor.Apply(_saved);
        ModLog.Verbose("ColorsPage: reverted to " + _saved.Count + " saved colour(s)");
        Select(_selected);
    }

    /// The window is opening for `decor`: start from what is saved on the chest and build the page into `page`.
    internal static void Open(ChestDecorator decor, VisualElement page)
    {
        var p = new ChestDecorPageState(decor);
        _page = new ColorsPage();
        _page._saved = p.Saved;
        _page._working = ChestColorData.Clone(p.Saved);
        _page._pendingMode = p.FirstMode ?? ModSettings.DefaultMode.Value;
        _page._count = Mathf.Min(decor.Slots.Count, MaxRows);
        if (decor.Slots.Count > MaxRows)
        {
            ModLog.Warn("Chest has " + decor.Slots.Count + " colourable parts, only the first " + MaxRows +
                        " are shown.");
        }

        Color start = _page._count > 0 ? _page.ColorOf(0) : Color.white;
        _page._view = new ColorsView(page, ChestDecorUI.T, _page, "#" + ColorUtility.ToHtmlStringRGB(start));
        _page.Select(0);
        ModLog.Verbose("ColorsPage: opened (" + _page._count + " part(s), " + _page._saved.Count +
                       " saved colour(s), new parts get " + _page._pendingMode + ")");
    }

    /// The window is closing.
    internal static void Close()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ColorsPage.Close: page open={_page != null}");
        }

        _page = null;
    }

    /// The tab was chosen again: show the current state.
    internal static void Refresh()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ColorsPage.Refresh: page open={_page != null}");
        }

        if (_page != null)
        {
            _page.ShowAll();
        }
    }

    private Color ColorOf(int index)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ColorsPage.ColorOf", RuleLog.StatusSeconds, $"ColorsPage.ColorOf(index={index})");
        }

        PartColor custom;
        ChestDecorator.Slot slot = Decor.Slots[index];
        {
            Color returnedAt62 = _working.TryGetValue(slot.Key, out custom) ? custom.Rgb : slot.OriginalColor;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ColorsPage.ColorOf:62", RuleLog.StatusSeconds,
                    $"ColorsPage.ColorOf: returns {returnedAt62} (line 62)");
            }

            return returnedAt62;
        }
    }

    private void ShowAll()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ColorsPage.ShowAll", RuleLog.StatusSeconds, $"ColorsPage.ShowAll: {_count} part row(s)");
        }

        var rows = new List<PartRowData>();
        for (int i = 0; i < _count; i++)
        {
            ChestDecorator.Slot slot = Decor.Slots[i];
            rows.Add(new PartRowData
            {
                Name = slot.DisplayName,
                Color = ColorOf(i),
                Custom = _working.ContainsKey(slot.Key)
            });
        }

        _view.ShowParts(rows, _selected);
        _view.ShowMode(CurrentMode == ColorMode.Full);
        _view.ShowStatus(!ChestColorData.SameColors(_working, _saved));
    }

    private void Select(int index)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ColorsPage.Select", RuleLog.StatusSeconds, $"ColorsPage.Select(index={index})");
        }

        if (Decor == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ColorsPage.Select:82", RuleLog.StatusSeconds,
                    $"ColorsPage.Select: returns (line 82) - inputs (index={index})");
            }

            return;
        }

        _selected = _count > 0 ? Mathf.Clamp(index, 0, _count - 1) : 0;
        if (_count > 0)
        {
            _view.ShowColor(ColorOf(_selected));
        }

        ShowAll();
    }

    private void LiveApply(string why)
    {
        if (!ModSettings.LivePreview.Value)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ColorsPage.LiveApply: returns (line 90) - inputs (why={why})");
            }

            return;
        }

        Decor.Apply(_working);
        ModLog.Verbose("ColorsPage: live preview applied (" + why + ")");
    }

    /// What is saved on the chest when the window opens.
    private sealed class ChestDecorPageState
    {
        internal readonly ColorMode? FirstMode;
        internal readonly Dictionary<string, PartColor> Saved;

        internal ChestDecorPageState(ChestDecorator decor)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestDecorPageState.ChestDecorPageState", RuleLog.StatusSeconds,
                    $"ChestDecorPageState.ChestDecorPageState(decor={decor})");
            }

            Saved = decor.LoadSaved();
            string first = null;
            foreach (string key in Saved.Keys)
            {
                if (first == null || string.CompareOrdinal(key, first) < 0)
                {
                    first = key;
                }
            }

            FirstMode = first != null ? Saved[first].Mode : null;
        }
    }
}
