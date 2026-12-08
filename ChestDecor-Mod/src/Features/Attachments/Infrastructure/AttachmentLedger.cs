// AttachmentLedger.cs - what was paid for saved attachments: recording older costs and handing materials back

using System.Collections.Generic;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     What was paid for the attachments saved on a chest (split from ChestDecorator, class-size and dependency rules):
///     recording the catalog cost on older attachments, reading the saved list for a refund, and handing one
///     attachment's materials back.
/// </summary>
internal static class AttachmentLedger
{
    /// <summary>
    ///     Records the catalog cost on every paid attachment saved without one. Expected outcome: how many were
    ///     recorded (an item already gone from the catalog has nothing left to record).
    /// </summary>
    internal static int RecordCosts(List<ChestAttachment> list)
    {
        int recorded = 0;
        foreach (ChestAttachment attachment in list)
        {
            bool missing = attachment != null && attachment.Paid && attachment.Cost == null;
            AttachEntry entry = missing ? AttachCatalog.FindIfBuilt(attachment.Prefab) : null;
            if (entry != null)
            {
                attachment.Cost = AttachCostRecord.CostOf(entry);
                recorded++;
            }
        }

        ModLog.Verbose($"AttachmentLedger.RecordCosts: returns {recorded} of {list.Count} attachment(s) recorded");
        return recorded;
    }

    /// <summary>The attachments saved in <paramref name="data" />, or null when there are none.</summary>
    internal static List<ChestAttachment> SavedToRefund(string data, int maxEntries)
    {
        List<ChestAttachment> attachments =
            string.IsNullOrEmpty(data) ? null : ChestAttachment.Parse(data, maxEntries);
        List<ChestAttachment> found = attachments != null && attachments.Count > 0 ? attachments : null;
        ModLog.Verbose($"AttachmentLedger.SavedToRefund: returns {found?.Count ?? 0} attachment(s)");
        return found;
    }

    /// <summary>
    ///     Hands one paid attachment's materials to the recipient, then the rest to the ground at the chest. Expected
    ///     outcome: what could not be handed out (null for a free attachment).
    /// </summary>
    internal static List<PaidMaterial> RefundOne(ChestAttachment attachment, Player recipient, Vector3 position)
    {
        List<PaidMaterial> outstanding = null;
        if (attachment != null && attachment.Paid && !string.IsNullOrEmpty(attachment.Prefab))
        {
            List<PaidMaterial> owed = AttachCostRecord.OwedMaterials(attachment);
            outstanding = AttachHandOut.Give(attachment.Prefab, owed, recipient, position);
            if (outstanding.Count > 0 && recipient != null)
            {
                // the recipient couldn't be given everything: the ground at the chest is the second route
                outstanding = AttachHandOut.Give(attachment.Prefab, outstanding, null, position);
            }
        }

        ModLog.Verbose($"AttachmentLedger.RefundOne: returns {outstanding?.Count ?? 0} outstanding material(s) - " +
                       $"{attachment?.Prefab}, paid {attachment?.Paid}");
        return outstanding;
    }
}
