using System;
using BepInEx.Configuration;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using ChestDecor.Core;

namespace ChestDecor;

/// <summary>Adds "[K] Decorate chest" to the chest's hover text.</summary>
[HarmonyPatch(typeof(Container), nameof(Container.GetHoverText))]
internal static class ContainerHoverPatch
{
    // The game asks for the hover text of the looked-at chest every frame. Whether the hint applies (ward and
    // access rules, who built the chest) does not change from one frame to the next, so the answer is kept
    // for a short moment instead of being worked out again every frame. Only the hint is cached: pressing the
    // hotkey still runs the full check (see DecorOpener.Tick).
    private const float CacheSeconds = 0.5f;

    private static int _containerId;
    private static float _validUntil;
    private static bool _show;

    // the hint text, rebuilt only when the hotkey setting changes
    private static KeyboardShortcut _hintKey;
    private static string _hint;

    private static void Postfix(Container __instance, ref string __result)
    {
        if (RuleLog.IsOn()) ModLog.Every("ContainerHoverPatch.Postfix", 2d, $"ContainerHoverPatch.Postfix(__instance={__instance}, __result={__result})");
        if (!ModSettings.AnyEditorPage || !ModSettings.ShowHoverHint.Value) { if (RuleLog.IsOn()) ModLog.Every("ContainerHoverPatch.Postfix:31", 2d, $"ContainerHoverPatch.Postfix: returns (line 31) - inputs (__instance={__instance}, __result={__result})"); return; }     // AnyEditorPage includes EnableMod

        var player = Player.m_localPlayer;
        if (player == null) { if (RuleLog.IsOn()) ModLog.Every("ContainerHoverPatch.Postfix:34", 2d, $"ContainerHoverPatch.Postfix: returns (line 34) - inputs (__instance={__instance}, __result={__result})"); return; }
        if (!ShowFor(__instance, player)) { if (RuleLog.IsOn()) ModLog.Every("ContainerHoverPatch.Postfix:35", 2d, $"ContainerHoverPatch.Postfix: returns (line 35) - inputs (__instance={__instance}, __result={__result})"); return; }

        __result += Hint();
    }

    private static bool ShowFor(Container container, Player player)
    {
        if (RuleLog.IsOn()) ModLog.Every("ContainerHoverPatch.ShowFor", 2d, $"ContainerHoverPatch.ShowFor(container={container}, player={player})");
        var id = container.GetInstanceID();
        var now = Time.unscaledTime;
        if (id == _containerId && now < _validUntil) { var returnedAt45 = _show; if (RuleLog.IsOn()) ModLog.Every("ContainerHoverPatch.ShowFor:45", 2d, $"ContainerHoverPatch.ShowFor: returns {returnedAt45} (line 45)"); return returnedAt45; }

        var decorator = container.GetComponent<ChestDecorator>();
        var show = decorator != null && decorator.CanBeDecorated && DecorOpener.CanCustomize(container, player);

        _containerId = id;
        _validUntil = now + CacheSeconds;
        _show = show;
        { var returnedAt53 = show; if (RuleLog.IsOn()) ModLog.Every("ContainerHoverPatch.ShowFor:53", 2d, $"ContainerHoverPatch.ShowFor: returns {returnedAt53} (line 53)"); return returnedAt53; }
    }

    private static string Hint()
    {
        if (RuleLog.IsOn()) ModLog.Every("ContainerHoverPatch.Hint", 2d, $"ContainerHoverPatch.Hint: hotkey={ModSettings.Hotkey.Value}");
        if (ZInput.IsGamepadActive())
        {
            string glyphs = ModSettings.DecorPad.Glyphs();
            { var padHint = $"\n[<color=yellow><b>{glyphs}</b></color>] Decorate chest"; if (RuleLog.IsOn()) ModLog.Every("ContainerHoverPatch.Hint:pad", 2d, $"ContainerHoverPatch.Hint: returns {padHint} (gamepad)"); return padHint; }
        }
        var key = ModSettings.Hotkey.Value;
        if (_hint == null || !key.Equals(_hintKey))
        {
            _hintKey = key;
            _hint = $"\n[<color=yellow><b>{key}</b></color>] Decorate chest";
        }
        { var returnedAt65 = _hint; if (RuleLog.IsOn()) ModLog.Every("ContainerHoverPatch.Hint:65", 2d, $"ContainerHoverPatch.Hint: returns {returnedAt65} (line 65)"); return returnedAt65; }
    }
}
