// ChestSavedData.cs - what is saved on a chest's ZDO (colours, attachments) and what the poll saw last

using System.Collections.Generic;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Colours.Infrastructure;
using KydlCore.Common;

namespace ChestDecor.Features.Decoration.Infrastructure;

/// <summary>
///     Reads and writes the colours and the attachments in the chest's ZDO (synced to everyone) and remembers the last
///     data the chest showed, so the poll only redoes what another player really changed.
/// </summary>
internal sealed class ChestSavedData
{
    /// <summary>
    ///     A chest further from the local player than this (metres) is not polled: nobody can be looking at it, and the
    ///     next poll after the player comes back within range shows whatever changed in the meantime.
    /// </summary>
    private const float PollRange = 64f;

    private readonly ChestDecorator _owner;

    /// <summary>The attachment data the chest showed last (null until the first read or write).</summary>
    internal string SeenAttach;

    /// <summary>The colour data the chest showed last (null until the first read or write).</summary>
    internal string SeenColours;

    internal ChestSavedData(ChestDecorator owner)
    {
        _owner = owner;
        ModLog.Verbose($"ChestSavedData: created for '{owner.name}'");
    }

    /// <summary>The raw colour data now in the ZDO. Expected outcome: null when the ZDO cannot be read.</summary>
    internal string RawColours()
    {
        string raw = _owner.ValidZdo ? _owner.NView.GetZDO().GetString(ChestDecorator.ZdoKey) : null;
        ModLog.Verbose($"ChestSavedData.RawColours: {(raw != null ? raw.Length : -1)} character(s)");
        return raw;
    }

    /// <summary>The raw attachment data now in the ZDO. Expected outcome: null when the ZDO cannot be read.</summary>
    internal string RawAttach()
    {
        string raw = _owner.ValidZdo ? _owner.NView.GetZDO().GetString(ChestDecorator.AttachZdoKey) : null;
        ModLog.Verbose($"ChestSavedData.RawAttach: {(raw != null ? raw.Length : -1)} character(s)");
        return raw;
    }

    /// <summary>The colours saved on the chest (empty when the ZDO cannot be read).</summary>
    internal Dictionary<string, PartColor> LoadColours()
    {
        string raw = RawColours();
        Dictionary<string, PartColor> colours =
            raw == null ? new Dictionary<string, PartColor>() : ChestColorData.Parse(raw);
        ModLog.Verbose($"ChestSavedData.LoadColours: returns {colours.Count} colour(s) (readable={raw != null})");
        return colours;
    }

    /// <summary>Writes the colours into the ZDO. Expected outcome: true when the ZDO could be written.</summary>
    internal bool SaveColours(IDictionary<string, PartColor> colors)
    {
        bool saved = _owner.ValidZdo;
        if (saved)
        {
            _owner.NView.ClaimOwnership();
            string data = ChestColorData.Serialize(colors);
            _owner.NView.GetZDO().Set(ChestDecorator.ZdoKey, data);
            SeenColours = data;
        }

        ModLog.Verbose($"ChestSavedData.SaveColours: returns {saved} (colors={colors})");
        return saved;
    }

    /// <summary>The attachments saved on the chest (empty when the ZDO cannot be read).</summary>
    internal List<ChestAttachment> LoadAttachments()
    {
        string raw = RawAttach();
        List<ChestAttachment> list = raw == null
            ? new List<ChestAttachment>()
            : ChestAttachment.Parse(raw, ChestDecorator.HardMaxAttachments);
        ModLog.Verbose($"ChestSavedData.LoadAttachments: returns {list.Count} attachment(s) (readable={raw != null})");
        return list;
    }

    /// <summary>Writes the attachments into the ZDO. Expected outcome: true when the ZDO could be written.</summary>
    internal bool SaveAttachments(IList<ChestAttachment> list)
    {
        bool saved = _owner.ValidZdo;
        if (saved)
        {
            _owner.NView.ClaimOwnership();
            string data = ChestAttachment.Serialize(list);
            _owner.NView.GetZDO().Set(ChestDecorator.AttachZdoKey, data);
            SeenAttach = data;
        }

        ModLog.Verbose($"ChestSavedData.SaveAttachments: returns {saved} (list={list})");
        return saved;
    }

    /// <summary>
    ///     True when the chest is within poll range of the local player (or there is no local player yet).
    /// </summary>
    internal bool InPollRange()
    {
        Player local = Player.m_localPlayer;
        bool near = local == null ||
                    (_owner.transform.position - local.transform.position).sqrMagnitude <= PollRange * PollRange;
        ModLog.Verbose($"ChestSavedData.InPollRange: returns {near} (range {PollRange})");
        return near;
    }

    /// <summary>
    ///     True when the ZDO colours differ from what was shown last (then they are remembered as seen and returned).
    /// </summary>
    internal bool ColoursChanged(out string colours)
    {
        colours = RawColours();
        bool changed = colours != SeenColours;
        if (changed)
        {
            SeenColours = colours;
        }

        ModLog.Verbose($"ChestSavedData.ColoursChanged: returns {changed}");
        return changed;
    }

    /// <summary>True when the ZDO attachments differ from what was shown last (they are not marked as seen).</summary>
    internal bool AttachChanged(out string attach)
    {
        attach = RawAttach();
        bool changed = attach != SeenAttach;
        ModLog.Verbose($"ChestSavedData.AttachChanged: returns {changed}");
        return changed;
    }
}
