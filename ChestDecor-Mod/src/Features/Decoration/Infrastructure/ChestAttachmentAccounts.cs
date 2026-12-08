// ChestAttachmentAccounts.cs - what the chest owes for its saved attachments: recording older costs and refunds

using System.Collections.Generic;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using ChestDecor.Features.Attachments.Infrastructure;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Decoration.Infrastructure;

/// <summary>
///     What one chest owes for its saved attachments (split from ChestDecorator, class-size and dependency rules):
///     recording the paid cost on older attachments, and the refund when the chest is destroyed. The saved list in the
///     chest's ZDO is the only state.
/// </summary>
internal sealed class ChestAttachmentAccounts
{
    private readonly ChestDecorator _owner;
    private string _costCheckedFor; // the attachment data already checked for unrecorded costs

    internal ChestAttachmentAccounts(ChestDecorator owner)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentAccounts.ChestAttachmentAccounts", RuleLog.StatusSeconds,
                $"ChestAttachmentAccounts.ChestAttachmentAccounts(owner={owner})");
        }

        _owner = owner;
    }

    /// <summary>
    ///     An attachment saved without its cost can only be refunded by working it out from the catalog, which is
    ///     impossible once the item has left it (removed or changed mod content). While the item is still in the
    ///     catalog, its cost is recorded on the attachment here, so the refund no longer depends on the catalog from
    ///     then on. It records what a refund would have given anyway (the original price can't be known), so nothing
    ///     changes in the amount, it just can't be lost later. Only the machine that owns the chest does this, and only
    ///     while nobody has the editor open (their window would otherwise see the chest "changed by someone else"). It
    ///     also never builds the catalog itself: it waits until something else has, so it can't cause a build while the
    ///     world is still loading.
    /// </summary>
    internal void RecordUnrecordedCosts(ZDO zdo, string data)
    {
        if (!CostCheckDue(data))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Slot.RecordUnrecordedCosts: returns, not due - inputs (zdo={zdo}, data={data})");
            }

            return;
        }

        List<ChestAttachment> list = ChestAttachment.Parse(data, ChestDecorator.HardMaxAttachments);
        int recorded = AttachmentLedger.RecordCosts(list);
        if (recorded > 0)
        {
            data = ChestAttachment.Serialize(list);
            zdo.Set(ChestDecorator.AttachZdoKey, data);
            _owner.NoteAttachSeen(data); // what is shown does not change
            ModLog.Verbose($"Recorded the paid cost of {recorded} older attachment(s) on a chest.");
        }

        _costCheckedFor = data;
    }

    /// <summary>
    ///     The saved data is new, the catalog is built (else: try again on a later poll), this machine owns the chest
    ///     and nobody has the editor open.
    /// </summary>
    private bool CostCheckDue(string data)
    {
        bool changed = !string.IsNullOrEmpty(data) && data != _costCheckedFor;
        bool due = changed && AttachCatalog.IsBuilt && _owner.NView.IsOwner() && _owner.LockHolderName() == null;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Slot.CostCheckDue: returns {due} (changed {changed}, catalog {AttachCatalog.IsBuilt})");
        }

        return due;
    }

    /// <summary>
    ///     Refunds the paid attachments when the chest itself is destroyed. This must run before WearNTear destroys the
    ///     GameObject because the attachment list lives in the chest ZDO. It works one attachment at a time and the
    ///     saved list is the only state:
    ///     * An attachment is taken off the saved list only after its materials were really handed out, so a second
    ///     destruction callback (or another mod wrapping WearNTear) finds exactly what is still owed: nothing is paid
    ///     twice and nothing that failed is forgotten.
    ///     * If handing the materials to <paramref name="recipient" /> fails part-way, whatever is left is dropped on
    ///     the ground at the chest instead, because the chest (and with it the saved list) is about to disappear.
    ///     * If even that fails, the attachment stays on the chest with only the outstanding materials as its cost, for
    ///     another attempt (a later callback, or removing it by hand if the chest survives).
    ///     <paramref name="recipient" /> comes from <see cref="RefundRecipient" />; null means no player is responsible
    ///     and everything is dropped at the chest. <paramref name="cause" /> is only used for the log.
    /// </summary>
    internal void RefundOnDestroy(Player recipient, string cause)
    {
        List<ChestAttachment> attachments = AttachmentsToRefund(out ZDO zdo, out string skipped);
        if (attachments == null)
        {
            ModLog.Verbose($"ChestDecorator.RefundAttachmentsOnDestroy: nothing to do ({skipped}) - cause={cause}, " +
                           $"recipient={recipient}");
            return;
        }

        Vector3 position = _owner.ModelRoot.position;
        ModLog.Verbose(
            $"Chest {cause}: refunding {attachments.Count} attachment(s) " +
            (recipient != null ? "to " + recipient.GetPlayerName() : "on the ground at the chest") + ".");

        var remaining = new List<ChestAttachment>(attachments);
        foreach (ChestAttachment attachment in attachments)
        {
            List<PaidMaterial> outstanding = AttachmentLedger.RefundOne(attachment, recipient, position);
            if (outstanding != null && outstanding.Count > 0)
            {
                // keep it on the chest, owing only what was not handed out
                ChestAttachment kept = attachment.Clone();
                kept.Cost = outstanding;
                remaining[remaining.IndexOf(attachment)] = kept;
                ModLog.Warn(
                    $"Refund of '{attachment.Prefab}' is incomplete; {outstanding.Count} material(s) are kept on the " +
                    $"chest for another attempt.");
            }
            else
            {
                remaining.Remove(attachment); // fully handled (refunded, or free, so nothing is owed)
            }

            // saved after every attachment, so what is already handed out is never handed out again
            string left = ChestAttachment.Serialize(remaining);
            zdo.Set(ChestDecorator.AttachZdoKey, left);
            _owner.NoteAttachSeen(left);
        }
    }

    /// <summary>
    ///     The saved attachments when this machine has to refund them (refunds on, it owns the chest, something is
    ///     attached), else null and <paramref name="skipped" /> says why.
    /// </summary>
    private List<ChestAttachment> AttachmentsToRefund(out ZDO zdo, out string skipped)
    {
        zdo = null;
        skipped = RefundSkipReason();
        List<ChestAttachment> attachments = null;
        if (skipped == null)
        {
            zdo = _owner.NView.GetZDO();
            attachments = AttachmentLedger.SavedToRefund(zdo?.GetString(ChestDecorator.AttachZdoKey),
                ChestDecorator.HardMaxAttachments);
            if (attachments == null)
            {
                skipped = zdo == null ? "no ZDO" : "nothing attached";
            }
        }

        ModLog.Verbose($"ChestDecorator.AttachmentsToRefund: returns {attachments?.Count ?? 0} attachment(s) - " +
                       $"skipped={skipped ?? "<no>"}");
        return attachments;
    }

    /// <summary>
    ///     Why this machine does not refund (null = it does): refunds off, the chest is not valid, or another machine
    ///     owns the chest (only the owner handles it: it is the one that writes the chest's data).
    /// </summary>
    private string RefundSkipReason()
    {
        string reason = null;
        if (!ModSettings.RefundOnRemove.Value || !_owner.ValidZdo)
        {
            reason = "refunds off or chest not valid";
        }
        else if (!_owner.NView.IsOwner())
        {
            reason = "not the owner";
        }
        else
        {
            // refunds on, valid chest, ours: nothing to skip
        }

        ModLog.Verbose($"ChestDecorator.RefundSkipReason: returns {reason ?? "<none>"}");
        return reason;
    }
}
