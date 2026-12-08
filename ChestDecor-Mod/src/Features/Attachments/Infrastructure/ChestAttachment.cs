// ChestAttachment.cs - one item attached to a chest: which prefab to show and where it sits, in the chest's own ...

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     One item attached to a chest: which prefab to show and where it sits, in the chest's own local space. Stored in
///     the chest's ZDO so it persists with the world and syncs to other players that have the mod.
/// </summary>
internal sealed class ChestAttachment
{
    internal const float MinScale = 0.05f;
    internal const float MaxScale = 2f;
    internal const int DefaultMaxEntries = 16;
    private const int NumberFields = 7; // px py pz rx ry rz scale, fields 1..7
    private const int MinFields = 1 + NumberFields; // prefab + the numbers
    private const int PaidField = 8;
    private const int PositionStart = 0; // indexes into the seven numbers
    private const int EulerStart = 3;
    private const int ScaleIndex = 6;
    private const int YOffset = 1;
    private const int ZOffset = 2;
    private const int CostField = 9;

    /// <summary>Safety limit for one stored amount, so a damaged save can't spawn an absurd number of items.</summary>
    internal const int MaxPaidAmount = 100000;

    /// <summary>
    ///     The exact materials that were paid when this attachment was created (empty when it was free). A refund
    ///     returns exactly these, so changing a recipe, a build cost or the config after crafting can never change what
    ///     comes back. Null on an attachment saved without its cost: that one is refunded from the current catalog
    ///     until the chest's owner records it (see ChestDecorator.RecordUnrecordedCosts), after which it no longer
    ///     depends on the catalog.
    /// </summary>
    internal List<PaidMaterial> Cost { get; set; }

    internal Vector3 Euler { get; set; }

    /// <summary>
    ///     True when the player really paid for this attachment, false when it was attached for free (Free Attachments
    ///     setting or the game's no-cost cheat). Only a paid attachment is refunded when it is removed, so attaching
    ///     for free and removing later can't produce materials. Attachments saved before this existed count as paid.
    /// </summary>
    internal bool Paid { get; set; } = true;

    internal Vector3 Position { get; set; }
    internal string Prefab { get; set; }
    internal float Scale { get; set; } = 1f;

    internal ChestAttachment Clone()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachment.Clone", RuleLog.StatusSeconds,
                $"ChestAttachment.Clone: cost entries={(Cost != null ? Cost.Count : 0)}");
        }

        var copy = (ChestAttachment)MemberwiseClone();
        if (Cost != null)
        {
            copy.Cost = new List<PaidMaterial>(Cost); // the list must not be shared
        }

        {
            ChestAttachment returnedAt49 = copy;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachment.Clone:49", RuleLog.StatusSeconds,
                    $"ChestAttachment.Clone: returns {returnedAt49} (line 49)");
            }

            return returnedAt49;
        }
    }

    /// <summary>
    ///     Takes over what was paid (and whether anything was) from another attachment, e.g. when a position is reset.
    /// </summary>
    internal void CopyPaymentFrom(ChestAttachment other)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestAttachment.CopyPaymentFrom(other={other})");
        }

        if (other == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestAttachment.CopyPaymentFrom: returns (line 56) - inputs (other={other})");
            }

            return;
        }

        Paid = other.Paid;
        Cost = other.Cost != null ? new List<PaidMaterial>(other.Cost) : null;
    }

    internal static List<ChestAttachment> CloneList(IList<ChestAttachment> source)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachment.CloneList", RuleLog.StatusSeconds,
                $"ChestAttachment.CloneList(source={source})");
        }

        var result = new List<ChestAttachment>();
        if (source == null)
        {
            List<ChestAttachment> returnedAt65 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachment.CloneList:65", RuleLog.StatusSeconds,
                    $"ChestAttachment.CloneList: returns {returnedAt65} (line 65)");
            }

            return returnedAt65;
        }

        foreach (ChestAttachment item in source)
        {
            result.Add(item.Clone());
        }

        {
            List<ChestAttachment> returnedAt67 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachment.CloneList:67", RuleLog.StatusSeconds,
                    $"ChestAttachment.CloneList: returns {returnedAt67} (line 67)");
            }

            return returnedAt67;
        }
    }

    // ------------------------------------------------------------------------------------------------ Serialisation:
    // prefab|px|py|pz|rx|ry|rz|scale|paid|cost;prefab2|...
    //   paid = 1 / 0 (no paid field counts as paid)
    //   cost = name:amount,name:amount (names URL-escaped); an empty cost field means "paid nothing";
    //          no cost field at all means "not recorded"
    // ------------------------------------------------------------------------------------------------

    internal static string Serialize(IList<ChestAttachment> list)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachment.Serialize", RuleLog.StatusSeconds, $"ChestAttachment.Serialize(list={list})");
        }

        if (list == null || list.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachment.Serialize:80", RuleLog.StatusSeconds,
                    $"ChestAttachment.Serialize: returns \"\" (line 80) - inputs (list={list})");
            }

            return "";
        }

        var sb = new StringBuilder();
        foreach (ChestAttachment a in list)
        {
            AppendEntry(sb, a);
        }

        {
            string returnedAt94 = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachment.Serialize:94", RuleLog.StatusSeconds,
                    $"ChestAttachment.Serialize: returns {returnedAt94} (line 94)");
            }

            return returnedAt94;
        }
    }

    /// <summary>
    ///     One attachment in the save format. Expected outcome: returns whether it was written (it has a prefab).
    /// </summary>
    private static bool AppendEntry(StringBuilder sb, ChestAttachment a)
    {
        if (a == null || string.IsNullOrEmpty(a.Prefab))
        {
            ModLog.Verbose($"ChestAttachment.AppendEntry: returns false - no attachment or no prefab ({a})");
            return false;
        }

        if (sb.Length > 0)
        {
            sb.Append(';');
        }

        sb.Append(a.Prefab.Replace(';', '_').Replace('|', '_'));
        Append(sb, a.Position.x);
        Append(sb, a.Position.y);
        Append(sb, a.Position.z);
        Append(sb, a.Euler.x);
        Append(sb, a.Euler.y);
        Append(sb, a.Euler.z);
        Append(sb, a.Scale);
        sb.Append('|').Append(a.Paid ? '1' : '0');
        if (a.Cost != null)
        {
            sb.Append('|').Append(SerializeCost(a.Cost)); // null = not recorded: no field at all
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachment.AppendEntry", RuleLog.StatusSeconds,
                $"ChestAttachment.AppendEntry: returns true - {a.Prefab}, cost recorded {a.Cost != null}");
        }

        return true;
    }

    private static string SerializeCost(IList<PaidMaterial> cost)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachment.SerializeCost", RuleLog.StatusSeconds,
                $"ChestAttachment.SerializeCost(cost={cost})");
        }

        var sb = new StringBuilder();
        foreach (PaidMaterial m in cost)
        {
            if (string.IsNullOrEmpty(m.Prefab) || m.Amount <= 0)
            {
                continue;
            }

            if (sb.Length > 0)
            {
                sb.Append(',');
            }

            // escaped so the name can never contain the ; | , : separators of the save format
            sb.Append(Uri.EscapeDataString(m.Prefab)).Append(':')
                .Append(Mathf.Min(m.Amount, MaxPaidAmount).ToString(CultureInfo.InvariantCulture));
        }

        {
            string returnedAt109 = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachment.SerializeCost:109", RuleLog.StatusSeconds,
                    $"ChestAttachment.SerializeCost: returns {returnedAt109} (line 109)");
            }

            return returnedAt109;
        }
    }

    private static List<PaidMaterial> ParseCost(string text)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachment.ParseCost", RuleLog.StatusSeconds, $"ChestAttachment.ParseCost(text={text})");
        }

        var result = new List<PaidMaterial>();
        if (string.IsNullOrEmpty(text))
        {
            List<PaidMaterial> returnedAt116 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachment.ParseCost:116", RuleLog.StatusSeconds,
                    $"ChestAttachment.ParseCost: returns {returnedAt116} (line 116)");
            }

            return returnedAt116;
        }

        foreach (string part in text.Split(','))
        {
            int colon = part.LastIndexOf(':');
            // Stryker disable once Equality : a colon at 0 gives an empty name, which the next check drops as well
            if (colon <= 0)
            {
                continue;
            }

            string name = Uri.UnescapeDataString(part.Substring(0, colon));
            // Stryker disable once all : safety net - after the colon check the escaped name is never empty
            if (name.Length == 0)
            {
                continue;
            }

            if (!int.TryParse(part.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out int amount) || amount <= 0)
            {
                continue;
            }

            result.Add(new PaidMaterial(name, Mathf.Min(amount, MaxPaidAmount)));
        }

        {
            List<PaidMaterial> returnedAt133 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachment.ParseCost:133", RuleLog.StatusSeconds,
                    $"ChestAttachment.ParseCost: returns {returnedAt133} (line 133)");
            }

            return returnedAt133;
        }
    }

    private static void Append(StringBuilder sb, float value)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachment.Append", RuleLog.StatusSeconds,
                $"ChestAttachment.Append(sb={sb}, value={value})");
        }

        sb.Append('|').Append(value.ToString("0.####", CultureInfo.InvariantCulture));
    }

    internal static List<ChestAttachment> Parse(string data)
    {
        List<ChestAttachment> list = Parse(data, DefaultMaxEntries);
        ModLog.Verbose(
            $"ChestAttachment.Parse: returns {list.Count} attachment(s) (default limit {DefaultMaxEntries})");
        return list;
    }

    internal static List<ChestAttachment> Parse(string data, int max)
    {
        var result = new List<ChestAttachment>();
        if (string.IsNullOrEmpty(data))
        {
            List<ChestAttachment> returnedAt145 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachment.Parse:145", RuleLog.StatusSeconds,
                    $"ChestAttachment.Parse: returns {returnedAt145} (line 145)");
            }

            return returnedAt145;
        }

        foreach (string entry in data.Split(';'))
        {
            if (result.Count >= max)
            {
                ModLog.Verbose(
                    "ChestAttachment.Parse: more than " + max + " stored attachments, the rest is not loaded");
                break;
            }

            ChestAttachment parsed = ParseEntry(entry);
            if (parsed != null)
            {
                result.Add(parsed);
            }
        }

        {
            List<ChestAttachment> returnedAt172 = result;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestAttachment.Parse:172", RuleLog.StatusSeconds,
                    $"ChestAttachment.Parse: returns {returnedAt172} (line 172)");
            }

            return returnedAt172;
        }
    }

    /// <summary>
    ///     One saved entry. Expected outcome: the attachment, or null when the entry is damaged (too few fields, no
    ///     prefab, a number that is not finite).
    /// </summary>
    private static ChestAttachment ParseEntry(string entry)
    {
        string[] f = entry.Split('|');
        // Stryker disable once all : 'entry.Length > 0' only keeps an empty entry (trailing ';') out of the debug log
        if (f.Length < MinFields || f[0].Length == 0)
        {
            if (entry.Length > 0)
            {
                ModLog.Verbose(
                    "ChestAttachment.ParseEntry: entry '" + entry + "' skipped (too few fields or no prefab)");
            }

            return null;
        }

        // px py pz rx ry rz scale. A loop instead of seven 'out var' in one condition: same result, and Stryker can
        // mutate it (with the chained 'out var' every mutation failed to compile, so this save format was not
        // mutation-tested; 2026-10-26)
        float[] v = new float[NumberFields];
        bool readable = true;
        for (int i = 0; i < v.Length && readable; i++)
        {
            readable = Read(f[i + 1], out v[i]);
        }

        if (!readable)
        {
            ModLog.Verbose("ChestAttachment.ParseEntry: entry '" + entry +
                           "' skipped (a position, angle or scale is not a finite number)");
            return null;
        }

        var a = new ChestAttachment
        {
            Prefab = f[0],
            Position = Vec(v, PositionStart),
            Euler = Vec(v, EulerStart),
            Scale = Mathf.Clamp(v[ScaleIndex], MinScale, MaxScale),
            Paid = f.Length <= PaidField || f[PaidField] != "0", // saves from before the paid flag count as paid
            Cost = f.Length > CostField ? ParseCost(f[CostField]) : null // saves from before the cost have none
        };
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachment.ParseEntry", RuleLog.StatusSeconds,
                $"ChestAttachment.ParseEntry: returns {a.Prefab} - {f.Length} field(s), paid {a.Paid}");
        }

        return a;
    }

    private static Vector3 Vec(float[] v, int start)
    {
        var vec = new Vector3(v[start], v[start + YOffset], v[start + ZOffset]);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachment.Vec", RuleLog.StatusSeconds,
                $"ChestAttachment.Vec: returns {vec} - start {start}");
        }

        return vec;
    }

    private static bool Read(string text, out float value)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestAttachment.Read", RuleLog.StatusSeconds, $"ChestAttachment.Read(text={text})");
        }

        // "NaN" and "Infinity" parse as valid floats, but an item at such a position / size can't be shown or measured
        // (every limit calculation would turn into NaN too), so a damaged entry is skipped like any other unreadable
        // one.
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
               && !float.IsNaN(value) && !float.IsInfinity(value);
    }

    internal static bool Same(IList<ChestAttachment> a, IList<ChestAttachment> b)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestAttachment.Same(a={a}, b={b})");
        }

        {
            bool returnedAt188 = string.Equals(Serialize(a), Serialize(b), StringComparison.Ordinal);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestAttachment.Same: returns {returnedAt188} (line 188)");
            }

            return returnedAt188;
        }
    }
}
