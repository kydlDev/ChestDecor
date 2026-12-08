// CopyRulesTests.cs - the plan that turns the networked attachment copies of a chest into the wanted ones (T-032)

using System.Collections.Generic;
using System.Linq;
using ChestDecor.Features.Attachments.Domain;

namespace ChestDecor.Tests.Unit;

/// <summary>
///     CopyRules (linked in): nothing wanted and nothing existing is an empty plan; a new attachment is spawned, a
///     moved one is moved (the object is kept), a removed one and a duplicate are destroyed, and an existing copy
///     nobody wants is an orphan that is destroyed.
/// </summary>
[TestFixture]
public class CopyRulesTests
{
    private static CopySpec Spec(int index, string prefab, float x, string handle = null)
    {
        return new CopySpec(CopyRules.KeyOf(index, prefab), prefab, new[] { x, 1f, 2f, 0f, 90f, 0f, 1f }, handle);
    }

    [Test]
    public void Nothing_Wanted_Nothing_Existing_IsEmpty()
    {
        CopyPlan plan = CopyRules.Diff(new List<CopySpec>(), new List<CopySpec>());
        Assert.That(plan.IsEmpty, Is.True);
    }

    [Test]
    public void Null_Lists_AreTreatedAsEmpty()
    {
        Assert.That(CopyRules.Diff(null, null).IsEmpty, Is.True);
    }

    [Test]
    public void NewAttachment_IsSpawned()
    {
        CopyPlan plan = CopyRules.Diff(new[] { Spec(0, "Torch", 0f) }, new List<CopySpec>());
        Assert.That(plan.Spawn.Select(s => s.Key), Is.EqualTo(new[] { "0:Torch" }));
        Assert.That(plan.Move, Is.Empty);
        Assert.That(plan.Destroy, Is.Empty);
    }

    [Test]
    public void SameAttachment_IsLeftAlone()
    {
        CopyPlan plan = CopyRules.Diff(new[] { Spec(0, "Torch", 0f) }, new[] { Spec(0, "Torch", 0.0001f, "h1") });
        Assert.That(plan.IsEmpty, Is.True, "a difference below the tolerance is no move");
    }

    [Test]
    public void MovedAttachment_IsMoved_KeepingTheObject()
    {
        CopyPlan plan = CopyRules.Diff(new[] { Spec(0, "Torch", 1f) }, new[] { Spec(0, "Torch", 0f, "h1") });
        Assert.That(plan.Move.Select(s => s.Handle), Is.EqualTo(new[] { "h1" }));
        Assert.That(plan.Move[0].Placement[0], Is.EqualTo(1f));
        Assert.That(plan.Spawn, Is.Empty);
        Assert.That(plan.Destroy, Is.Empty);
    }

    [Test]
    public void RemovedAttachment_IsDestroyed()
    {
        CopyPlan plan = CopyRules.Diff(new List<CopySpec>(), new[] { Spec(0, "Torch", 0f, "h1") });
        Assert.That(plan.Destroy, Is.EqualTo(new[] { "h1" }));
    }

    [Test]
    public void DuplicateCopy_OfOneKey_IsDestroyed_FirstIsKept()
    {
        CopyPlan plan = CopyRules.Diff(new[] { Spec(0, "Torch", 0f) },
            new[] { Spec(0, "Torch", 0f, "h1"), Spec(0, "Torch", 0f, "h2") });
        Assert.That(plan.Destroy, Is.EqualTo(new[] { "h2" }));
        Assert.That(plan.Spawn, Is.Empty);
        Assert.That(plan.Move, Is.Empty);
    }

    [Test]
    public void RemovingTheFirstOfTwo_ShiftsTheKeys_SoTheLastCopyIsRespawned()
    {
        // saved list was [Torch, Mug]; the Torch is removed, so the Mug is now index 0 and its old key is orphaned
        CopyPlan plan = CopyRules.Diff(new[] { Spec(0, "Mug", 0f) },
            new[] { Spec(0, "Torch", 0f, "h1"), Spec(1, "Mug", 0f, "h2") });
        Assert.That(plan.Spawn.Select(s => s.Key), Is.EqualTo(new[] { "0:Mug" }));
        Assert.That(plan.Destroy.OrderBy(h => h), Is.EqualTo(new[] { "h1", "h2" }));
    }

    [Test]
    public void SamePlacement_DifferentLength_IsFalse()
    {
        Assert.That(CopyRules.SamePlacement(new[] { 1f }, new[] { 1f, 2f }), Is.False);
        Assert.That(CopyRules.SamePlacement(null, new[] { 1f }), Is.False);
    }
}
