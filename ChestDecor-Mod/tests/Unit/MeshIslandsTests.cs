// MeshIslandsTests.cs - the mesh piece finder (MeshIslands): small separate pieces are found, welded corners join

using System.Collections.Generic;
using System.Linq;
using ChestDecor.Features.Colours.Domain;

namespace ChestDecor.Tests.Unit;

/// <summary>
///     The mesh piece finder (MeshIslands, linked in): a big box with two small separate cubes (like the Grausten
///     chest's body and skulls) - the cubes are marked small, the box not; corners at the same position join pieces
///     even when the mesh lists them twice (split UVs); a mesh of one piece has nothing small.
/// </summary>
[TestFixture]
public class MeshIslandsTests
{
    private sealed class Builder
    {
        internal readonly List<int> I = new();
        internal readonly List<float> X = new(), Y = new(), Z = new();

        /// <summary>A cube (12 triangles) with its own 8 corners.</summary>
        internal int Cube(float cx, float cy, float cz, float size)
        {
            int start = X.Count;
            for (int k = 0; k < 8; k++)
            {
                X.Add(cx + ((k & 1) == 0 ? -size : size) / 2f);
                Y.Add(cy + ((k & 2) == 0 ? -size : size) / 2f);
                Z.Add(cz + ((k & 4) == 0 ? -size : size) / 2f);
            }

            int[] faces =
            {
                0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1,
                5, 7, 1, 7, 3
            };
            I.AddRange(faces.Select(f => f + start));
            return faces.Length / 3;
        }

        internal bool[] Small(float share)
        {
            return MeshIslands.SmallIslandTriangles(X.ToArray(), Y.ToArray(), Z.ToArray(), I.ToArray(), share);
        }
    }

    [Test]
    public void BodyWithTwoSkulls_OnlyTheSkullsAreSmall()
    {
        var b = new Builder();
        int body = b.Cube(0f, 0f, 0f, 1.5f);
        int skull1 = b.Cube(0.9f, 0.3f, 0.6f, 0.25f);
        int skull2 = b.Cube(-0.9f, 0.3f, 0.6f, 0.25f);

        bool[] small = b.Small(0.35f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(small.Length, Is.EqualTo(body + skull1 + skull2));
            Assert.That(small.Take(body).Any(s => s), Is.False, "the body is no decoration");
            Assert.That(small.Skip(body).All(s => s), Is.True, "both skulls are decoration");
        }
    }

    [Test]
    public void OnePieceMesh_HasNothingSmall()
    {
        var b = new Builder();
        b.Cube(0f, 0f, 0f, 1f);

        Assert.That(b.Small(0.35f).Any(s => s), Is.False);
    }

    [Test]
    public void CornersAtTheSamePosition_JoinPieces()
    {
        // a small cube that touches the big one at one corner (the same position, listed twice) is part of the body
        var b = new Builder();
        int body = b.Cube(0f, 0f, 0f, 1.5f);
        b.Cube(0.75f + 0.125f, 0.75f + 0.125f, 0.75f + 0.125f, 0.25f);

        bool[] small = b.Small(0.35f);

        Assert.That(small.Skip(body).Any(s => s), Is.False, "welded to the body, so not a separate piece");
    }

    [Test]
    public void ShareLimit_DecidesWhatCountsAsSmall()
    {
        var b = new Builder();
        int body = b.Cube(0f, 0f, 0f, 1.5f);
        b.Cube(2f, 0f, 0f, 0.6f);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(b.Small(0.35f).Skip(body).All(s => s), Is.True, "0.6 m cube in a ~3.3 m mesh at 35 %");
            Assert.That(b.Small(0.1f).Skip(body).Any(s => s), Is.False, "too big at 10 %");
        }
    }
}
