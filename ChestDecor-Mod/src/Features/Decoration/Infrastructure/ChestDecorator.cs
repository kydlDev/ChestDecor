// ChestDecorator.cs - lives on every player-built container

using System;
using System.Collections.Generic;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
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
    ///     A chest further from the local player than this (metres) is not polled: nobody can be looking at it, and the
    ///     next poll after the player comes back within range shows whatever changed in the meantime.
    /// </summary>
    private const float PollRange = 64f;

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

    private string _costCheckedFor; // the attachment data already checked for unrecorded costs
    private bool _editing;

    private string _lastSeenAttach;
    private string _lastSeenZdo;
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

    // ------------------------------------------------------------------------------------------------ Attachments
    // ------------------------------------------------------------------------------------------------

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

    // ------------------------------------------------------------------------------------------------ Attach /
    // lifecycle ------------------------------------------------------------------------------------------------

    /// <summary>
    ///     Called from the Container.Awake patch. Only chests: carts, ships (cargo hold), incinerators and cargo crates
    ///     have a Container too, but they are vehicles / machines / loose cargo, not chests. Placement ghosts have no
    ///     valid network view. Whether a chest was built by a player is checked when it is used (CanBeDecorated),
    ///     because the game only stamps the creator on a freshly placed piece after Awake has already run.
    /// </summary>
    public static void Attach(Container container)
    {
        bool candidate = container != null && container.GetComponent<ChestDecorator>() == null && IsChest(container);
        ZNetView nview = candidate ? container.GetComponentInParent<ZNetView>() : null;
        bool placed = nview != null && nview.IsValid() && container.GetComponentInParent<Piece>() != null;
        if (!placed)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Slot.Attach:skipped", RuleLog.StatusSeconds,
                    $"Slot.Attach: returns, not a placed chest (container={container}, candidate={candidate})");
            }

            return;
        }

        container.gameObject.AddComponent<ChestDecorator>();
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.Attach", RuleLog.StatusSeconds, $"Slot.Attach: decorator added to {container.name}");
        }
    }

    /// <summary>
    ///     False for containers that belong to something that is not a chest (see <see cref="Attach" />).
    /// </summary>
    private static bool IsChest(Container container)
    {
        bool machine = container.GetComponentInParent<Incinerator>() != null;
        bool chest = !IsVehicle(container) && !machine && !IsCargoCrate(container);
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.IsChest", RuleLog.StatusSeconds,
                $"Slot.IsChest: returns {chest} (incinerator {machine}) - container={container}");
        }

        return chest;
    }

    /// <summary>A cart (wagon) or the cargo hold of a boat / raft.</summary>
    private static bool IsVehicle(Container container)
    {
        bool cart = container.m_wagon != null || container.GetComponentInParent<Vagon>() != null;
        bool vehicle = cart || container.GetComponentInParent<Ship>() != null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.IsVehicle", RuleLog.StatusSeconds,
                $"Slot.IsVehicle: returns {vehicle} (cart {cart}) - container={container}");
        }

        return vehicle;
    }

    /// <summary>A loose cargo crate (its piece or object name contains "cargocrate").</summary>
    private static bool IsCargoCrate(Container container)
    {
        Piece root = container.GetComponentInParent<Piece>();
        string name = root != null ? root.gameObject.name : container.gameObject.name;
        bool crate = name.IndexOf("cargocrate", StringComparison.OrdinalIgnoreCase) >= 0;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.IsCargoCrate", RuleLog.StatusSeconds,
                $"Slot.IsCargoCrate: returns {crate} for '{name}'");
        }

        return crate;
    }

    // ------------------------------------------------------------------------------------------------ Scanning
    // ------------------------------------------------------------------------------------------------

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

    // ------------------------------------------------------------------------------------------------ Applying colours
    // (local visual only)
    // ------------------------------------------------------------------------------------------------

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

    // ------------------------------------------------------------------------------------------------ Persistence
    // ------------------------------------------------------------------------------------------------

    /// <summary>Reads the colours currently saved on the chest.</summary>
    public Dictionary<string, PartColor> LoadSaved()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.LoadSaved", RuleLog.StatusSeconds, $"Slot.LoadSaved: valid={Valid}");
        }

        if (!Valid)
        {
            var returnedAt188 = new Dictionary<string, PartColor>();
            if (RuleLog.IsOn())
            {
                ModLog.Every("Slot.LoadSaved:188", RuleLog.StatusSeconds,
                    $"Slot.LoadSaved: returns {returnedAt188} (line 188)");
            }

            return returnedAt188;
        }

        Dictionary<string, PartColor> returnedAt189 = ChestColorData.Parse(NView.GetZDO().GetString(ZdoKey));
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.LoadSaved:189", RuleLog.StatusSeconds,
                $"Slot.LoadSaved: returns {returnedAt189} (line 189)");
        }

        return returnedAt189;
    }

    /// <summary>Shows whatever is currently saved on the chest.</summary>
    public void ApplySaved()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.ApplySaved", RuleLog.StatusSeconds,
                $"Slot.ApplySaved: valid={Valid}, editing={_editing}");
        }

        if (!Valid)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Slot.ApplySaved:196", RuleLog.StatusSeconds,
                    $"Slot.ApplySaved: returns (line 196) - when !Valid: Valid={Valid}");
            }

            return;
        }

        _lastSeenZdo = NView.GetZDO().GetString(ZdoKey);
        Apply(ChestColorData.Parse(_lastSeenZdo));
        ApplySavedAttachments();
    }

    /// <summary>Writes the colours into the chest's ZDO (synced to everyone) and shows them.</summary>
    public bool Save(IDictionary<string, PartColor> colors)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Slot.Save(colors={colors})");
        }

        if (!Valid)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Slot.Save: returns false (line 206) - inputs (colors={colors})");
            }

            return false;
        }

        NView.ClaimOwnership();
        string data = ChestColorData.Serialize(colors);
        NView.GetZDO().Set(ZdoKey, data);
        _lastSeenZdo = data;
        Apply(colors);
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Slot.Save: returns true (line 213) - inputs (colors={colors})");
        }

        return true;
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
            ModLog.Verbose($"Slot.PollRemote: editing={_editing}, valid={Valid}");
        }

        if (_editing || !Valid)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"Slot.PollRemote: returns (line 235) - when _editing || !Valid: _editing={_editing}, " +
                    $"Valid={Valid}");
            }

            return;
        }

        // nothing to refresh for a chest the player is nowhere near (no data is read at all)
        Player local = Player.m_localPlayer;
        if (local != null && (transform.position - local.transform.position).sqrMagnitude > PollRange * PollRange)
        {
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"Slot.PollRemote: returns (line 242) - when (transform.position - " +
                        $"local.transform.position).sqrMagnitude > PollRange * PollRange: " +
                        $"transform.position={transform.position}, " +
                        $"local.transform.position={local.transform.position}, range={PollRange}");
                }

                return;
            }
        }

        ZDO zdo = NView.GetZDO();

        string colors = zdo.GetString(ZdoKey);
        if (colors != _lastSeenZdo)
        {
            _lastSeenZdo = colors;
            Apply(ChestColorData.Parse(colors));
        }

        string attach = zdo.GetString(AttachZdoKey);
        if (attach != _lastSeenAttach)
        {
            ApplySavedAttachments();
        }

        RecordUnrecordedCosts(zdo, attach);
    }

    /// <summary>
    ///     An attachment saved without its cost can only be refunded by working it out from the catalog, which is
    ///     impossible once the item has left it (removed or changed mod content). While the item is still in the
    ///     catalog, its cost is recorded on the attachment here, so the refund no longer depends on the catalog from
    ///     then on. It records what a refund would have given anyway (the original price can't be known), so nothing
    ///     changes in the amount, it just can't be lost later. Only the machine that owns the chest does this, and only
    ///     while nobody has the editor open (their window would otherwise see the chest "changed by someone else"). It
    ///     also never builds the catalog itself: it waits until something else has, so it can't cause a build while the
    ///     world is still loading.
    /// </summary>
    private void RecordUnrecordedCosts(ZDO zdo, string data)
    {
        if (!CostCheckDue(data))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"Slot.RecordUnrecordedCosts: returns, not due - inputs (zdo={zdo}, data={data})");
            }

            return;
        }

        List<ChestAttachment> list = ChestAttachment.Parse(data, HardMaxAttachments);
        int recorded = RecordCosts(list);
        if (recorded > 0)
        {
            data = ChestAttachment.Serialize(list);
            zdo.Set(AttachZdoKey, data);
            _lastSeenAttach = data; // what is shown does not change
            ModLog.Verbose($"Recorded the paid cost of {recorded} older attachment(s) on a chest.");
        }

        _costCheckedFor = data;
    }

    /// <summary>
    ///     The saved data is new, the catalog is built (else: try again on a later poll), this machine owns the chest
    ///     and nobody has the editor open.
    /// </summary>
    private bool CostCheckDue(string data)
    {
        bool changed = !string.IsNullOrEmpty(data) && data != _costCheckedFor;
        bool due = changed && AttachCatalog.IsBuilt && NView.IsOwner() && LockHolderName() == null;
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"Slot.CostCheckDue: returns {due} (changed {changed}, catalog {AttachCatalog.IsBuilt})");
        }

        return due;
    }

    /// <summary>
    ///     Records the catalog cost on every paid attachment saved without one. Expected outcome: how many were
    ///     recorded (an item already gone from the catalog has nothing left to record).
    /// </summary>
    private static int RecordCosts(List<ChestAttachment> list)
    {
        int recorded = 0;
        foreach (ChestAttachment attachment in list)
        {
            bool missing = attachment != null && attachment.Paid && attachment.Cost == null;
            AttachEntry entry = missing ? AttachCatalog.FindIfBuilt(attachment.Prefab) : null;
            if (entry != null)
            {
                attachment.Cost = AttachPayment.CostOf(entry);
                recorded++;
            }
        }

        ModLog.Verbose($"ChestDecorator.RecordCosts: returns {recorded} of {list.Count} attachment(s) recorded");
        return recorded;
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

    public LockResult TryLock(Player player, out string holder)
    {
        LockResult returnedAt615 = _lock.TryLock(player, out holder);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestDecorator.TryLock:615", RuleLog.StatusSeconds,
                $"ChestDecorator.TryLock: returns {returnedAt615}");
        }

        return returnedAt615;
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
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.LoadSavedAttachments", RuleLog.StatusSeconds,
                $"Slot.LoadSavedAttachments: valid={Valid}");
        }

        if (!Valid)
        {
            var returnedAt336 = new List<ChestAttachment>();
            if (RuleLog.IsOn())
            {
                ModLog.Every("Slot.LoadSavedAttachments:336", RuleLog.StatusSeconds,
                    $"Slot.LoadSavedAttachments: returns {returnedAt336} (line 336)");
            }

            return returnedAt336;
        }

        List<ChestAttachment> returnedAt337 =
            ChestAttachment.Parse(NView.GetZDO().GetString(AttachZdoKey), HardMaxAttachments);
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.LoadSavedAttachments:337", RuleLog.StatusSeconds,
                $"Slot.LoadSavedAttachments: returns {returnedAt337} (line 337)");
        }

        return returnedAt337;
    }

    /// <summary>Shows whatever is currently saved on the chest.</summary>
    private void ApplySavedAttachments()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.ApplySavedAttachments", RuleLog.StatusSeconds,
                $"Slot.ApplySavedAttachments: valid={Valid}");
        }

        if (!Valid)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Slot.ApplySavedAttachments:344", RuleLog.StatusSeconds,
                    $"Slot.ApplySavedAttachments: returns (line 344) - when !Valid: Valid={Valid}");
            }

            return;
        }

        _lastSeenAttach = NView.GetZDO().GetString(AttachZdoKey);
        ShowAttachments(ChestAttachment.Parse(_lastSeenAttach, HardMaxAttachments));
    }

    /// <summary>
    ///     Refunds the paid attachments when the chest itself is destroyed. This must run before WearNTear destroys the
    ///     GameObject because the attachment list lives in the chest ZDO. It works one attachment at a time and the
    ///     saved list is the only state:
    ///     * An attachment is taken off the saved list only after its materials were really handed out, so a second
    ///     destruction callback (or another mod wrapping WearNTear) finds exactly what is still owed: nothing is paid
    ///     twice and nothing that failed is forgotten.
    ///     * If handing the materials to <paramref name="recipient" /> fails part-way, whatever is left is dropped on
    ///     the ground at the chest instead, because the chest (and with it the saved list) is about to disappear.
    ///     * If even that fails, the attachment stays on the chest with only the outstanding materials as its cost, for
    ///     another attempt (a later callback, or removing it by hand if the chest survives).
    ///     <paramref name="recipient" /> comes from <see cref="RefundRecipient" />; null means no player is responsible
    ///     and everything is dropped at the chest. <paramref name="cause" /> is only used for the log.
    /// </summary>
    internal void RefundAttachmentsOnDestroy(Player recipient, string cause)
    {
        List<ChestAttachment> attachments = AttachmentsToRefund(out ZDO zdo, out string skipped);
        if (attachments == null)
        {
            ModLog.Verbose($"ChestDecorator.RefundAttachmentsOnDestroy: nothing to do ({skipped}) - cause={cause}, " +
                           $"recipient={recipient}");
            return;
        }

        Vector3 position = ModelRoot.position;
        ModLog.Verbose(
            $"Chest {cause}: refunding {attachments.Count} attachment(s) " +
            (recipient != null ? "to " + recipient.GetPlayerName() : "on the ground at the chest") + ".");

        var remaining = new List<ChestAttachment>(attachments);
        foreach (ChestAttachment attachment in attachments)
        {
            List<PaidMaterial> outstanding = RefundOne(attachment, recipient, position);
            if (outstanding != null && outstanding.Count > 0)
            {
                // keep it on the chest, owing only what was not handed out
                ChestAttachment kept = attachment.Clone();
                kept.Cost = outstanding;
                remaining[remaining.IndexOf(attachment)] = kept;
                ModLog.Warn(
                    $"Refund of '{attachment.Prefab}' is incomplete; {outstanding.Count} material(s) are kept on the " +
                    $"chest for another attempt.");
            }
            else
            {
                remaining.Remove(attachment); // fully handled (refunded, or free, so nothing is owed)
            }

            // saved after every attachment, so what is already handed out is never handed out again
            string left = ChestAttachment.Serialize(remaining);
            zdo.Set(AttachZdoKey, left);
            _lastSeenAttach = left;
        }
    }

    /// <summary>
    ///     The saved attachments when this machine has to refund them (refunds on, it owns the chest, something is
    ///     attached), else null and <paramref name="skipped" /> says why.
    /// </summary>
    private List<ChestAttachment> AttachmentsToRefund(out ZDO zdo, out string skipped)
    {
        zdo = null;
        skipped = RefundSkipReason();
        List<ChestAttachment> attachments = null;
        if (skipped == null)
        {
            zdo = NView.GetZDO();
            attachments = SavedToRefund(zdo);
            if (attachments == null)
            {
                skipped = zdo == null ? "no ZDO" : "nothing attached";
            }
        }

        ModLog.Verbose($"ChestDecorator.AttachmentsToRefund: returns {attachments?.Count ?? 0} attachment(s) - " +
                       $"skipped={skipped ?? "<no>"}");
        return attachments;
    }

    /// <summary>
    ///     Why this machine does not refund (null = it does): refunds off, the chest is not valid, or another machine
    ///     owns the chest (only the owner handles it: it is the one that writes the chest's data).
    /// </summary>
    private string RefundSkipReason()
    {
        string reason = null;
        if (!ModSettings.RefundOnRemove.Value || !Valid)
        {
            reason = "refunds off or chest not valid";
        }
        else if (!NView.IsOwner())
        {
            reason = "not the owner";
        }
        else
        {
            // refunds on, valid chest, ours: nothing to skip
        }

        ModLog.Verbose($"ChestDecorator.RefundSkipReason: returns {reason ?? "<none>"}");
        return reason;
    }

    /// <summary>The attachments saved in <paramref name="zdo" />, or null when there are none.</summary>
    private static List<ChestAttachment> SavedToRefund(ZDO zdo)
    {
        string data = zdo != null ? zdo.GetString(AttachZdoKey) : null;
        List<ChestAttachment> attachments =
            string.IsNullOrEmpty(data) ? null : ChestAttachment.Parse(data, HardMaxAttachments);
        List<ChestAttachment> found = attachments != null && attachments.Count > 0 ? attachments : null;
        ModLog.Verbose($"ChestDecorator.SavedToRefund: returns {found?.Count ?? 0} attachment(s)");
        return found;
    }

    /// <summary>
    ///     Hands one paid attachment's materials to the recipient, then the rest to the ground at the chest. Expected
    ///     outcome: what could not be handed out (null for a free attachment).
    /// </summary>
    private static List<PaidMaterial> RefundOne(ChestAttachment attachment, Player recipient, Vector3 position)
    {
        List<PaidMaterial> outstanding = null;
        if (attachment != null && attachment.Paid && !string.IsNullOrEmpty(attachment.Prefab))
        {
            List<PaidMaterial> owed = AttachPayment.OwedMaterials(attachment);
            outstanding = AttachPayment.Give(attachment.Prefab, owed, recipient, position);
            if (outstanding.Count > 0 && recipient != null)
            {
                // the recipient couldn't be given everything: the ground at the chest is the second route
                outstanding = AttachPayment.Give(attachment.Prefab, outstanding, null, position);
            }
        }

        ModLog.Verbose($"ChestDecorator.RefundOne: returns {outstanding?.Count ?? 0} outstanding material(s) - " +
                       $"{attachment?.Prefab}, paid {attachment?.Paid}");
        return outstanding;
    }

    /// <summary>
    ///     Writes the attachments into the chest's ZDO (synced to everyone). Does not change what is shown.
    /// </summary>
    internal bool SaveAttachments(IList<ChestAttachment> list)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.SaveAttachments", RuleLog.StatusSeconds, $"Slot.SaveAttachments(list={list})");
        }

        if (!Valid)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Slot.SaveAttachments:428", RuleLog.StatusSeconds,
                    $"Slot.SaveAttachments: returns false (line 428) - inputs (list={list})");
            }

            return false;
        }

        NView.ClaimOwnership();
        string data = ChestAttachment.Serialize(list);
        NView.GetZDO().Set(AttachZdoKey, data);
        _lastSeenAttach = data;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.SaveAttachments:434", RuleLog.StatusSeconds,
                $"Slot.SaveAttachments: returns true (line 434) - inputs (list={list})");
        }

        return true;
    }

    /// <summary>One colourable part of the chest (all renderers sharing a material name).</summary>
    public sealed class Slot
    {
        internal string DisplayName { get; set; }
        internal string Key { get; set; }
        internal Color OriginalColor { get; set; }
    }
}
