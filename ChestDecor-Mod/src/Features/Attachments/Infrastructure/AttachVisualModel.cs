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
            bool approximately = Mathf.Approximately(a.x, b.x) && Mathf.Approximately(a.y, b.y) &&
                                 Mathf.Approximately(a.z, b.z) && Mathf.Approximately(a.w, b.w);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisualModel.SameTurn:34", RuleLog.StatusSeconds,
                    $"AttachVisualModel.SameTurn: returns {approximately} (line 34)");
            }

            return approximately;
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
            var extentAround = new Bounds(Vector3.zero, Vector3.zero);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisualModel.ExtentAround:47", RuleLog.StatusSeconds,
                    $"AttachVisualModel.ExtentAround: returns {extentAround} (line 47)");
            }

            return extentAround;
        }

        // (nearly) exact comparison on purpose: a visibly different turn would move an edge by a few millimetres
        if (IsCached(rotation, scale))
        {
            Bounds extentAroundResult = _extent;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisualModel.ExtentAround:51", RuleLog.StatusSeconds,
                    $"AttachVisualModel.ExtentAround: returns {extentAroundResult} (line 51)");
            }

            return extentAroundResult;
        }

        var m = Matrix4x4.Rotate(rotation);
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);

        for (int i = 0; i < points.Length; i++)
        {
            Vector3 p = points[i];
            var turned = new Vector3((m.m00 * p.x + m.m01 * p.y + m.m02 * p.z) * scale,
                (m.m10 * p.x + m.m11 * p.y + m.m12 * p.z) * scale,
                (m.m20 * p.x + m.m21 * p.y + m.m22 * p.z) * scale);
            min = Vector3.Min(min, turned);
            max = Vector3.Max(max, turned);
        }

        var result = new Bounds();
        result.SetMinMax(min, max);

        _extentRotation = rotation;
        _extentScale = scale;
        _extent = result;
        _hasExtent = true;
        {
            Bounds resultResult = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisualModel.ExtentAround:79", RuleLog.StatusSeconds,
                    $"AttachVisualModel.ExtentAround: returns {resultResult} (line 79)");
            }

            return resultResult;
        }
    }

    /// <summary>True when the last measured extent was for this turn and size.</summary>
    private bool IsCached(Quaternion rotation, float scale)
    {
        bool sameSize = _hasExtent && Mathf.Approximately(_extentScale, scale);
        bool cached = sameSize && SameTurn(_extentRotation, rotation);
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisualModel.IsCached", RuleLog.StatusSeconds,
                $"AttachVisualModel.IsCached: returns {cached} - scale {scale}");
        }

        return cached;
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
            if (part.Mesh != null)
            {
                AddOutline(part, centre, list, seen);
            }
        }

        {
            Vector3[] toArray = list.ToArray();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachVisualModel.BuildOutline:126", RuleLog.StatusSeconds,
                    $"AttachVisualModel.BuildOutline: returns {toArray} (line 126)");
            }

            return toArray;
        }
    }

    /// <summary>
    ///     Adds one part's outline points. The real vertices when Unity lets us read them: a tilted round item then
    ///     really ends where its surface ends. Otherwise the corners of the mesh's bounding box (never too small).
    /// </summary>
    private static void AddOutline(AttachVisualPart part, Vector3 centre, List<Vector3> list, HashSet<Vector3> seen)
    {
        Vector3[] vertices = ReadableVertices(part.Mesh);
        if (vertices.Length > 0)
        {
            foreach (Vector3 v in vertices)
            {
                Vector3 point = part.Local.MultiplyPoint3x4(v) - centre;
                if (seen.Add(point))
                {
                    list.Add(point);
                }
            }
        }
        else
        {
            for (int i = 0; i < AttachVisuals.BoxCorners; i++)
            {
                list.Add(part.Local.MultiplyPoint3x4(AttachVisuals.Corner(part.Mesh.bounds, i)) - centre);
            }
        }

        ModLog.Verbose($"AttachVisualModel.AddOutline: {part.Mesh.name}, {vertices.Length} vertices, {list.Count} " +
                       $"point(s) so far");
    }

    /// <summary>The mesh's vertices, or none when Unity won't let us read them or there are too many.</summary>
    private static Vector3[] ReadableVertices(Mesh mesh)
    {
        Vector3[] vertices = Array.Empty<Vector3>();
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
                $"AttachVisualModel: {ex.GetType().FullName}: {ex.Message} while reading the mesh vertices - using " +
                $"the bounding box instead");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachVisualModel.ReadableVertices", RuleLog.StatusSeconds,
                $"AttachVisualModel.ReadableVertices: returns {vertices.Length} vertices - {mesh.name}");
        }

        return vertices;
    }
}
