// CopySpec.cs - what one networked attachment copy looks like (or should look like) next to a chest

using System;
using ChestDecor.Core;

namespace ChestDecor.Features.Attachments.Domain;

/// <summary>
///     One networked copy of an attachment (D-014, T-032): its key (index and prefab on the chest), the prefab and the
///     placement in the chest's local space. A wanted copy has no handle; an existing one carries the handle of the
///     spawned object (its ZDO id) so a surplus copy can be named for destruction.
/// </summary>
internal readonly struct CopySpec : IEquatable<CopySpec>
{
    internal CopySpec(string key, string prefab, float[] placement, string handle)
    {
        if (RuleLog.IsOn())
        {
            RuleLog.Every("CopySpec.CopySpec", RuleLog.StatusSeconds,
                $"CopySpec.CopySpec(key={key}, prefab={prefab}, handle={handle})");
        }

        Key = key;
        Prefab = prefab;
        Placement = placement ?? new float[CopyRules.PlacementLength];
        Handle = handle;
    }

    internal string Key { get; }
    internal string Prefab { get; }

    /// <summary>Position x y z, euler x y z, scale (see <see cref="CopyRules.PlacementLength" /> numbers).</summary>
    internal float[] Placement { get; }

    internal string Handle { get; }

    /// <summary>Same key, prefab and placement within the tolerance (the handle is not compared).</summary>
    public bool Equals(CopySpec other)
    {
        bool same = Key == other.Key && Prefab == other.Prefab && CopyRules.SamePlacement(Placement, other.Placement);
        RuleLog.Verbose($"CopySpec.Equals: returns {same} for {Key} / {other.Key}");
        return same;
    }

    public override bool Equals(object obj)
    {
        bool same = obj is CopySpec other && Equals(other);
        RuleLog.Verbose($"CopySpec.Equals(object): returns {same}");
        return same;
    }

    public override int GetHashCode()
    {
        int hash = (Key, Prefab).GetHashCode();
        RuleLog.Verbose($"CopySpec.GetHashCode: returns {hash}");
        return hash;
    }

    public static bool operator ==(CopySpec left, CopySpec right)
    {
        bool same = left.Equals(right);
        RuleLog.Verbose($"CopySpec.operator==: returns {same}");
        return same;
    }

    public static bool operator !=(CopySpec left, CopySpec right)
    {
        bool differ = !left.Equals(right);
        RuleLog.Verbose($"CopySpec.operator!=: returns {differ}");
        return differ;
    }
}
