// TwoMeansSplit.cs - 2-means clustering of texel features (brightness, colourfulness) for the chest part split

using System;
using ChestDecor.Core;

namespace ChestDecor.Features.Colours.Domain;

/// <summary>
///     The pure maths of the texture part split (ZoneMap): 2-means clustering on brightness and colourfulness, the
///     quality numbers that decide whether the split is clear, and the soft membership of each texel. No Unity types,
///     so the unit tests run it on made-up feature lists.
/// </summary>
internal static class TwoMeansSplit
{
    internal const float MinSeparation = 0.25f; // min distance between the two cluster centres
    internal const float MinSeparationRatio = 3f; // centre distance / typical spread inside a cluster
    internal const float MinShare = 0.03f; // smaller cluster must cover at least this much
    internal const float SoftLow = 0.35f; // membership is 0 below this point of the axis between the centres
    internal const float SoftHigh = 0.65f; // ... and 1 above this one
    private const int MaxIterations = 20;
    private const float ConvergedMove = 1e-4f;
    private const double MinSpread = 1e-4;

    /// <summary>
    ///     Clusters the solid texels. <paramref name="fx" /> / <paramref name="fy" /> are the two features, only texels
    ///     with <paramref name="solid" /> set count. Expected outcome: centre A is the LARGER cluster.
    /// </summary>
    internal static SplitResult Cluster(float[] fx, float[] fy, bool[] solid)
    {
        int solidCount = CountSolid(solid);
        var r = new SplitResult { SolidCount = solidCount };
        if (solidCount == 0)
        {
            RuleLog.Verbose($"TwoMeansSplit.Cluster: returns an empty split - solid texels {solidCount}");
            return r;
        }

        double meanX = 0, meanY = 0;
        for (int i = 0; i < fx.Length; i++)
        {
            if (solid[i])
            {
                meanX += fx[i];
                meanY += fy[i];
            }
        }

        int ia = Farthest(fx, fy, solid, (float)(meanX / solidCount), (float)(meanY / solidCount));
        int ib = Farthest(fx, fy, solid, fx[ia], fy[ia]);
        r.Ax = fx[ia];
        r.Ay = fy[ia];
        r.Bx = fx[ib];
        r.By = fy[ib];
        int iterations = Iterate(fx, fy, solid, r);
        Measure(fx, fy, solid, r);
        if (r.CountA < r.CountB)
        {
            (r.Ax, r.Bx) = (r.Bx, r.Ax);
            (r.Ay, r.By) = (r.By, r.Ay);
            (r.CountA, r.CountB) = (r.CountB, r.CountA);
        }

        RuleLog.Verbose($"TwoMeansSplit.Cluster: returns {r} - {iterations} iteration(s), {solidCount} solid texel(s)");
        return r;
    }

    /// <summary>
    ///     Is the split clear enough to colour two parts? Expected outcome: true only when all three limits hold.
    /// </summary>
    internal static bool IsClear(SplitResult r)
    {
        bool clear = r.Separation >= MinSeparation && r.Ratio >= MinSeparationRatio && r.MinShare >= MinShare;
        RuleLog.Verbose($"TwoMeansSplit.IsClear: returns {clear} - {r}");
        return clear;
    }

    /// <summary>
    ///     Soft membership of zone 1 (B) per texel along the axis A -> B: 0 up to 35 % of the way, 1 from 65 %, smooth
    ///     in between. Expected outcome: one weight per texel, each in 0..1.
    /// </summary>
    internal static float[] Membership(float[] fx, float[] fy, SplitResult r)
    {
        float dx = r.Bx - r.Ax;
        float dy = r.By - r.Ay;
        float d2 = dx * dx + dy * dy;
        float[] w1 = new float[fx.Length];
        for (int i = 0; i < fx.Length; i++)
        {
            float t = d2 > 0f ? ((fx[i] - r.Ax) * dx + (fy[i] - r.Ay) * dy) / d2 : 0f;
            w1[i] = Smooth(SoftLow, SoftHigh, t);
        }

        RuleLog.Verbose($"TwoMeansSplit.Membership: returns {w1.Length} weight(s) - axis ({dx:F3}, {dy:F3})");
        return w1;
    }

    /// <summary>
    ///     Smoothstep from <paramref name="a" /> to <paramref name="b" />. Expected outcome: a value in 0..1.
    /// </summary>
    internal static float Smooth(float a, float b, float x)
    {
        float t = Math.Max(0f, Math.Min(1f, (x - a) / (b - a)));
        float s = t * t * (3f - 2f * t);
        if (RuleLog.IsOn())
        {
            RuleLog.Every("TwoMeansSplit.Smooth", RuleLog.StatusSeconds, $"TwoMeansSplit.Smooth: returns {s} - x={x}");
        }

        return s;
    }

    private static int CountSolid(bool[] solid)
    {
        int n = 0;
        foreach (bool s in solid)
        {
            n += s ? 1 : 0;
        }

        RuleLog.Verbose($"TwoMeansSplit.CountSolid: returns {n} of {solid.Length}");
        return n;
    }

    /// <summary>Farthest-first start: the solid texel farthest from (x, y). Expected outcome: a solid index.</summary>
    private static int Farthest(float[] fx, float[] fy, bool[] solid, float x, float y)
    {
        int found = -1;
        float best = -1f;
        for (int i = 0; i < fx.Length; i++)
        {
            float d = solid[i] ? Dist2(fx[i] - x, fy[i] - y) : -1f;
            if (d > best)
            {
                best = d;
                found = i;
            }
        }

        RuleLog.Verbose($"TwoMeansSplit.Farthest: returns {found} - from ({x:F3}, {y:F3}), dist^2 {best:F4}");
        return found;
    }

    /// <summary>Lloyd iterations until the centres stop moving. Expected outcome: returns the iterations run.</summary>
    private static int Iterate(float[] fx, float[] fy, bool[] solid, SplitResult r)
    {
        int iter = 0;
        while (iter < MaxIterations)
        {
            iter++;
            double sax = 0, say = 0, sbx = 0, sby = 0;
            int na = 0, nb = 0;
            for (int i = 0; i < fx.Length; i++)
            {
                if (!solid[i])
                {
                    continue;
                }

                if (Dist2(fx[i] - r.Ax, fy[i] - r.Ay) <= Dist2(fx[i] - r.Bx, fy[i] - r.By))
                {
                    sax += fx[i];
                    say += fy[i];
                    na++;
                }
                else
                {
                    sbx += fx[i];
                    sby += fy[i];
                    nb++;
                }
            }

            if (na == 0 || nb == 0 || MoveCentres(r, sax / na, say / na, sbx / nb, sby / nb) < ConvergedMove)
            {
                break;
            }
        }

        RuleLog.Verbose(
            $"TwoMeansSplit.Iterate: returns {iter} - centres A ({r.Ax:F3}, {r.Ay:F3}) B ({r.Bx:F3}, {r.By:F3})");
        return iter;
    }

    /// <summary>Puts the centres on the new means. Expected outcome: returns how far they moved in total.</summary>
    private static float MoveCentres(SplitResult r, double ax, double ay, double bx, double by)
    {
        float moved = Math.Abs((float)ax - r.Ax) + Math.Abs((float)ay - r.Ay) + Math.Abs((float)bx - r.Bx) +
                      Math.Abs((float)by - r.By);
        r.Ax = (float)ax;
        r.Ay = (float)ay;
        r.Bx = (float)bx;
        r.By = (float)by;
        RuleLog.Verbose($"TwoMeansSplit.MoveCentres: returns {moved:F5}");
        return moved;
    }

    /// <summary>Counts per cluster, spread inside the clusters, separation and the smaller share.</summary>
    private static void Measure(float[] fx, float[] fy, bool[] solid, SplitResult r)
    {
        double within = 0;
        r.CountA = 0;
        r.CountB = 0;
        for (int i = 0; i < fx.Length; i++)
        {
            if (!solid[i])
            {
                continue;
            }

            float da = Dist2(fx[i] - r.Ax, fy[i] - r.Ay);
            float db = Dist2(fx[i] - r.Bx, fy[i] - r.By);
            if (da <= db)
            {
                r.CountA++;
                within += da;
            }
            else
            {
                r.CountB++;
                within += db;
            }
        }

        within = Math.Sqrt(within / r.SolidCount);
        r.Separation = (float)Math.Sqrt(Dist2(r.Bx - r.Ax, r.By - r.Ay));
        r.Ratio = (float)(r.Separation / Math.Max(within, MinSpread));
        r.MinShare = Math.Min(r.CountA, r.CountB) / (float)r.SolidCount;
        RuleLog.Verbose($"TwoMeansSplit.Measure: {r} - spread inside {within:F4}");
    }

    private static float Dist2(float dx, float dy)
    {
        float d = dx * dx + dy * dy;
        if (RuleLog.IsOn())
        {
            RuleLog.Every("TwoMeansSplit.Dist2", RuleLog.StatusSeconds, $"TwoMeansSplit.Dist2: returns {d}");
        }

        return d;
    }
}
