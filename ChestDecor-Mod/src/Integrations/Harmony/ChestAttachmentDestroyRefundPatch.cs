// ChestAttachmentDestroyRefundPatch.cs - returns the materials paid for Chest Decor attachments when the chest ...

using System;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using HarmonyLib;
using KydlCore.Common;

namespace ChestDecor.Integrations.Harmony;

/// <summary>
///     Returns the materials paid for Chest Decor attachments when the chest itself is destroyed. Vanilla dismantling
///     reaches WearNTear.Destroy before the chest GameObject/ZDO is removed, which is the last reliable point at which
///     the saved attachment list can be read. A hammer removal is handled earlier, in
///     <see cref="ChestAttachmentRemoveRefundPatch" />, so it is attributed to the player who asked for it. Who
///     receives the refund is decided in <see cref="RefundRecipient" />: the remover or the attacking player, and
///     otherwise nobody (the materials are dropped at the chest). The owning machine's local player is never used as a
///     stand-in. Whatever one callback has already returned is removed from the chest's saved list, so a second
///     callback for the same chest can neither pay it twice nor skip what is still owed.
/// </summary>
[HarmonyPatch]
internal static class ChestAttachmentDestroyRefundPatch
{
    [HarmonyPatch(typeof(WearNTear), "Destroy", typeof(HitData), typeof(bool))]
    [HarmonyPrefix]
    private static void DestroyPrefix(WearNTear __instance, HitData hitData, bool blockDrop)
    {
        try
        {
            Container container = __instance != null ? __instance.GetComponent<Container>() : null;
            if (container == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"ChestAttachmentDestroyRefundPatch.DestroyPrefix: returns (line 30) - inputs " +
                        $"(__instance={__instance}, hitData={hitData}, blockDrop={blockDrop})");
                }

                return;
            }

            ChestDecorator decorator = container.GetComponent<ChestDecorator>();
            if (decorator == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"ChestAttachmentDestroyRefundPatch.DestroyPrefix: returns (line 33) - inputs " +
                        $"(__instance={__instance}, hitData={hitData}, blockDrop={blockDrop})");
                }

                return;
            }

            // A hammer removal already refunded its remover in RPC_Remove (nothing is left to do here). What reaches
            // this point is damage or another cause, and only a player attacker counts as a recipient.
            Player recipient = RefundRecipient.FromHit(hitData, out string cause);
            decorator.RefundAttachmentsOnDestroy(recipient, cause);
        }
        catch (Exception e)
        {
            ModLog.Warn($"Could not refund attachments on chest destruction: {e.Message}");
        }
    }
}
