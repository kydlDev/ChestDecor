// EditorGuards.cs - When the decorate window must close or stay locked, and whether the chest may be written to.

using System.Collections.Generic;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Camera.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Presentation.Editor;

/// <summary>
///     When the decorate window must close or stay locked, and whether the chest may be written to.
/// </summary>
internal static class EditorGuards
{
    /// <summary>
    ///     Why the open window must close now (chest or player gone, player walked away, lock taken over), or null.
    ///     Keeps the editor lock alive on the way.
    /// </summary>
    internal static string CloseReason()
    {
        string reason = null;
        if (ChestDecorUI.WindowView == null || ChestDecorUI.Decor == null || Player.m_localPlayer == null)
        {
            reason =
                $"chest or player gone (view={ChestDecorUI.WindowView != null}, chest={ChestDecorUI.Decor != null}, " +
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
            ModLog.Every("EditorGuards.CloseReason", RuleLog.StatusSeconds,
                $"EditorGuards.CloseReason: returns {reason ?? "null (stays open)"}");
        }

        return reason;
    }

    /// <summary>The player is farther from the chest than the window allows (logs the distance now and then).</summary>
    private static bool WalkedAway(out string distance)
    {
        float dist = Vector3.Distance(Player.m_localPlayer.transform.position, ChestDecorUI.Decor.transform.position);
        float max = ModSettings.MaxWindowDistance.Value;
        if (Time.unscaledTime >= ChestDecorUI.NextDistanceLogAt)
        {
            ChestDecorUI.NextDistanceLogAt = Time.unscaledTime + ChestDecorUI.DistanceLogSeconds;
            string camera = FreeCamera.IsArmed ? "armed" : "off";
            ModLog.Verbose("ChestDecorUI: open, player " + dist.ToString("0.0") + " m from the chest (closes beyond " +
                           max + " m), free camera " + (ModSettings.CameraOn ? camera : "disabled in the config"));
        }

        bool away = dist > max;
        distance = dist.ToString("0.0") + " m > " + max + " m";
        if (RuleLog.IsOn())
        {
            ModLog.Every("EditorGuards.WalkedAway", RuleLog.StatusSeconds,
                $"EditorGuards.WalkedAway: returns {away} - {dist:0.0} m, max {max} m");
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
        if (Time.unscaledTime >= ChestDecorUI.NextBeatAt)
        {
            ChestDecorUI.NextBeatAt = Time.unscaledTime + ChestDecorator.LockHeartbeatSeconds;
            held = ChestDecorUI.Decor.Heartbeat();
            if (!held)
            {
                ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_taken_over"));
                ModLog.Info($"ChestDecorUI: editor lock taken over by another player - window closed, unsaved " +
                            $"changes dropped (chest={ChestDecorUI.Decor.name})");
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("EditorGuards.KeepLock", RuleLog.StatusSeconds,
                $"EditorGuards.KeepLock: returns {held} - next beat " +
                $"in {ChestDecorUI.NextBeatAt - Time.unscaledTime:0.0} s");
        }

        return held;
    }

    /// <summary>
    ///     Call before anything that writes to the chest (attach, remove, save). Confirms this player is still the
    ///     chest's one editor; if not, the window closes and nothing is written. Expected outcome: true only while this
    ///     player holds the lock.
    /// </summary>
    internal static bool CanWriteToChest()
    {
        if (ChestDecorUI.Decor != null && (ChestDecorUI.Decor.HoldsLock() ||
                                           (ChestDecorUI.Decor.Heartbeat() && ChestDecorUI.Decor.HoldsLock())))
        {
            bool holdsLock = ChestDecorUI.Decor.HoldsLock();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"EditorGuards.CanWriteToChest: returns {holdsLock} (line 224)");
            }

            return holdsLock;
        }

        string holder = ChestDecorUI.Decor != null ? ChestDecorUI.Decor.LockHolderName() : null;
        ChestDecorUI.Toast(holder != null
            ? holder + " has taken over this chest."
            : "You are no longer editing this chest.");
        ModLog.Info("ChestDecorUI: write refused - lock held by " + (holder ?? "nobody"));
        ChestDecorUI.Close();
        {
            bool isOpen = ChestDecorUI.IsOpen;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"EditorGuards.CanWriteToChest: returns {isOpen} (line 229)");
            }

            return isOpen;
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
        List<ChestAttachment> fresh = ChestDecorUI.Decor.LoadSavedAttachments();
        List<ChestAttachment> mine =
            ChestAttachment.Parse(ChestAttachment.Serialize(ChestDecorUI.SavedAtt), ChestDecorator.HardMaxAttachments);
        bool same = ChestAttachment.Same(fresh, mine);
        if (same)
        {
            bool attachmentsUnchanged = same;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"EditorGuards.AttachmentsUnchanged: returns {attachmentsUnchanged} (line 243)");
            }

            return attachmentsUnchanged;
        }

        ModLog.Warn("ChestDecorUI: attachments on the chest changed behind the window (" + mine.Count + " -> " +
                    fresh.Count + ") - reloaded, action cancelled");
        ChestDecorUI.SavedAtt = fresh;
        ChestDecorUI.WorkAtt = ChestAttachment.CloneList(fresh);
        ChestDecorUI.Decor.ShowAttachments(ChestDecorUI.WorkAtt);
        AttachPage.RefreshRows();
        PositionPage.Refresh();
        ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_changed_elsewhere"));
        {
            bool attachmentsUnchangedResult = same;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"EditorGuards.AttachmentsUnchanged: returns {attachmentsUnchangedResult} (line 251)");
            }

            return attachmentsUnchangedResult;
        }
    }

    /// Both checks, for an action that changes the attachments.
    internal static bool CanChangeAttachments()
    {
        bool canWriteToChest = CanWriteToChest() && AttachmentsUnchanged();
        if (RuleLog.IsOn())
        {
            ModLog.Every("EditorGuards.CanChangeAttachments:559", RuleLog.StatusSeconds,
                $"EditorGuards.CanChangeAttachments: returns {canWriteToChest}");
        }

        return canWriteToChest;
    }

    internal static string ChestName()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("EditorGuards.ChestName", RuleLog.StatusSeconds,
                $"EditorGuards.ChestName: chest={ChestDecorUI.Decor != null}");
        }

        string raw = ChestDecorUI.Decor != null && ChestDecorUI.Decor.Container != null
            ? ChestDecorUI.Decor.Container.m_name
            : "";
        if (string.IsNullOrEmpty(raw))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("EditorGuards.ChestName:261", RuleLog.StatusSeconds,
                    $"EditorGuards.ChestName: returns \"Chest\" (line 261) - no container name " +
                    $"(decor={ChestDecorUI.Decor != null})");
            }

            return "Chest";
        }

        {
            string chestName = Localization.instance != null ? Localization.instance.Localize(raw) : raw;
            if (RuleLog.IsOn())
            {
                ModLog.Every("EditorGuards.ChestName:262", RuleLog.StatusSeconds,
                    $"EditorGuards.ChestName: returns {chestName} (line 262)");
            }

            return chestName;
        }
    }
}
