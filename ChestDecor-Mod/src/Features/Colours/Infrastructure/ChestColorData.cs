// ChestColorData.cs - the saved colour format of a chest (split from ChestDecorator, class-size rule): ...

using System;
using System.Collections.Generic;
using System.Text;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Colours.Infrastructure;

/// <summary>
///     The saved colour format of a chest (split from ChestDecorator, class-size rule): key=RRGGBB;key2=RRGGBB,f (no
///     suffix = Tint, ",f" = Full colour).
/// </summary>
internal static class ChestColorData
{
    // ------------------------------------------------------------------------------------------------ Serialisation:
    // key=RRGGBB;key2=RRGGBB,f
    //   no suffix = Tint, ",f" = Full colour
    // ------------------------------------------------------------------------------------------------

    internal const string FullSuffix = ",f";

    internal static string Serialize(IDictionary<string, PartColor> colors)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestColorData.Serialize", RuleLog.StatusSeconds,
                $"ChestColorData.Serialize(colors={colors})");
        }

        if (colors == null || colors.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestColorData.Serialize:25", RuleLog.StatusSeconds,
                    $"ChestColorData.Serialize: returns \"\" (line 25) - inputs (colors={colors})");
            }

            return "";
        }

        var keys = new List<string>(colors.Keys);
        keys.Sort(StringComparer.Ordinal);

        var sb = new StringBuilder();
        foreach (string key in keys)
        {
            PartColor part = colors[key];
            if (sb.Length > 0)
            {
                sb.Append(';');
            }

            sb.Append(key).Append('=').Append(ColorUtility.ToHtmlStringRGB(part.Rgb));
            if (part.Mode == ColorMode.Full)
            {
                sb.Append(FullSuffix);
            }
        }

        {
            string toString = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestColorData.Serialize:38", RuleLog.StatusSeconds,
                    $"ChestColorData.Serialize: returns {toString} (line 38)");
            }

            return toString;
        }
    }

    internal static Dictionary<string, PartColor> Parse(string data)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestColorData.Parse", RuleLog.StatusSeconds, $"ChestColorData.Parse(data={data})");
        }

        var result = new Dictionary<string, PartColor>();
        if (string.IsNullOrEmpty(data))
        {
            Dictionary<string, PartColor> parse = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestColorData.Parse:45", RuleLog.StatusSeconds,
                    $"ChestColorData.Parse: returns {parse} (line 45)");
            }

            return parse;
        }

        foreach (string entry in data.Split(';'))
        {
            int idx = entry.IndexOf('=');
            if (idx <= 0)
            {
                continue;
            }

            string key = entry.Substring(0, idx);
            string value = entry.Substring(idx + 1);

            ColorMode mode = ColorMode.Tint;
            int comma = value.IndexOf(',');
            if (comma >= 0)
            {
                if (string.Equals(value.Substring(comma), FullSuffix, StringComparison.OrdinalIgnoreCase))
                {
                    mode = ColorMode.Full;
                }

                value = value.Substring(0, comma);
            }

            if (ColorUtility.TryParseHtmlString("#" + value, out Color color))
            {
                result[key] = new PartColor(color, mode);
            }
        }

        {
            Dictionary<string, PartColor> parseResult = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestColorData.Parse:67", RuleLog.StatusSeconds,
                    $"ChestColorData.Parse: returns {parseResult} (line 67)");
            }

            return parseResult;
        }
    }

    internal static bool SameColors(IDictionary<string, PartColor> a, IDictionary<string, PartColor> b)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestColorData.SameColors", RuleLog.StatusSeconds,
                $"ChestColorData.SameColors(a={a}, b={b})");
        }

        {
            bool equals = string.Equals(Serialize(a), Serialize(b), StringComparison.Ordinal);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestColorData.SameColors:73", RuleLog.StatusSeconds,
                    $"ChestColorData.SameColors: returns {equals} (line 73)");
            }

            return equals;
        }
    }

    internal static Dictionary<string, PartColor> Clone(IDictionary<string, PartColor> source)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestColorData.Clone", RuleLog.StatusSeconds, $"ChestColorData.Clone(source={source})");
        }

        {
            Dictionary<string, PartColor> clone = source == null
                ? new Dictionary<string, PartColor>()
                : new Dictionary<string, PartColor>(source);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestColorData.Clone:79", RuleLog.StatusSeconds,
                    $"ChestColorData.Clone: returns {clone} (line 79)");
            }

            return clone;
        }
    }
}
