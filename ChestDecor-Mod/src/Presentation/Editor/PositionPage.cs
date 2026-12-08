// PositionPage.cs - the "Position items" tab, game side: the attached items, the seven sliders (their ranges ...

using System.Collections.Generic;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using ChestDecor.Ui;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChestDecor.Presentation.Editor;

/// <summary>
///     The "Position items" tab, game side: the attached items, the seven sliders (their ranges follow the placement
///     limits) and the Save / Revert / Reset item actions. PositionView (Unity project) draws it; the dots under the
///     sliders are UiSlider marks.
/// </summary>
internal sealed class PositionPage : IPositionActions
{
    private const int PositionAxes = 3; // axes 0..2: left / right, up / down, front / back (metres)
    private const int TiltAxis = 3;
    private const int TurnAxis = 4;
    private const int RollAxis = 5;
    private const int XAxis = 0;
    private const int YAxis = 1;
    private const int ZAxis = 2;
    private const float FullTurn = 360f;

    private static PositionPage _page;

    private PositionView _view;

    internal static int SelectedIndex { get; set; }
    private static ChestDecorator Decor => ChestDecorUI.Decor;
    internal static bool HasSelection => SelectedIndex >= 0 && SelectedIndex < ChestDecorUI.WorkAtt.Count;

    // --- IPositionActions
    // ------------------------------------------------------------------------------------------------------
    public void Select(int index)
    {
        if (index < 0 || index >= ChestDecorUI.WorkAtt.Count)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PositionPage.Select:122", RuleLog.StatusSeconds,
                    $"PositionPage.Select: returns (line 122) - inputs (index={index})");
            }

            return;
        }

        SelectedIndex = index;
        ModLog.Verbose("PositionPage: item " + index + " selected");
        ShowItems();
        RefreshSliders();
    }

    public void Remove(int index)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PositionPage.Remove", RuleLog.StatusSeconds, $"PositionPage.Remove(index={index})");
        }

        AttachmentRemoval.Remove(index);
    }

    public void Slider(int axis, float value)
    {
        if (Decor == null || !HasSelection)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PositionPage.Slider: returns (line 133) - inputs (axis={axis}, value={value})");
            }

            return;
        }

        ChestAttachment a = ChestDecorUI.WorkAtt[SelectedIndex];
        bool asked = axis < PositionAxes ? MoveAlong(a, axis, value) : TurnOrSize(a, axis, value);
        ModLog.Verbose($"PositionPage.Slider: axis {axis} -> {value:0.000}, applied as asked={asked}");
        Decor.ShowAttachments(ChestDecorUI.WorkAtt);
        ShowStatus();
    }

    public void Save()
    {
        if (Decor == null || !EditorGuards.CanChangeAttachments())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PositionPage.Save: returns (line 163) - when Decor == null || " +
                    $"!EditorGuards.CanChangeAttachments(): Decor={Decor}");
            }

            return;
        }

        if (Decor.SaveAttachments(ChestDecorUI.WorkAtt))
        {
            ChestDecorUI.SavedAtt = ChestAttachment.CloneList(ChestDecorUI.WorkAtt);
            ModLog.Verbose("PositionPage: positions of " + ChestDecorUI.SavedAtt.Count + " item(s) saved");
            ShowStatus();
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_positions_saved"));
        }
        else
        {
            ModLog.Warn($"PositionPage: saving the positions failed ({ChestDecorUI.WorkAtt.Count} attachment(s))");
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_positions_failed"));
        }
    }

    public void Revert()
    {
        if (Decor == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"PositionPage.Revert: returns (line 176) - when Decor == null: Decor={Decor}");
            }

            return;
        }

        ChestDecorUI.WorkAtt = ChestAttachment.CloneList(ChestDecorUI.SavedAtt);
        Decor.ShowAttachments(ChestDecorUI.WorkAtt);
        ModLog.Verbose(
            $"PositionPage: positions reverted to the saved ones ({ChestDecorUI.WorkAtt.Count} attachment(s))");
        Refresh();
    }

    /// Puts the selected item back to its starting spot, rotation and size.
    public void ResetItem()
    {
        if (Decor == null || !HasSelection)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"PositionPage.ResetItem: returns (line 186) - when Decor == null || !HasSelection: " +
                    $"Decor={Decor}, HasSelection={HasSelection}");
            }

            return;
        }

        // resetting the position must not turn a paid item into a free one (or back), nor lose what was paid
        ChestAttachment previous = ChestDecorUI.WorkAtt[SelectedIndex];
        ChestAttachment reset = Decor.CreateDefault(previous.Prefab, SelectedIndex);
        reset.CopyPaymentFrom(previous);
        ChestDecorUI.WorkAtt[SelectedIndex] = reset;
        Decor.ShowAttachments(ChestDecorUI.WorkAtt);
        ModLog.Verbose("PositionPage: item " + SelectedIndex + " reset to its default place");
        RefreshSliders();
        ShowStatus();
    }

    /// <summary>
    ///     Moves the item along one of the three position axes, kept within 10 cm of the chest surface (see
    ///     PlacementLimits); the other position sliders follow when the limit moved them. Expected outcome: returns
    ///     whether the item reached the asked value.
    /// </summary>
    private bool MoveAlong(ChestAttachment a, int axis, float value)
    {
        Vector3 moved = a.Position;
        moved[axis] = value;
        a.Position = PlacementLimits.Clamp(moved, Decor.LocalBounds, axis, a.Position);
        for (int k = 0; k < PositionAxes; k++)
        {
            if (k != axis || !Mathf.Approximately(a.Position[k], value))
            {
                _view.SetValue(k, a.Position[k]);
            }
        }

        bool reached = Mathf.Approximately(a.Position[axis], value);
        if (!reached)
        {
            ModLog.Verbose("PositionPage: axis " + axis + " stopped at " + a.Position[axis].ToString("0.000") +
                           " m by the placement limit (asked " + value.ToString("0.000") + ")");
        }

        ModLog.Verbose($"PositionPage.MoveAlong: returns {reached} - axis={axis}, position {a.Position:F3}");
        return reached;
    }

    /// <summary>
    ///     Tilt, turn, roll or size. The item turns / grows around its middle and the limits are measured from the
    ///     middle: position and ranges stay as they are. Expected outcome: returns whether the value was applied
    ///     unclamped (only the size can be clamped).
    /// </summary>
    private static bool TurnOrSize(ChestAttachment a, int axis, float value)
    {
        Vector3 e = a.Euler;
        bool asked = true;
        if (axis == TiltAxis)
        {
            a.Euler = new Vector3(value, e.y, e.z);
        }
        else if (axis == TurnAxis)
        {
            a.Euler = new Vector3(e.x, value, e.z);
        }
        else if (axis == RollAxis)
        {
            a.Euler = new Vector3(e.x, e.y, value);
        }
        else
        {
            a.Scale = Mathf.Clamp(value, ChestAttachment.MinScale, ChestAttachment.MaxScale);
            asked = Mathf.Approximately(a.Scale, value);
        }

        ModLog.Verbose("PositionPage: item " + SelectedIndex + " size " + a.Scale.ToString("0.00") + ", rotation " +
                       a.Euler.ToString("F0") + ", position unchanged " + a.Position.ToString("F3"));
        return asked;
    }

    /// The window is opening: the first item is selected.
    internal static void Open(VisualElement page)
    {
        SelectedIndex = 0;
        _page = new PositionPage();
        _page._view = new PositionView(page, ChestDecorUI.T, _page);
        Refresh();
        ModLog.Verbose("PositionPage: opened (" + ChestDecorUI.WorkAtt.Count + " attached item(s))");
    }

    internal static void Close()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PositionPage.Close: page open={_page != null}");
        }

        _page = null;
    }

    /// Items, sliders and status from the current state. Expected outcome: returns whether an item is selected.
    internal static bool Refresh()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PositionPage.Refresh", RuleLog.StatusSeconds,
                $"PositionPage.Refresh: page open={_page != null}, chest={Decor != null}");
        }

        if (_page == null || Decor == null)
        {
            bool returnedAt40 = HasSelection && _page != null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PositionPage.Refresh:40", RuleLog.StatusSeconds,
                    $"PositionPage.Refresh: returns {returnedAt40} (line 40)");
            }

            return returnedAt40;
        }

        SelectedIndex = ChestDecorUI.WorkAtt.Count == 0
            ? 0
            : Mathf.Clamp(SelectedIndex, 0, ChestDecorUI.WorkAtt.Count - 1);
        _page.ShowItems();
        _page.RefreshSliders();
        _page.ShowStatus();
        {
            bool returnedAt45 = HasSelection;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PositionPage.Refresh:45", RuleLog.StatusSeconds,
                    $"PositionPage.Refresh: returns {returnedAt45} (line 45)");
            }

            return returnedAt45;
        }
    }

    private void ShowItems()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PositionPage.ShowItems", RuleLog.StatusSeconds,
                $"PositionPage.ShowItems: {ChestDecorUI.WorkAtt.Count} attachment(s)");
        }

        var names = new List<string>();
        foreach (ChestAttachment a in ChestDecorUI.WorkAtt)
        {
            names.Add(NameOf(a.Prefab));
        }

        _view.ShowItems(names, SelectedIndex);
    }

    private void ShowStatus()
    {
        bool changed = !ChestAttachment.Same(ChestDecorUI.WorkAtt, ChestDecorUI.SavedAtt);
        _view.ShowStatus(changed);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"PositionPage.ShowStatus: unsaved changes={changed}");
        }
    }

    private static string NameOf(string prefab)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PositionPage.NameOf", RuleLog.StatusSeconds, $"PositionPage.NameOf(prefab={prefab})");
        }

        AttachEntry entry = AttachCatalog.Find(prefab);
        {
            string returnedAt62 =
                entry != null && !string.IsNullOrEmpty(entry.DisplayName) ? entry.DisplayName : prefab;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PositionPage.NameOf:62", RuleLog.StatusSeconds,
                    $"PositionPage.NameOf: returns {returnedAt62} (line 62)");
            }

            return returnedAt62;
        }
    }

    /// Puts the selected item's values on the sliders (and sets each slider's range).
    private void RefreshSliders()
    {
        bool has = HasSelection;
        _view.SetEnabled(has);
        Bounds b = Decor.LocalBounds;
        if (has)
        {
            KeepInsideLimits(ChestDecorUI.WorkAtt[SelectedIndex], b);
        }

        for (int k = 0; k < PositionView.Axes; k++)
        {
            float min, max;
            if (k < PositionAxes)
            {
                min = PlacementLimits.Low(b, k);
                max = PlacementLimits.High(b, k);
            } // the item's middle: 10 cm outside each side
            else if (k <= RollAxis)
            {
                min = 0f;
                max = FullTurn;
            }
            else
            {
                min = ChestAttachment.MinScale;
                max = ChestAttachment.MaxScale;
            }

            float value = has ? ValueOf(ChestDecorUI.WorkAtt[SelectedIndex], k) : (min + max) * 0.5f;
            _view.SetSlider(k, min, max, value);
        }

        if (has)
        {
            ModLog.Verbose("PositionPage: sliders for item " + SelectedIndex + " ('" +
                           ChestDecorUI.WorkAtt[SelectedIndex].Prefab + "'), chest bounds " +
                           b.size.ToString("F2") + " m, middle ranges x " + Range(b, XAxis) + ", y " + Range(b, YAxis) +
                           ", z " + Range(b, ZAxis) +
                           " (the same at every rotation and size), position " +
                           ChestDecorUI.WorkAtt[SelectedIndex].Position.ToString("F3"));
        }
    }

    private static string Range(Bounds b, int k)
    {
        string returnedAt319 = PlacementLimits.Low(b, k).ToString("0.00") + ".." +
                               PlacementLimits.High(b, k).ToString("0.00");
        if (RuleLog.IsOn())
        {
            ModLog.Every("PositionPage.Range:319", RuleLog.StatusSeconds,
                $"PositionPage.Range: returns {returnedAt319}");
        }

        return returnedAt319;
    }

    /// <summary>
    ///     An item saved before the limits were measured from its middle (2026-10-26) can be further out than now
    ///     allowed: it is moved inside when it is selected (only the unsaved working copy; Save keeps it). Expected
    ///     outcome: returns whether it is allowed now.
    /// </summary>
    private static bool KeepInsideLimits(ChestAttachment a, Bounds chest)
    {
        if (PlacementLimits.Allowed(a.Position, chest))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PositionPage.KeepInsideLimits:94", RuleLog.StatusSeconds,
                    $"PositionPage.KeepInsideLimits: returns true (line 94) - inputs (a={a}, chest={chest})");
            }

            return true;
        }

        Vector3 was = a.Position;
        a.Position = PlacementLimits.Clamp(a.Position, chest);
        ModLog.Verbose("PositionPage: '" + a.Prefab + "' moved inside the placement limits, " + was.ToString("F3") +
                       " -> " + a.Position.ToString("F3"));
        Decor.ShowAttachments(ChestDecorUI.WorkAtt);
        {
            bool returnedAt99 = PlacementLimits.Allowed(a.Position, chest);
            if (RuleLog.IsOn())
            {
                ModLog.Every("PositionPage.KeepInsideLimits:99", RuleLog.StatusSeconds,
                    $"PositionPage.KeepInsideLimits: returns {returnedAt99} (line 99)");
            }

            return returnedAt99;
        }
    }

    private static float ValueOf(ChestAttachment a, int axis)
    {
        float value;
        if (axis < PositionAxes)
        {
            value = a.Position[axis];
        }
        else if (axis <= RollAxis)
        {
            value = Wrap360(a.Euler[axis - PositionAxes]);
        }
        else
        {
            value = a.Scale;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("PositionPage.ValueOf", RuleLog.StatusSeconds,
                $"PositionPage.ValueOf: returns {value} - axis={axis}, item={a}");
        }

        return value;
    }

    private static float Wrap360(float degrees)
    {
        float d = degrees % FullTurn;
        float returnedAt449 = d < 0f ? d + FullTurn : d;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PositionPage.Wrap360:449", RuleLog.StatusSeconds,
                $"PositionPage.Wrap360: returns {returnedAt449}");
        }

        return returnedAt449;
    }
}
