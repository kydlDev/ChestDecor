// CopyRules.cs - the decisions behind the networked attachment copies (D-014, T-032): which copies to spawn, move,
// destroy

using System;
using System.Collections.Generic;
using ChestDecor.Core;

namespace ChestDecor.Features.Attachments.Domain;

/// <summary>What has to change so the copies next to a chest match the saved attachments.</summary>
internal sealed class CopyPlan
{
    /// <summary>Wanted copies that do not exist yet.</summary>
    internal List<CopySpec> Spawn { get; } = new();

    /// <summary>Existing copies whose placement differs: the object is moved, not respawned.</summary>
    internal List<CopySpec> Move { get; } = new();

    /// <summary>Handles of existing copies nobody wants (removed attachment, surplus duplicate, orphan).</summary>
    internal List<string> Destroy { get; } = new();

    /// <summary>True when nothing has to change.</summary>
    internal bool IsEmpty => Spawn.Count == 0 && Move.Count == 0 && Destroy.Count == 0;

    public override string ToString()
    {
        string text = $"spawn {Spawn.Count}, move {Move.Count}, destroy {Destroy.Count}";
        RuleLog.Verbose($"CopyPlan.ToString: returns '{text}'");
        return text;
    }
}

/// <summary>
///     The pure decisions of the networked copies: the key of a copy, whether two placements are the same, and the plan
///     that turns the existing copies into the wanted ones. No Unity types: the unit tests feed it made-up lists.
/// </summary>
internal static class CopyRules
{
    /// <summary>Numbers in a placement: position x y z, euler x y z, scale.</summary>
    internal const int PlacementLength = 7;

    /// <summary>Two numbers closer than this are the same (the save format keeps 4 decimals).</summary>
    internal const float Tolerance = 0.0005f;

    /// <summary>
    ///     The key of a copy: the attachment's place in the saved list and its prefab. Expected: "0:Prefab".
    /// </summary>
    internal static string KeyOf(int index, string prefab)
    {
        string key = index + ":" + prefab;
        RuleLog.Verbose($"CopyRules.KeyOf: returns {key}");
        return key;
    }

    /// <summary>True when both placements have the same numbers within the tolerance.</summary>
    internal static bool SamePlacement(float[] a, float[] b)
    {
        bool same = a != null && b != null && a.Length == b.Length;
        for (int i = 0; same && i < a.Length; i++)
        {
            same = Math.Abs(a[i] - b[i]) <= Tolerance;
        }

        RuleLog.Verbose($"CopyRules.SamePlacement: returns {same}");
        return same;
    }

    /// <summary>
    ///     What to spawn, move and destroy so the existing copies equal the wanted ones. A wanted copy is matched by
    ///     key; the first existing copy of a key is kept (moved when its placement differs), later ones of the same key
    ///     and every copy no wanted key names are destroyed. Expected outcome: an empty plan when they match.
    /// </summary>
    internal static CopyPlan Diff(IList<CopySpec> wanted, IList<CopySpec> existing)
    {
        var plan = new CopyPlan();
        var kept = new Dictionary<string, CopySpec>();
        foreach (CopySpec copy in existing ?? new List<CopySpec>())
        {
            Classify(copy, kept, plan);
        }

        foreach (CopySpec want in wanted ?? new List<CopySpec>())
        {
            AddWanted(want, kept, plan);
        }

        foreach (CopySpec orphan in kept.Values)
        {
            plan.Destroy.Add(orphan.Handle); // no wanted key names it
        }

        RuleLog.Verbose($"CopyRules.Diff: returns {plan} for {wanted?.Count ?? 0} wanted, " +
                        $"{existing?.Count ?? 0} existing");
        return plan;
    }

    /// <summary>First existing copy of a key is remembered, any further one is a surplus to destroy.</summary>
    private static void Classify(CopySpec copy, Dictionary<string, CopySpec> kept, CopyPlan plan)
    {
        bool surplus = kept.ContainsKey(copy.Key);
        if (surplus)
        {
            plan.Destroy.Add(copy.Handle);
        }
        else
        {
            kept[copy.Key] = copy;
        }

        RuleLog.Verbose($"CopyRules.Classify: {copy.Key} surplus {surplus}");
    }

    /// <summary>A wanted copy is spawned, moved or already right; its existing copy is no longer an orphan.</summary>
    private static void AddWanted(CopySpec want, Dictionary<string, CopySpec> kept, CopyPlan plan)
    {
        bool exists = kept.TryGetValue(want.Key, out CopySpec have);
        if (!exists)
        {
            plan.Spawn.Add(want);
        }
        else if (!have.Equals(want))
        {
            plan.Move.Add(new CopySpec(want.Key, want.Prefab, want.Placement, have.Handle));
        }
        else
        {
            // same key and placement: nothing to do
        }

        kept.Remove(want.Key);
        RuleLog.Verbose($"CopyRules.AddWanted: {want.Key} exists {exists}");
    }
}
