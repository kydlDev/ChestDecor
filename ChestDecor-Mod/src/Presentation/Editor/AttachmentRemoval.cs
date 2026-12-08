// AttachmentRemoval.cs - removing an attachment from the chest right away, and refunding what it cost

using System.Collections.Generic;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Presentation.Editor;

/// <summary>
///     Removing an attachment from the chest right away, and refunding what it cost.
/// </summary>
internal static class AttachmentRemoval
{
    private static ChestDecorator Decor => ChestDecorUI.Decor;

    /// <summary>Takes an item off the chest right away (and refunds it if the config says so).</summary>
    internal static void Remove(int index)
    {
        // the range is checked again after CanChangeAttachments (it may reload), so the index below is still right
        bool ok = Decor != null && InRange(index) && EditorGuards.CanChangeAttachments() && InRange(index);
        if (ok)
        {
            TakeOff(index);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachmentRemoval.Remove", RuleLog.StatusSeconds,
                $"AttachmentRemoval.Remove: index {index}, removable {ok}");
        }
    }

    /// <summary>True when <paramref name="index" /> is an attachment in both the saved and the edited list.</summary>
    private static bool InRange(int index)
    {
        bool inRange = index >= 0 && index < ChestDecorUI.SavedAtt.Count && index < ChestDecorUI.WorkAtt.Count;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachmentRemoval.InRange", RuleLog.StatusSeconds,
                $"AttachmentRemoval.InRange: returns {inRange} - index {index}, saved {ChestDecorUI.SavedAtt.Count}");
        }

        return inRange;
    }

    /// <summary>Saves the chest without the attachment; then refunds it (or tells the player why not).</summary>
    private static void TakeOff(int index)
    {
        // the saved state: its paid flag and stored cost decide the refund
        ChestAttachment removed = ChestDecorUI.SavedAtt[index];
        // what the editor shows: may hold unsaved position edits
        ChestAttachment removedWork = ChestDecorUI.WorkAtt[index];
        int selectionBefore = PositionPage.SelectedIndex;
        List<ChestAttachment> next = ChestAttachment.CloneList(ChestDecorUI.SavedAtt);
        next.RemoveAt(index);
        bool saved = Decor.SaveAttachments(next);
        if (saved)
        {
            ChestDecorUI.SavedAtt = next;
            ChestDecorUI.WorkAtt.RemoveAt(index);
            Decor.ShowAttachments(ChestDecorUI.WorkAtt);
            if (index < PositionPage.SelectedIndex)
            {
                PositionPage.SelectedIndex--;
            }

            Settle(index, removed, removedWork, selectionBefore);
        }
        else
        {
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_remove_failed"));
        }

        ModLog.Verbose($"AttachmentRemoval.TakeOff: '{removed.Prefab}' at {index}, saved {saved}");
    }

    /// <summary>
    ///     Refunds a removed attachment when the config says so. A refund that could not be completed puts it back
    ///     owing the rest; otherwise the player is told it is gone.
    /// </summary>
    private static void Settle(int index, ChestAttachment removed, ChestAttachment removedWork, int selectionBefore)
    {
        AttachEntry entry = AttachCatalog.Find(removed.Prefab);
        string shownName = entry != null ? entry.DisplayName : removed.Prefab;
        bool refund = ModSettings.RefundOnRemove.Value && removed.Paid;
        List<PaidMaterial> outstanding = refund ? Refund(removed) : new List<PaidMaterial>();
        if (outstanding.Count > 0)
        {
            PutBackWithOutstanding(index, removed, removedWork, outstanding, shownName, selectionBefore);
        }
        else
        {
            // an older attachment whose cost was never recorded, and its item is gone from the game: no refund
            string toast = refund && removed.Cost == null && entry == null
                ? "chestdecor_toast_removed_no_refund"
                : "chestdecor_toast_removed";
            ChestDecorUI.Toast(ChestDecorUI.T(toast).Replace("{0}", shownName));
            PositionPage.Refresh();
        }

        ModLog.Verbose($"AttachmentRemoval.Settle: '{removed.Prefab}' refund {refund}, {outstanding.Count} owed");
    }

    /// <summary>Hands the removed attachment's cost back. Returns what could not be handed out.</summary>
    private static List<PaidMaterial> Refund(ChestAttachment removed)
    {
        Player player = Player.m_localPlayer;
        List<PaidMaterial> outstanding = player != null
            ? AttachHandOut.Refund(player, player.transform.position, removed)
            : AttachCostRecord.OwedMaterials(removed);
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachmentRemoval.Refund", RuleLog.StatusSeconds,
                $"AttachmentRemoval.Refund: returns {outstanding.Count} outstanding - player {player != null}");
        }

        return outstanding;
    }

    /// <summary>
    ///     A removal whose refund could not be completed must not lose the rest: the attachment goes back on the chest
    ///     owing only the materials that were not handed out, so removing it again tries again without paying anything
    ///     twice.
    /// </summary>
    private static void PutBackWithOutstanding(int index, ChestAttachment removed, ChestAttachment removedWork,
        List<PaidMaterial> outstanding, string shownName, int selectionBefore)
    {
        ChestAttachment kept = removed.Clone();
        kept.Cost = outstanding;

        // the editor's copy keeps the position the player had set but not saved yet, and owes the same materials
        ChestAttachment shown = (removedWork ?? removed).Clone();
        shown.Paid = kept.Paid;
        shown.Cost = new List<PaidMaterial>(outstanding);

        List<ChestAttachment> restored = ChestAttachment.CloneList(ChestDecorUI.SavedAtt);
        restored.Insert(Mathf.Min(index, restored.Count), kept);

        if (Decor.SaveAttachments(restored))
        {
            ChestDecorUI.SavedAtt = restored;
            ChestDecorUI.WorkAtt.Insert(Mathf.Min(index, ChestDecorUI.WorkAtt.Count), shown);
            PositionPage.SelectedIndex = selectionBefore;
            Decor.ShowAttachments(ChestDecorUI.WorkAtt);
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_refund_kept").Replace("{0}", shownName));
        }
        else
        {
            ModLog.Warn(
                $"Refund of '{removed.Prefab}' was incomplete and the attachment could not be put back on the chest.");
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_refund_incomplete").Replace("{0}", shownName));
        }

        PositionPage.Refresh();
    }
}
