// DecorOpener.cs - the way into the decorate window: the hotkey, the checks (looked-at chest, built by a player, ...

using System;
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
            {
                bool returnedAt34 = ChestDecorUI.IsOpen;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("DecorOpener.Tick:34", RuleLog.StatusSeconds,
                        $"DecorOpener.Tick: returns {returnedAt34} (line 34)");
                }

                return returnedAt34;
            }
        }

        if (_pending != null)
        {
            if (Time.unscaledTime >= _pendingAt)
            {
                FinishOpen();
            }

            {
                bool returnedAt38 = ChestDecorUI.IsOpen;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("DecorOpener.Tick:38", RuleLog.StatusSeconds,
                        $"DecorOpener.Tick: returns {returnedAt38} (line 38)");
                }

                return returnedAt38;
            }
        }

        Player player = Player.m_localPlayer;
        if (player == null || ModSettings.Hotkey == null ||
            !(ModSettings.Hotkey.Value.IsDown() || ModSettings.DecorPad.Down()))
        {
            bool returnedAt42 = ChestDecorUI.IsOpen;
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.Tick:42", RuleLog.StatusSeconds,
                    $"DecorOpener.Tick: returns {returnedAt42} (line 42)");
            }

            return returnedAt42;
        }

        ModLog.Verbose("DecorOpener: hotkey " + ModSettings.Hotkey.Value + " pressed");
        if (!PlayerCanAct(player))
        {
            ModLog.Verbose(
                $"DecorOpener: the player can't act right now (menu, chat, inventory) - ignored (window " +
                $"open={ChestDecorUI.IsOpen})");
            return ChestDecorUI.IsOpen;
        }

        if (!ModSettings.AnyEditorPage)
        {
            bool returnedAt46 = Refuse("Chest Decor: colours and attachments are both switched off in the settings.",
                "[Colours] and [Attachments] Enable are both off");
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.Tick:46", RuleLog.StatusSeconds,
                    $"DecorOpener.Tick: returns {returnedAt46} (line 46)");
            }

            return returnedAt46;
        }

        Container container = GetLookedAtContainer(player);
        if (container == null)
        {
            bool returnedAt48 = Refuse("Look at a chest to customize it.", "nothing looked at is a container");
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.Tick:48", RuleLog.StatusSeconds,
                    $"DecorOpener.Tick: returns {returnedAt48} (line 48)");
            }

            return returnedAt48;
        }

        ChestDecorator decorator = container.GetComponent<ChestDecorator>();
        if (decorator == null)
        {
            bool returnedAt50 = Refuse("This chest can't be customized.",
                "'" + container.name + "' has no ChestDecorator");
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.Tick:50", RuleLog.StatusSeconds,
                    $"DecorOpener.Tick: returns {returnedAt50} (line 50)");
            }

            return returnedAt50;
        }

        if (!decorator.CanBeDecorated)
        {
            bool returnedAt51 = Refuse("Only chests built by players can be customized.",
                "'" + container.name + "' was not built by a player");
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.Tick:51", RuleLog.StatusSeconds,
                    $"DecorOpener.Tick: returns {returnedAt51} (line 51)");
            }

            return returnedAt51;
        }

        if (!CanCustomize(container, player))
        {
            bool returnedAt52 = Refuse("You don't have access to this chest.", "no access to '" + container.name + "'");
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.Tick:52", RuleLog.StatusSeconds,
                    $"DecorOpener.Tick: returns {returnedAt52} (line 52)");
            }

            return returnedAt52;
        }

        // Only one player at a time may use a chest's Chest Decor window.
        string holder;
        ChestDecorator.LockResult result = decorator.TryLock(player, out holder);
        ModLog.Verbose("DecorOpener: lock on '" + container.name + "' -> " + result +
                       (holder != null ? " (holder " + holder + ")" : ""));
        if (result == ChestDecorator.LockResult.Busy)
        {
            ModLog.Verbose($"DecorOpener.Tick: refused - lock busy, holder={holder}");
            return Refuse(holder + " is already editing this chest.", "busy");
        }

        if (result == ChestDecorator.LockResult.Unavailable)
        {
            bool returnedAt59 = Refuse("This chest can't be customized right now.", "lock unavailable");
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.Tick:59", RuleLog.StatusSeconds,
                    $"DecorOpener.Tick: returns {returnedAt59} (line 59)");
            }

            return returnedAt59;
        }

        _pending = decorator;
        bool alone = AloneInWorld();
        _pendingAt = Time.unscaledTime + (alone ? 0f : LockConfirmSeconds);
        ModLog.Verbose("DecorOpener: lock taken, window opens in " + (alone ? 0f : LockConfirmSeconds) + " s" +
                       (alone ? " (alone in the world)" : " (lock settles first)"));
        if (_pendingAt <= Time.unscaledTime)
        {
            FinishOpen();
        }

        {
            bool returnedAt66 = ChestDecorUI.IsOpen;
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.Tick:66", RuleLog.StatusSeconds,
                    $"DecorOpener.Tick: returns {returnedAt66} (line 66)");
            }

            return returnedAt66;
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
        try
        {
            {
                bool returnedAt79 = ZNet.instance != null && ZNet.instance.IsServer() &&
                                    ZNet.instance.GetPeerConnections() == 0;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("DecorOpener.AloneInWorld:79", RuleLog.StatusSeconds,
                        $"DecorOpener.AloneInWorld: returns {returnedAt79} (line 79)");
                }

                return returnedAt79;
            }
        }
        catch (NullReferenceException e)
        {
            ModLog.Verbose("DecorOpener: peer count not readable (" + e.Message + ") - waiting for the lock");
            return ZNet.instance == null;
        }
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

        if (CheckAccessMethod != null)
        {
            try
            {
                if (!(bool)CheckAccessMethod.Invoke(container, new object[] { player.GetPlayerID() }))
                {
                    bool returnedAt154 = container == null;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("DecorOpener.CanCustomize:154", RuleLog.StatusSeconds,
                            $"DecorOpener.CanCustomize: returns {returnedAt154} (line 154)");
                    }

                    return returnedAt154;
                }
            }
            catch (TargetInvocationException e)
            {
                ModLog.Verbose("DecorOpener: container access check failed: " + e.InnerException?.Message);
            }
        }

        {
            bool returnedAt158 = PrivateArea.CheckAccess(container.transform.position, 0f, false);
            if (RuleLog.IsOn())
            {
                ModLog.Every("DecorOpener.CanCustomize:158", RuleLog.StatusSeconds,
                    $"DecorOpener.CanCustomize: returns {returnedAt158} (line 158)");
            }

            return returnedAt158;
        }
    }
}
