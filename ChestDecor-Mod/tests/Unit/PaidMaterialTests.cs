// PaidMaterialTests.cs - the paid material value (PaidMaterial): fields, equality, hash code, operators

using ChestDecor.Features.Attachments.Domain;

namespace ChestDecor.Tests.Unit;

/// <summary>
///     One paid material is a value: two of them are equal exactly when prefab and amount are equal, and every way to
///     compare them (Equals, Equals(object), ==, !=, hash code) agrees.
/// </summary>
[TestFixture]
public class PaidMaterialTests
{
    [Test]
    public void Constructor_KeepsPrefabAndAmount()
    {
        var m = new PaidMaterial("Wood", 7);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(m.Prefab, Is.EqualTo("Wood"));
            Assert.That(m.Amount, Is.EqualTo(7));
        }
    }

    [TestCase("Wood", 7, "Wood", 7, true)]
    [TestCase("Wood", 7, "Wood", 8, false)]
    [TestCase("Wood", 7, "Stone", 7, false)]
    [TestCase("Wood", 7, "Stone", 8, false)]
    public void Comparisons_AllAgree(string p1, int a1, string p2, int a2, bool same)
    {
        var left = new PaidMaterial(p1, a1);
        var right = new PaidMaterial(p2, a2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(left.Equals(right), Is.EqualTo(same));
            Assert.That(left.Equals((object)right), Is.EqualTo(same));
            Assert.That(left == right, Is.EqualTo(same));
            Assert.That(left != right, Is.EqualTo(!same));
            if (same)
            {
                Assert.That(left.GetHashCode(), Is.EqualTo(right.GetHashCode()));
            }
        }
    }

    [Test]
    public void EqualValues_HaveTheHashOfTheirFields()
    {
        var m = new PaidMaterial("Wood", 7);

        Assert.That(m.GetHashCode(), Is.EqualTo(("Wood", 7).GetHashCode()));
    }

    [Test]
    public void EqualsObject_NullOrOtherType_IsFalse()
    {
        var m = new PaidMaterial("Wood", 7);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(m.Equals(null), Is.False);
            Assert.That(m.Equals("Wood"), Is.False);
        }
    }
}
