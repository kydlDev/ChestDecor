// ChestDecorator.cs - lives on every player-built container

using System.Collections.Generic;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Colours.Infrastructure;
using KydlCore.Common;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ChestDecor.Features.Decoration.Infrastructure;

/// <summary>
///     Lives on every player-built container. Discovers the colourable "parts" (distinct materials) of the chest,
///     applies colour tints locally and stores/reads the saved colours in the chest's ZDO so they persist with the
///     world and sync to other players that have the mod. It also owns the chest's attachments (see
///     <see cref="ChestAttachment" />): purely visual items shown on the chest, stored in the ZDO under their own key,
///     independent of the colours.
/// </summary>
public class ChestDecorator : MonoBehaviour
{
    // --- editor lock (ChestEditLock)
    // -------------------------------------------------------------------------------------
    public enum LockResult
    {
        Acquired,
        Busy,
        Unavailable
    }

    internal const string ColorProperty = "_Color";
    internal const string MainTexProperty = "_MainTex";

    /// <summary>
    ///     The first remote poll comes between these many seconds after Start, so chests don't tick together.
    /// </summary>
    private const float FirstPollMin = 0.5f;

    private const float FirstPollMax = 1.5f;

    /// <summary>Seconds between two remote polls of one chest.</summary>
    private const float PollInterval = 1f;

    private readonly List<ChestDecoratorRendererInfo> _renderers = new();

    private readonly List<Slot> _slots = new();

    // materials whose single texture was split into two parts: material key -> analysis
    private readonly Dictionary<string, ZoneMap> _zones = new();

    private ChestAttachmentAccounts _accounts; // unrecorded costs and refunds (ChestAttachmentAccounts.cs)

    private ChestSavedData _data; // what is saved on the ZDO and what the poll saw last (ChestSavedData.cs)
    private bool _editing;
    private ChestEditLock _lock; // one editor at a time (ChestEditLock.cs)
    private ChestPainter _painter; // the colours on the materials (ChestPainter.cs)

    private bool _scanned;
    private ChestAttachmentView _view; // the attached items shown on the chest (ChestAttachmentView.cs)

    /// <summary>ZDO key the colours are stored under.</summary>
    public static string ZdoKey { get; } = "ChestDecor_Colors";

    // attachments
    /// <summary>ZDO key the attachments are stored under.</summary>
    public static string AttachZdoKey { get; } = "ChestDecor_Attach";

    /// <summary>Upper limit of the "Max Attachments" setting (the editor has room for this many).</summary>
    public static int HardMaxAttachments { get; } = 8;

    /// <summary>How often (seconds) the editor refreshes its heartbeat.</summary>
    public static float LockHeartbeatSeconds { get; } = ChestEditLock.LockHeartbeatSeconds;

    public Container Container { get; private set; }

    public IReadOnlyList<Slot> Slots
    {
        get
        {
            EnsureScanned();
            return _slots;
        }
    }

    private bool Valid => NView != null && NView.IsValid() && NView.GetZDO() != null;

    /// <summary>The chest's network view and whether its data can be read (for ChestEditLock).</summary>
    internal ZNetView NView { get; private set; }

    internal bool ValidZdo => Valid;


    /// <summary>False for chests the config says are off limits (e.g. not built by a player).</summary>
    public bool CanBeDecorated
    {
        get
        {
            if (!Valid)
            {
                return false;
            }

            if (!ModSettings.OnlyPlayerBuilt.Value)
            {
                return true;
            }

            // "creator" is the ZDO key Piece.SetCreator writes; 0 means world-generated.
            return NView.GetZDO().GetLong("creator") != 0L;
        }
    }

    /// <summary>How many items this chest can hold (config, 1 - 8).</summary>
    public static int MaxAttachments => Mathf.Clamp(ModSettings.MaxAttachments.Value, 1, HardMaxAttachments);

    /// <summary>The object whose local space attachment positions are expressed in (the chest piece's root).</summary>
    internal Transform ModelRoot => NView != null ? NView.transform : transform;

    /// <summary>Bounding box of the chest itself (attachments excluded), in the chest's local space.</summary>
    public Bounds LocalBounds => _view.LocalBounds;

    private void Awake()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Slot.Awake: chest {gameObject.name}");
        }

        Container = GetComponent<Container>();
        NView = GetComponentInParent<ZNetView>();
        _painter = new ChestPainter(_renderers, _zones);
        _view = new ChestAttachmentView(this);
        _lock = new ChestEditLock(this);
        _accounts = new ChestAttachmentAccounts(this);
        _data = new ChestSavedData(this);
    }

    private void Start()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Slot.Start: chest {gameObject.name}, zdo view={NView != null}");
        }

        ApplySaved();
        // Poll for changes made by other players. Randomised so chests don't all tick on the same frame.
        InvokeRepeating(nameof(PollRemote), Random.Range(FirstPollMin, FirstPollMax), PollInterval);
    }

    private void OnDestroy()
    {
        CancelInvoke();
        Unlock();
        _painter?.DestroyClones();
        ModLog.Verbose("ChestDecorator: '" + name + "' destroyed (lock released, material clones freed)");
    }

    /// <summary>Remembers the attachment data as already shown (so the poll does not redo it).</summary>
    internal void NoteAttachSeen(string data)
    {
        _data.SeenAttach = data;
        ModLog.Verbose($"ChestDecorator.NoteAttachSeen: {(data != null ? data.Length : -1)} character(s)");
    }


    private void EnsureScanned()
    {
        if (_scanned)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Slot.EnsureScanned:154", RuleLog.StatusSeconds,
                    $"Slot.EnsureScanned: returns (line 154) - when _scanned: _scanned={_scanned}");
            }

            return;
        }

        _scanned = true;
        ChestPartScanner.Scan(NView != null ? NView.gameObject : gameObject, IsAttachment, _slots, _renderers, _zones);
        ModLog.Verbose("ChestDecorator: '" + name + "' scanned - " + _slots.Count + " colourable part(s), " +
                       _renderers.Count + " renderer(s), " + _zones.Count + " split texture(s)");
    }

    internal static string ZoneKey(string materialKey, int zone)
    {
        string returnedAt314 = ChestPartScanner.ZoneKey(materialKey, zone);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.ZoneKey:314", RuleLog.StatusSeconds,
                $"ChestDecorator.ZoneKey: returns {returnedAt314}");
        }

        return returnedAt314;
    }


    /// <summary>
    ///     Shows the given colours on the chest. Slots missing from the dictionary use their original look. Nothing is
    ///     saved.
    /// </summary>
    public void Apply(IDictionary<string, PartColor> colors)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.Apply", RuleLog.StatusSeconds, $"Slot.Apply(colors={colors})");
        }

        // Nothing to show and nothing ever applied: skip scanning the chest's renderers entirely.
        if (!_scanned && (colors == null || colors.Count == 0))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Slot.Apply:174", RuleLog.StatusSeconds,
                    $"Slot.Apply: returns (line 174) - inputs (colors={colors})");
            }

            return;
        }

        EnsureScanned();
        _painter.Paint(colors);
    }

    /// <summary>Reads the colours currently saved on the chest.</summary>
    public Dictionary<string, PartColor> LoadSaved()
    {
        Dictionary<string, PartColor> saved = _data.LoadColours();
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.LoadSaved", RuleLog.StatusSeconds,
                $"ChestDecorator.LoadSaved: returns {saved.Count} colour(s)");
        }

        return saved;
    }

    /// <summary>Shows whatever is currently saved on the chest.</summary>
    public void ApplySaved()
    {
        string raw = _data.RawColours();
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.ApplySaved", RuleLog.StatusSeconds,
                $"ChestDecorator.ApplySaved: readable={raw != null}, editing={_editing}");
        }

        if (raw == null)
        {
            ModLog.Verbose($"ChestDecorator.ApplySaved: returns nothing to show (raw={raw})");
            return;
        }

        _data.SeenColours = raw;
        Apply(ChestColorData.Parse(raw));
        ApplySavedAttachments();
    }

    /// <summary>Writes the colours into the chest's ZDO (synced to everyone) and shows them.</summary>
    public bool Save(IDictionary<string, PartColor> colors)
    {
        bool saved = _data.SaveColours(colors);
        if (saved)
        {
            Apply(colors);
        }

        ModLog.Verbose($"ChestDecorator.Save: returns {saved} (colors={colors})");
        return saved;
    }

    /// <summary>While the editor is open, changes from other players must not overwrite the local preview.</summary>
    public void BeginEdit()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Slot.BeginEdit: was editing={_editing}");
        }

        _editing = true;
    }

    public void EndEdit()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.EndEdit", RuleLog.StatusSeconds, $"Slot.EndEdit: was editing={_editing}");
        }

        _editing = false;
        ApplySaved();
    }

    private void PollRemote()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestDecorator.PollRemote: editing={_editing}, valid={Valid}");
        }

        // nothing to refresh for a chest being edited, unreadable, or nowhere near the player
        if (_editing || !Valid || !_data.InPollRange())
        {
            ModLog.Verbose($"ChestDecorator.PollRemote: returns nothing to do (editing={_editing}, valid={Valid})");
            return;
        }

        if (_data.ColoursChanged(out string colors))
        {
            Apply(ChestColorData.Parse(colors));
        }

        if (_data.AttachChanged(out string attach))
        {
            ApplySavedAttachments();
        }

        _accounts.RecordUnrecordedCosts(NView.GetZDO(), attach);
    }


    private bool IsAttachment(Transform t)
    {
        bool returnedAt585 = _view != null && _view.IsAttachment(t);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.IsAttachment:585", RuleLog.StatusSeconds,
                $"ChestDecorator.IsAttachment: returns {returnedAt585}");
        }

        return returnedAt585;
    }

    /// <summary>
    ///     Shows exactly these attachments on the chest (local visual only, nothing is saved). Cheap: models are
    ///     reused.
    /// </summary>
    internal void ShowAttachments(IList<ChestAttachment> list)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.ShowAttachments", RuleLog.StatusSeconds,
                $"ChestDecorator.ShowAttachments(list={list})");
        }

        _view.ShowAttachments(list);
    }

    /// <summary>
    ///     Bounds of an attachment's geometry around its own position, with its rotation and size applied.
    /// </summary>
    internal Bounds ExtentOf(ChestAttachment a)
    {
        Bounds returnedAt602 = _view.ExtentOf(a);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.ExtentOf:602", RuleLog.StatusSeconds,
                $"ChestDecorator.ExtentOf: returns {returnedAt602}");
        }

        return returnedAt602;
    }

    /// <summary>
    ///     A starting placement for a new attachment: resting on top of the chest, spread along its width by index.
    /// </summary>
    internal ChestAttachment CreateDefault(string prefab, int index)
    {
        ChestAttachment returnedAt610 = _view.CreateDefault(prefab, index);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.CreateDefault:610", RuleLog.StatusSeconds,
                $"ChestDecorator.CreateDefault: returns {returnedAt610}");
        }

        return returnedAt610;
    }

    public LockAttempt TryLock(Player player)
    {
        LockResult result = _lock.TryLock(player, out string holder);
        var attempt = new LockAttempt(result, holder);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.TryLock:615", RuleLog.StatusSeconds,
                $"ChestDecorator.TryLock: returns {result} (holder {holder ?? "<none>"})");
        }

        return attempt;
    }

    public bool HoldsLock()
    {
        bool returnedAt620 = _lock != null && _lock.HoldsLock();
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.HoldsLock:620", RuleLog.StatusSeconds,
                $"ChestDecorator.HoldsLock: returns {returnedAt620}");
        }

        return returnedAt620;
    }

    public string LockHolderName()
    {
        string returnedAt625 = _lock != null ? _lock.LockHolderName() : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.LockHolderName:625", RuleLog.StatusSeconds,
                $"ChestDecorator.LockHolderName: returns {returnedAt625}");
        }

        return returnedAt625;
    }

    public bool Heartbeat()
    {
        bool returnedAt630 = _lock != null && _lock.Heartbeat();
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.Heartbeat:630", RuleLog.StatusSeconds,
                $"ChestDecorator.Heartbeat: returns {returnedAt630}");
        }

        return returnedAt630;
    }

    public void Unlock()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestDecorator.Unlock: lock held={_lock != null}");
        }

        if (_lock != null)
        {
            _lock.Unlock();
        }
    }

    /// <summary>Reads the attachments currently saved on the chest.</summary>
    internal List<ChestAttachment> LoadSavedAttachments()
    {
        List<ChestAttachment> saved = _data.LoadAttachments();
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.LoadSavedAttachments", RuleLog.StatusSeconds,
                $"ChestDecorator.LoadSavedAttachments: returns {saved.Count} attachment(s)");
        }

        return saved;
    }

    /// <summary>Shows whatever is currently saved on the chest.</summary>
    private void ApplySavedAttachments()
    {
        string raw = _data.RawAttach();
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.ApplySavedAttachments", RuleLog.StatusSeconds,
                $"ChestDecorator.ApplySavedAttachments: readable={raw != null}");
        }

        if (raw == null)
        {
            ModLog.Verbose($"ChestDecorator.ApplySavedAttachments: returns nothing to show (raw={raw})");
            return;
        }

        _data.SeenAttach = raw;
        ShowAttachments(ChestAttachment.Parse(raw, HardMaxAttachments));
    }


    /// <summary>Refunds the paid attachments when the chest is destroyed (see ChestAttachmentAccounts).</summary>
    internal void RefundAttachmentsOnDestroy(Player recipient, string cause)
    {
        ModLog.Verbose($"ChestDecorator.RefundAttachmentsOnDestroy: recipient={recipient}, cause={cause}");
        _accounts.RefundOnDestroy(recipient, cause);
    }

    /// <summary>
    ///     Writes the attachments into the chest's ZDO (synced to everyone). Does not change what is shown.
    /// </summary>
    internal bool SaveAttachments(IList<ChestAttachment> list)
    {
        bool saved = _data.SaveAttachments(list);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.SaveAttachments", RuleLog.StatusSeconds,
                $"ChestDecorator.SaveAttachments: returns {saved} (list={list})");
        }

        return saved;
    }

    /// <summary>One colourable part of the chest (all renderers sharing a material name).</summary>
    public sealed class Slot
    {
        internal string DisplayName { get; set; }
        internal string Key { get; set; }
        internal Color OriginalColor { get; set; }
    }
}
