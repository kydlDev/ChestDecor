// PlacementLimits.cs - where an attached item may be, in the chest's local space

using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Where an attached item may be, in the chest's local space. Everything is measured from the item's MIDDLE (its
///     position: the visible model is centred on it, see AttachVisuals.Build), never from its edges, so turning or
///     resizing an item never changes how far it may go (user, 2026-10-26, after the in-game test with a spear):
///     * Outwards: the middle may be at most <see cref="Margin" /> (10 cm) outside the chest's box, on every side. That
///     is the end of the Left / right, Up / down and Front / back sliders, and it is the same at every rotation and
///     size.
///     * Inwards: the middle may sink at most <see cref="Margin" /> (10 cm) below the chest surface, measured from the
///     nearest side. A flat item (a spear lying down) is then nearly all outside; a standing one can be half inside,
///     like a spike. So the middle always stays in a 20 cm shell around the chest surface. (Before 2026-10-26 the
///     outward limit used the item's rotated edges: a standing spear could go 1 m+ away and every turn changed it.)
/// </summary>
internal static class PlacementLimits
{
    /// <summary>Metres the item's middle may be outside the chest, and metres it may sink into it.</summary>
    internal const float Margin = 0.10f;

    private const float Eps = 0.0005f;

    /// <summary>x, y and z.</summary>
    private const int Axes = 3;

    /// <summary>Lowest allowed position (the item's middle) on an axis: 10 cm outside the chest's low side.</summary>
    internal static float Low(Bounds chest, int axis)
    {
        float returnedAt29 = chest.min[axis] - Margin;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlacementLimits.Low:29", RuleLog.StatusSeconds,
                $"PlacementLimits.Low: returns {returnedAt29}");
        }

        return returnedAt29;
    }

    /// <summary>Highest allowed position (the item's middle) on an axis: 10 cm outside the chest's high side.</summary>
    internal static float High(Bounds chest, int axis)
    {
        float returnedAt35 = chest.max[axis] + Margin;
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlacementLimits.High:35", RuleLog.StatusSeconds,
                $"PlacementLimits.High: returns {returnedAt35}");
        }

        return returnedAt35;
    }

    /// <summary>True when the position is deeper than <see cref="Margin" /> inside the chest.</summary>
    internal static bool TooDeep(Vector3 p, Bounds chest)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlacementLimits.TooDeep", RuleLog.StatusSeconds,
                $"PlacementLimits.TooDeep(p={p}, chest={chest})");
        }

        for (int k = 0; k < Axes; k++)
        {
            float innerLow = chest.min[k] + Margin;
            float innerHigh = chest.max[k] - Margin;

            // Stryker disable once Equality : at innerLow == innerHigh the next line returns false anyway
            if (innerLow >= innerHigh)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PlacementLimits.TooDeep:42", RuleLog.StatusSeconds,
                        $"PlacementLimits.TooDeep: returns false (line 42) - inputs (p={p}, chest={chest})");
                }

                return false;
            } // chest too thin here: nothing is "deep"

            if (p[k] <= innerLow + Eps || p[k] >= innerHigh - Eps)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("PlacementLimits.TooDeep:43", RuleLog.StatusSeconds,
                        $"PlacementLimits.TooDeep: returns false (line 43) - inputs (p={p}, chest={chest})");
                }

                return false;
            } // within 10 cm of a side on this axis
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("PlacementLimits.TooDeep:45", RuleLog.StatusSeconds,
                    $"PlacementLimits.TooDeep: returns true (line 45) - inputs (p={p}, chest={chest})");
            }

            return true;
        }
    }

    /// <summary>Only keeps every axis inside its range (<see cref="Low" /> .. <see cref="High" />).</summary>
    internal static Vector3 ClampToRange(Vector3 p, Bounds chest)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlacementLimits.ClampToRange", RuleLog.StatusSeconds,
                $"PlacementLimits.ClampToRange(p={p}, chest={chest})");
        }

        for (int k = 0; k < Axes; k++)
        {
            p[k] = Mathf.Clamp(p[k], Low(chest, k), High(chest, k));
        }

        {
            Vector3 returnedAt54 = p;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PlacementLimits.ClampToRange:54", RuleLog.StatusSeconds,
                    $"PlacementLimits.ClampToRange: returns {returnedAt54} (line 54)");
            }

            return returnedAt54;
        }
    }

    /// <summary>True when the position breaks neither rule (inside the range, not too deep).</summary>
    internal static bool Allowed(Vector3 p, Bounds chest)
    {
        bool returnedAt114 = ClampToRange(p, chest) == p && !TooDeep(p, chest);
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlacementLimits.Allowed:114", RuleLog.StatusSeconds,
                $"PlacementLimits.Allowed: returns {returnedAt114}");
        }

        return returnedAt114;
    }

    /// <summary>
    ///     Limits a position after the slider of <paramref name="changedAxis" /> was moved. Every axis is kept inside
    ///     its range; if the move would sink the middle too deep, that axis stops at the allowed depth on the side it
    ///     came from ( <paramref name="previous" /> is where the item was before the move).
    /// </summary>
    internal static Vector3 Clamp(Vector3 p, Bounds chest, int changedAxis, Vector3 previous)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlacementLimits.Clamp", RuleLog.StatusSeconds,
                $"PlacementLimits.Clamp(p={p}, chest={chest}, changedAxis={changedAxis}, previous={previous})");
        }

        p = ClampToRange(p, chest);

        if (!TooDeep(p, chest))
        {
            Vector3 returnedAt70 = p;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PlacementLimits.Clamp:70", RuleLog.StatusSeconds,
                    $"PlacementLimits.Clamp: returns {returnedAt70} (line 70)");
            }

            return returnedAt70;
        }

        int a = changedAxis;
        float innerLow = chest.min[a] + Margin;
        float innerHigh = chest.max[a] - Margin;

        float target;
        if (previous[a] <= innerLow)
        {
            target = innerLow;
        }
        else if (previous[a] >= innerHigh)
        {
            target = innerHigh;
        }
        // Stryker disable once Equality : only an exact tie (item in the very middle) is decided differently, either
        // side is right
        else
        {
            target = p[a] - innerLow < innerHigh - p[a] ? innerLow : innerHigh;
        }

        p[a] = target;
        {
            Vector3 returnedAt83 = p;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PlacementLimits.Clamp:83", RuleLog.StatusSeconds,
                    $"PlacementLimits.Clamp: returns {returnedAt83} (line 83)");
            }

            return returnedAt83;
        }
    }

    /// <summary>
    ///     Limits a position that was not produced by a slider (a default spot, an old save): pushes it out the
    ///     shortest way.
    /// </summary>
    internal static Vector3 Clamp(Vector3 p, Bounds chest)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PlacementLimits.Clamp", RuleLog.StatusSeconds,
                $"PlacementLimits.Clamp(p={p}, chest={chest})");
        }

        p = ClampToRange(p, chest);

        if (!TooDeep(p, chest))
        {
            Vector3 returnedAt92 = p;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PlacementLimits.Clamp:92", RuleLog.StatusSeconds,
                    $"PlacementLimits.Clamp: returns {returnedAt92} (line 92)");
            }

            return returnedAt92;
        }

        int bestAxis = 0;
        float bestTarget = 0f;
        float bestDistance = float.MaxValue;
        for (int k = 0; k < Axes; k++)
        {
            float innerLow = chest.min[k] + Margin;
            float innerHigh = chest.max[k] - Margin;

            float toLow = p[k] - innerLow;
            float toHigh = innerHigh - p[k];
            // Stryker disable Equality : < vs <= only decide exact ties between equally short ways out
            if (toLow < bestDistance)
            {
                bestDistance = toLow;
                bestAxis = k;
                bestTarget = innerLow;
            }

            // Stryker restore Equality Stryker disable once Equality : as above
            if (toHigh < bestDistance)
            {
                bestDistance = toHigh;
                bestAxis = k;
                bestTarget = innerHigh;
            }
        }

        p[bestAxis] = bestTarget;
        {
            Vector3 returnedAt112 = p;
            if (RuleLog.IsOn())
            {
                ModLog.Every("PlacementLimits.Clamp:112", RuleLog.StatusSeconds,
                    $"PlacementLimits.Clamp: returns {returnedAt112} (line 112)");
            }

            return returnedAt112;
        }
    }
}
