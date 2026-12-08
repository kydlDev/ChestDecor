// GeometryParts.cs - chests whose decorations share the body's texture get them as an own colour part (mesh split)

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using ChestDecor.Features.Colours.Domain;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChestDecor.Features.Colours.Infrastructure;

/// <summary>
///     Some chests carry decorations that use the same texture pixels as the body (the Grausten chest's five skulls:
///     one on the lid, four on the base corners; user 2026-12-08: "change the skull color independently from the chest
///     base color"). The texture split (ZoneMap) cannot see them, the mesh can: they are separate small pieces. For the
///     materials listed here, each renderer's mesh is split into two submeshes (body, decorations) and the decorations
///     get a copy of the material with its own name, so the part scan lists them as their own part and the painter
///     colours them on their own. The split mesh and the material copy are made once per source and shared by every
///     chest of that kind.
/// </summary>
internal static class GeometryParts
{
    private const float MaxDiagonalShare = 0.35f; // a skull is about a quarter of the chest's size, the emblem half

    private const string PartSuffix = " decor";
    private const int TriangleCorners = 3;
    private const int LastCorner = TriangleCorners - 1;
    private const int BodySubMesh = 0;
    private const int DecorSubMesh = 1;

    /// <summary>Material key (ChestPartScanner.KeyOf) -> the shown name of its decoration part.</summary>
    private static readonly Dictionary<string, string> Parts = new(StringComparer.Ordinal)
    {
        { "graustenchest_mat", "Skulls" }
    };

    private static readonly Dictionary<int, Mesh> SplitMeshes = new();
    private static readonly Dictionary<int, Material> PartMaterials = new();
    private static readonly HashSet<int> Unsplittable = new();

    /// <summary>The shown name when <paramref name="m" /> is a decoration material made here, else null.</summary>
    internal static string PartName(Material m)
    {
        string name = null;
        if (m != null)
        {
            string key = ChestPartScanner.KeyOf(m);
            foreach (KeyValuePair<string, string> p in Parts)
            {
                if (key == p.Key + PartSuffix)
                {
                    name = p.Value;
                }
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("GeometryParts.PartName", RuleLog.StatusSeconds,
                $"GeometryParts.PartName: returns {name ?? "<none>"} - material={m}");
        }

        return name;
    }

    /// <summary>
    ///     Splits the renderer when its only material is listed. Expected outcome: returns whether the renderer now has
    ///     the decoration part (already split before counts too).
    /// </summary>
    internal static bool Apply(Renderer r)
    {
        MeshFilter filter = r as MeshRenderer != null ? r.GetComponent<MeshFilter>() : null;
        Material[] mats = r.sharedMaterials;
        if (!CanSplit(filter, mats))
        {
            bool already = mats.Length == 2 && PartName(mats[1]) != null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("GeometryParts.Apply", RuleLog.StatusSeconds,
                    $"GeometryParts.Apply: returns {already} - '{r.name}' not listed or already split");
            }

            return already;
        }

        Mesh split = SplitOf(filter.sharedMesh);
        if (split == null)
        {
            ModLog.Verbose($"GeometryParts.Apply: returns false - the mesh of '{r.name}' has no decoration pieces");
            return false;
        }

        filter.sharedMesh = split;
        r.sharedMaterials = new[] { mats[0], PartMaterialOf(mats[0]) };
        ModLog.Verbose($"GeometryParts.Apply: returns true - '{r.name}' split, mesh '{split.name}'");
        return true;
    }

    /// <summary>The two-submesh copy of <paramref name="source" />, or null when it has no small pieces.</summary>
    /// <summary>Whether the renderer has a mesh and exactly one listed material.</summary>
    private static bool CanSplit(MeshFilter filter, Material[] mats)
    {
        bool hasMesh = filter != null && filter.sharedMesh != null;
        bool oneMaterial = mats.Length == 1 && mats[0] != null;
        bool listed = hasMesh && oneMaterial && Parts.ContainsKey(ChestPartScanner.KeyOf(mats[0]));
        if (RuleLog.IsOn())
        {
            ModLog.Every("GeometryParts.CanSplit", RuleLog.StatusSeconds,
                $"GeometryParts.CanSplit: returns {listed} - mesh {hasMesh}, one material {oneMaterial}");
        }

        return listed;
    }

    private static Mesh SplitOf(Mesh source)
    {
        int id = source.GetInstanceID();
        if (SplitMeshes.TryGetValue(id, out Mesh known) || Unsplittable.Contains(id))
        {
            ModLog.Verbose($"GeometryParts.SplitOf: returns the cached result ({known != null}) for '{source.name}'");
            return known;
        }

        Mesh split = null;
        try
        {
            split = Build(source);
        }
        catch (UnityException ex)
        {
            ModLog.Warn($"GeometryParts.SplitOf: {ex.GetType().FullName}: {ex.Message} while reading mesh " +
                        $"'{source.name}' (readable {source.isReadable}) - the chest keeps one part");
        }

        if (split == null)
        {
            Unsplittable.Add(id);
        }
        else
        {
            SplitMeshes[id] = split;
        }

        ModLog.Verbose($"GeometryParts.SplitOf: returns {(split != null ? split.name : "<none>")} for '{source.name}'");
        return split;
    }

    /// <summary>Reads the mesh, asks MeshIslands which triangles are decoration, builds the two-submesh copy.</summary>
    private static Mesh Build(Mesh source)
    {
        if (!source.isReadable || source.subMeshCount != 1)
        {
            ModLog.Verbose($"GeometryParts.Build: returns null - '{source.name}' readable {source.isReadable}, " +
                           $"submeshes {source.subMeshCount}");
            return null;
        }

        Vector3[] v = source.vertices;
        int[] tris = source.triangles;
        float[] x = new float[v.Length], y = new float[v.Length], z = new float[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            x[i] = v[i].x;
            y[i] = v[i].y;
            z[i] = v[i].z;
        }

        bool[] small = MeshIslands.SmallIslandTriangles(x, y, z, tris, MaxDiagonalShare);
        var body = new List<int>(tris.Length);
        var decor = new List<int>();
        for (int t = 0; t < small.Length; t++)
        {
            List<int> to = small[t] ? decor : body;
            to.Add(tris[t * TriangleCorners]);
            to.Add(tris[t * TriangleCorners + 1]);
            to.Add(tris[t * TriangleCorners + LastCorner]);
        }

        if (decor.Count == 0 || body.Count == 0)
        {
            ModLog.Verbose($"GeometryParts.Build: returns null - '{source.name}' body " +
                           $"{body.Count / TriangleCorners}, decoration {decor.Count / TriangleCorners} triangle(s)");
            return null;
        }

        Mesh split = Object.Instantiate(source);
        split.name = source.name + PartSuffix;
        split.subMeshCount = DecorSubMesh + 1;
        split.SetTriangles(body, BodySubMesh);
        split.SetTriangles(decor, DecorSubMesh);
        ModLog.Info($"Chest parts: mesh '{source.name}' split into body ({body.Count / TriangleCorners} " +
                    $"triangles) and decoration ({decor.Count / TriangleCorners} triangles)");
        return split;
    }

    /// <summary>The decoration copy of <paramref name="source" /> (same shader and textures, its own name).</summary>
    private static Material PartMaterialOf(Material source)
    {
        int id = source.GetInstanceID();
        if (!PartMaterials.TryGetValue(id, out Material copy))
        {
            copy = new Material(source) { name = ChestPartScanner.StripInstance(source.name) + PartSuffix };
            PartMaterials[id] = copy;
        }

        ModLog.Verbose($"GeometryParts.PartMaterialOf: returns '{copy.name}' for '{source.name}'");
        return copy;
    }

    /// <summary>Forgets the split meshes and material copies (the world was left or the mod is unloaded).</summary>
    internal static void Clear()
    {
        int meshes = SplitMeshes.Count;
        foreach (Mesh m in SplitMeshes.Values)
        {
            Object.Destroy(m);
        }

        foreach (Material m in PartMaterials.Values)
        {
            Object.Destroy(m);
        }

        SplitMeshes.Clear();
        PartMaterials.Clear();
        Unsplittable.Clear();
        ModLog.Verbose($"GeometryParts.Clear: {meshes} split mesh(es) dropped");
    }
}
