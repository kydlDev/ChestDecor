// ChestAttachmentRemoveRefundPatch.cs - refunds the attachments of a chest that a player removes with the hammer, ...

using System;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using HarmonyLib;
using KydlCore.Common;

namespace ChestDecor.Integrations.Harmony;

/// <summary>
///     Refunds the attachments of a chest that a player removes with the hammer, to that player, on the machine that
///     owns the chest. Kept apart from <see cref="ChestAttachmentDestroyRefundPatch" /> so that a game update that
///     changes one of the two methods only switches off its own half (see Plugin.ApplyPatches).
/// </summary>
[HarmonyPatch]
internal static class ChestAttachmentRemoveRefundPatch
{
    [HarmonyPatch(typeof(WearNTear), "RPC_Remove")]
    [HarmonyPrefix]
    private static void RpcRemovePrefix(WearNTear __instance, long sender, bool blockDrop)
    {
        try
        {
            Container container = __instance != null ? __instance.GetComponent<Container>() : null;
            if (container == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"ChestAttachmentRemoveRefundPatch.RpcRemovePrefix: returns (line 23) - inputs " +
                        $"(__instance={__instance}, sender={sender}, blockDrop={blockDrop})");
                }

                return;
            }

            ChestDecorator decorator = container.GetComponent<ChestDecorator>();
            if (decorator == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"ChestAttachmentRemoveRefundPatch.RpcRemovePrefix: returns (line 26) - inputs " +
                        $"(__instance={__instance}, sender={sender}, blockDrop={blockDrop})");
                }

                return;
            }

            Player recipient = RefundRecipient.FromRpcSender(sender, out string cause);
            decorator.RefundAttachmentsOnDestroy(recipient, cause);
        }
        catch (Exception e)
        {
            ModLog.Warn($"Could not refund attachments on chest removal: {e.Message}");
        }
    }
}
