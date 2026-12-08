// MeshIslands.cs - finds the separate pieces ("islands") of a mesh and marks the small ones (skulls on a chest)

using System;
using System.Collections.Generic;
using ChestDecor.Core;

namespace ChestDecor.Features.Colours.Domain;

/// <summary>
///     Splits a mesh into its separate pieces ("islands": triangles connected through shared corners, where corners at
///     the same position count as one even when the mesh splits them for UVs or normals) and marks the small pieces.
///     Used for chests whose decorations (the Grausten chest's skulls) share the texture with the body, so only the
///     geometry can tell them apart. No Unity types: the unit tests feed it made-up meshes.
/// </summary>
internal static class MeshIslands
{
    private const float WeldPrecision = 1e4f; // corners closer than 0.1 mm are one corner
    private const int CornersPerTriangle = 3;
    private const int LastCorner = CornersPerTriangle - 1;

    /// <summary>
    ///     Per triangle: true when its island is small, i.e. the diagonal of the island's box is at most
    ///     <paramref name="maxDiagonalShare" /> of the whole mesh's box diagonal. Expected outcome: one flag per
    ///     triangle (indices.Length / 3).
    /// </summary>
    internal static bool[] SmallIslandTriangles(float[] x, float[] y, float[] z, int[] indices,
        float maxDiagonalShare)
    {
        int triangles = indices.Length / CornersPerTriangle;
        int[] parent = Weld(x, y, z);
        for (int t = 0; t < triangles; t++)
        {
            int first = t * CornersPerTriangle;
            Union(parent, indices[first], indices[first + 1]);
            Union(parent, indices[first + 1], indices[first + LastCorner]);
        }

        var boxes = new Dictionary<int, Box>();
        var whole = new Box();
        for (int i = 0; i < x.Length; i++)
        {
            int root = Find(parent, i);
            if (!boxes.TryGetValue(root, out Box b))
            {
                boxes[root] = b = new Box();
            }

            b.Add(x[i], y[i], z[i]);
            whole.Add(x[i], y[i], z[i]);
        }

        float limit = whole.Diagonal() * maxDiagonalShare;
        bool[] small = new bool[triangles];
        int smallCount = 0;
        for (int t = 0; t < triangles; t++)
        {
            small[t] = boxes[Find(parent, indices[t * CornersPerTriangle])].Diagonal() <= limit;
            // Stryker disable once all : smallCount only feeds the log line below
            smallCount += small[t] ? 1 : 0;
        }

        RuleLog.Verbose($"MeshIslands.SmallIslandTriangles: returns {smallCount} of {triangles} triangle(s) small - " +
                        $"{boxes.Count} island(s), limit {limit:F3} m ({maxDiagonalShare:P0} " +
                        $"of {whole.Diagonal():F3} m)");
        return small;
    }

    /// <summary>
    ///     Union-find start: corners at the same (rounded) position are joined. Expected outcome: one per corner.
    /// </summary>
    private static int[] Weld(float[] x, float[] y, float[] z)
    {
        int[] parent = new int[x.Length];
        var first = new Dictionary<(int, int, int), int>();
        int welded = 0;
        for (int i = 0; i < x.Length; i++)
        {
            parent[i] = i;
            (int, int, int) key = (Round(x[i]), Round(y[i]), Round(z[i]));
            if (first.TryGetValue(key, out int other))
            {
                parent[i] = other;
                // Stryker disable once all : welded only feeds the log line below
                welded++;
            }
            else
            {
                first[key] = i;
            }
        }

        RuleLog.Verbose($"MeshIslands.Weld: returns {parent.Length} corner(s), {welded} welded to an earlier one");
        return parent;
    }

    private static int Round(float v)
    {
        int r = (int)Math.Round(v * WeldPrecision);
        if (RuleLog.IsOn())
        {
            RuleLog.Every("MeshIslands.Round", RuleLog.StatusSeconds, $"MeshIslands.Round: returns {r} - v={v}");
        }

        return r;
    }

    private static int Find(int[] parent, int i)
    {
        while (parent[i] != i)
        {
            parent[i] = parent[parent[i]];
            i = parent[i];
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("MeshIslands.Find", RuleLog.StatusSeconds, $"MeshIslands.Find: returns {i}");
        }

        return i;
    }

    private static void Union(int[] parent, int a, int b)
    {
        int ra = Find(parent, a);
        int rb = Find(parent, b);
        if (ra != rb)
        {
            parent[ra] = rb;
        }

        if (RuleLog.IsOn())
        {
            RuleLog.Every("MeshIslands.Union", RuleLog.StatusSeconds, $"MeshIslands.Union: {a} ({ra}) + {b} ({rb})");
        }
    }

    /// <summary>An axis-aligned box that grows to hold every point added.</summary>
    private sealed class Box
    {
        private float _maxX = float.MinValue, _maxY = float.MinValue, _maxZ = float.MinValue;
        private float _minX = float.MaxValue, _minY = float.MaxValue, _minZ = float.MaxValue;

        internal void Add(float x, float y, float z)
        {
            _minX = Math.Min(_minX, x);
            _minY = Math.Min(_minY, y);
            _minZ = Math.Min(_minZ, z);
            _maxX = Math.Max(_maxX, x);
            _maxY = Math.Max(_maxY, y);
            _maxZ = Math.Max(_maxZ, z);
            if (RuleLog.IsOn())
            {
                RuleLog.Every("MeshIslands.Box.Add", RuleLog.StatusSeconds, $"MeshIslands.Box.Add: ({x}, {y}, {z})");
            }
        }

        internal float Diagonal()
        {
            float dx = _maxX - _minX, dy = _maxY - _minY, dz = _maxZ - _minZ;
            float d = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (RuleLog.IsOn())
            {
                RuleLog.Every("MeshIslands.Box.Diagonal", RuleLog.StatusSeconds,
                    $"MeshIslands.Box.Diagonal: returns {d}");
            }

            return d;
        }
    }
}
