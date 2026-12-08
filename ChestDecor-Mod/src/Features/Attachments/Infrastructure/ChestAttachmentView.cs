// ChestAttachmentView.cs - the attached items as they are SHOWN on one chest (split from ChestDecorator, ...

using System.Collections.Generic;
using System.Linq;
using ChestDecor.Core;
using ChestDecor.Features.Decoration.Infrastructure;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     The attached items as they are SHOWN on one chest (split from ChestDecorator, class-size rule): the holder
///     objects, their placement, the chest's own bounds and the default spot of a new item. Local visuals only;
///     ChestDecorator saves and loads the list.
/// </summary>
internal sealed class ChestAttachmentView
{
    private static readonly HashSet<string> MissingLogged = new();
    private readonly List<Transform> _attachHolders = new();
    private readonly List<string> _attachPrefabs = new();
    private readonly ChestDecorator _owner;
    private readonly List<ChestAttachment> _showBuffer = new();
    private Transform _attachRoot;
    private Bounds? _localBounds;

    internal ChestAttachmentView(ChestDecorator owner)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentView.ChestAttachmentView", RuleLog.StatusSeconds,
                $"ChestAttachmentView.ChestAttachmentView(owner={owner})");
        }

        _owner = owner;
    }

    /// <summary>
    ///     Bounding box of the chest itself (attachments excluded), in the chest's local space. Used to set the range
    ///     of the position sliders and to pick a starting spot on top of the chest.
    /// </summary>
    internal Bounds LocalBounds => _localBounds ??= MeasureLocalBounds();

    /// <summary>The chest's own box (see <see cref="LocalBounds" />), measured once.</summary>
    private Bounds MeasureLocalBounds()
    {
        Transform root = _owner.ModelRoot;
        Matrix4x4 toLocal = root.worldToLocalMatrix;
        bool any = false;
        var bounds = new Bounds(Vector3.zero, Vector3.zero);
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(false))
        {
            Mesh mesh = ChestMesh(r);
            for (int i = 0; mesh != null && i < AttachVisuals.BoxCorners; i++)
            {
                Vector3 p = (toLocal * r.transform.localToWorldMatrix).MultiplyPoint3x4(
                    AttachVisuals.Corner(mesh.bounds, i));
                bounds = any ? Grown(bounds, p) : new Bounds(p, Vector3.zero);
                any = true;
            }
        }

        // nothing readable: assume a typical chest so the sliders still have a sensible range
        Bounds result = any ? bounds : new Bounds(new Vector3(0f, 0.4f, 0f), new Vector3(1f, 0.8f, 0.7f));
        ModLog.Verbose($"ChestAttachmentView.MeasureLocalBounds: returns {result} - measured {any}");
        return result;
    }

    /// <summary>The mesh of a shown chest part, or null (hidden, an attachment, no mesh).</summary>
    private Mesh ChestMesh(MeshRenderer r)
    {
        bool part = r != null && r.enabled && !IsAttachment(r.transform);
        MeshFilter filter = part ? r.GetComponent<MeshFilter>() : null;
        Mesh mesh = filter != null ? filter.sharedMesh : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentView.ChestMesh", RuleLog.StatusSeconds,
                $"ChestAttachmentView.ChestMesh: returns {(mesh != null ? mesh.name : "null")} - part {part}");
        }

        return mesh;
    }

    /// <summary><paramref name="bounds" /> grown to hold <paramref name="p" />.</summary>
    private static Bounds Grown(Bounds bounds, Vector3 p)
    {
        bounds.Encapsulate(p);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentView.Grown", RuleLog.StatusSeconds,
                $"ChestAttachmentView.Grown: returns {bounds}");
        }

        return bounds;
    }

    /// <summary>
    ///     True for a transform that belongs to a shown attachment (never a colourable part, never in the chest's
    ///     bounds).
    /// </summary>
    internal bool IsAttachment(Transform t)
    {
        bool returnedAt95 = _attachRoot != null && t != null && t.IsChildOf(_attachRoot);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentView.IsAttachment:95", RuleLog.StatusSeconds,
                $"ChestAttachmentView.IsAttachment: returns {returnedAt95}");
        }

        return returnedAt95;
    }

    /// <summary>
    ///     Shows exactly these attachments on the chest (local visual only, nothing is saved). Models are reused
    ///     between calls, so this is cheap enough to call on every slider movement.
    /// </summary>
    internal void ShowAttachments(IList<ChestAttachment> list)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentView.ShowAttachments", RuleLog.StatusSeconds,
                $"ChestAttachmentView.ShowAttachments(list={list})");
        }

        FillShowBuffer(list);
        if (_showBuffer.Count == 0 && _attachHolders.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachmentView.ShowAttachments:43", RuleLog.StatusSeconds,
                    $"ChestAttachmentView.ShowAttachments: returns (line 43) - inputs (list={list})");
            }

            return;
        }

        EnsureAttachRoot();
        for (int i = 0; i < _showBuffer.Count; i++)
        {
            ShowAt(i, _showBuffer[i]);
        }

        TrimHolders(_showBuffer.Count);
    }

    /// <summary>The attachments to show: named ones only, at most the hard limit.</summary>
    private void FillShowBuffer(IList<ChestAttachment> list)
    {
        _showBuffer.Clear();
        if (list != null)
        {
            _showBuffer.AddRange(list.Where(a => a != null && !string.IsNullOrEmpty(a.Prefab))
                .Take(ChestDecorator.HardMaxAttachments));
        }

        ModLog.Verbose($"ChestAttachmentView.FillShowBuffer: {_showBuffer.Count} of {list?.Count ?? 0} shown");
    }

    /// <summary>Holder <paramref name="i" /> shows <paramref name="a" />: built, rebuilt or only moved.</summary>
    private void ShowAt(int i, ChestAttachment a)
    {
        if (i >= _attachHolders.Count)
        {
            _attachHolders.Add(BuildHolder(a));
            _attachPrefabs.Add(a.Prefab);
        }
        else if (_attachPrefabs[i] != a.Prefab || _attachHolders[i] == null)
        {
            DestroyHolder(i);
            _attachHolders[i] = BuildHolder(a);
            _attachPrefabs[i] = a.Prefab;
        }
        else
        {
            // the same item is already shown here: it only moves
        }

        PlaceHolder(_attachHolders[i], a);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentView.ShowAt", RuleLog.StatusSeconds,
                $"ChestAttachmentView.ShowAt: holder {i} shows {a.Prefab}");
        }
    }

    /// <summary>Removes the holders past <paramref name="count" />.</summary>
    private void TrimHolders(int count)
    {
        int before = _attachHolders.Count;
        while (_attachHolders.Count > count)
        {
            int last = _attachHolders.Count - 1;
            DestroyHolder(last);
            _attachHolders.RemoveAt(last);
            _attachPrefabs.RemoveAt(last);
        }

        ModLog.Verbose($"ChestAttachmentView.TrimHolders: {before} -> {_attachHolders.Count} holder(s)");
    }

    /// <summary>Destroys the model of holder <paramref name="i" /> (an empty slot is fine).</summary>
    private void DestroyHolder(int i)
    {
        Transform holder = _attachHolders[i];
        if (holder != null)
        {
            Object.Destroy(holder.gameObject);
        }

        ModLog.Verbose($"ChestAttachmentView.DestroyHolder: slot {i}, had a model {holder != null}");
    }

    private void EnsureAttachRoot()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentView.EnsureAttachRoot", RuleLog.StatusSeconds,
                $"ChestAttachmentView.EnsureAttachRoot: root exists={_attachRoot != null}");
        }

        if (_attachRoot != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachmentView.EnsureAttachRoot:77", RuleLog.StatusSeconds,
                    $"ChestAttachmentView.EnsureAttachRoot: returns (line 77) - when _attachRoot != null: " +
                    $"_attachRoot={_attachRoot}");
            }

            return;
        }

        var go = new GameObject("ChestDecor_Attachments");
        go.layer = _owner.ModelRoot.gameObject.layer;
        go.transform.SetParent(_owner.ModelRoot, false);
        _attachRoot = go.transform;
    }

    private Transform BuildHolder(ChestAttachment a)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentView.BuildHolder", RuleLog.StatusSeconds,
                $"ChestAttachmentView.BuildHolder(a={a})");
        }

        GameObject prefab = AttachCatalog.ResolvePrefab(a.Prefab);
        AttachVisualModel model = prefab != null ? AttachVisuals.GetModel(prefab) : null;
        Transform holder = null;
        if (prefab == null)
        {
            LogMissingOnce(a.Prefab, "was not found (removed mod or renamed prefab?)");
        }
        else if (!model.Valid)
        {
            LogMissingOnce(a.Prefab, "has no model that can be shown");
        }
        else
        {
            holder = AttachVisuals.Build(model, a.Prefab, _attachRoot, _attachRoot.gameObject.layer);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentView.BuildHolder:end", RuleLog.StatusSeconds,
                $"ChestAttachmentView.BuildHolder: returns {holder} - {a.Prefab}");
        }

        return holder;
    }

    private static void LogMissingOnce(string prefab, string problem)
    {
        if (MissingLogged.Add(prefab))
        {
            ModLog.Warn($"Attached item '{prefab}' {problem}; it is skipped.");
        }
    }

    private static void PlaceHolder(Transform holder, ChestAttachment a)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentView.PlaceHolder", RuleLog.StatusSeconds,
                $"ChestAttachmentView.PlaceHolder(holder={holder}, a={a})");
        }

        if (holder == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachmentView.PlaceHolder:114", RuleLog.StatusSeconds,
                    $"ChestAttachmentView.PlaceHolder: returns (line 114) - inputs (holder={holder}, a={a})");
            }

            return;
        }

        holder.localPosition = a.Position;
        holder.localRotation = Quaternion.Euler(a.Euler);
        holder.localScale = Vector3.one * Mathf.Clamp(a.Scale, ChestAttachment.MinScale, ChestAttachment.MaxScale);
    }

    /// <summary>
    ///     Bounds of an attachment's geometry around its own position, in the chest's axes, with its current rotation
    ///     and size applied. Used for the default spot (resting on the chest); the placement limits themselves are
    ///     measured from the item's middle (<see cref="PlacementLimits" />), so they don't change with its turn or
    ///     size.
    /// </summary>
    internal Bounds ExtentOf(ChestAttachment a)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachmentView.ExtentOf", RuleLog.StatusSeconds, $"ChestAttachmentView.ExtentOf(a={a})");
        }

        if (a == null)
        {
            var returnedAt171 = new Bounds(Vector3.zero, Vector3.zero);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachmentView.ExtentOf:171", RuleLog.StatusSeconds,
                    $"ChestAttachmentView.ExtentOf: returns {returnedAt171} (line 171)");
            }

            return returnedAt171;
        }

        GameObject prefab = AttachCatalog.ResolvePrefab(a.Prefab);
        if (prefab == null)
        {
            var returnedAt174 = new Bounds(Vector3.zero, Vector3.zero);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachmentView.ExtentOf:174", RuleLog.StatusSeconds,
                    $"ChestAttachmentView.ExtentOf: returns {returnedAt174} (line 174)");
            }

            return returnedAt174;
        }

        AttachVisualModel model = AttachVisuals.GetModel(prefab);
        if (!model.Valid)
        {
            var returnedAt177 = new Bounds(Vector3.zero, Vector3.zero);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachmentView.ExtentOf:177", RuleLog.StatusSeconds,
                    $"ChestAttachmentView.ExtentOf: returns {returnedAt177} (line 177)");
            }

            return returnedAt177;
        }

        // the same rotation and size PlaceHolder gives the visible copy
        float scale = Mathf.Clamp(a.Scale, ChestAttachment.MinScale, ChestAttachment.MaxScale);
        {
            Bounds returnedAt181 = model.ExtentAround(Quaternion.Euler(a.Euler), scale);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachmentView.ExtentOf:181", RuleLog.StatusSeconds,
                    $"ChestAttachmentView.ExtentOf: returns {returnedAt181} (line 181)");
            }

            return returnedAt181;
        }
    }

    /// <summary>
    ///     A starting placement for a new attachment: resting on top of the chest, spread along its width by
    ///     <paramref name="index" />, and scaled down if the item is large compared to the chest.
    /// </summary>
    internal ChestAttachment CreateDefault(string prefab, int index)
    {
        var attachment = new ChestAttachment { Prefab = prefab };
        Bounds chest = LocalBounds;

        var size = new Vector3(0.3f, 0.3f, 0.3f);
        GameObject go = AttachCatalog.ResolvePrefab(prefab);
        if (go != null)
        {
            AttachVisualModel model = AttachVisuals.GetModel(go);
            if (model.Valid)
            {
                size = model.Bounds.size;
            }
        }

        float longest = Mathf.Max(size.x, Mathf.Max(size.y, Mathf.Max(size.z, 0.01f)));
        float target = Mathf.Max(0.25f, Mathf.Min(chest.size.x, chest.size.z) * 0.55f);
        float scale = Mathf.Clamp(Mathf.Min(1f, target / longest), ChestAttachment.MinScale, 1f);
        attachment.Scale = scale;

        int slots = ChestDecorator.MaxAttachments;
        float spread = (index - (slots - 1) * 0.5f) * (chest.size.x / slots);
        attachment.Euler = Vector3.zero;

        // the item's lowest point rests on the chest's top - unless that puts its middle more than 10 cm above the
        // chest (a tall item): then the placement limit lowers it into the chest (PlacementLimits, measured from the
        // middle since 2026-10-26)
        Bounds extent = ExtentOf(attachment);
        var resting = new Vector3(chest.center.x + spread, chest.max.y - extent.min.y, chest.center.z);
        attachment.Position = PlacementLimits.Clamp(resting, chest);
        ModLog.Verbose("ChestAttachmentView: default spot for '" + prefab + "' at " +
                       attachment.Position.ToString("F3") + ", size " + scale.ToString("0.00") +
                       (attachment.Position == resting
                           ? ""
                           : " (lowered from " + resting.ToString("F3") + " by the placement limit)"));
        {
            ChestAttachment returnedAt217 = attachment;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachmentView.CreateDefault:217", RuleLog.StatusSeconds,
                    $"ChestAttachmentView.CreateDefault: returns {returnedAt217} (line 217)");
            }

            return returnedAt217;
        }
    }
}
