// DecorOpener.cs - the way into the decorate window: the hotkey, the checks (looked-at chest, built by a player, ...

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Colours.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Presentation.Editor;

/// <summary>
///     The way into the decorate window: the hotkey, the checks (looked-at chest, built by a player, access), the
///     chest's editor lock and the short wait that settles a race between two players. Also drops the per-world texture
///     caches when the world goes away.
/// </summary>
internal static class DecorOpener
{
    /// How long (seconds) to wait after taking a chest's editor lock before opening the window. Two players who press
    /// the key in the same instant both write the lock; once the data has synced only one of them is still the holder,
    /// the other one is told the chest is busy.
    private const float LockConfirmSeconds = 0.5f;

    // Container.CheckAccess is private; resolved once.
    private static readonly MethodInfo CheckAccessMethod = AccessTools.Method(typeof(Container), "CheckAccess");

    // The game's own "is the player allowed to act right now" check (not in menus, chat, inventory...).
    private static readonly MethodInfo TakeInputMethod =
        AccessTools.Method(typeof(Player), "TakeInput", Type.EmptyTypes);

    // A chest we hold the editor lock on whose window has not opened yet (see FinishOpen).
    private static ChestDecorator _pending;

    private static float _pendingAt;

    // The scene (world) the texture caches were filled in; 0 = no world loaded.
    private static int _worldId;

    /// Every frame (Plugin.Update, mod on). Expected outcome: returns whether the window is open after this frame.
    internal static bool Tick()
    {
        if (ChestDecorUI.IsOpen)
        {
            ChestDecorUI.Tick();
        }
        else if (_pending != null)
        {
            if (Time.unscaledTime >= _pendingAt)
            {
                FinishOpen();
            }
        }
        else if (HotkeyPressed(out Player player))
        {
            TryOpen(player);
        }
        else
        {
            // nothing asked for the window this frame
        }

        bool open = ChestDecorUI.IsOpen;
        if (RuleLog.IsOn())
        {
            ModLog.Every("DecorOpener.Tick", RuleLog.StatusSeconds,
                $"DecorOpener.Tick: returns {open} - pending {_pending != null}");
        }

        return open;
    }

    /// <summary>True when the local player pressed the editor key (keyboard or pad) this frame.</summary>
    private static bool HotkeyPressed(out Player player)
    {
        player = Player.m_localPlayer;
        bool bound = player != null && ModSettings.Hotkey != null;
        bool pressed = bound && (ModSettings.Hotkey.Value.IsDown() || ModSettings.DecorPad.Down());
        if (pressed)
        {
            ModLog.Verbose("DecorOpener: hotkey " + ModSettings.Hotkey.Value + " pressed");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("DecorOpener.HotkeyPressed", RuleLog.StatusSeconds,
                $"DecorOpener.HotkeyPressed: returns {pressed} - player {player != null}");
        }

        return pressed;
    }

    /// <summary>The editor key was pressed: opens the looked-at chest when nothing stands in the way.</summary>
    private static void TryOpen(Player player)
    {
        ChestDecorator decorator = null;
        if (!PlayerCanAct(player))
        {
            ModLog.Verbose(
                $"DecorOpener: the player can't act right now (menu, chat, inventory) - ignored (window " +
                $"open={ChestDecorUI.IsOpen})");
        }
        else
        {
            decorator = DecoratorToOpen(player);
        }

        if (decorator != null)
        {
            Claim(decorator, player);
        }

        ModLog.Verbose($"DecorOpener.TryOpen: chest {(decorator != null ? decorator.name : "<none>")}");
    }

    /// <summary>The looked-at chest's decorator, or null after telling the player why it can't be opened.</summary>
    private static ChestDecorator DecoratorToOpen(Player player)
    {
        Container container = ModSettings.AnyEditorPage ? GetLookedAtContainer(player) : null;
        ChestDecorator decorator = container != null ? container.GetComponent<ChestDecorator>() : null;
        string toast = RefusalOf(container, decorator, player, out string why);
        if (toast != null)
        {
            Refuse(toast, why);
            decorator = null;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("DecorOpener.DecoratorToOpen", RuleLog.StatusSeconds,
                $"DecorOpener.DecoratorToOpen: returns {decorator} - refused: {why ?? "no"}");
        }

        return decorator;
    }

    /// <summary>The toast that refuses to open the chest (and the log reason), or null when it may open.</summary>
    private static string RefusalOf(Container container, ChestDecorator decorator, Player player, out string why)
    {
        string toast;
        if (!ModSettings.AnyEditorPage)
        {
            toast = "Chest Decor: colours and attachments are both switched off in the settings.";
            why = "[Colours] and [Attachments] Enable are both off";
        }
        else if (container == null)
        {
            toast = "Look at a chest to customize it.";
            why = "nothing looked at is a container";
        }
        else if (decorator == null)
        {
            toast = "This chest can't be customized.";
            why = "'" + container.name + "' has no ChestDecorator";
        }
        else if (!decorator.CanBeDecorated)
        {
            toast = "Only chests built by players can be customized.";
            why = "'" + container.name + "' was not built by a player";
        }
        else if (!CanCustomize(container, player))
        {
            toast = "You don't have access to this chest.";
            why = "no access to '" + container.name + "'";
        }
        else
        {
            toast = null;
            why = null;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("DecorOpener.RefusalOf", RuleLog.StatusSeconds,
                $"DecorOpener.RefusalOf: returns {toast ?? "null"} - {why ?? "may open"}");
        }

        return toast;
    }

    /// <summary>
    ///     Only one player at a time may use a chest's Chest Decor window: takes the lock, then opens the window at
    ///     once when alone in the world, or after the lock had time to settle.
    /// </summary>
    private static void Claim(ChestDecorator decorator, Player player)
    {
        LockAttempt attempt = decorator.TryLock(player);
        ChestDecorator.LockResult result = attempt.Result;
        string holder = attempt.Holder;
        ModLog.Verbose("DecorOpener: lock on '" + decorator.name + "' -> " + result +
                       (holder != null ? " (holder " + holder + ")" : ""));
        if (result == ChestDecorator.LockResult.Busy)
        {
            Refuse(holder + " is already editing this chest.", "busy");
        }
        else if (result == ChestDecorator.LockResult.Unavailable)
        {
            Refuse("This chest can't be customized right now.", "lock unavailable");
        }
        else
        {
            _pending = decorator;
            bool alone = AloneInWorld();
            _pendingAt = Time.unscaledTime + (alone ? 0f : LockConfirmSeconds);
            ModLog.Verbose("DecorOpener: lock taken, window opens in " + (alone ? 0f : LockConfirmSeconds) + " s" +
                           (alone ? " (alone in the world)" : " (lock settles first)"));
            if (_pendingAt <= Time.unscaledTime)
            {
                FinishOpen();
            }
        }
    }

    private static bool Refuse(string toast, string why)
    {
        ModLog.Verbose("DecorOpener: not opened - " + why);
        ChestDecorUI.Toast(toast);
        {
            bool returnedAt73 = ChestDecorUI.IsOpen;
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.Refuse:73", RuleLog.StatusSeconds,
                    $"DecorOpener.Refuse: returns {returnedAt73} (line 73)");
            }

            return returnedAt73;
        }
    }

    /// True in a world nobody else is connected to, where nobody can be racing for the lock.
    private static bool AloneInWorld()
    {
        ZNet net = ZNet.instance;
        List<ZNetPeer> peers = net != null && net.IsServer() ? net.GetPeers() : null;
        bool alone = peers != null && !peers.Any(peer => peer != null && peer.IsReady());
        if (RuleLog.IsOn())
        {
            ModLog.Every("DecorOpener.AloneInWorld:result", RuleLog.StatusSeconds,
                $"DecorOpener.AloneInWorld: returns {alone} (peer list {(peers != null ? peers.Count : -1)})");
        }

        return alone;
    }

    /// Opens the window once the lock is confirmed to still be ours after the data had time to sync.
    private static void FinishOpen()
    {
        ChestDecorator decorator = _pending;
        _pending = null;
        if (decorator == null)
        {
            ModLog.Verbose($"DecorOpener: the chest is gone before the window opened (pending={_pending != null})");
            return;
        }

        if (Player.m_localPlayer == null)
        {
            decorator.Unlock();
            ModLog.Verbose($"DecorOpener: no local player any more - lock released (chest={decorator.name})");
            return;
        }

        if (!decorator.HoldsLock())
        {
            string holder = decorator.LockHolderName();
            decorator.Unlock();
            Refuse((holder ?? "Another player") + " is already editing this chest.",
                "lost the lock race to " + (holder ?? "?"));
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("DecorOpener.FinishOpen:95", RuleLog.StatusSeconds,
                        $"DecorOpener.FinishOpen: returns (line 95) - lock held by {holder ?? "nobody"}");
                }

                return;
            }
        }

        ChestDecorUI.Open(decorator);
        if (!ChestDecorUI.IsOpen)
        {
            decorator.Unlock();
            ModLog.Warn($"DecorOpener: the window could not be built - chest lock released (chest={decorator.name})");
        }
    }

    /// <summary>
    ///     The neutral textures and zone maps are per source texture and shared by every chest, but they belong to the
    ///     world that was loaded when they were made. When that world goes away (main menu, another world) they are
    ///     dropped, so memory does not grow per world. Expected outcome: returns whether the caches were cleared in
    ///     this call.
    /// </summary>
    internal static bool WatchWorld()
    {
        ZNetScene scene = ZNetScene.instance;
        int id = scene != null ? scene.GetInstanceID() : 0; // by id: a destroyed scene compares equal to null
        if (id == _worldId)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.WatchWorld:110", RuleLog.StatusSeconds,
                    $"DecorOpener.WatchWorld: returns false (line 110) - when id == _worldId: id={id}, " +
                    $"_worldId={_worldId}");
            }

            return false;
        }

        bool hadWorld = _worldId != 0;
        ModLog.Verbose("DecorOpener: world changed (scene id " + _worldId + " -> " + id + ")");
        _worldId = id;
        if (!hadWorld)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.WatchWorld:114", RuleLog.StatusSeconds,
                    $"DecorOpener.WatchWorld: returns false (line 114) - when !hadWorld: hadWorld={hadWorld}");
            }

            return false;
        }

        try
        {
            NeutralTextures.Clear();
            ZoneMap.Clear();
            GeometryParts.Clear();
            ModLog.Verbose($"DecorOpener: texture and mesh caches cleared after leaving a world (scene id {_worldId})");
            return id == _worldId;
        }
        catch (Exception e)
        {
            ModLog.Warn("Clearing the texture caches after leaving a world failed: " + e.Message);
            return id != _worldId;
        }
    }

    /// Plugin.OnDestroy. Expected outcome: no pending lock and no open window afterwards.
    internal static bool Shutdown()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"DecorOpener.Shutdown: pending chest={_pending != null}, window open={ChestDecorUI.IsOpen}");
        }

        if (_pending != null)
        {
            _pending.Unlock();
            _pending = null;
        }

        ChestDecorUI.Close();
        {
            bool returnedAt125 = _pending == null && !ChestDecorUI.IsOpen;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"DecorOpener.Shutdown: returns {returnedAt125} (line 125)");
            }

            return returnedAt125;
        }
    }

    private static bool PlayerCanAct(Player player)
    {
        if (TakeInputMethod != null)
        {
            try
            {
                {
                    bool returnedAt132 = (bool)TakeInputMethod.Invoke(player, null);
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("DecorOpener.PlayerCanAct:132", RuleLog.StatusSeconds,
                            $"DecorOpener.PlayerCanAct: returns {returnedAt132} (line 132)");
                    }

                    return returnedAt132;
                }
            }
            catch (TargetInvocationException e)
            {
                ModLog.Verbose("DecorOpener: TakeInput check failed: " + e.InnerException?.Message);
            }
        }

        // fallback if the game's method can't be called
        {
            bool returnedAt136 = !(Chat.instance != null && Chat.instance.HasFocus());
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.PlayerCanAct:136", RuleLog.StatusSeconds,
                    $"DecorOpener.PlayerCanAct: returns {returnedAt136} (line 136)");
            }

            return returnedAt136;
        }
    }

    internal static Container GetLookedAtContainer(Player player)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("DecorOpener.GetLookedAtContainer", RuleLog.StatusSeconds,
                $"DecorOpener.GetLookedAtContainer(player={player})");
        }

        GameObject hovered = player.GetHoverObject();
        {
            Container returnedAt143 = hovered != null ? hovered.GetComponentInParent<Container>() : null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.GetLookedAtContainer:143", RuleLog.StatusSeconds,
                    $"DecorOpener.GetLookedAtContainer: returns {returnedAt143} (line 143)");
            }

            return returnedAt143;
        }
    }

    /// Same rules as opening the chest: privacy setting plus any ward on the spot.
    internal static bool CanCustomize(Container container, Player player)
    {
        if (!ModSettings.RequireAccess.Value)
        {
            bool returnedAt149 = container != null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.CanCustomize:149", RuleLog.StatusSeconds,
                    $"DecorOpener.CanCustomize: returns {returnedAt149} (line 149)");
            }

            return returnedAt149;
        }

        bool? access = ContainerAccess(container, player);
        bool allowed = access == false
            ? container == null
            : PrivateArea.CheckAccess(container.transform.position, 0f, false);
        if (RuleLog.IsOn())
        {
            ModLog.Every("DecorOpener.CanCustomize:result", RuleLog.StatusSeconds,
                $"DecorOpener.CanCustomize: returns {allowed} (container access {access?.ToString() ?? "unknown"})");
        }

        return allowed;
    }

    /// <summary>
    ///     The container's own access check (private chests). Expected outcome: its answer, or null when the game has
    ///     no such method or it failed. A refusal is final; anything else goes on to the ward check.
    /// </summary>
    private static bool? ContainerAccess(Container container, Player player)
    {
        bool? access = null;
        if (CheckAccessMethod != null)
        {
            try
            {
                access = (bool)CheckAccessMethod.Invoke(container, new object[] { player.GetPlayerID() });
            }
            catch (TargetInvocationException e)
            {
                ModLog.Verbose("DecorOpener: container access check failed: " + e.InnerException?.Message);
            }
        }

        ModLog.Verbose($"DecorOpener.ContainerAccess: returns {access?.ToString() ?? "null"}");
        return access;
    }
}
