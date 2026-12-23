// PatchInstaller.cs - The game patches of the mod, each on its own: one that fails must not stop the others.

using System;
using ChestDecor.Bootstrap;
using ChestDecor.Features.Camera.Infrastructure;
using KydlCore.Common;
using KydlCore.Integrations.Harmony;

namespace ChestDecor.Integrations.Harmony;

/// <summary>
///     The game patches of the mod, each on its own (MIGRATION_DECISIONS A5): one that fails after a game update must
///     not stop the others, and the log says what the player will miss. How a patch is applied: KydlCore's KyPatches.
/// </summary>
internal static class PatchInstaller
{
    /// <summary>Applies every patch class. Expected outcome: 0, else the number of patches that failed.</summary>
    internal static int Apply(HarmonyLib.Harmony harmony)
    {
        int failed = 0;
        failed += Failed(harmony, typeof(ContainerAwakePatch),
            "chests can't be decorated at all (nothing gets the decorator)", null);
        failed += Failed(harmony, typeof(ContainerHoverPatch),
            "the '[K] Decorate chest' hint is not shown (the hotkey still works)", null);
        failed += Failed(harmony, typeof(MenuUpdatePatch), "Esc also opens the pause menu when it closes the editor",
            null);
        failed += Failed(harmony, typeof(GameCameraLateUpdatePatch), "the free camera is off while the editor is open",
            FreeCamera.Unavailable);
        failed += Failed(harmony, typeof(ChestAttachmentDestroyRefundPatch),
            "attachments are not refunded when a chest is destroyed by damage", null);
        failed += Failed(harmony, typeof(ChestAttachmentRemoveRefundPatch),
            "attachments are not refunded to the player who removes a chest with the hammer", null);
        if (failed > 0)
        {
            ModLog.Warn($"{failed} patch(es) could not be applied, probably because the game changed; the rest of " +
                        $"{Plugin.ModName} still works. Please report this with the game version.");
        }

        ModLog.Verbose($"PatchInstaller.Apply: returns {failed} failed");
        return failed;
    }

    private static int Failed(HarmonyLib.Harmony harmony, Type patchClass, string consequence, Action onFailure)
    {
        bool applied = KyPatches.Apply(harmony, patchClass, $"so {consequence}", onFailure);
        ModLog.Verbose($"PatchInstaller.Failed: {patchClass.Name} applied={applied}");
        return applied ? 0 : 1;
    }
}
