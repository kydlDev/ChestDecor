// SplitResult.cs - the two cluster centres of a texture part split and the numbers that judge it

using System.Globalization;
using ChestDecor.Core;

namespace ChestDecor.Features.Colours.Domain;

/// <summary>
///     The two cluster centres of a texture part split (A = base, the larger one after <see cref="TwoMeansSplit" />;
///     B = trim) and the numbers that judge whether the split is clear.
/// </summary>
internal sealed class SplitResult
{
    internal float Ax { get; set; }
    internal float Ay { get; set; }
    internal float Bx { get; set; }
    internal float By { get; set; }
    internal int CountA { get; set; }
    internal int CountB { get; set; }
    internal int SolidCount { get; set; }
    internal float Separation { get; set; }
    internal float Ratio { get; set; }
    internal float MinShare { get; set; }

    /// <summary>The log / Info text: "separation 0.40, ratio 5.2, smaller share 12 %".</summary>
    public override string ToString()
    {
        string text = string.Format(CultureInfo.InvariantCulture,
            "separation {0:F2}, ratio {1:F1}, smaller share {2:P0}", Separation, Ratio, MinShare);
        if (RuleLog.IsOn())
        {
            RuleLog.Every("SplitResult.ToString", RuleLog.StatusSeconds,
                $"SplitResult.ToString: returns '{text}' - counts A {CountA}, B {CountB}");
        }

        return text;
    }
}
