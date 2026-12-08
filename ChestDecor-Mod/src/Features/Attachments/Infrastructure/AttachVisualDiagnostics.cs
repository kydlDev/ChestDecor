// AttachVisualDiagnostics.cs - Logs why a prefab model has no (or few) meshes: rejected renderers and their paths.

using System.Collections.Generic;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Logs why a prefab model has no (or few) meshes: rejected renderers and their paths.
/// </summary>
internal static class AttachVisualDiagnostics
{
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

        ModLog.Verbose(
            $"AttachVisualDiagnostics.DiagnoseMesh: returns {(mesh != null ? mesh.name : "null")} - {r.name}");
        return mesh;
    }

    internal static void LogModelDiagnostics(GameObject prefab, Transform root, HashSet<Renderer> skip,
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

        if (AttachVisualWalk.UnderAttach(r.transform, root))
        {
            reasons.Add("under-attach");
        }

        ModLog.Verbose($"AttachVisualDiagnostics.RejectReasons: returns {reasons.Count} reason(s) - {r.name}");
        return reasons;
    }

    private static string GetTransformPath(Transform t, Transform root)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisualDiagnostics.GetTransformPath", RuleLog.StatusSeconds,
                $"AttachVisualDiagnostics.GetTransformPath(t={t}, root={root})");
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
                ModLog.Every("AttachVisualDiagnostics.GetTransformPath:181", RuleLog.StatusSeconds,
                    $"AttachVisualDiagnostics.GetTransformPath: returns {returnedAt181} (line 181)");
            }

            return returnedAt181;
        }
    }
}
