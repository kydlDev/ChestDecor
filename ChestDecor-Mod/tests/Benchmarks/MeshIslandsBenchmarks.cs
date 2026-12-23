// MeshIslandsBenchmarks.cs - cost of finding the small mesh islands of a chest (MeshIslands, the Grausten skulls)

using System;
using System.Collections.Generic;
using BenchmarkDotNet.Attributes;
using ChestDecor.Features.Colours.Domain;

namespace ChestDecor.Tests.Benchmarks;

/// <summary>
///     Coverage benchmark of the island search that runs once per chest mesh when a chest is scanned (GeometryParts): a
///     big body (a grid of quads) and five small cubes (like the four corner skulls and the lid skull). Triangle
///     counts: a simple chest and a detailed one. Comparison axis: builds (before / after a change of the search).
/// </summary>
// Runs: key press
[MemoryDiagnoser]
public class MeshIslandsBenchmarks
{
    private const int SmallCubes = 5;
    private const float CubeSize = 0.05f; // metres; the body is 1 m wide
    private const float MaxDiagonalShare = 0.35f; // as GeometryParts uses it

    private int[] _indices;
    private float[] _x;
    private float[] _y;
    private float[] _z;

    /// <summary>Triangles of the chest body (the cubes add 12 each).</summary>
    [Params(2048, 20000)]
    public int BodyTriangles { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var x = new List<float>();
        var y = new List<float>();
        var z = new List<float>();
        var indices = new List<int>();
        AddGrid(x, y, z, indices, (int)Math.Sqrt(BodyTriangles / 2.0));
        for (int c = 0; c < SmallCubes; c++)
        {
            AddCube(x, y, z, indices, 0.1f + 0.2f * c, 1.1f);
        }

        _x = x.ToArray();
        _y = y.ToArray();
        _z = z.ToArray();
        _indices = indices.ToArray();
    }

    /// <summary>One flag per triangle: true for the triangles of a small island.</summary>
    [Benchmark]
    public bool[] SmallIslandTriangles()
    {
        return MeshIslands.SmallIslandTriangles(_x, _y, _z, _indices, MaxDiagonalShare);
    }

    /// <summary>A flat grid of side x side quads, 1 m wide, sharing its corners (one island).</summary>
    private static void AddGrid(List<float> x, List<float> y, List<float> z, List<int> indices, int side)
    {
        int start = x.Count;
        for (int row = 0; row <= side; row++)
        {
            for (int col = 0; col <= side; col++)
            {
                x.Add(col / (float)side);
                y.Add(0f);
                z.Add(row / (float)side);
            }
        }

        for (int row = 0; row < side; row++)
        {
            for (int col = 0; col < side; col++)
            {
                int corner = start + row * (side + 1) + col;
                indices.AddRange(new[] { corner, corner + side + 1, corner + 1 });
                indices.AddRange(new[] { corner + 1, corner + side + 1, corner + side + 2 });
            }
        }
    }

    /// <summary>A small closed cube (8 corners, 12 triangles) standing apart from the grid.</summary>
    private static void AddCube(List<float> x, List<float> y, List<float> z, List<int> indices, float px, float pz)
    {
        int start = x.Count;
        for (int corner = 0; corner < 8; corner++)
        {
            x.Add(px + (corner & 1) * CubeSize);
            y.Add(((corner >> 1) & 1) * CubeSize);
            z.Add(pz + ((corner >> 2) & 1) * CubeSize);
        }

        int[] faces =
        {
            0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3
        };
        foreach (int f in faces)
        {
            indices.Add(start + f);
        }
    }
}
