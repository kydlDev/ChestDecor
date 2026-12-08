// ChestPartScanner.cs - the part scan of a chest (split from ChestDecorator, class-size rule): which materials can ...

using System;
using System.Collections.Generic;
using System.Text;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Decoration.Infrastructure;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Colours.Infrastructure;

/// <summary>
///     The part scan of a chest (split from ChestDecorator, class-size rule): which materials can be coloured, and the
///     optional LogPartScan report.
/// </summary>
internal static class ChestPartScanner
{
    /// <summary>A texture split into base / trim gives this many parts.</summary>
    private const int ZoneCount = 2;

    internal static readonly HashSet<string> ScanLogged = new();

    /// <summary>
    ///     Finds the colourable parts of a chest: every renderer material with a _Color, split into base / trim when
    ///     its texture allows.
    /// </summary>
    internal static void Scan(GameObject root, Func<Transform, bool> isAttachment, List<ChestDecorator.Slot> slots,
        List<ChestDecoratorRendererInfo> renderers, Dictionary<string, ZoneMap> zones)
    {
        // Optional one-time (per chest type) report of what the scan found, to help diagnose "why only 1 part?".
        string prefabName = root.name.Replace("(Clone)", "").Trim();
        var run = new ScanRun
        {
            Root = root.transform,
            Slots = slots,
            Renderers = renderers,
            Zones = zones,
            Log = ModSettings.LogPartScan.Value && ScanLogged.Add(prefabName) ? new StringBuilder() : null
        };

        int rendererCount = 0;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            // attached items are not part of the chest: they must never become colourable parts
            if (!isAttachment(r.transform) && ScanRenderer(run, r))
            {
                rendererCount++;
            }
        }

        if (run.Log != null)
        {
            ModLog.Info(
                $"Part scan of '{prefabName}': {rendererCount} renderer(s), {slots.Count} " +
                $"part(s)\n{run.Log.ToString().TrimEnd()}");
        }
    }

    /// <summary>Scans one renderer's materials. False for a renderer that cannot be coloured (not a mesh).</summary>
    private static bool ScanRenderer(ScanRun run, Renderer r)
    {
        bool mesh = r is MeshRenderer || r is SkinnedMeshRenderer;
        if (!mesh)
        {
            run.Log?.AppendLine($"  ignored {r.GetType().Name} '{PathOf(r.transform, run.Root)}'");
        }
        else
        {
            // decorations that share the body's texture (Grausten skulls) become their own part through the mesh
            if (ModSettings.SplitParts.Value && GeometryParts.Apply(r))
            {
                run.Log?.AppendLine(
                    $"  '{PathOf(r.transform, run.Root)}': decoration pieces split into their own part");
            }

            ScanMaterials(run, r);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPartScanner.ScanRenderer", RuleLog.StatusSeconds,
                $"ChestPartScanner.ScanRenderer: returns {mesh} - {r.name}");
        }

        return mesh;
    }

    /// <summary>
    ///     Gives every colourable material of the renderer its part key; lists the renderer when any has one.
    /// </summary>
    private static void ScanMaterials(ScanRun run, Renderer r)
    {
        Material[] mats = r.sharedMaterials;
        string[] keys = new string[mats.Length];
        bool any = false;
        run.Log?.AppendLine(
            $"  {r.GetType().Name} '{PathOf(r.transform, run.Root)}' mesh '{MeshNameOf(r)}', {mats.Length} " +
            $"material slot(s)");
        for (int i = 0; i < mats.Length; i++)
        {
            keys[i] = ScanMaterial(run, i, mats[i]);
            any |= keys[i] != null;
        }

        if (any)
        {
            run.Renderers.Add(new ChestDecoratorRendererInfo { Renderer = r, Original = mats, Keys = keys });
        }

        ModLog.Verbose($"ChestPartScanner.ScanMaterials: {r.name}, {mats.Length} slot(s), colourable {any}");
    }

    /// <summary>The part key of material slot <paramref name="i" />, or null when it cannot be coloured.</summary>
    private static string ScanMaterial(ScanRun run, int i, Material m)
    {
        string key = null;
        if (m == null)
        {
            run.Log?.AppendLine($"    [{i}] <no material>");
        }
        else if (!m.HasProperty(ChestDecorator.ColorProperty))
        {
            run.Log?.AppendLine(
                $"    [{i}] '{m.name}' shader '{ShaderNameOf(m)}' -> SKIPPED " +
                $"(no {ChestDecorator.ColorProperty} property)");
        }
        else
        {
            key = KeyOf(m);
            bool isNew = !run.SlotByKey.ContainsKey(key);
            string zoneNote = isNew ? AddSlots(run, key, m) : " (already listed, shares this part)";
            run.Log?.AppendLine(
                $"    [{i}] '{m.name}' shader '{ShaderNameOf(m)}' {DescribeMainTex(m)} -> part '{key}'{zoneNote}");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPartScanner.ScanMaterial", RuleLog.StatusSeconds,
                $"ChestPartScanner.ScanMaterial: returns {key ?? "null"} for slot {i}");
        }

        return key;
    }

    /// <summary>
    ///     Lists the part(s) of a new material: one, or base + trim when one material and one texture hold both wood
    ///     and metal. Returns the note for the scan report.
    /// </summary>
    private static string AddSlots(ScanRun run, string key, Material m)
    {
        string decorName = GeometryParts.PartName(m);
        ZoneMap zones = null;
        if (ModSettings.SplitParts.Value && decorName == null)
        {
            zones = ZoneMap.TryGetSplit(m.HasProperty(ChestDecorator.MainTexProperty)
                ? m.GetTexture(ChestDecorator.MainTexProperty)
                : null);
        }

        string note = "";
        if (zones != null)
        {
            AddZoneSlots(run, key, m, zones);
            note = " (texture split into 2 parts)";
        }
        else
        {
            var slot = new ChestDecorator.Slot
            {
                Key = key,
                DisplayName = decorName ?? PrettyName(m.name),
                OriginalColor = Opaque(m.GetColor(ChestDecorator.ColorProperty))
            };
            run.SlotByKey[key] = slot;
            run.Slots.Add(slot);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPartScanner.AddSlots", RuleLog.StatusSeconds,
                $"ChestPartScanner.AddSlots: returns '{note}' for '{key}'");
        }

        return note;
    }

    /// <summary>The base and the trim part of a split material.</summary>
    private static void AddZoneSlots(ScanRun run, string key, Material m, ZoneMap zones)
    {
        run.Zones[key] = zones;
        for (int z = 0; z < ZoneCount; z++)
        {
            var zoneSlot = new ChestDecorator.Slot
            {
                Key = ZoneKey(key, z),
                DisplayName = PrettyName(m.name) + (z == 0 ? " (base)" : " (trim)"),
                OriginalColor = Opaque(zones.Average[z])
            };
            run.Slots.Add(zoneSlot);
            if (z == 0)
            {
                run.SlotByKey[key] = zoneSlot;
            }
        }

        ModLog.Verbose($"ChestPartScanner.AddZoneSlots: '{key}' split into {ZoneCount} parts");
    }

    internal static string PathOf(Transform t, Transform root)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestPartScanner.PathOf(t={t}, root={root})");
        }

        if (t == root)
        {
            string returnedAt125 = t.name;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestPartScanner.PathOf: returns {returnedAt125} (line 125)");
            }

            return returnedAt125;
        }

        string path = t.name;
        for (Transform p = t.parent; p != null && p != root; p = p.parent)
        {
            path = p.name + "/" + path;
        }

        {
            string returnedAt129 = path;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestPartScanner.PathOf: returns {returnedAt129} (line 129)");
            }

            return returnedAt129;
        }
    }

    internal static string MeshNameOf(Renderer r)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestPartScanner.MeshNameOf(r={r})");
        }

        Mesh mesh = null;
        var skinned = r as SkinnedMeshRenderer;
        if (skinned != null)
        {
            mesh = skinned.sharedMesh;
        }
        else
        {
            MeshFilter filter = r.GetComponent<MeshFilter>();
            if (filter != null)
            {
                mesh = filter.sharedMesh;
            }
        }

        {
            string returnedAt143 = mesh != null ? mesh.name : "?";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestPartScanner.MeshNameOf: returns {returnedAt143} (line 143)");
            }

            return returnedAt143;
        }
    }

    internal static string ShaderNameOf(Material m)
    {
        string returnedAt218 = m.shader != null ? m.shader.name : "?";
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPartScanner.ShaderNameOf:218", RuleLog.StatusSeconds,
                $"ChestPartScanner.ShaderNameOf: returns {returnedAt218}");
        }

        return returnedAt218;
    }

    internal static string DescribeMainTex(Material m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestPartScanner.DescribeMainTex(m={m})");
        }

        if (!m.HasProperty(ChestDecorator.MainTexProperty))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"ChestPartScanner.DescribeMainTex: returns \"(no _MainTex)\" (line 151) - inputs (m={m})");
            }

            return "(no _MainTex)";
        }

        Texture tex = m.GetTexture(ChestDecorator.MainTexProperty);
        {
            string returnedAt153 = tex != null ? $"_MainTex '{tex.name}' {tex.width}x{tex.height}" : "(_MainTex empty)";
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestPartScanner.DescribeMainTex: returns {returnedAt153} (line 153)");
            }

            return returnedAt153;
        }
    }

    /// <summary>The colour with full alpha (a part's starting colour in the picker).</summary>
    private static Color Opaque(Color c)
    {
        c.a = 1f;
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPartScanner.Opaque", RuleLog.StatusSeconds, $"ChestPartScanner.Opaque: returns {c}");
        }

        return c;
    }

    internal static string ZoneKey(string materialKey, int zone)
    {
        string returnedAt253 = materialKey + "#" + zone;
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPartScanner.ZoneKey:253", RuleLog.StatusSeconds,
                $"ChestPartScanner.ZoneKey: returns {returnedAt253}");
        }

        return returnedAt253;
    }

    internal static string StripInstance(string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestPartScanner.StripInstance(name={name})");
        }

        const string suffix = " (Instance)";
        while (name.EndsWith(suffix, StringComparison.Ordinal))
        {
            name = name.Substring(0, name.Length - suffix.Length);
        }

        {
            string returnedAt164 = name.Trim();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestPartScanner.StripInstance: returns {returnedAt164} (line 164)");
            }

            return returnedAt164;
        }
    }

    internal static string KeyOf(Material m)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestPartScanner.KeyOf(m={m})");
        }

        string n = StripInstance(m.name).ToLowerInvariant();
        // keep the separators used by the serialised format out of keys
        {
            string key = n.Replace(';', '_').Replace('=', '_');
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestPartScanner.KeyOf: returns {key} (line 172)");
            }

            return key;
        }
    }

    internal static string PrettyName(string materialName)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestPartScanner.PrettyName(materialName={materialName})");
        }

        string n = StripInstance(materialName).Replace('_', ' ').Trim();
        if (n.Length == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose(
                    $"ChestPartScanner.PrettyName: returns \"Part\" (line 179) - inputs (materialName={materialName})");
            }

            return "Part";
        }

        {
            string returnedAt180 = char.ToUpperInvariant(n[0]) + n.Substring(1);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ChestPartScanner.PrettyName: returns {returnedAt180} (line 180)");
            }

            return returnedAt180;
        }
    }

    /// <summary>What one scan fills in, and its optional report.</summary>
    private sealed class ScanRun
    {
        internal StringBuilder Log;
        internal List<ChestDecoratorRendererInfo> Renderers;
        internal Transform Root;
        internal List<ChestDecorator.Slot> Slots;
        internal Dictionary<string, ZoneMap> Zones;
        internal Dictionary<string, ChestDecorator.Slot> SlotByKey { get; } = new();
    }
}
