// TwoMeansSplitBenchmarks.cs - cost of splitting a chest texture into two colour zones (TwoMeansSplit)

using System;
using BenchmarkDotNet.Attributes;
using ChestDecor.Features.Colours.Domain;

namespace ChestDecor.Tests.Benchmarks;

/// <summary>
///     Coverage benchmark of the texture split that runs once per chest material when a chest is scanned (ZoneMap): two
///     clusters of texel features, a few transparent texels. Texel counts: a 128 x 128 texture and the largest one
///     ZoneMap reads (512 x 512, ZoneMap.MaxSize). Comparison axis: builds (before / after a change of the split).
/// </summary>
// Runs: key press
[MemoryDiagnoser]
public class TwoMeansSplitBenchmarks
{
    private const int Seed = 42;
    private const float TransparentShare = 0.05f; // texels that do not count (alpha cut-out)
    private const float LightShare = 0.3f; // texels of the smaller (light) zone

    private float[] _fx;
    private float[] _fy;
    private SplitResult _result;
    private bool[] _solid;

    /// <summary>Texels in the texture.</summary>
    [Params(16384, 262144)]
    public int Texels { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var rng = new Random(Seed);
        _fx = new float[Texels];
        _fy = new float[Texels];
        _solid = new bool[Texels];
        for (int i = 0; i < Texels; i++)
        {
            bool light = rng.NextDouble() < LightShare;
            float centre = light ? 0.8f : 0.2f;
            _fx[i] = centre + (float)(rng.NextDouble() - 0.5) * 0.1f;
            _fy[i] = centre + (float)(rng.NextDouble() - 0.5) * 0.1f;
            _solid[i] = rng.NextDouble() >= TransparentShare;
        }

        _result = TwoMeansSplit.Cluster(_fx, _fy, _solid);
    }

    /// <summary>The clustering itself (k-means with two centres).</summary>
    [Benchmark]
    public int Cluster()
    {
        return TwoMeansSplit.Cluster(_fx, _fy, _solid).CountA;
        // an int keeps the result type internal
    }

    /// <summary>The soft membership of every texel once the clusters are known.</summary>
    [Benchmark]
    public float[] Membership()
    {
        return TwoMeansSplit.Membership(_fx, _fy, _result);
    }
}
