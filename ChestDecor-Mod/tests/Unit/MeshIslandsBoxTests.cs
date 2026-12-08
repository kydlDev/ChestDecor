// MeshIslandsBoxTests.cs - exact limits of the mesh piece finder (MeshIslands): the share limit and every box axis

using ChestDecor.Features.Colours.Domain;

namespace ChestDecor.Tests.Unit;

/// <summary>
///     Tight cases for MeshIslands: a piece exactly at the limit counts as small, a triangle's three corners are one
///     piece, and the box diagonal of a piece uses all three axes.
/// </summary>
[TestFixture]
public class MeshIslandsBoxTests
{
    private const float BodyEdge = 10f;
    private const float Share = 0.1f; // limit = 10 % of the body diagonal (17.32 m) = 1.732 m

    [Test]
    public void SingleTriangle_AllThreeCornersAreOnePiece()
    {
        // corners 0 and 1 are 0.1 m apart, corner 2 is 10 m away: only when corner 2 joins is the piece big
        bool[] small = MeshIslands.SmallIslandTriangles(new[] { 0f, 0.1f, 10f }, new float[3], new float[3],
            new[] { 0, 1, 2 }, 0.35f);

        Assert.That(small, Is.EqualTo(new[] { false }));
    }

    [Test]
    public void PieceExactlyAtTheLimit_IsSmall()
    {
        // one piece: its box IS the whole box, so its diagonal equals the limit at a share of 1
        bool[] small = MeshIslands.SmallIslandTriangles(new[] { 0f, 1f, 0f }, new[] { 0f, 0f, 1f }, new float[3],
            new[] { 0, 1, 2 }, 1f);

        Assert.That(small, Is.EqualTo(new[] { true }));
    }

    [TestCase(0, 1.5f, true)]
    [TestCase(1, 1.5f, true)]
    [TestCase(2, 1.5f, true)]
    [TestCase(0, 2.0f, false)]
    [TestCase(1, 2.0f, false)]
    [TestCase(2, 2.0f, false)]
    public void BoxDiagonal_UsesEveryAxis(int axis, float length, bool expectedSmall)
    {
        // body: one triangle spanning the whole 10 m box; piece: a triangle whose box runs along ONE axis only
        float[] x = { 0f, BodyEdge, 0f, 3f, 3f, 3f };
        float[] y = { 0f, BodyEdge, 0f, 3f, 3f, 3f };
        float[] z = { 0f, BodyEdge, 0f, 3f, 3f, 3f };
        float[][] axes = { x, y, z };
        axes[axis][4] += length;

        bool[] small = MeshIslands.SmallIslandTriangles(x, y, z, new[] { 0, 1, 2, 3, 4, 5 }, Share);

        Assert.That(small, Is.EqualTo(new[] { false, expectedSmall }));
    }
}
