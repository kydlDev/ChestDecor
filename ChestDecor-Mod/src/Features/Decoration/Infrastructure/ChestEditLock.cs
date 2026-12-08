// ChestEditLock.cs - the chest's editor lock (split from ChestDecorator, class-size rule): only one player at a ...

using System;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Decoration.Infrastructure;

/// <summary>
///     The chest's editor lock (split from ChestDecorator, class-size rule): only one player at a time may have the
///     window open for a chest.
/// </summary>
internal sealed class ChestEditLock
{
    // ------------------------------------------------------------------------------------------------ Editor lock:
    // only one player at a time may have this chest's Chest Decor window open
    //
    // The lock lives in the chest's ZDO (so every player sees it): who holds it, their name, and a heartbeat time. The
    // holder refreshes the heartbeat every couple of seconds while the window is open and clears the lock when it
    // closes. A lock whose heartbeat has stopped (crash, disconnect, game closed) counts as free after
    // <see cref="LockTimeoutSeconds"/>, so a chest can never stay locked for good.
    // ------------------------------------------------------------------------------------------------

    internal const string LockIdKey = "ChestDecor_EditorId";
    internal const string LockNameKey = "ChestDecor_EditorName";
    internal const string LockBeatKey = "ChestDecor_EditorBeat";

    /// <summary>How often (seconds) the editor refreshes its heartbeat.</summary>
    internal const float LockHeartbeatSeconds = 2f;

    /// <summary>A lock without a heartbeat for this long (seconds) is treated as abandoned.</summary>
    internal const double LockTimeoutSeconds = 10.0;

    private readonly ChestDecorator _owner;

    /// <summary>The player id this component holds the lock as (0 = not holding it).</summary>
    private long _lockId;

    internal ChestEditLock(ChestDecorator owner)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestEditLock.ChestEditLock", RuleLog.StatusSeconds,
                $"ChestEditLock.ChestEditLock(owner={owner})");
        }

        _owner = owner;
    }

    /// <summary>Time shared by all players (the server's), in milliseconds.</summary>
    private static long NowMs()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestEditLock.NowMs", RuleLog.StatusSeconds,
                $"ChestEditLock.NowMs: znet={ZNet.instance != null}");
        }

        double seconds = ZNet.instance != null ? ZNet.instance.GetTimeSeconds() : Time.realtimeSinceStartup;
        {
            long returnedAt43 = (long)(seconds * 1000.0);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.NowMs:43", RuleLog.StatusSeconds,
                    $"ChestEditLock.NowMs: returns {returnedAt43} (line 43)");
            }

            return returnedAt43;
        }
    }

    /// <summary>True when somebody other than <paramref name="me" /> holds a lock that is still alive.</summary>
    private static bool HeldByOther(ZDO zdo, long me, out string holder)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestEditLock.HeldByOther", RuleLog.StatusSeconds,
                $"ChestEditLock.HeldByOther(zdo={zdo}, me={me})");
        }

        holder = null;
        long id = zdo.GetLong(LockIdKey);
        if (id == 0L || id == me)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.HeldByOther:52", RuleLog.StatusSeconds,
                    $"ChestEditLock.HeldByOther: returns false (line 52) - inputs (zdo={zdo}, me={me})");
            }

            return false;
        }

        // a heartbeat far from "now" in either direction is stale (also covers a time that was reset)
        double age = (NowMs() - zdo.GetLong(LockBeatKey)) / 1000.0;
        if (age > LockTimeoutSeconds || age < -LockTimeoutSeconds)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.HeldByOther:56", RuleLog.StatusSeconds,
                    $"ChestEditLock.HeldByOther: returns false (line 56) - inputs (zdo={zdo}, me={me})");
            }

            return false;
        }

        holder = zdo.GetString(LockNameKey);
        if (string.IsNullOrEmpty(holder))
        {
            holder = "another player";
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.HeldByOther:60", RuleLog.StatusSeconds,
                    $"ChestEditLock.HeldByOther: returns true (line 60) - inputs (zdo={zdo}, me={me})");
            }

            return true;
        }
    }

    private void WriteLock(ZDO zdo, long id, string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestEditLock.WriteLock", RuleLog.StatusSeconds,
                $"ChestEditLock.WriteLock(zdo={zdo}, id={id}, name={name})");
        }

        zdo.Set(LockIdKey, id);
        zdo.Set(LockBeatKey, NowMs());
        if (!string.IsNullOrEmpty(name))
        {
            zdo.Set(LockNameKey, name);
        }
    }

    /// <summary>
    ///     Tries to become the one editor of this chest. The chest is only claimed when nobody else holds a live lock,
    ///     so a player who is already editing is not disturbed. Two players asking in the same instant are sorted out
    ///     by <see cref="HoldsLock" />, which the caller checks again once the data has had time to sync.
    /// </summary>
    internal ChestDecorator.LockResult TryLock(Player player, out string holder)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestEditLock.TryLock", RuleLog.StatusSeconds, $"ChestEditLock.TryLock(player={player})");
        }

        holder = null;
        if (player == null || !_owner.ValidZdo)
        {
            const ChestDecorator.LockResult returnedAt80 = ChestDecorator.LockResult.Unavailable;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.TryLock:80", RuleLog.StatusSeconds,
                    $"ChestEditLock.TryLock: returns {returnedAt80} (line 80)");
            }

            return returnedAt80;
        }

        long me = player.GetPlayerID();
        if (me == 0L)
        {
            const ChestDecorator.LockResult returnedAt83 = ChestDecorator.LockResult.Unavailable;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.TryLock:83", RuleLog.StatusSeconds,
                    $"ChestEditLock.TryLock: returns {returnedAt83} (line 83)");
            }

            return returnedAt83;
        }

        if (HeldByOther(_owner.NView.GetZDO(), me, out holder))
        {
            const ChestDecorator.LockResult returnedAt85 = ChestDecorator.LockResult.Busy;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.TryLock:85", RuleLog.StatusSeconds,
                    $"ChestEditLock.TryLock: returns {returnedAt85} (line 85)");
            }

            return returnedAt85;
        }

        _owner.NView.ClaimOwnership();
        ZDO zdo = _owner.NView.GetZDO();
        if (HeldByOther(zdo, me, out holder))
        {
            const ChestDecorator.LockResult returnedAt89 = ChestDecorator.LockResult.Busy;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.TryLock:89", RuleLog.StatusSeconds,
                    $"ChestEditLock.TryLock: returns {returnedAt89} (line 89)");
            }

            return returnedAt89;
        }

        WriteLock(zdo, me, player.GetPlayerName());
        _lockId = me;
        {
            const ChestDecorator.LockResult returnedAt93 = ChestDecorator.LockResult.Acquired;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.TryLock:93", RuleLog.StatusSeconds,
                    $"ChestEditLock.TryLock: returns {returnedAt93} (line 93)");
            }

            return returnedAt93;
        }
    }

    /// <summary>
    ///     True when this player is still the registered editor of the chest, as the chest's data says right now.
    /// </summary>
    internal bool HoldsLock()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestEditLock.HoldsLock", RuleLog.StatusSeconds,
                $"ChestEditLock.HoldsLock: lockId={_lockId}, zdo valid={_owner.ValidZdo}");
        }

        {
            bool returnedAt100 =
                _lockId != 0L && _owner.ValidZdo && _owner.NView.GetZDO().GetLong(LockIdKey) == _lockId;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.HoldsLock:100", RuleLog.StatusSeconds,
                    $"ChestEditLock.HoldsLock: returns {returnedAt100} (line 100)");
            }

            return returnedAt100;
        }
    }

    /// <summary>Name of the player who holds a live lock other than ours, or null.</summary>
    internal string LockHolderName()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestEditLock.LockHolderName", RuleLog.StatusSeconds,
                $"ChestEditLock.LockHolderName: lockId={_lockId}, zdo valid={_owner.ValidZdo}");
        }

        if (!_owner.ValidZdo)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.LockHolderName:107", RuleLog.StatusSeconds,
                    $"ChestEditLock.LockHolderName: returns null (line 107) - when !_owner.ValidZdo: " +
                    $"_owner.ValidZdo={_owner.ValidZdo}");
            }

            return null;
        }

        {
            string returnedAt108 = HeldByOther(_owner.NView.GetZDO(), _lockId, out string holder) ? holder : null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.LockHolderName:108", RuleLog.StatusSeconds,
                    $"ChestEditLock.LockHolderName: returns {returnedAt108} (line 108)");
            }

            return returnedAt108;
        }
    }

    /// <summary>Keeps the lock alive. Returns false when somebody else has taken the chest over.</summary>
    internal bool Heartbeat()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestEditLock.Heartbeat", RuleLog.StatusSeconds,
                $"ChestEditLock.Heartbeat: lockId={_lockId}, zdo valid={_owner.ValidZdo}");
        }

        if (_lockId == 0L || !_owner.ValidZdo)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.Heartbeat:115", RuleLog.StatusSeconds,
                    $"ChestEditLock.Heartbeat: returns false (line 115) - when _lockId == 0L || !_owner.ValidZdo: " +
                    $"_lockId={_lockId}, _owner.ValidZdo={_owner.ValidZdo}");
            }

            return false;
        }

        if (HeldByOther(_owner.NView.GetZDO(), _lockId, out _))
        {
            _lockId = 0L;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("ChestEditLock.Heartbeat:120", RuleLog.StatusSeconds,
                        $"ChestEditLock.Heartbeat: returns false (line 120) - another player took the chest over, " +
                        $"lockId reset to {_lockId}");
                }

                return false;
            }
        }

        _owner.NView.ClaimOwnership(); // only the owner's writes reach the other players
        WriteLock(_owner.NView.GetZDO(), _lockId, null);
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.Heartbeat:125", RuleLog.StatusSeconds,
                    $"ChestEditLock.Heartbeat: returns true (line 125) - lock {_lockId} renewed");
            }

            return true;
        }
    }

    /// <summary>Gives the chest back (only clears the lock if it is still ours).</summary>
    internal void Unlock()
    {
        long me = _lockId;
        _lockId = 0L;
        if (me == 0L)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestEditLock.Unlock:133", RuleLog.StatusSeconds,
                    $"ChestEditLock.Unlock: returns (line 133) - when me == 0L: me={me}");
            }

            return;
        }

        try
        {
            if (!_owner.ValidZdo)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("ChestEditLock.Unlock:137", RuleLog.StatusSeconds,
                        $"ChestEditLock.Unlock: returns (line 137) - when !_owner.ValidZdo: " +
                        $"_owner.ValidZdo={_owner.ValidZdo}");
                }

                return;
            }

            ZDO zdo = _owner.NView.GetZDO();
            if (zdo.GetLong(LockIdKey) != me)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("ChestEditLock.Unlock:139", RuleLog.StatusSeconds,
                        $"ChestEditLock.Unlock: returns (line 139) - when zdo.GetLong(LockIdKey, 0L) != me: " +
                        $"LockIdKey={LockIdKey}, me={me}");
                }

                return;
            }

            _owner.NView.ClaimOwnership();
            zdo.Set(LockIdKey, 0L);
            zdo.Set(LockBeatKey, 0L);
            zdo.Set(LockNameKey, "");
        }
        catch (Exception e)
        {
            ModLog.Verbose($"Releasing the chest editor lock failed: {e.Message}");
        }
    }
}
