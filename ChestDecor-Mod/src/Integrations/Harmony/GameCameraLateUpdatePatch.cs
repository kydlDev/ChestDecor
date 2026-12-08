// GameCameraLateUpdatePatch.cs - runs after the game has placed its camera for the frame (it rebuilds the pose ...

using System;
using ChestDecor.Core;
using ChestDecor.Features.Camera.Infrastructure;
using HarmonyLib;
using KydlCore.Common;

namespace ChestDecor.Integrations.Harmony;

/// <summary>
///     Runs after the game has placed its camera for the frame (it rebuilds the pose from the player every frame), and
///     replaces the pose while the free camera is engaged.
/// </summary>
[HarmonyPatch(typeof(GameCamera), "LateUpdate")]
internal static class GameCameraLateUpdatePatch
{
    internal static void Postfix(GameCamera __instance)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("GameCameraLateUpdatePatch.Postfix", RuleLog.StatusSeconds,
                $"GameCameraLateUpdatePatch.Postfix(__instance={__instance})");
        }

        if (!FreeCamera.IsArmed)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("GameCameraLateUpdatePatch.Postfix:19", RuleLog.StatusSeconds,
                    $"GameCameraLateUpdatePatch.Postfix: returns (line 19) - inputs (__instance={__instance})");
            }

            return;
        }

        try
        {
            FreeCamera.Apply(__instance.transform);
        }
        catch (Exception e)
        {
            ModLog.Verbose(
                $"GameCameraLateUpdatePatch.Postfix: {e.GetType().FullName}: {e.Message} - handing it to the free " +
                $"camera fault handler");
            FreeCamera.Fault(e);
        }
    }
}
