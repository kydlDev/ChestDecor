// PartColor.cs - how a chosen colour is applied to a part of the chest

using System;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Colours.Infrastructure;

/// <summary>How a chosen colour is applied to a part of the chest.</summary>
public enum ColorMode
{
    /// <summary>Multiply the colour with the part's existing texture (dark textures stay dark).</summary>
    Tint = 0,

    /// <summary>Repaint the part: keep the texture's shading/detail but replace its colour and darkness.</summary>
    Full = 1
}

/// <summary>The colour chosen for one part of the chest, plus how it is applied.</summary>
public struct PartColor : IEquatable<PartColor>
{
    public Color Rgb;
    public ColorMode Mode;

    public PartColor(Color rgb, ColorMode mode)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("PartColor.PartColor", RuleLog.StatusSeconds, $"PartColor.PartColor(rgb={rgb}, mode={mode})");
        }

        Rgb = new Color(rgb.r, rgb.g, rgb.b, 1f);
        Mode = mode;
    }

    /// <summary>
    ///     Same fields, same value (S3898: no boxing when a caller compares two of them). Expected outcome: true when
    ///     every field is equal.
    /// </summary>
    public bool Equals(PartColor other)
    {
        bool same = (Rgb, Mode).Equals((other.Rgb, other.Mode));

        if (RuleLog.IsOn())
        {
            ModLog.Every("PartColor.Equals", RuleLog.StatusSeconds, $"PartColor.Equals: returns {same}");
        }

        return same;
    }

    public override bool Equals(object obj)
    {
        bool same = obj is PartColor other && Equals(other);

        if (RuleLog.IsOn())
        {
            ModLog.Every("PartColor.Equals(object)", RuleLog.StatusSeconds,
                $"PartColor.Equals(object): returns {same}");
        }

        return same;
    }

    public override int GetHashCode()
    {
        int hash = (Rgb, Mode).GetHashCode();

        if (RuleLog.IsOn())
        {
            ModLog.Every("PartColor.GetHashCode", RuleLog.StatusSeconds, $"PartColor.GetHashCode: returns {hash}");
        }

        return hash;
    }

    public static bool operator ==(PartColor left, PartColor right)
    {
        bool same = left.Equals(right);

        if (RuleLog.IsOn())
        {
            ModLog.Every("PartColor.operator==", RuleLog.StatusSeconds, $"PartColor.operator==: returns {same}");
        }

        return same;
    }

    public static bool operator !=(PartColor left, PartColor right)
    {
        bool differ = !left.Equals(right);

        if (RuleLog.IsOn())
        {
            ModLog.Every("PartColor.operator!=", RuleLog.StatusSeconds, $"PartColor.operator!=: returns {differ}");
        }

        return differ;
    }
}
