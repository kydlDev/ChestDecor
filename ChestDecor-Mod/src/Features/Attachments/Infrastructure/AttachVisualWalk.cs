// AttachVisualWalk.cs - Walks a prefab for the renderers that belong to its visible model.

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Walks a prefab for the renderers that belong to its visible model.
/// </summary>
internal static class AttachVisualWalk
{
    internal static bool Collect(AttachVisualModel model, Transform root, HashSet<Renderer> skip, bool allowAttach,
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
        ModLog.Verbose(
            $"AttachVisualWalk.Collect: returns {found} - {model.Parts.Count} part(s), attach {allowAttach}, " +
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
            ModLog.Every("AttachVisualWalk.Shown", RuleLog.StatusSeconds,
                $"AttachVisualWalk.Shown: returns {shown} - {r.name}");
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
            ModLog.Every("AttachVisualWalk.MeshOf", RuleLog.StatusSeconds,
                $"AttachVisualWalk.MeshOf: returns {mesh} - {r.name}");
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
            ModLog.Verbose($"AttachVisualWalk.SwitchedOn(t={t}, root={root})");
        }

        for (Transform p = t; p != null; p = p.parent)
        {
            if (!p.gameObject.activeSelf)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose(
                        $"AttachVisualWalk.SwitchedOn: returns false (line 228) - inputs (t={t}, root={root})");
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
                ModLog.Verbose($"AttachVisualWalk.SwitchedOn: returns true (line 231) - inputs (t={t}, root={root})");
            }

            return true;
        }
    }

    internal static bool UnderAttach(Transform t, Transform root)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisualWalk.UnderAttach", RuleLog.StatusSeconds,
                $"AttachVisualWalk.UnderAttach(t={t}, root={root})");
        }

        for (Transform p = t; p != null && p != root; p = p.parent)
        {
            if (p.name.StartsWith("attach", StringComparison.OrdinalIgnoreCase))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachVisualWalk.UnderAttach:238", RuleLog.StatusSeconds,
                        $"AttachVisualWalk.UnderAttach: returns true (line 238) - inputs (t={t}, root={root})");
                }

                return true;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisualWalk.UnderAttach:239", RuleLog.StatusSeconds,
                    $"AttachVisualWalk.UnderAttach: returns false (line 239) - inputs (t={t}, root={root})");
            }

            return false;
        }
    }

    private static Matrix4x4 RelativeMatrix(Transform t, Transform root)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"AttachVisualWalk.RelativeMatrix(t={t}, root={root})");
        }

        Matrix4x4 m = Matrix4x4.identity;
        for (Transform p = t; p != null && p != root; p = p.parent)
        {
            m = Matrix4x4.TRS(p.localPosition, p.localRotation, p.localScale) * m;
        }

        {
            Matrix4x4 relativeMatrix = m;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"AttachVisualWalk.RelativeMatrix: returns {relativeMatrix} (line 248)");
            }

            return relativeMatrix;
        }
    }

    /// <summary>
    ///     Puts a transform's local position, rotation and scale to those of a matrix. Unlike Matrix4x4.lossyScale
    ///     (never negative) this keeps a mirrored part mirrored: when the matrix flips handedness, one axis gets a
    ///     negative scale and the rotation is taken from the remaining right-handed axes.
    /// </summary>
    internal static void ApplyMatrix(Transform t, Matrix4x4 m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisualWalk.ApplyMatrix", RuleLog.StatusSeconds,
                $"AttachVisualWalk.ApplyMatrix(t={t}, m={m})");
        }

        t.localPosition = new Vector3(m.m03, m.m13, m.m23);

        var x = (Vector3)m.GetColumn(0);
        var y = (Vector3)m.GetColumn(1);
        var z = (Vector3)m.GetColumn(2);
        float sx = x.magnitude;
        float sy = y.magnitude;
        float sz = z.magnitude;

        if (sx < AttachVisuals.MinAxisScale || sy < AttachVisuals.MinAxisScale || sz < AttachVisuals.MinAxisScale)
        {
            // a flattened part has no usable axes: keep what the matrix can still say
            t.localRotation = m.rotation;
            t.localScale = m.lossyScale;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachVisualWalk.ApplyMatrix:273", RuleLog.StatusSeconds,
                        $"AttachVisualWalk.ApplyMatrix: returns (line 273) - inputs (t={t}, m={m})");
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
}
