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
    internal static readonly HashSet<string> ScanLogged = new();

    /// <summary>
    ///     Finds the colourable parts of a chest: every renderer material with a _Color, split into base / trim when
    ///     its texture allows.
    /// </summary>
    internal static void Scan(GameObject root, Func<Transform, bool> isAttachment, List<ChestDecorator.Slot> _slots,
        List<ChestDecoratorRendererInfo> _renderers, Dictionary<string, ZoneMap> _zones)
    {
        var slotByKey = new Dictionary<string, ChestDecorator.Slot>();

        // Optional one-time (per chest type) report of what the scan found, to help diagnose "why only 1 part?".
        string prefabName = root.name.Replace("(Clone)", "").Trim();
        StringBuilder log = null;
        if (ModSettings.LogPartScan.Value && ScanLogged.Add(prefabName))
        {
            log = new StringBuilder();
        }

        Transform rootTransform = root.transform;
        int rendererCount = 0;

        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            // attached items are not part of the chest: they must never become colourable parts
            if (isAttachment(r.transform))
            {
                continue;
            }

            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer))
            {
                log?.AppendLine($"  ignored {r.GetType().Name} '{PathOf(r.transform, rootTransform)}'");
                continue;
            }

            // decorations that share the body's texture (Grausten skulls) become their own part through the mesh
            if (ModSettings.SplitParts.Value && GeometryParts.Apply(r))
            {
                log?.AppendLine(
                    $"  '{PathOf(r.transform, rootTransform)}': decoration pieces split into their own part");
            }

            Material[] mats = r.sharedMaterials;
            string[] keys = new string[mats.Length];
            bool any = false;
            rendererCount++;

            log?.AppendLine(
                $"  {r.GetType().Name} '{PathOf(r.transform, rootTransform)}' mesh '{MeshNameOf(r)}', {mats.Length} " +
                $"material slot(s)");

            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null)
                {
                    log?.AppendLine($"    [{i}] <no material>");
                    continue;
                }

                if (!m.HasProperty(ChestDecorator.ColorProperty))
                {
                    log?.AppendLine(
                        $"    [{i}] '{m.name}' shader '{ShaderNameOf(m)}' -> SKIPPED " +
                        $"(no {ChestDecorator.ColorProperty} property)");
                    continue;
                }

                string key = KeyOf(m);
                keys[i] = key;
                any = true;

                bool isNew = !slotByKey.ContainsKey(key);
                string zoneNote = "";
                if (isNew)
                {
                    // One material + one texture often holds both wood and metal: try to split it in two parts.
                    ZoneMap zones = null;
                    string decorName = GeometryParts.PartName(m);
                    if (ModSettings.SplitParts.Value && decorName == null)
                    {
                        zones = ZoneMap.TryGetSplit(m.HasProperty(ChestDecorator.MainTexProperty)
                            ? m.GetTexture(ChestDecorator.MainTexProperty)
                            : null);
                    }

                    if (zones != null)
                    {
                        _zones[key] = zones;
                        zoneNote = " (texture split into 2 parts)";
                        for (int z = 0; z < 2; z++)
                        {
                            var zoneSlot = new ChestDecorator.Slot
                            {
                                Key = ZoneKey(key, z),
                                DisplayName = PrettyName(m.name) + (z == 0 ? " (base)" : " (trim)"),
                                OriginalColor = Opaque(zones.Average[z])
                            };
                            _slots.Add(zoneSlot);
                            if (z == 0)
                            {
                                slotByKey[key] = zoneSlot;
                            }
                        }
                    }
                    else
                    {
                        var slot = new ChestDecorator.Slot
                        {
                            Key = key,
                            DisplayName = decorName ?? PrettyName(m.name),
                            OriginalColor = Opaque(m.GetColor(ChestDecorator.ColorProperty))
                        };
                        slotByKey[key] = slot;
                        _slots.Add(slot);
                    }
                }

                log?.AppendLine(
                    $"    [{i}] '{m.name}' shader '{ShaderNameOf(m)}' {DescribeMainTex(m)} -> part " +
                    $"'{key}'{(isNew ? zoneNote : " (already listed, shares this part)")}");
            }

            if (any)
            {
                _renderers.Add(new ChestDecoratorRendererInfo { Renderer = r, Original = mats, Keys = keys });
            }
        }

        if (log != null)
        {
            ModLog.Info(
                $"Part scan of '{prefabName}': {rendererCount} renderer(s), {_slots.Count} " +
                $"part(s)\n{log.ToString().TrimEnd()}");
        }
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
}
