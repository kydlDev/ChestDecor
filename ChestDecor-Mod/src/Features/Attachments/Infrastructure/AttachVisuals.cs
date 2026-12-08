// AttachVisuals.cs - creates the visible model of an attached item

using System;
using System.Collections.Generic;
using ChestDecor.Configuration;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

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
    internal const float MinAxisScale = 1e-6f; // a flattened axis: the matrix cannot be inverted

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
                AttachVisualDiagnostics.LogModelDiagnostics(prefab, root, skip, lodGroup, lodInfo);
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
        bool found = plantLike && AttachVisualWalk.Collect(model, root, skip, false, false, true);
        found = found || AttachVisualWalk.Collect(model, root, skip, false, false) ||
                AttachVisualWalk.Collect(model, root, skip, true, false) ||
                AttachVisualWalk.Collect(model, root, skip, true, true);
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

            AttachVisualWalk.ApplyMatrix(go.transform, part.Local);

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
