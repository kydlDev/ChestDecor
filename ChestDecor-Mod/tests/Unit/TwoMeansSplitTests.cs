// TwoMeansSplitTests.cs - the texture part split maths (TwoMeansSplit): clear splits, unclear ones, membership

using System.Linq;
using ChestDecor.Features.Colours.Domain;
using ChestDecor.Tests.Common;
using FsCheck;

namespace ChestDecor.Tests.Unit;

/// <summary>
///     The texture part split (ZoneMap uses TwoMeansSplit, the file is linked in): brown wood with grey iron bands
///     splits into base (the larger cluster) and trim; a texture of one colour does not; the soft membership is 0 on
///     the base side, 1 on the trim side and between 0 and 1 everywhere.
/// </summary>
[TestFixture]
public class TwoMeansSplitTests
{
    /// <summary><paramref name="nA" /> texels at (ax, ay), <paramref name="nB" /> at (bx, by), all solid.</summary>
    private static (float[] fx, float[] fy, bool[] solid) TwoBlobs(int nA, float ax, float ay, int nB, float bx,
        float by)
    {
        int n = nA + nB;
        float[] fx = new float[n];
        float[] fy = new float[n];
        bool[] solid = Enumerable.Repeat(true, n).ToArray();
        for (int i = 0; i < n; i++)
        {
            bool a = i < nA;
            float jitter = (i % 5 - 2) * 0.005f; // a little spread inside each cluster
            fx[i] = (a ? ax : bx) + jitter;
            fy[i] = (a ? ay : by) - jitter;
        }

        return (fx, fy, solid);
    }

    [Test]
    public void WoodWithIronBands_SplitsClearly_LargerClusterIsBase()
    {
        (float[] fx, float[] fy, bool[] solid) = TwoBlobs(30, 0.7f, 0.1f, 300, 0.3f, 0.9f);

        SplitResult r = TwoMeansSplit.Cluster(fx, fy, solid);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(TwoMeansSplit.IsClear(r), Is.True, r.ToString());
            Assert.That(r.CountA, Is.EqualTo(300), "A = the larger cluster (base)");
            Assert.That(r.CountB, Is.EqualTo(30));
            Assert.That(r.Ax, Is.EqualTo(0.3f).Within(0.01f));
            Assert.That(r.Bx, Is.EqualTo(0.7f).Within(0.01f));
            Assert.That(r.MinShare, Is.EqualTo(30f / 330f).Within(1e-4f));
        }
    }

    [Test]
    public void OneColour_IsNotAClearSplit()
    {
        (float[] fx, float[] fy, bool[] solid) = TwoBlobs(100, 0.5f, 0.5f, 100, 0.5f, 0.5f);

        SplitResult r = TwoMeansSplit.Cluster(fx, fy, solid);

        Assert.That(TwoMeansSplit.IsClear(r), Is.False, r.ToString());
    }

    [Test]
    public void TinySecondRegion_BelowMinShare_IsNotClear()
    {
        (float[] fx, float[] fy, bool[] solid) = TwoBlobs(1000, 0.3f, 0.9f, 10, 0.9f, 0.0f);

        SplitResult r = TwoMeansSplit.Cluster(fx, fy, solid);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.MinShare, Is.LessThan(TwoMeansSplit.MinShare));
            Assert.That(TwoMeansSplit.IsClear(r), Is.False);
        }
    }

    [Test]
    public void TransparentTexels_DoNotCount()
    {
        (float[] fx, float[] fy, bool[] solid) = TwoBlobs(200, 0.3f, 0.9f, 50, 0.7f, 0.1f);
        for (int i = 200; i < 250; i++)
        {
            solid[i] = false; // the whole second colour is transparent
        }

        SplitResult r = TwoMeansSplit.Cluster(fx, fy, solid);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.SolidCount, Is.EqualTo(200));
            Assert.That(TwoMeansSplit.IsClear(r), Is.False);
        }
    }

    [Test]
    public void NoSolidTexel_GivesAnEmptySplit()
    {
        SplitResult r = TwoMeansSplit.Cluster(new float[4], new float[4], new bool[4]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(r.SolidCount, Is.Zero);
            Assert.That(TwoMeansSplit.IsClear(r), Is.False);
        }
    }

    [Test]
    public void Membership_IsZeroAtBase_OneAtTrim()
    {
        (float[] fx, float[] fy, bool[] solid) = TwoBlobs(30, 0.7f, 0.1f, 300, 0.3f, 0.9f);
        SplitResult r = TwoMeansSplit.Cluster(fx, fy, solid);

        float[] w1 = TwoMeansSplit.Membership(fx, fy, r);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(w1.Take(30).All(w => w > 0.99f), Is.True, "trim texels belong to zone 1");
            Assert.That(w1.Skip(30).All(w => w < 0.01f), Is.True, "base texels belong to zone 0");
        }
    }

    [TestCase(0.35f, 0f)]
    [TestCase(0.5f, 0.5f)]
    [TestCase(0.65f, 1f)]
    [TestCase(-3f, 0f)]
    [TestCase(3f, 1f)]
    public void Smooth_FixedPoints(float x, float expected)
    {
        Assert.That(TwoMeansSplit.Smooth(TwoMeansSplit.SoftLow, TwoMeansSplit.SoftHigh, x),
            Is.EqualTo(expected).Within(1e-5f));
    }

    [Test]
    public void Membership_StaysInZeroToOne_ForAnyTexel()
    {
        (float[] fx, float[] fy, bool[] solid) = TwoBlobs(30, 0.7f, 0.1f, 300, 0.3f, 0.9f);
        SplitResult r = TwoMeansSplit.Cluster(fx, fy, solid);
        Props.Check(Prop.ForAll<float, float>((x, y) =>
        {
            if (float.IsNaN(x) || float.IsNaN(y) || float.IsInfinity(x) || float.IsInfinity(y))
            {
                return true;
            }

            float w = TwoMeansSplit.Membership(new[] { x % 10f }, new[] { y % 10f }, r)[0];
            return w >= 0f && w <= 1f;
        }));
    }
}
