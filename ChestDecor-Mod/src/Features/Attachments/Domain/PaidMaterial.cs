// PaidMaterial.cs - one material that was really paid for an attachment: the item prefab and how many of it

using System;
using ChestDecor.Core;

namespace ChestDecor.Features.Attachments.Domain;

/// <summary>
///     One material that was really paid for an attachment: the item prefab and how many of it. A list of these is
///     stored on every attachment when it is created (see <see cref="ChestAttachment.Cost" />), so a refund returns
///     exactly what was paid, whatever the recipe or the config says later.
/// </summary>
public readonly struct PaidMaterial : IEquatable<PaidMaterial>
{
    public readonly string Prefab;
    public readonly int Amount;

    public PaidMaterial(string prefab, int amount)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("PaidMaterial.PaidMaterial", RuleLog.StatusSeconds,
                $"PaidMaterial.PaidMaterial(prefab={prefab}, amount={amount})");
        }

        Prefab = prefab;
        Amount = amount;
    }

    /// <summary>
    ///     Same fields, same value (S3898: no boxing when a caller compares two of them). Expected outcome: true when
    ///     every field is equal.
    /// </summary>
    public bool Equals(PaidMaterial other)
    {
        bool same = (Prefab, Amount).Equals((other.Prefab, other.Amount));
        RuleLog.Every("PaidMaterial.Equals", RuleLog.StatusSeconds, $"PaidMaterial.Equals: returns {same}");
        return same;
    }

    public override bool Equals(object obj)
    {
        bool same = obj is PaidMaterial other && Equals(other);
        RuleLog.Every("PaidMaterial.Equals(object)", RuleLog.StatusSeconds,
            $"PaidMaterial.Equals(object): returns {same}");
        return same;
    }

    public override int GetHashCode()
    {
        int hash = (Prefab, Amount).GetHashCode();
        RuleLog.Every("PaidMaterial.GetHashCode", RuleLog.StatusSeconds, $"PaidMaterial.GetHashCode: returns {hash}");
        return hash;
    }

    public static bool operator ==(PaidMaterial left, PaidMaterial right)
    {
        bool same = left.Equals(right);
        RuleLog.Every("PaidMaterial.operator==", RuleLog.StatusSeconds, $"PaidMaterial.operator==: returns {same}");
        return same;
    }

    public static bool operator !=(PaidMaterial left, PaidMaterial right)
    {
        bool differ = !left.Equals(right);
        RuleLog.Every("PaidMaterial.operator!=", RuleLog.StatusSeconds, $"PaidMaterial.operator!=: returns {differ}");
        return differ;
    }
}
