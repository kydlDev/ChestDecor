// ContainerAwakePatch.cs - give every eligible container a ChestDecorator once it has been initialised

using System;
using ChestDecor.Features.Decoration.Infrastructure;
using HarmonyLib;
using KydlCore.Common;

namespace ChestDecor.Integrations.Harmony;

/// <summary>Give every eligible container a ChestDecorator once it has been initialised.</summary>
[HarmonyPatch(typeof(Container), "Awake")]
internal static class ContainerAwakePatch
{
    internal static void Postfix(Container __instance)
    {
        try
        {
            ContainerAttacher.Attach(__instance);
        }
        catch (Exception e)
        {
            ModLog.Warn($"Could not attach to chest: {e.Message}");
        }
    }
}
