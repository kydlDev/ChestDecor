// TwoMeansSplitReferenceTests.cs - TwoMeansSplit against a plain re-implementation, plus exact limits and weights

using System;
using System.Linq;
using ChestDecor.Features.Colours.Domain;

namespace ChestDecor.Tests.Unit;

/// <summary>
///     The 2-means split on hundreds of made-up textures (several colour blobs, equal halves, a slow ramp, almost no
///     solid texel, transparent texels with extreme values) must give the same centres, counts and quality numbers as a
///     short straightforward re-implementation of the same rule. Plus the exact limits of IsClear, the exact membership
///     weights and the text of the result.
/// </summary>
[TestFixture]
public class TwoMeansSplitReferenceTests
{
    private const int Datasets = 400;
    private const int Seed = 20261208;
    private const float Far = 50f; // value of a transparent texel: it must never be used
    private const float Tolerance = 1e-5f;
    private const int Kinds = 4;

    private sealed class Ref
    {
        internal float Ax, Ay, Bx, By, Separation, Ratio, MinShare;
        internal int CountA, CountB, SolidCount;
    }

    private static float D2(float dx, float dy)
    {
        return dx * dx + dy * dy;
    }

    private static int Farthest(float[] fx, float[] fy, int[] solid, float x, float y)
    {
        int found = -1;
        float best = -1f;
        foreach (int i in solid)
        {
            float d = D2(fx[i] - x, fy[i] - y);
            if (d > best)
            {
                best = d;
                found = i;
            }
        }

        return found;
    }

    private static double CountShares(float[] fx, float[] fy, int[] s, Ref r)
    {
        double within = 0;
        foreach (int i in s)
        {
            float da = D2(fx[i] - r.Ax, fy[i] - r.Ay);
            float db = D2(fx[i] - r.Bx, fy[i] - r.By);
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

        return within;
    }

    private static Ref Reference(float[] fx, float[] fy, bool[] isSolid)
    {
        int[] s = Enumerable.Range(0, fx.Length).Where(i => isSolid[i]).ToArray();
        var r = new Ref { SolidCount = s.Length };
        if (s.Length == 0)
        {
            return r;
        }

        double mx = 0, my = 0;
        foreach (int i in s)
        {
            mx += fx[i];
            my += fy[i];
        }

        int ia = Farthest(fx, fy, s, (float)(mx / s.Length), (float)(my / s.Length));
        int ib = Farthest(fx, fy, s, fx[ia], fy[ia]);
        (r.Ax, r.Ay, r.Bx, r.By) = (fx[ia], fy[ia], fx[ib], fy[ib]);
        for (int iter = 0; iter < 20; iter++)
        {
            double sax = 0, say = 0, sbx = 0, sby = 0;
            int na = 0, nb = 0;
            foreach (int i in s)
            {
                if (D2(fx[i] - r.Ax, fy[i] - r.Ay) <= D2(fx[i] - r.Bx, fy[i] - r.By))
                {
                    (sax, say, na) = (sax + fx[i], say + fy[i], na + 1);
                }
                else
                {
                    (sbx, sby, nb) = (sbx + fx[i], sby + fy[i], nb + 1);
                }
            }

            if (na == 0 || nb == 0)
            {
                break;
            }

            float nax = (float)(sax / na), nay = (float)(say / na), nbx = (float)(sbx / nb), nby = (float)(sby / nb);
            float moved = Math.Abs(nax - r.Ax) + Math.Abs(nay - r.Ay) + Math.Abs(nbx - r.Bx) + Math.Abs(nby - r.By);
            (r.Ax, r.Ay, r.Bx, r.By) = (nax, nay, nbx, nby);
            if (moved < 1e-4f)
            {
                break;
            }
        }

        double within = Math.Sqrt(CountShares(fx, fy, s, r) / s.Length);
        r.Separation = (float)Math.Sqrt(D2(r.Bx - r.Ax, r.By - r.Ay));
        r.Ratio = (float)(r.Separation / Math.Max(within, 1e-4));
        r.MinShare = Math.Min(r.CountA, r.CountB) / (float)s.Length;
        if (r.CountA < r.CountB)
        {
            (r.Ax, r.Bx, r.Ay, r.By) = (r.Bx, r.Ax, r.By, r.Ay);
            (r.CountA, r.CountB) = (r.CountB, r.CountA);
        }

        return r;
    }

    private static (float[] fx, float[] fy, bool[] solid) Texture(Random rng, int kind)
    {
        int n;
        float[] fx;
        float[] fy;
        if (kind == 1)
        {
            n = 2 * rng.Next(1, 30); // two blobs of exactly the same size
            fx = new float[n];
            fy = new float[n];
            for (int i = 0; i < n; i++)
            {
                float c = i < n / 2 ? 0.2f : 0.8f;
                fx[i] = c + (float)(rng.NextDouble() - 0.5) * 0.1f;
                fy[i] = c + (float)(rng.NextDouble() - 0.5) * 0.1f;
            }
        }
        else if (kind == 2)
        {
            n = rng.Next(25, 70); // a ramp: the centres need many rounds to settle
            fx = Enumerable.Range(0, n).Select(i => i * i * 0.0004f).ToArray();
            fy = new float[n];
        }
        else
        {
            n = kind == 3 ? rng.Next(1, 6) : rng.Next(1, 80);
            int blobs = rng.Next(1, 5);
            float[] cx = Enumerable.Range(0, blobs).Select(_ => (float)rng.NextDouble()).ToArray();
            float[] cy = Enumerable.Range(0, blobs).Select(_ => (float)rng.NextDouble()).ToArray();
            fx = new float[n];
            fy = new float[n];
            for (int i = 0; i < n; i++)
            {
                int b = rng.Next(blobs);
                fx[i] = cx[b] + (float)(rng.NextDouble() - 0.5) * 0.1f;
                fy[i] = cy[b] + (float)(rng.NextDouble() - 0.5) * 0.1f;
            }
        }

        bool[] solid = Enumerable.Range(0, n).Select(_ => rng.NextDouble() < 0.85).ToArray();
        for (int i = 0; i < n; i++)
        {
            if (!solid[i])
            {
                fx[i] = Far * (rng.Next(2) * 2 - 1);
                fy[i] = Far * (rng.Next(2) * 2 - 1);
            }
        }

        return (fx, fy, solid);
    }

    [Test]
    public void Cluster_MatchesThePlainReference_OnManyTextures()
    {
        var rng = new Random(Seed);
        for (int ds = 0; ds < Datasets; ds++)
        {
            (float[] fx, float[] fy, bool[] solid) = Texture(rng, ds % Kinds);

            SplitResult actual = TwoMeansSplit.Cluster(fx, fy, solid);
            Ref expected = Reference(fx, fy, solid);

            string why = $"dataset {ds} (kind {ds % Kinds}, {fx.Length} texels)";
            using (Assert.EnterMultipleScope())
            {
                Assert.That(actual.SolidCount, Is.EqualTo(expected.SolidCount), why);
                Assert.That(actual.CountA, Is.EqualTo(expected.CountA), why);
                Assert.That(actual.CountB, Is.EqualTo(expected.CountB), why);
                Assert.That(actual.Ax, Is.EqualTo(expected.Ax).Within(Tolerance), why);
                Assert.That(actual.Ay, Is.EqualTo(expected.Ay).Within(Tolerance), why);
                Assert.That(actual.Bx, Is.EqualTo(expected.Bx).Within(Tolerance), why);
                Assert.That(actual.By, Is.EqualTo(expected.By).Within(Tolerance), why);
                Assert.That(actual.Separation, Is.EqualTo(expected.Separation).Within(Tolerance), why);
                Assert.That(actual.Ratio, Is.EqualTo(expected.Ratio).Within(Tolerance * 10f), why);
                Assert.That(actual.MinShare, Is.EqualTo(expected.MinShare).Within(Tolerance), why);
            }
        }
    }

    [Test]
    public void IsClear_NeedsEachLimit_AtItsExactValue()
    {
        SplitResult Make(float separation, float ratio, float share)
        {
            return new SplitResult { Separation = separation, Ratio = ratio, MinShare = share };
        }

        float s = TwoMeansSplit.MinSeparation, q = TwoMeansSplit.MinSeparationRatio, m = TwoMeansSplit.MinShare;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(TwoMeansSplit.IsClear(Make(s, q, m)), Is.True, "all three exactly at the limit");
            Assert.That(TwoMeansSplit.IsClear(Make(s - 1e-4f, q, m)), Is.False, "separation just below");
            Assert.That(TwoMeansSplit.IsClear(Make(s, q - 1e-3f, m)), Is.False, "ratio just below");
            Assert.That(TwoMeansSplit.IsClear(Make(s, q, m - 1e-4f)), Is.False, "share just below");
        }
    }

    [Test]
    public void Membership_FollowsTheAxisExactly()
    {
        var r = new SplitResult { Ax = 0.2f, Ay = 0.1f, Bx = 0.8f, By = 0.5f };
        float[] fx = { 0.5f, 0.44f, 0.56f, 0.2f, 0.8f, 0.5f, 0.1f, 0.9f };
        float[] fy = { 0.3f, 0.26f, 0.34f, 0.1f, 0.5f, 0.9f, 0.7f, 0.0f };

        float[] w = TwoMeansSplit.Membership(fx, fy, r);

        double dx = r.Bx - r.Ax, dy = r.By - r.Ay;
        for (int i = 0; i < fx.Length; i++)
        {
            double t = ((fx[i] - r.Ax) * dx + (fy[i] - r.Ay) * dy) / (dx * dx + dy * dy);
            double raw = (t - TwoMeansSplit.SoftLow) / (TwoMeansSplit.SoftHigh - TwoMeansSplit.SoftLow);
            double u = Math.Max(0, Math.Min(1, raw));
            Assert.That(w[i], Is.EqualTo((float)(u * u * (3 - 2 * u))).Within(1e-4f), $"texel {i}, t = {t:F3}");
        }
    }

    [Test]
    public void Membership_WithEqualCentres_IsZeroEverywhere()
    {
        var r = new SplitResult { Ax = 0.4f, Ay = 0.4f, Bx = 0.4f, By = 0.4f };

        float[] w = TwoMeansSplit.Membership(new[] { 0.1f, 0.4f, 0.9f }, new[] { 0.2f, 0.4f, 0.7f }, r);

        Assert.That(w, Is.EqualTo(new[] { 0f, 0f, 0f }));
    }

    [Test]
    public void SplitResult_ToString_ShowsTheThreeQualityNumbers()
    {
        var r = new SplitResult { Separation = 0.4f, Ratio = 5.21f, MinShare = 0.12f };

        Assert.That(r.ToString(), Is.EqualTo("separation 0.40, ratio 5.2, smaller share 12 %"));
    }
}
