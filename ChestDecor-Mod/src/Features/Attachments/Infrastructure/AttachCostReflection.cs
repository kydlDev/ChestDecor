// AttachCostReflection.cs - Finds the game's own Player methods by reflection and builds their arguments (signatures
// changed between game versions).

using System;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Finds the game's own Player methods by reflection and builds their arguments (signatures changed between game
///     versions).
/// </summary>
internal static class AttachCostReflection
{
    internal static MethodInfo Find(Type type, string name, Type firstParam)
    {
        MethodInfo found = null;
        for (Type owner = type; owner != null && found == null; owner = owner.BaseType)
        {
            foreach (MethodInfo m in AccessTools.GetDeclaredMethods(owner))
            {
                if (!m.IsStatic && m.Name == name && FirstParamMatches(m.GetParameters(), firstParam))
                {
                    found = m;
                    break;
                }
            }
        }

        ModLog.Verbose(
            $"AttachCostReflection.Find: returns {(found != null ? found.ToString() : "null")} - " +
            $"{type.Name}.{name}({firstParam?.Name ?? "no parameters"})");
        return found;
    }

    /// <summary>
    ///     No parameters when <paramref name="firstParam" /> is null, else the first one is of that type.
    /// </summary>
    private static bool FirstParamMatches(ParameterInfo[] ps, Type firstParam)
    {
        bool match = firstParam == null ? ps.Length == 0 : ps.Length > 0 && ps[0].ParameterType == firstParam;
        ModLog.Verbose($"AttachCostReflection.FirstParamMatches: returns {match} - {ps.Length} parameter(s), wanted " +
                       $"{firstParam?.Name ?? "none"}");
        return match;
    }

    /// <summary>
    ///     Arguments for a game method whose exact signature differs between versions: the first one is given, the rest
    ///     are filled in by type / name (quality 1, amount 1, no flags, the requested enum mode).
    /// </summary>
    internal static object[] BuildArgs(MethodInfo method, object first, string enumMode = AttachCost.CanBuildMode)
    {
        ParameterInfo[] ps = method.GetParameters();
        object[] args = new object[ps.Length];
        args[0] = first;
        for (int i = 1; i < ps.Length; i++)
        {
            args[i] = DefaultArg(ps[i], enumMode);
        }

        ModLog.Verbose(
            $"AttachCostReflection.BuildArgs: returns {args.Length} argument(s) for {method.Name}, mode {enumMode}");
        return args;
    }

    /// <summary>
    ///     One filled-in argument: the enum mode, false, quality / amount 1, the default, or the type's default.
    /// </summary>
    private static object DefaultArg(ParameterInfo p, string enumMode)
    {
        Type t = p.ParameterType;
        object value;
        if (t.IsEnum)
        {
            value = Enum.Parse(t, enumMode);
        }
        else if (t == typeof(bool))
        {
            value = false;
        }
        else if (t == typeof(int))
        {
            bool itemQuality = p.Name != null && p.Name.IndexOf("itemQuality", StringComparison.OrdinalIgnoreCase) >= 0;
            value = IntArg(p, itemQuality);
        }
        else if (p.HasDefaultValue)
        {
            value = p.DefaultValue;
        }
        else
        {
            value = t.IsValueType ? Activator.CreateInstance(t) : null;
        }

        ModLog.Verbose($"AttachCostReflection.DefaultArg: returns {value ?? "null"} for {p.Name} ({t.Name})");
        return value;
    }

    /// <summary>itemQuality: its default (or -1 = any); qualityLevel, amount, multiplier: 1.</summary>
    private static object IntArg(ParameterInfo p, bool itemQuality)
    {
        object value = 1;
        if (itemQuality)
        {
            value = p.HasDefaultValue ? p.DefaultValue : AttachCost.AnyQuality;
        }

        ModLog.Verbose($"AttachCostReflection.IntArg: returns {value} for {p.Name}");
        return value;
    }
}
