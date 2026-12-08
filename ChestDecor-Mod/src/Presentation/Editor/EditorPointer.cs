// EditorPointer.cs - Where the pointer is and whether a text field has focus, for the decorate window.

using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChestDecor.Presentation.Editor;

/// <summary>
///     Where the pointer is and whether a text field has focus, for the decorate window.
/// </summary>
internal static class EditorPointer
{
    private static Vector2 PanelPoint(IPanel panel)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("EditorPointer.PanelPoint", RuleLog.StatusSeconds, $"EditorPointer.PanelPoint(panel={panel})");
        }

        Vector3 m = Input.mousePosition;
        {
            Vector2 returnedAt50 = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(m.x, Screen.height - m.y));
            if (RuleLog.IsOn())
            {
                ModLog.Every("EditorPointer.PanelPoint:50", RuleLog.StatusSeconds,
                    $"EditorPointer.PanelPoint: returns {returnedAt50} (line 50)");
            }

            return returnedAt50;
        } // screen y is up, panel y is down
    }

    /// True while the mouse is over the decorate window (or one of its open drop-down lists): clicks and the wheel
    /// belong to the window.
    internal static bool PointerOverWindow()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("EditorPointer.PointerOverWindow", RuleLog.StatusSeconds,
                $"EditorPointer.PointerOverWindow: window open={ChestDecorUI.WindowView != null}");
        }

        if (!ChestDecorUI.IsOpen || ChestDecorUI.WindowView == null || ChestDecorUI.WindowView.Window.panel == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("EditorPointer.PointerOverWindow:57", RuleLog.StatusSeconds,
                    $"EditorPointer.PointerOverWindow: returns false (line 57) - when !IsOpen || WindowView == null " +
                    $"|| " +
                    $"WindowView.Window.panel == null: IsOpen={ChestDecorUI.IsOpen}, " +
                    $"WindowView={ChestDecorUI.WindowView}");
            }

            return false;
        }

        Vector2 p = PanelPoint(ChestDecorUI.WindowView.Window.panel);
        {
            bool returnedAt59 = ChestDecorUI.WindowView.Window.worldBound.Contains(p);
            if (RuleLog.IsOn())
            {
                ModLog.Every("EditorPointer.PointerOverWindow:59", RuleLog.StatusSeconds,
                    $"EditorPointer.PointerOverWindow: returns {returnedAt59} (line 59)");
            }

            return returnedAt59;
        }
    }

    internal static VisualElement Focused()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("EditorPointer.Focused", RuleLog.StatusSeconds,
                $"EditorPointer.Focused: window open={ChestDecorUI.WindowView != null}");
        }

        IPanel panel = ChestDecorUI.WindowView != null ? ChestDecorUI.WindowView.Window.panel : null;
        {
            VisualElement returnedAt66 = panel != null && panel.focusController != null
                ? panel.focusController.focusedElement as VisualElement
                : null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("EditorPointer.Focused:66", RuleLog.StatusSeconds,
                    $"EditorPointer.Focused: returns {returnedAt66} (line 66)");
            }

            return returnedAt66;
        }
    }

    /// Takes the keyboard away from a text box, e.g. when the player clicks out in the world. Expected outcome: nothing
    /// typed into any more.
    internal static bool ReleaseTextFocus()
    {
        VisualElement f = Focused();
        if (f != null)
        {
            f.Blur();
            ModLog.Verbose(
                $"ChestDecorUI: text box lost the keyboard (click outside the window), typing " +
                $"now={ChestDecorUI.IsTyping}");
        }

        {
            bool released = !ChestDecorUI.IsTyping;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"EditorPointer.ReleaseTextFocus: returns {released} (line 85) - a text box had the " +
                    $"keyboard={f != null}");
            }

            return released;
        }
    }
}
