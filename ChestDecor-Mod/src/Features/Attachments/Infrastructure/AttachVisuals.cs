// AttachVisuals.cs - creates the visible model of an attached item

using System;
using System.Collections.Generic;
using ChestDecor.Configuration;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Creates the visible model of an attached item. The prefab itself is never instantiated (that would spawn a
///     networked object with scripts, physics and a ZDO). Instead the meshes and materials of its renderers are copied
///     onto plain GameObjects, so an attachment is purely visual, costs nothing on the network and can't be picked up,
///     hit or collided with.
/// </summary>
internal static class AttachVisuals
{
    internal const int BoxCorners = 8;
    private const float MinAxisScale = 1e-6f; // a flattened axis: the matrix cannot be inverted

    private static readonly Dictionary<string, AttachVisualModel> Cache = new();

    internal static void ClearCache()
    {
        int was = Cache.Count;
        Cache.Clear();
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"AttachVisuals.ClearCache: {was} cached model(s) dropped");
        }
    }

    internal static AttachVisualModel GetModel(GameObject prefab)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisuals.GetModel", RuleLog.StatusSeconds, $"AttachVisuals.GetModel(prefab={prefab})");
        }

        if (prefab == null)
        {
            var returnedAt26 = new AttachVisualModel();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisuals.GetModel:26", RuleLog.StatusSeconds,
                    $"AttachVisuals.GetModel: returns {returnedAt26} (line 26)");
            }

            return returnedAt26;
        }

        string key = prefab.name;
        if (Cache.TryGetValue(key, out AttachVisualModel cached) && IsStillLoaded(cached))
        {
            AttachVisualModel returnedAt29 = cached;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisuals.GetModel:29", RuleLog.StatusSeconds,
                    $"AttachVisuals.GetModel: returns {returnedAt29} (line 29)");
            }

            return returnedAt29;
        }

        AttachVisualModel model = Create(prefab);
        Cache[key] = model;
        {
            AttachVisualModel returnedAt33 = model;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisuals.GetModel:33", RuleLog.StatusSeconds,
                    $"AttachVisuals.GetModel: returns {returnedAt33} (line 33)");
            }

            return returnedAt33;
        }
    }

    /// <summary>A cached model whose meshes were unloaded (world change) must be read again.</summary>
    private static bool IsStillLoaded(AttachVisualModel model)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisuals.IsStillLoaded", RuleLog.StatusSeconds,
                $"AttachVisuals.IsStillLoaded(model={model})");
        }

        foreach (AttachVisualPart part in model.Parts)
        {
            if (part.Mesh == null)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachVisuals.IsStillLoaded:41", RuleLog.StatusSeconds,
                        $"AttachVisuals.IsStillLoaded: returns false (line 41) - inputs (model={model})");
                }

                return false;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisuals.IsStillLoaded:42", RuleLog.StatusSeconds,
                    $"AttachVisuals.IsStillLoaded: returns true (line 42) - inputs (model={model})");
            }

            return true;
        }
    }

    // ------------------------------------------------------------------------------------------------ Reading a prefab
    // ------------------------------------------------------------------------------------------------

    private static AttachVisualModel Create(GameObject prefab)
    {
        var model = new AttachVisualModel();
        try
        {
            Transform root = prefab.transform;

            // Prefabs with several levels of detail: use the best one only, otherwise all levels would overlap.
            var skip = new HashSet<Renderer>();
            var lodInfo = new Dictionary<Renderer, string>();
            LODGroup lodGroup = prefab.GetComponentInChildren<LODGroup>(true);
            if (lodGroup != null)
            {
                SkipLowerLods(lodGroup.GetLODs(), skip, lodInfo);
            }

            CollectModel(model, prefab, root, skip);
            if (model.Valid)
            {
                MeasureBounds(model);
            }
            else if (ModSettings.VerboseModelDiagnostics != null && ModSettings.VerboseModelDiagnostics.Value)
            {
                LogModelDiagnostics(prefab, root, skip, lodGroup, lodInfo);
            }
            else
            {
                // invalid model, diagnostics switched off: the caller logs the missing model itself
            }
        }
        catch (Exception e)
        {
            ModLog.Warn($"Could not read the model of '{prefab.name}': {e.GetType().FullName}: {e.Message}");
            if (ModSettings.VerboseModelDiagnostics != null && ModSettings.VerboseModelDiagnostics.Value)
            {
                ModLog.Warn($"[ModelDiag] {prefab.name}: exception while reading model: {e}");
            }

            model.Parts.Clear();
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisuals.Create", RuleLog.StatusSeconds,
                $"AttachVisuals.Create: returns {model.Parts.Count} part(s), valid {model.Valid} - " +
                $"prefab={prefab.name}");
        }

        return model;
    }

    /// <summary>Every renderer of LOD1 and lower is skipped, unless LOD0 uses it too.</summary>
    private static void SkipLowerLods(LOD[] lods, HashSet<Renderer> skip, Dictionary<Renderer, string> lodInfo)
    {
        for (int i = 1; i < lods.Length; i++)
        {
            foreach (Renderer r in lods[i].renderers ?? new Renderer[0])
            {
                if (r != null)
                {
                    skip.Add(r);
                    lodInfo[r] = $"LOD{i} (skipped)";
                }
            }
        }

        if (lods.Length > 0)
        {
            foreach (Renderer r in lods[0].renderers ?? new Renderer[0])
            {
                if (r != null)
                {
                    skip.Remove(r);
                    lodInfo[r] = "LOD0 (kept)";
                }
            }
        }

        ModLog.Verbose($"AttachVisuals.SkipLowerLods: {skip.Count} renderer(s) skipped of {lods.Length} LOD level(s)");
    }

    /// <summary>
    ///     Plants and bushes (anything pickable or plantable) keep switched-off child objects for their other states
    ///     (picked, growth stages): only what is switched on shows the plant as it stands, so that comes first. Then
    ///     1st pass ignores "attach*" children (the model shown while the item is equipped, which would double the
    ///     dropped model); 2nd pass takes everything; 3rd pass uses skinned meshes as a last resort.
    /// </summary>
    private static bool CollectModel(AttachVisualModel model, GameObject prefab, Transform root,
        HashSet<Renderer> skip)
    {
        bool plantLike = prefab.GetComponentInChildren<Pickable>(true) != null || prefab.GetComponent<Plant>() != null;
        bool found = plantLike && Collect(model, root, skip, false, false, true);
        found = found || Collect(model, root, skip, false, false) || Collect(model, root, skip, true, false) ||
                Collect(model, root, skip, true, true);
        ModLog.Verbose($"AttachVisuals.CollectModel: returns {found} - prefab={prefab.name}, plant-like {plantLike}, " +
                       $"{model.Parts.Count} part(s)");
        return found;
    }

    /// <summary>The model's box: every corner of every part's mesh box, in the prefab's space.</summary>
    private static void MeasureBounds(AttachVisualModel model)
    {
        bool any = false;
        foreach (AttachVisualPart part in model.Parts)
        {
            Bounds mb = part.Mesh.bounds;
            for (int i = 0; i < BoxCorners; i++)
            {
                Vector3 p = part.Local.MultiplyPoint3x4(Corner(mb, i));
                if (!any)
                {
                    model.Bounds = new Bounds(p, Vector3.zero);
                    any = true;
                }
                else
                {
                    model.Bounds.Encapsulate(p);
                }
            }
        }

        ModLog.Verbose($"AttachVisuals.MeasureBounds: {model.Parts.Count} part(s), box {model.Bounds.size:F3} m");
    }

    /// <summary>
    ///     Corner <paramref name="i" /> (0..7) of the box: bit 0 = x, bit 1 = y, bit 2 = z on the plus side.
    /// </summary>
    internal static Vector3 Corner(Bounds box, int i)
    {
        var sign = new Vector3(Side(i, 1), Side(i, 2), Side(i, 4));
        Vector3 corner = box.center + Vector3.Scale(box.extents, sign);
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisuals.Corner", RuleLog.StatusSeconds,
                $"AttachVisuals.Corner: returns {corner} - corner {i}");
        }

        return corner;
    }

    /// <summary>+1 when the bit is set in <paramref name="i" />, -1 when not.</summary>
    private static float Side(int i, int bit)
    {
        float side = (i & bit) == 0 ? -1f : 1f;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisuals.Side", RuleLog.StatusSeconds,
                $"AttachVisuals.Side: returns {side} - corner {i}, bit {bit}");
        }

        return side;
    }

    /// <summary>
    ///     The renderer's mesh for the diagnostics, adding why there is none to <paramref name="reasons" />.
    /// </summary>
    private static Mesh DiagnoseMesh(Renderer r, List<string> reasons)
    {
        Mesh mesh = null;
        string problem = null;
        if (r is MeshRenderer)
        {
            MeshFilter filter = r.GetComponent<MeshFilter>();
            mesh = filter != null ? filter.sharedMesh : null;
            problem = filter == null ? "MeshRenderer-without-MeshFilter" : "MeshFilter.sharedMesh-null";
        }
        else if (r is SkinnedMeshRenderer skinned)
        {
            mesh = skinned.sharedMesh;
            problem = "SkinnedMeshRenderer.sharedMesh-null";
        }
        else
        {
            problem = "renderer-type-not-supported-by-collector";
        }

        if (mesh == null)
        {
            reasons.Add(problem);
        }

        ModLog.Verbose($"AttachVisuals.DiagnoseMesh: returns {(mesh != null ? mesh.name : "null")} - {r.name}");
        return mesh;
    }

    private static void LogModelDiagnostics(GameObject prefab, Transform root, HashSet<Renderer> skip,
        LODGroup lodGroup, Dictionary<Renderer, string> lodInfo)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        ModLog.Warn(
            $"[ModelDiag] {prefab.name}: INVALID physical model; renderer count={renderers.Length}, " +
            $"LODGroup={(lodGroup != null ? "yes" : "no")}, skippedByLOD={skip.Count}");

        foreach (Renderer r in renderers)
        {
            if (r == null)
            {
                continue;
            }

            string path = GetTransformPath(r.transform, root);
            List<string> reasons = RejectReasons(r, root, skip, lodInfo);
            Mesh mesh = DiagnoseMesh(r, reasons);
            Material[] materials = r.sharedMaterials;
            if (materials == null || materials.Length == 0)
            {
                reasons.Add("no-materials");
            }

            string state = reasons.Count == 0 ? "WOULD-BE-ACCEPTED" : string.Join(", ", reasons);
            ModLog.Warn(
                $"[ModelDiag] {prefab.name}: {path} [{r.GetType().Name}] enabled={r.enabled} " +
                $"active={r.gameObject.activeSelf} mesh={(mesh != null ? mesh.name : "<null>")} " +
                $"materials={(materials == null ? "<null>" : materials.Length.ToString())} => {state}");
        }

        ModLog.Warn(
            $"[ModelDiag] {prefab.name}: If no renderer is marked WOULD-BE-ACCEPTED, the reasons above explain the " +
            $"exclusion. Skinned meshes are only accepted in the final collector pass.");
    }

    /// <summary>
    ///     Why the collector would skip <paramref name="r" /> (LOD, switched off, shadow only, attach child).
    /// </summary>
    private static List<string> RejectReasons(Renderer r, Transform root, HashSet<Renderer> skip,
        Dictionary<Renderer, string> lodInfo)
    {
        var reasons = new List<string>();
        if (skip.Contains(r))
        {
            reasons.Add(lodInfo.TryGetValue(r, out string lod) ? lod : "LOD-skipped");
        }

        if (!r.enabled)
        {
            reasons.Add("renderer-disabled");
        }

        if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
        {
            reasons.Add("shadows-only");
        }

        if (UnderAttach(r.transform, root))
        {
            reasons.Add("under-attach");
        }

        ModLog.Verbose($"AttachVisuals.RejectReasons: returns {reasons.Count} reason(s) - {r.name}");
        return reasons;
    }

    private static string GetTransformPath(Transform t, Transform root)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisuals.GetTransformPath", RuleLog.StatusSeconds,
                $"AttachVisuals.GetTransformPath(t={t}, root={root})");
        }

        var parts = new List<string>();
        for (Transform p = t; p != null; p = p.parent)
        {
            parts.Add(p.name);
            if (p == root)
            {
                break;
            }
        }

        parts.Reverse();
        {
            string returnedAt181 = string.Join("/", parts);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisuals.GetTransformPath:181", RuleLog.StatusSeconds,
                    $"AttachVisuals.GetTransformPath: returns {returnedAt181} (line 181)");
            }

            return returnedAt181;
        }
    }

    private static bool Collect(AttachVisualModel model, Transform root, HashSet<Renderer> skip, bool allowAttach,
        bool allowSkinned,
        bool activeOnly = false)
    {
        model.Parts.Clear();
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = Shown(r, root, skip, allowAttach, activeOnly) ? MeshOf(r, allowSkinned) : null;
            Material[] materials = mesh != null ? r.sharedMaterials : null;
            if (materials != null && materials.Length > 0)
            {
                model.Parts.Add(new AttachVisualPart
                {
                    Mesh = mesh,
                    Materials = materials,
                    Local = RelativeMatrix(r.transform, root)
                });
            }
        }

        bool found = model.Parts.Count > 0;
        ModLog.Verbose($"AttachVisuals.Collect: returns {found} - {model.Parts.Count} part(s), attach {allowAttach}, " +
                       $"skinned {allowSkinned}, active only {activeOnly}");
        return found;
    }

    /// <summary>
    ///     The renderer draws the item as it lies in the world: not a skipped LOD, enabled, switched on (when asked),
    ///     not a shadow-only helper, not under an "attach*" child (unless allowed).
    /// </summary>
    private static bool Shown(Renderer r, Transform root, HashSet<Renderer> skip, bool allowAttach, bool activeOnly)
    {
        bool drawn = !skip.Contains(r) && r.enabled && r.shadowCastingMode != ShadowCastingMode.ShadowsOnly;
        bool switchedOn = !activeOnly || SwitchedOn(r.transform, root);
        bool placed = allowAttach || !UnderAttach(r.transform, root);
        bool shown = drawn && switchedOn && placed;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisuals.Shown", RuleLog.StatusSeconds,
                $"AttachVisuals.Shown: returns {shown} - {r.name}");
        }

        return shown;
    }

    /// <summary>The mesh of a mesh renderer, or of a skinned one when allowed; null otherwise.</summary>
    private static Mesh MeshOf(Renderer r, bool allowSkinned)
    {
        Mesh mesh = null;
        if (r is MeshRenderer)
        {
            MeshFilter filter = r.GetComponent<MeshFilter>();
            mesh = filter != null ? filter.sharedMesh : null;
        }
        else if (allowSkinned && r is SkinnedMeshRenderer skinned)
        {
            mesh = skinned.sharedMesh;
        }
        else
        {
            // a skinned mesh before the last pass, or a renderer type the collector does not use: no mesh
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisuals.MeshOf", RuleLog.StatusSeconds,
                $"AttachVisuals.MeshOf: returns {mesh} - {r.name}");
        }

        return mesh;
    }

    /// <summary>
    ///     True when the object and every parent up to the prefab root are switched on (as stored in the prefab).
    /// </summary>
    private static bool SwitchedOn(Transform t, Transform root)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"AttachVisuals.SwitchedOn(t={t}, root={root})");
        }

        for (Transform p = t; p != null; p = p.parent)
        {
            if (!p.gameObject.activeSelf)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"AttachVisuals.SwitchedOn: returns false (line 228) - inputs (t={t}, root={root})");
                }

                return false;
            }

            if (p == root)
            {
                break;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"AttachVisuals.SwitchedOn: returns true (line 231) - inputs (t={t}, root={root})");
            }

            return true;
        }
    }

    private static bool UnderAttach(Transform t, Transform root)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisuals.UnderAttach", RuleLog.StatusSeconds,
                $"AttachVisuals.UnderAttach(t={t}, root={root})");
        }

        for (Transform p = t; p != null && p != root; p = p.parent)
        {
            if (p.name.StartsWith("attach", StringComparison.OrdinalIgnoreCase))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachVisuals.UnderAttach:238", RuleLog.StatusSeconds,
                        $"AttachVisuals.UnderAttach: returns true (line 238) - inputs (t={t}, root={root})");
                }

                return true;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisuals.UnderAttach:239", RuleLog.StatusSeconds,
                    $"AttachVisuals.UnderAttach: returns false (line 239) - inputs (t={t}, root={root})");
            }

            return false;
        }
    }

    private static Matrix4x4 RelativeMatrix(Transform t, Transform root)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"AttachVisuals.RelativeMatrix(t={t}, root={root})");
        }

        Matrix4x4 m = Matrix4x4.identity;
        for (Transform p = t; p != null && p != root; p = p.parent)
        {
            m = Matrix4x4.TRS(p.localPosition, p.localRotation, p.localScale) * m;
        }

        {
            Matrix4x4 returnedAt248 = m;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"AttachVisuals.RelativeMatrix: returns {returnedAt248} (line 248)");
            }

            return returnedAt248;
        }
    }

    /// <summary>
    ///     Puts a transform's local position, rotation and scale to those of a matrix. Unlike Matrix4x4.lossyScale
    ///     (never negative) this keeps a mirrored part mirrored: when the matrix flips handedness, one axis gets a
    ///     negative scale and the rotation is taken from the remaining right-handed axes.
    /// </summary>
    private static void ApplyMatrix(Transform t, Matrix4x4 m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisuals.ApplyMatrix", RuleLog.StatusSeconds,
                $"AttachVisuals.ApplyMatrix(t={t}, m={m})");
        }

        t.localPosition = new Vector3(m.m03, m.m13, m.m23);

        var x = (Vector3)m.GetColumn(0);
        var y = (Vector3)m.GetColumn(1);
        var z = (Vector3)m.GetColumn(2);
        float sx = x.magnitude;
        float sy = y.magnitude;
        float sz = z.magnitude;

        if (sx < MinAxisScale || sy < MinAxisScale || sz < MinAxisScale)
        {
            // a flattened part has no usable axes: keep what the matrix can still say
            t.localRotation = m.rotation;
            t.localScale = m.lossyScale;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachVisuals.ApplyMatrix:273", RuleLog.StatusSeconds,
                        $"AttachVisuals.ApplyMatrix: returns (line 273) - inputs (t={t}, m={m})");
                }

                return;
            }
        }

        if (Vector3.Dot(Vector3.Cross(x, y), z) < 0f)
        {
            sx = -sx; // negative determinant: the part is mirrored
        }

        // with the sign folded into x, the three axes are a right-handed set again
        t.localRotation = Quaternion.LookRotation(z / sz, y / sy);
        t.localScale = new Vector3(sx, sy, sz);
    }

    // ------------------------------------------------------------------------------------------------ Building the
    // visible copy ------------------------------------------------------------------------------------------------

    /// <summary>
    ///     Creates "holder" (placed / rotated / scaled by the caller) with the model inside, centred on the holder's
    ///     origin so rotating and scaling happen around the middle of the item.
    /// </summary>
    internal static Transform Build(AttachVisualModel model, string name, Transform parent, int layer)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisuals.Build", RuleLog.StatusSeconds,
                $"AttachVisuals.Build(model={model}, name={name}, parent={parent}, layer={layer})");
        }

        var holder = new GameObject("Attach_" + name);
        holder.layer = layer;
        holder.transform.SetParent(parent, false);

        var visual = new GameObject("Visual");
        visual.layer = layer;
        visual.transform.SetParent(holder.transform, false);
        visual.transform.localPosition = -model.Bounds.center;

        foreach (AttachVisualPart part in model.Parts)
        {
            var go = new GameObject("AttachVisualPart");
            go.layer = layer;
            go.transform.SetParent(visual.transform, false);

            ApplyMatrix(go.transform, part.Local);

            go.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = part.Materials;
        }

        {
            Transform returnedAt314 = holder.transform;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisuals.Build:314", RuleLog.StatusSeconds,
                    $"AttachVisuals.Build: returns {returnedAt314} (line 314)");
            }

            return returnedAt314;
        }
    }
}
