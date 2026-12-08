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
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachmentRemoval.Remove", RuleLog.StatusSeconds, $"AttachmentRemoval.Remove(index={index})");
        }

        if (Decor == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachmentRemoval.Remove:19", RuleLog.StatusSeconds,
                    $"AttachmentRemoval.Remove: returns (line 19) - inputs (index={index})");
            }

            return;
        }

        if (index < 0 || index >= ChestDecorUI.SavedAtt.Count || index >= ChestDecorUI.WorkAtt.Count)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachmentRemoval.Remove:20", RuleLog.StatusSeconds,
                    $"AttachmentRemoval.Remove: returns (line 20) - inputs (index={index})");
            }

            return;
        }

        if (!ChestDecorUI.CanChangeAttachments())
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachmentRemoval.Remove:21", RuleLog.StatusSeconds,
                    $"AttachmentRemoval.Remove: returns (line 21) - inputs (index={index})");
            }

            return;
        } // checked again after the reload, so the index below is still right

        if (index >= ChestDecorUI.SavedAtt.Count || index >= ChestDecorUI.WorkAtt.Count)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachmentRemoval.Remove:22", RuleLog.StatusSeconds,
                    $"AttachmentRemoval.Remove: returns (line 22) - inputs (index={index})");
            }

            return;
        }

        ChestAttachment
            removed = ChestDecorUI.SavedAtt[index]; // the saved state: its paid flag and stored cost decide the refund
        ChestAttachment
            removedWork = ChestDecorUI.WorkAtt[index]; // what the editor shows: may hold unsaved position edits
        string prefab = removed.Prefab;
        int selectionBefore = PositionPage.SelectedIndex;

        List<ChestAttachment> next = ChestAttachment.CloneList(ChestDecorUI.SavedAtt);
        next.RemoveAt(index);
        if (!Decor.SaveAttachments(next))
        {
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_remove_failed"));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachmentRemoval.Remove:34", RuleLog.StatusSeconds,
                        $"AttachmentRemoval.Remove: returns (line 34) - inputs (index={index})");
                }

                return;
            }
        }

        ChestDecorUI.SavedAtt = next;
        ChestDecorUI.WorkAtt.RemoveAt(index);
        Decor.ShowAttachments(ChestDecorUI.WorkAtt);

        if (index < PositionPage.SelectedIndex)
        {
            PositionPage.SelectedIndex--;
        }

        AttachEntry entry = AttachCatalog.Find(prefab);
        string shownName = entry != null ? entry.DisplayName : prefab;

        if (ModSettings.RefundOnRemove.Value && removed.Paid)
        {
            Player player = Player.m_localPlayer;
            List<PaidMaterial> outstanding = player != null
                ? AttachPayment.Refund(player, player.transform.position, removed)
                : AttachPayment.OwedMaterials(removed);

            if (outstanding.Count > 0)
            {
                PutBackWithOutstanding(index, removed, removedWork, outstanding, shownName, selectionBefore);
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("AttachmentRemoval.Remove:56", RuleLog.StatusSeconds,
                            $"AttachmentRemoval.Remove: returns (line 56) - inputs (index={index})");
                    }

                    return;
                }
            }
        }

        if (ModSettings.RefundOnRemove.Value && removed.Paid && removed.Cost == null && entry == null)
        {
            // an older attachment whose cost was never recorded, and its item is gone from the game
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_removed_no_refund").Replace("{0}", shownName));
        }
        else
        {
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_removed").Replace("{0}", shownName));
        }

        PositionPage.Refresh();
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
