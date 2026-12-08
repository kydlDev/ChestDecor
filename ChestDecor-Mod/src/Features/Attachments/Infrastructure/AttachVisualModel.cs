// AttachVisualModel.cs - bounds of the model's geometry around the holder's position (the model's centre) once the ...

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

internal sealed class AttachVisualModel
{
    // Meshes with more vertices than this are measured by their bounding box instead of vertex by vertex.
    private const int MaxMeshVertices = 60000;

    internal readonly List<AttachVisualPart> Parts = new();
    internal Bounds Bounds; // in prefab-root space
    private Bounds _extent;
    private Quaternion _extentRotation;
    private float _extentScale;

    // The last extent that was measured, and the turn and size it was measured for. Dragging a position slider asks
    // again and again for the same turn and size, so the (long) walk over the outline points is only repeated when one
    // of them really changed.
    private bool _hasExtent;

    // Points that outline the model, in holder space (the model centred on Bounds.center, before the holder's rotation
    // and scale). Built the first time an extent is asked for: the catalog reads the model of every candidate, but only
    // attached items need this.
    private Vector3[] _outline;
    internal bool Valid => Parts.Count > 0;

    private static bool SameTurn(Quaternion a, Quaternion b)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisualModel.SameTurn", RuleLog.StatusSeconds,
                $"AttachVisualModel.SameTurn(a={a}, b={b})");
        }

        {
            bool returnedAt34 = Mathf.Approximately(a.x, b.x) && Mathf.Approximately(a.y, b.y) &&
                                Mathf.Approximately(a.z, b.z) && Mathf.Approximately(a.w, b.w);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisualModel.SameTurn:34", RuleLog.StatusSeconds,
                    $"AttachVisualModel.SameTurn: returns {returnedAt34} (line 34)");
            }

            return returnedAt34;
        }
    }

    /// <summary>
    ///     Bounds of the model's geometry around the holder's position (the model's centre) once the holder is turned
    ///     by <paramref name="rotation" /> and scaled by <paramref name="scale" />, measured along the axes of the
    ///     space the holder sits in (the chest's axes). Not necessarily centred on zero: after a rotation, an item can
    ///     reach further to one side of its position than to the other.
    /// </summary>
    internal Bounds ExtentAround(Quaternion rotation, float scale)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisualModel.ExtentAround", RuleLog.StatusSeconds,
                $"AttachVisualModel.ExtentAround(rotation={rotation}, scale={scale})");
        }

        Vector3[] points = _outline ??= BuildOutline();
        if (points.Length == 0)
        {
            var returnedAt47 = new Bounds(Vector3.zero, Vector3.zero);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisualModel.ExtentAround:47", RuleLog.StatusSeconds,
                    $"AttachVisualModel.ExtentAround: returns {returnedAt47} (line 47)");
            }

            return returnedAt47;
        }

        // (nearly) exact comparison on purpose: a visibly different turn would move an edge by a few millimetres
        if (_hasExtent && Mathf.Approximately(_extentScale, scale) && SameTurn(_extentRotation, rotation))
        {
            Bounds returnedAt51 = _extent;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisualModel.ExtentAround:51", RuleLog.StatusSeconds,
                    $"AttachVisualModel.ExtentAround: returns {returnedAt51} (line 51)");
            }

            return returnedAt51;
        }

        var m = Matrix4x4.Rotate(rotation);
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

        for (int i = 0; i < points.Length; i++)
        {
            Vector3 p = points[i];
            float x = (m.m00 * p.x + m.m01 * p.y + m.m02 * p.z) * scale;
            float y = (m.m10 * p.x + m.m11 * p.y + m.m12 * p.z) * scale;
            float z = (m.m20 * p.x + m.m21 * p.y + m.m22 * p.z) * scale;

            if (x < min.x)
            {
                min.x = x;
            }

            if (y < min.y)
            {
                min.y = y;
            }

            if (z < min.z)
            {
                min.z = z;
            }

            if (x > max.x)
            {
                max.x = x;
            }

            if (y > max.y)
            {
                max.y = y;
            }

            if (z > max.z)
            {
                max.z = z;
            }
        }

        var result = new Bounds();
        result.SetMinMax(min, max);

        _extentRotation = rotation;
        _extentScale = scale;
        _extent = result;
        _hasExtent = true;
        {
            Bounds returnedAt79 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisualModel.ExtentAround:79", RuleLog.StatusSeconds,
                    $"AttachVisualModel.ExtentAround: returns {returnedAt79} (line 79)");
            }

            return returnedAt79;
        }
    }

    private Vector3[] BuildOutline()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisualModel.BuildOutline", RuleLog.StatusSeconds,
                $"AttachVisualModel.BuildOutline: bounds centre={Bounds.center}, size={Bounds.size}");
        }

        var list = new List<Vector3>();
        var seen = new HashSet<Vector3>(); // exact duplicates (UV seams, hard edges) can't change an extent
        Vector3 centre = Bounds.center;

        foreach (AttachVisualPart part in Parts)
        {
            Mesh mesh = part.Mesh;
            if (mesh == null)
            {
                continue;
            }

            // The real vertices when Unity lets us read them: a tilted round item then really ends where its surface
            // ends. Otherwise the corners of the mesh's bounding box (never too small).
            Vector3[] vertices = null;
            try
            {
                if (mesh.isReadable && mesh.vertexCount > 0 && mesh.vertexCount <= MaxMeshVertices)
                {
                    vertices = mesh.vertices;
                }
            }
            catch (Exception ex)
            {
                ModLog.Verbose(
                    $"AttachVisualModel: {ex.GetType().FullName}: {ex.Message} while reading the mesh vertices - " +
                    $"using the bounding box instead");
                vertices = null;
            }

            if (vertices != null && vertices.Length > 0)
            {
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 point = part.Local.MultiplyPoint3x4(vertices[i]) - centre;
                    if (seen.Add(point))
                    {
                        list.Add(point);
                    }
                }
            }
            else
            {
                Bounds mb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    list.Add(part.Local.MultiplyPoint3x4(corner) - centre);
                }
            }
        }

        {
            Vector3[] returnedAt126 = list.ToArray();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisualModel.BuildOutline:126", RuleLog.StatusSeconds,
                    $"AttachVisualModel.BuildOutline: returns {returnedAt126} (line 126)");
            }

            return returnedAt126;
        }
    }
}
