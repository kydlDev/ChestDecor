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

    private const float DistanceLogSeconds = 5f;

    private static DecorWindowView _view;
    private static KyWindow _win; // the window as Core knows it (null while closed)
    private static int _closedFrame = -100;
    private static float _nextBeat, _nextDistanceLog;

    // attachments of the open chest: what is saved, and what is shown (saved + unsaved position edits)
    internal static List<ChestAttachment> SavedAtt { get; set; } = new();
    internal static List<ChestAttachment> WorkAtt { get; set; } = new();

    /// The chest the window is open for (null while closed). For the pages.
    internal static ChestDecorator Decor { get; private set; }

    internal static ChestDecorTab Tab => _view != null ? (ChestDecorTab)_view.Tab : ChestDecorTab.Colors;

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

            for (VisualElement e = Focused(); e != null; e = e.parent)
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
    // -------------------------------------------------------------------------------
    private static Vector2 PanelPoint(IPanel panel)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.PanelPoint", RuleLog.StatusSeconds, $"ChestDecorUI.PanelPoint(panel={panel})");
        }

        Vector3 m = Input.mousePosition;
        {
            Vector2 returnedAt50 = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(m.x, Screen.height - m.y));
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestDecorUI.PanelPoint:50", RuleLog.StatusSeconds,
                    $"ChestDecorUI.PanelPoint: returns {returnedAt50} (line 50)");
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
            ModLog.Every("ChestDecorUI.PointerOverWindow", RuleLog.StatusSeconds,
                $"ChestDecorUI.PointerOverWindow: window open={_view != null}");
        }

        if (!IsOpen || _view == null || _view.Window.panel == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestDecorUI.PointerOverWindow:57", RuleLog.StatusSeconds,
                    $"ChestDecorUI.PointerOverWindow: returns false (line 57) - when !IsOpen || _view == null || " +
                    $"_view.Window.panel == null: IsOpen={IsOpen}, _view={_view}");
            }

            return false;
        }

        Vector2 p = PanelPoint(_view.Window.panel);
        {
            bool returnedAt59 = _view.Window.worldBound.Contains(p);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestDecorUI.PointerOverWindow:59", RuleLog.StatusSeconds,
                    $"ChestDecorUI.PointerOverWindow: returns {returnedAt59} (line 59)");
            }

            return returnedAt59;
        }
    }

    private static VisualElement Focused()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.Focused", RuleLog.StatusSeconds,
                $"ChestDecorUI.Focused: window open={_view != null}");
        }

        IPanel panel = _view != null ? _view.Window.panel : null;
        {
            VisualElement returnedAt66 = panel != null && panel.focusController != null
                ? panel.focusController.focusedElement as VisualElement
                : null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestDecorUI.Focused:66", RuleLog.StatusSeconds,
                    $"ChestDecorUI.Focused: returns {returnedAt66} (line 66)");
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
                $"ChestDecorUI: text box lost the keyboard (click outside the window), typing now={IsTyping}");
        }

        {
            bool released = !IsTyping;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"ChestDecorUI.ReleaseTextFocus: returns {released} (line 85) - a text box had the " +
                    $"keyboard={f != null}");
            }

            return released;
        }
    }

    // --- open / close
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
            _nextBeat = Time.unscaledTime + ChestDecorator.LockHeartbeatSeconds;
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
        _view = new DecorWindowView(T, ChestName(), Close, OnTab, pages, ModSettings.CameraOn);
        if (pages[(int)ChestDecorTab.Colors])
        {
            ColorsPage.Open(decor, _view.Pages[(int)ChestDecorTab.Colors]);
        }

        if (pages[(int)ChestDecorTab.Attach])
        {
            AttachPage.Open(_view.Pages[(int)ChestDecorTab.Attach]);
        }

        if (pages[(int)ChestDecorTab.Position])
        {
            PositionPage.Open(_view.Pages[(int)ChestDecorTab.Position]);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.BuildWindow", RuleLog.StatusSeconds,
                $"ChestDecorUI.BuildWindow: returns {_view.Window} - pages {string.Join("/", pages)}");
        }

        return _view.Window;
    }

    internal static void Close()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.Close", RuleLog.StatusSeconds,
                $"ChestDecorUI.Close: window open={_view != null}");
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

        ModLog.Verbose($"ChestDecorUI: Core closed the window (Escape), window open={_view != null}");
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
            else if (_view != null)
            {
                _view.Window.RemoveFromHierarchy();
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

        _view = null;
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

        string closeReason = CloseReason();
        if (closeReason != null)
        {
            ModLog.Verbose($"ChestDecorUI: {closeReason} - closing");
            Close();
            ModLog.Verbose($"ChestDecorUI.Tick: returns - {closeReason}, window closed={_view == null}");
            return;
        }

        AttachPage.Tick();
    }

    /// <summary>
    ///     Why the open window must close now (chest or player gone, player walked away, lock taken over), or null.
    ///     Keeps the editor lock alive on the way.
    /// </summary>
    private static string CloseReason()
    {
        string reason = null;
        if (_view == null || Decor == null || Player.m_localPlayer == null)
        {
            reason = $"chest or player gone (view={_view != null}, chest={Decor != null}, " +
                     $"player={Player.m_localPlayer != null})";
        }
        else if (WalkedAway(out string distance))
        {
            reason = "player walked away (" + distance + ")";
        }
        else if (!KeepLock())
        {
            reason = "editor lock taken over by another player";
        }
        else
        {
            // still near the chest and still its editor: stays open
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.CloseReason", RuleLog.StatusSeconds,
                $"ChestDecorUI.CloseReason: returns {reason ?? "null (stays open)"}");
        }

        return reason;
    }

    /// <summary>The player is farther from the chest than the window allows (logs the distance now and then).</summary>
    private static bool WalkedAway(out string distance)
    {
        float dist = Vector3.Distance(Player.m_localPlayer.transform.position, Decor.transform.position);
        float max = ModSettings.MaxWindowDistance.Value;
        if (Time.unscaledTime >= _nextDistanceLog)
        {
            _nextDistanceLog = Time.unscaledTime + DistanceLogSeconds;
            string camera = FreeCamera.IsArmed ? "armed" : "off";
            ModLog.Verbose("ChestDecorUI: open, player " + dist.ToString("0.0") + " m from the chest (closes beyond " +
                           max + " m), free camera " + (ModSettings.CameraOn ? camera : "disabled in the config"));
        }

        bool away = dist > max;
        distance = dist.ToString("0.0") + " m > " + max + " m";
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.WalkedAway", RuleLog.StatusSeconds,
                $"ChestDecorUI.WalkedAway: returns {away} - {dist:0.0} m, max {max} m");
        }

        return away;
    }

    /// <summary>
    ///     Sends the editor-lock heartbeat when due. Expected outcome: returns false when another player took the chest
    ///     over (the player is told; unsaved changes are dropped when the window closes).
    /// </summary>
    private static bool KeepLock()
    {
        bool held = true;
        if (Time.unscaledTime >= _nextBeat)
        {
            _nextBeat = Time.unscaledTime + ChestDecorator.LockHeartbeatSeconds;
            held = Decor.Heartbeat();
            if (!held)
            {
                Toast(T("chestdecor_toast_taken_over"));
                ModLog.Info($"ChestDecorUI: editor lock taken over by another player - window closed, unsaved " +
                            $"changes dropped (chest={Decor.name})");
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.KeepLock", RuleLog.StatusSeconds,
                $"ChestDecorUI.KeepLock: returns {held} - next beat in {_nextBeat - Time.unscaledTime:0.0} s");
        }

        return held;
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

    /// <summary>
    ///     Call before anything that writes to the chest (attach, remove, save). Confirms this player is still the
    ///     chest's one editor; if not, the window closes and nothing is written. Expected outcome: true only while this
    ///     player holds the lock.
    /// </summary>
    internal static bool CanWriteToChest()
    {
        if (Decor != null && (Decor.HoldsLock() || (Decor.Heartbeat() && Decor.HoldsLock())))
        {
            bool returnedAt224 = Decor.HoldsLock();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestDecorUI.CanWriteToChest: returns {returnedAt224} (line 224)");
            }

            return returnedAt224;
        }

        string holder = Decor != null ? Decor.LockHolderName() : null;
        Toast(holder != null ? holder + " has taken over this chest." : "You are no longer editing this chest.");
        ModLog.Info("ChestDecorUI: write refused - lock held by " + (holder ?? "nobody"));
        Close();
        {
            bool returnedAt229 = IsOpen;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestDecorUI.CanWriteToChest: returns {returnedAt229} (line 229)");
            }

            return returnedAt229;
        }
    }

    /// <summary>
    ///     The attachments saved on the chest must still be exactly what this window loaded. If not (the chest was
    ///     changed behind this window's back) the window reloads them and the action is cancelled, so an item that is
    ///     already gone can never be removed, refunded or saved back twice. Expected outcome: true when nothing
    ///     changed.
    /// </summary>
    private static bool AttachmentsUnchanged()
    {
        // Both sides go through the same save-format round trip, so rounding or an older save format can never make an
        // unchanged chest look changed.
        List<ChestAttachment> fresh = Decor.LoadSavedAttachments();
        List<ChestAttachment> mine =
            ChestAttachment.Parse(ChestAttachment.Serialize(SavedAtt), ChestDecorator.HardMaxAttachments);
        bool same = ChestAttachment.Same(fresh, mine);
        if (same)
        {
            bool returnedAt243 = same;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestDecorUI.AttachmentsUnchanged: returns {returnedAt243} (line 243)");
            }

            return returnedAt243;
        }

        ModLog.Warn("ChestDecorUI: attachments on the chest changed behind the window (" + mine.Count + " -> " +
                    fresh.Count + ") - reloaded, action cancelled");
        SavedAtt = fresh;
        WorkAtt = ChestAttachment.CloneList(fresh);
        Decor.ShowAttachments(WorkAtt);
        AttachPage.RefreshRows();
        PositionPage.Refresh();
        Toast(T("chestdecor_toast_changed_elsewhere"));
        {
            bool returnedAt251 = same;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestDecorUI.AttachmentsUnchanged: returns {returnedAt251} (line 251)");
            }

            return returnedAt251;
        }
    }

    /// Both checks, for an action that changes the attachments.
    internal static bool CanChangeAttachments()
    {
        bool returnedAt559 = CanWriteToChest() && AttachmentsUnchanged();
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.CanChangeAttachments:559", RuleLog.StatusSeconds,
                $"ChestDecorUI.CanChangeAttachments: returns {returnedAt559}");
        }

        return returnedAt559;
    }

    private static string ChestName()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorUI.ChestName", RuleLog.StatusSeconds,
                $"ChestDecorUI.ChestName: chest={Decor != null}");
        }

        string raw = Decor != null && Decor.Container != null ? Decor.Container.m_name : "";
        if (string.IsNullOrEmpty(raw))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestDecorUI.ChestName:261", RuleLog.StatusSeconds,
                    $"ChestDecorUI.ChestName: returns \"Chest\" (line 261) - no container name " +
                    $"(decor={Decor != null})");
            }

            return "Chest";
        }

        {
            string returnedAt262 = Localization.instance != null ? Localization.instance.Localize(raw) : raw;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestDecorUI.ChestName:262", RuleLog.StatusSeconds,
                    $"ChestDecorUI.ChestName: returns {returnedAt262} (line 262)");
            }

            return returnedAt262;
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
