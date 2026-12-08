// ChestDecorUI.cs - the decorate window, GAME side: opens and closes it, owns the state the pages share (the ...

using System;
using System.Collections.Generic;
using ChestDecor.Bootstrap;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Camera.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using ChestDecor.Ui;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChestDecor.Presentation.Editor;

/// <summary>
///     The decorate window, GAME side: opens and closes it, owns the state the pages share (the chest, the saved and
///     shown attachments, the tab), keeps the chest's editor lock alive and is the only class the rest of the plugin
///     talks to. What the window shows is built by DecorWindowView / ColorsView / AttachView / PositionView (Unity
///     project, ChestDecor-Unity/Assets/ChestDecor_UI/Runtime, previewed there). The pages' game logic lives in
///     ColorsPage, AttachPage and PositionPage.
/// </summary>
internal static class ChestDecorUI
{
    private const string
        WindowId = "editor"; // KyUi window id (Core builds guid + ":" + id); the input lock and Escape belong to Core

    internal const float DistanceLogSeconds = 5f;
    private static KyWindow _win; // the window as Core knows it (null while closed)
    private static int _closedFrame = -100;

    internal static DecorWindowView WindowView { get; set; }
    internal static float NextBeatAt { get; set; }

    internal static float NextDistanceLogAt { get; set; }

    // attachments of the open chest: what is saved, and what is shown (saved + unsaved position edits)
    internal static List<ChestAttachment> SavedAtt { get; set; } = new();
    internal static List<ChestAttachment> WorkAtt { get; set; } = new();

    /// The chest the window is open for (null while closed). For the pages.
    internal static ChestDecorator Decor { get; private set; }

    internal static ChestDecorTab Tab => WindowView != null ? (ChestDecorTab)WindowView.Tab : ChestDecorTab.Colors;

    internal static bool IsOpen { get; private set; }

    /// True while the window is open and for the frame after it closes, so Esc doesn't also open the game menu.
    internal static bool BlocksMenu => IsOpen || Time.frameCount <= _closedFrame + 1;

    /// True while a text box (hex code, search, a slider's number box) has the keyboard, so letters must not move the
    /// camera.
    internal static bool IsTyping
    {
        get
        {
            if (!IsOpen)
            {
                return false;
            }

            for (VisualElement e = EditorPointer.Focused(); e != null; e = e.parent)
            {
                if (e is TextField)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// Localized text of a key (the pages and views use it).
    internal static string T(string key)
    {
        string returnedAt69 = Loc.T(key);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.T:69", RuleLog.StatusSeconds, $"ChestDecorUI.T: returns {returnedAt69}");
        }

        return returnedAt69;
    }

    // --- pointer / keyboard (the free camera asks)
    // ------------------------------------------------------------------------------- --- open / close
    // ------------------------------------------------------------------------------------------------------------
    internal static void Open(ChestDecorator decor)
    {
        if (IsOpen)
        {
            Close();
        }

        if (!CanOpen(decor, out bool[] pages))
        {
            ModLog.Verbose($"ChestDecorUI.Open: returns - not opened for '{decor.name}'");
            return;
        }

        // Anything that throws from here on must not leave input blocked or the chest locked for other players.
        try
        {
            Decor = decor;
            NextBeatAt = Time.unscaledTime + ChestDecorator.LockHeartbeatSeconds;
            SavedAtt = decor.LoadSavedAttachments();
            WorkAtt = ChestAttachment.CloneList(SavedAtt);
            decor.BeginEdit();
            IsOpen = true;

            // Core builds the window AS ChestDecor (KydlCore D-086: the kit's "Ui: ..." lines get the [ChestDecor] tag
            // and follow ChestDecor's debug switch), puts it on its UI root, holds the one input lock and closes it on
            // Escape (then calls OnWindowClosed)
            _win = KyUi.Open(Plugin.ModGuid, WindowId, () => BuildWindow(decor, pages), OnWindowClosed);
            if (_win == null)
            {
                throw new InvalidOperationException("KyUi.Open refused the window");
            }

            FreeCamera.Begin();
            ModLog.Verbose("ChestDecorUI: window opened for '" + decor.name + "' (" + decor.Slots.Count +
                           " colour part(s), " + SavedAtt.Count + " attachment(s))");
        }
        catch (Exception e)
        {
            ModLog.Warn("Could not open the Chest Decor window: " + e);
            Teardown(decor);
            Toast(T("chestdecor_toast_open_failed"));
        }
    }

    /// <summary>
    ///     The window can open: Core's UI root exists, at least one page is on, and this player still holds the chest's
    ///     editor lock. Tells the player why not otherwise.
    /// </summary>
    private static bool CanOpen(ChestDecorator decor, out bool[] pages)
    {
        // a switched-off functionality has no page (PROJECT_RULES 11)
        pages = Functions.Pages(ModSettings.ColoursOn, ModSettings.AttachmentsOn);
        string why = null;
        if (KyUi.Root == null)
        {
            Toast(T("chestdecor_toast_ui_not_ready"));
            why = "the Core UI root is missing";
        }
        else if (Functions.FirstPage(pages) < 0)
        {
            Toast(T("chestdecor_toast_all_off"));
            why = "no page is on ([Colours] / [Attachments] Enable off)";
        }
        else if (!decor.HoldsLock())
        {
            // the caller took the chest's editor lock; make sure we still are the one editor
            string holder = decor.LockHolderName();
            Toast((holder ?? "Another player") + " is already editing this chest.");
            why = "lock lost before opening (holder " + (holder ?? "?") + ")";
        }
        else
        {
            // every check passed: the window may open
        }

        bool can = why == null;
        ModLog.Verbose($"ChestDecorUI.CanOpen: returns {can} - {why ?? "ok"} (colours on={ModSettings.ColoursOn}, " +
                       $"attachments on={ModSettings.AttachmentsOn})");
        return can;
    }

    /// <summary>Builds the window's content when Core asks for it (the three pages that are on).</summary>
    private static VisualElement BuildWindow(ChestDecorator decor, bool[] pages)
    {
        WindowView = new DecorWindowView(T, EditorGuards.ChestName(), Close, OnTab, pages, ModSettings.CameraOn);
        if (pages[(int)ChestDecorTab.Colors])
        {
            ColorsPage.Open(decor, WindowView.Pages[(int)ChestDecorTab.Colors]);
        }

        if (pages[(int)ChestDecorTab.Attach])
        {
            AttachPage.Open(WindowView.Pages[(int)ChestDecorTab.Attach]);
        }

        if (pages[(int)ChestDecorTab.Position])
        {
            PositionPage.Open(WindowView.Pages[(int)ChestDecorTab.Position]);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.BuildWindow", RuleLog.StatusSeconds,
                $"ChestDecorUI.BuildWindow: returns {WindowView.Window} - pages {string.Join("/", pages)}");
        }

        return WindowView.Window;
    }

    internal static void Close()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.Close", RuleLog.StatusSeconds,
                $"ChestDecorUI.Close: window open={WindowView != null}");
        }

        if (!IsOpen)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestDecorUI.Close:140", RuleLog.StatusSeconds,
                    $"ChestDecorUI.Close: returns (line 140) - when !IsOpen: IsOpen={IsOpen}");
            }

            return;
        }

        Teardown(null);
    }

    /// Core closed the window (Escape): do the same clean-up as Close(). Not called again for a window that Teardown
    /// closes itself.
    private static void OnWindowClosed()
    {
        if (_win == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestDecorUI.OnWindowClosed: returns (line 147) - when _win == null: _win={_win}");
            }

            return;
        }

        ModLog.Verbose($"ChestDecorUI: Core closed the window (Escape), window open={WindowView != null}");
        Teardown(null);
    }

    /// <summary>
    ///     Puts everything back the way it was before the window opened. Every step has its own try / catch, so a
    ///     failing step can never skip the ones after it: the chest is always given back and the game's input always
    ///     released. Also used when opening fails half way, where `fallback` is the chest in case the window state does
    ///     not hold it yet.
    /// </summary>
    private static void Teardown(ChestDecorator fallback)
    {
        ChestDecorator decor = Decor ?? fallback;
        IsOpen = false;
        _closedFrame = Time.frameCount;
        try
        {
            FreeCamera.End();
        }
        catch (Exception e)
        {
            ModLog.Warn("Releasing the camera failed: " + e.Message);
        }

        try
        {
            if (decor != null)
            {
                decor.EndEdit();
            }
        } // drops any unsaved preview and goes back to what is saved on the chest
        catch (Exception e)
        {
            ModLog.Warn("Restoring chest visuals failed: " + e.Message);
        }

        try
        {
            if (decor != null)
            {
                decor.Unlock();
            }
        } // give the chest back to the other players
        catch (Exception e)
        {
            ModLog.Warn("Releasing the chest failed: " + e.Message);
        }

        try
        {
            KyWindow win = _win;
            _win = null; // first: Core calls OnWindowClosed back, which must find nothing to do
            if (win != null)
            {
                win.Close(); // off Core's UI root, input lock released with the last window
            }
            else if (WindowView != null)
            {
                WindowView.Window.RemoveFromHierarchy();
            }
            else
            {
                // nothing was built: nothing to remove
            }
        }
        catch (Exception e)
        {
            ModLog.Warn("Removing the window failed: " + e.Message);
        }

        WindowView = null;
        Decor = null;
        try
        {
            ColorsPage.Close();
            AttachPage.Close();
            PositionPage.Close();
        }
        catch (Exception e)
        {
            ModLog.Warn("Clearing the pages failed: " + e.Message);
        }

        SavedAtt = new List<ChestAttachment>();
        WorkAtt = new List<ChestAttachment>();
        ModLog.Verbose("ChestDecorUI: window closed, chest " +
                       (decor != null ? "'" + decor.name + "' released" : "(none)") + ", Core windows still open: " +
                       KyUi.AnyOpen);
    }

    /// Every frame while the window is open (DecorOpener.Tick).
    internal static void Tick()
    {
        if (!IsOpen)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestDecorUI.Tick:187", RuleLog.StatusSeconds,
                    $"ChestDecorUI.Tick: returns (line 187) - when !IsOpen: IsOpen={IsOpen}");
            }

            return;
        }

        string closeReason = EditorGuards.CloseReason();
        if (closeReason != null)
        {
            ModLog.Verbose($"ChestDecorUI: {closeReason} - closing");
            Close();
            ModLog.Verbose($"ChestDecorUI.Tick: returns - {closeReason}, window closed={WindowView == null}");
            return;
        }

        AttachPage.Tick();
    }

    private static void OnTab(int tab)
    {
        ModLog.Verbose("ChestDecorUI: tab " + (ChestDecorTab)tab);
        if (tab == (int)ChestDecorTab.Attach)
        {
            AttachPage.RefreshList();
        }
        else if (tab == (int)ChestDecorTab.Position)
        {
            PositionPage.Refresh();
        }
        else
        {
            ColorsPage.Refresh();
        }
    }

    internal static void Toast(string message)
    {
        ModLog.Verbose("Toast: " + message);
        if (MessageHud.instance != null)
        {
            MessageHud.instance.ShowMessage(MessageHud.MessageType.Center, message);
        }
    }

    /// The catalog was invalidated (a setting that decides what is listed changed): show the new list.
    internal static void CatalogChanged()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestDecorUI.CatalogChanged: window open={IsOpen}");
        }

        if (!IsOpen)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestDecorUI.CatalogChanged: returns (line 275) - when !IsOpen: IsOpen={IsOpen}");
            }

            return;
        }

        AttachPage.RefreshList();
    }

    /// A player setting that the open window shows changed (max attachments, costs): refresh what depends on it (hot
    /// reload, rule 17).
    internal static void SettingsChanged(string what)
    {
        if (!IsOpen)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestDecorUI.SettingsChanged: returns (line 282) - inputs (what={what})");
            }

            return;
        }

        ModLog.Verbose("ChestDecorUI: '" + what + "' changed - open window refreshed");
        AttachPage.RefreshList();
        PositionPage.Refresh();
    }
}
