// RefundRecipient.cs - decides who receives the refund when a decorated chest is destroyed

using System;
using System.Linq;
using ChestDecor.Core;
using KydlCore.Common;

// kydl:read-only-observer - reads who dealt a hit to pick the refund recipient; nothing is driven.

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Decides who receives the refund when a decorated chest is destroyed. One policy for every destruction path:
///     * Removed with the hammer -> the player who sent the removal request (resolved from the RPC sender).
///     * Destroyed by damage -> the player who delivered the hit, when the attacker is a player.
///     * Anything else -> NO player: monster damage, structural collapse, decay, fire, another mod, or a sender that
///     can't be identified. The materials are then dropped on the ground at the chest, like the pieces a destroyed
///     building drops. The machine that happens to own the chest is never used as a fallback. Chest ownership follows
///     whoever is nearest, so that machine's player can be a bystander (or, on a dedicated server, there is none).
/// </summary>
internal static class RefundRecipient
{
    /// <summary>
    ///     The player behind a hit, or null (with the reason in <paramref name="cause" />) when no player did it.
    /// </summary>
    internal static Player FromHit(HitData hit, out string cause)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"RefundRecipient.FromHit(hit={hit})");
        }

        if (hit == null)
        {
            cause = "destroyed without an attacker (collapse, decay or another mod)";
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"RefundRecipient.FromHit: returns null (line 29) - inputs (hit={hit})");
                }

                return null;
            }
        }

        Character attacker = hit.GetAttacker();
        var player = attacker as Player;
        if (player != null)
        {
            cause = "destroyed by " + player.GetPlayerName();
            {
                Player returnedAt37 = player;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"RefundRecipient.FromHit: returns {returnedAt37} (line 37)");
                }

                return returnedAt37;
            }
        }

        cause = attacker != null ? "destroyed by " + attacker.name : "destroyed by damage without an attacker";
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"RefundRecipient.FromHit: returns null (line 41) - inputs (hit={hit})");
            }

            return null;
        }
    }

    /// <summary>
    ///     The player who sent a removal RPC, or null when that player can't be found on this machine. An RPC sender is
    ///     a peer's session id, which is also the owner of that peer's player character, so the players in the world
    ///     are matched by character owner. That works the same for the local player, for players on other machines, and
    ///     on a dedicated server.
    /// </summary>
    internal static Player FromRpcSender(long sender, out string cause)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"RefundRecipient.FromRpcSender(sender={sender})");
        }

        cause = "removed by an unidentified player";
        if (sender == 0L)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"RefundRecipient.FromRpcSender: returns null (line 54) - inputs (sender={sender})");
            }

            return null;
        }

        Player player = null;

        // The request came from this very machine (single player, or the host / owner removing it themselves): then the
        // remover is, by definition, the player on this machine. This is not a guess about whoever happens to own the
        // chest: it only applies when the sender id is this machine's own id.
        if (IsThisMachine(sender))
        {
            player = Player.m_localPlayer;
        }

        if (player == null)
        {
            player = FindByCharacterOwner(sender);
        }

        if (player == null)
        {
            player = FindByPeer(sender);
        }

        if (player != null)
        {
            cause = "removed by " + player.GetPlayerName();
        }

        {
            Player returnedAt67 = player;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"RefundRecipient.FromRpcSender: returns {returnedAt67} (line 67)");
            }

            return returnedAt67;
        }
    }

    private static bool IsThisMachine(long peerId)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"RefundRecipient.IsThisMachine(peerId={peerId})");
        }

        try
        {
            {
                bool returnedAt73 = peerId == ZNet.GetUID();
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"RefundRecipient.IsThisMachine: returns {returnedAt73} (line 73)");
                }

                return returnedAt73;
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"RefundRecipient.IsThisMachine: {ex.GetType().FullName}: {ex.Message} (peerId={peerId}) - not this " +
                $"machine");
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"RefundRecipient.IsThisMachine: returns false (line 74) - inputs (peerId={peerId})");
                }

                return false;
            }
        }
    }

    /// <summary>
    ///     The player whose character is owned by this peer (every player's character is owned by their own machine).
    /// </summary>
    private static Player FindByCharacterOwner(long peerId)
    {
        Player found = null;
        try
        {
            found = Player.GetAllPlayers()?.FirstOrDefault(player => CharacterOwner(player) == peerId);
        }
        catch (Exception e)
        {
            ModLog.Verbose($"Looking up the removing player by character owner failed: {e.Message}");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"RefundRecipient.FindByCharacterOwner: returns {found} - peerId={peerId}");
        }

        return found;
    }

    /// <summary>The peer that owns the player's character, or null when it can't be read.</summary>
    private static long? CharacterOwner(Player player)
    {
        ZNetView nview = player != null ? player.GetComponent<ZNetView>() : null;
        ZDO zdo = nview != null && nview.IsValid() ? nview.GetZDO() : null;
        long? owner = zdo != null ? zdo.GetOwner() : null;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"RefundRecipient.CharacterOwner: returns {owner} - player {player}");
        }

        return owner;
    }

    /// <summary>Second way: the connected peer's character, through the network peer list.</summary>
    private static Player FindByPeer(long peerId)
    {
        Player found = null;
        try
        {
            ZNetPeer peer = ZNet.instance != null && ZDOMan.instance != null ? ZNet.instance.GetPeer(peerId) : null;
            ZDO characterZdo = peer != null ? ZDOMan.instance.GetZDO(peer.m_characterID) : null;
            long playerId = characterZdo != null ? characterZdo.GetLong(ZDOVars.s_playerID) : 0L;
            found = playerId != 0L ? Player.GetPlayer(playerId) : null;
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"RefundRecipient.FindByPeer: {ex.GetType().FullName}: {ex.Message} (peerId={peerId}) - no player " +
                $"found");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"RefundRecipient.FindByPeer: returns {found} - peerId={peerId}");
        }

        return found;
    }
}
