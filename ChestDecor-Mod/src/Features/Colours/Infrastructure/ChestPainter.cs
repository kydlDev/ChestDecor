// ChestPainter.cs - the colours on a chest's materials (split from ChestDecorator, class-size rule): material ...

using System.Collections.Generic;
using System.Linq;
using ChestDecor.Core;
using ChestDecor.Features.Decoration.Infrastructure;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Colours.Infrastructure;

/// <summary>
///     The colours on a chest's materials (split from ChestDecorator, class-size rule): material clones, Tint / Full
///     colour and the baked textures of split (base / trim) materials. Local visual only.
/// </summary>
internal sealed class ChestPainter
{
    private static Color32[] _bakeBuffer;

    // recolored texture of a split material (original material -> baked texture)
    private readonly Dictionary<Material, Texture2D> _baked = new();

    private readonly Dictionary<Material, Material> _clones = new();
    private readonly List<ChestDecoratorRendererInfo> _renderers;
    private readonly Dictionary<string, ZoneMap> _zones;

    internal ChestPainter(List<ChestDecoratorRendererInfo> renderers, Dictionary<string, ZoneMap> zones)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.ChestPainter", RuleLog.StatusSeconds,
                $"ChestPainter.ChestPainter(renderers={renderers}, zones={zones})");
        }

        _renderers = renderers;
        _zones = zones;
    }

    /// <summary>
    ///     Puts the colours on the scanned renderers (clones / baked textures are made and freed as needed). Nothing is
    ///     saved.
    /// </summary>
    internal void Paint(IDictionary<string, PartColor> colors)
    {
        var usedOriginals = new HashSet<Material>();
        // every original material is configured only once per call, however many renderers share it
        var replacements = new Dictionary<Material, Material>();
        foreach (ChestDecoratorRendererInfo info in _renderers)
        {
            if (info.Renderer != null)
            {
                info.Renderer.sharedMaterials = Recoloured(info, colors, replacements, usedOriginals);
            }
        }

        int freed = FreeUnused(usedOriginals);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.Paint", RuleLog.StatusSeconds,
                $"ChestPainter.Paint: {_renderers.Count} renderer(s), {usedOriginals.Count} material(s) recoloured, " +
                $"{freed} clone(s) freed");
        }
    }

    /// <summary>
    ///     The materials of one renderer with the recoloured ones in place (its original array when nothing changes).
    ///     Notes every original that got a replacement in <paramref name="usedOriginals" />.
    /// </summary>
    private Material[] Recoloured(ChestDecoratorRendererInfo info, IDictionary<string, PartColor> colors,
        Dictionary<Material, Material> replacements, HashSet<Material> usedOriginals)
    {
        Material[] result = null;
        for (int i = 0; colors != null && i < info.Keys.Length; i++)
        {
            Material replacement = info.Keys[i] != null
                ? ReplacementOf(info.Keys[i], info.Original[i], colors, replacements)
                : null;
            if (replacement != null)
            {
                usedOriginals.Add(info.Original[i]);
                result ??= (Material[])info.Original.Clone();
                result[i] = replacement;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.Recoloured", RuleLog.StatusSeconds,
                $"ChestPainter.Recoloured: returns {(result != null ? "a recoloured" : "the original")} set - " +
                $"{info.Renderer.name}");
        }

        return result ?? info.Original;
    }

    /// <summary>The replacement for <paramref name="original" />, built once per paint call.</summary>
    private Material ReplacementOf(string key, Material original, IDictionary<string, PartColor> colors,
        Dictionary<Material, Material> replacements)
    {
        if (!replacements.TryGetValue(original, out Material replacement))
        {
            replacement = BuildReplacement(key, original, colors);
            replacements[original] = replacement;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.ReplacementOf", RuleLog.StatusSeconds,
                $"ChestPainter.ReplacementOf: returns {replacement} for '{key}'");
        }

        return replacement;
    }

    /// <summary>Frees the clones (and baked textures) that are no longer in use. Returns how many.</summary>
    private int FreeUnused(HashSet<Material> usedOriginals)
    {
        var unused = _clones.Keys.Where(k => !usedOriginals.Contains(k)).ToList();
        foreach (Material key in unused)
        {
            if (_clones[key] != null)
            {
                Object.Destroy(_clones[key]);
            }

            _clones.Remove(key);
            if (_baked.TryGetValue(key, out Texture2D baked))
            {
                FreeBaked(baked);
                _baked.Remove(key);
            }
        }

        ModLog.Verbose($"ChestPainter.FreeUnused: returns {unused.Count} - {_clones.Count} clone(s) still in use");
        return unused.Count;
    }

    /// <summary>Destroys a baked texture (a missing one is fine).</summary>
    private static void FreeBaked(Texture2D baked)
    {
        if (baked != null)
        {
            Object.Destroy(baked);
        }

        ModLog.Verbose($"ChestPainter.FreeBaked: freed {(baked != null ? baked.name : "nothing")}");
    }

    /// <summary>The recoloured material to show instead of <paramref name="original" />, or null to keep it.</summary>
    private Material BuildReplacement(string key, Material original, IDictionary<string, PartColor> colors)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.BuildReplacement", RuleLog.StatusSeconds,
                $"ChestPainter.BuildReplacement(key={key}, original={original}, colors={colors})");
        }

        if (_zones.TryGetValue(key, out ZoneMap map))
        {
            Material zoned = ZoneReplacement(key, original, map, colors);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestPainter.BuildReplacement:zones", RuleLog.StatusSeconds,
                    $"ChestPainter.BuildReplacement: returns {zoned} - '{key}' has zones");
            }

            return zoned;
        }

        if (!colors.TryGetValue(key, out PartColor part))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestPainter.BuildReplacement:104", RuleLog.StatusSeconds,
                    $"ChestPainter.BuildReplacement: returns null (line 104) - inputs (key={key}, " +
                    $"original={original}, colors={colors})");
            }

            return null;
        }

        Material clone = GetClone(original);
        ConfigureClone(clone, original, part);
        {
            Material returnedAt108 = clone;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestPainter.BuildReplacement:108", RuleLog.StatusSeconds,
                    $"ChestPainter.BuildReplacement: returns {returnedAt108} (line 108)");
            }

            return returnedAt108;
        }
    }

    /// <summary>
    ///     The zoned (base / trim) replacement: the zone colours baked into a texture, or null when neither zone has a
    ///     colour. A colour stored under the material's own key (not a base / trim key) applies to the whole material.
    /// </summary>
    private Material ZoneReplacement(string key, Material original, ZoneMap map,
        IDictionary<string, PartColor> colors)
    {
        PartColor? zone0 = ColorOf(colors, ChestDecorator.ZoneKey(key, 0));
        PartColor? zone1 = ColorOf(colors, ChestDecorator.ZoneKey(key, 1));
        if (!zone0.HasValue && !zone1.HasValue)
        {
            zone0 = ColorOf(colors, key);
            zone1 = zone0;
        }

        Material clone = null;
        if (zone0.HasValue || zone1.HasValue)
        {
            clone = GetClone(original);
            ConfigureBaked(clone, original, map, zone0, zone1);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.ZoneReplacement", RuleLog.StatusSeconds,
                $"ChestPainter.ZoneReplacement: returns {clone} - '{key}' base {zone0.HasValue}, " +
                $"trim {zone1.HasValue}");
        }

        return clone;
    }

    /// <summary>The colour stored under <paramref name="key" />, or null.</summary>
    private static PartColor? ColorOf(IDictionary<string, PartColor> colors, string key)
    {
        PartColor? found = colors.TryGetValue(key, out PartColor c) ? c : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.ColorOf", RuleLog.StatusSeconds,
                $"ChestPainter.ColorOf: returns {(found.HasValue ? found.Value.ToString() : "null")} for '{key}'");
        }

        return found;
    }

    /// <summary>Bakes the zone colours into a texture of its own and puts it on the clone.</summary>
    private void ConfigureBaked(Material clone, Material original, ZoneMap map, PartColor? zone0, PartColor? zone1)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.ConfigureBaked", RuleLog.StatusSeconds,
                $"ChestPainter.ConfigureBaked(clone={clone}, original={original}, map={map}, zone0={zone0}, " +
                $"zone1={zone1})");
        }

        if (!_baked.TryGetValue(original, out Texture2D texture) || texture == null)
        {
            texture = new Texture2D(map.Width, map.Height, TextureFormat.RGBA32, true)
            {
                name = map.TextureName + "_ChestDecorBaked",
                hideFlags = HideFlags.HideAndDontSave
            };

            Texture source = original.GetTexture(ChestDecorator.MainTexProperty);
            if (source != null)
            {
                texture.wrapMode = source.wrapMode;
                texture.filterMode = source.filterMode;
                texture.anisoLevel = source.anisoLevel;
            }

            _baked[original] = texture;
        }

        Color32[] buffer = BakeBuffer(map.Pixels.Length);
        Color originalColor = original.GetColor(ChestDecorator.ColorProperty);
        map.Bake(zone0, zone1, new Color(originalColor.r, originalColor.g, originalColor.b, 1f), buffer);

        texture.SetPixels32(buffer);
        texture.Apply(true, false);

        clone.SetTexture(ChestDecorator.MainTexProperty, texture);
        clone.SetColor(ChestDecorator.ColorProperty,
            new Color(1f, 1f, 1f, originalColor.a)); // the colours are in the texture
    }

    /// <summary>
    ///     Tint: the material keeps its texture and only gets a new _Color (texture x colour). Full: the material gets
    ///     the neutral (brightness-only) copy of its texture, so the picked colour is what you actually see, even on
    ///     dark textures. Falls back to Tint if the texture can't be processed.
    /// </summary>
    private static void ConfigureClone(Material clone, Material original, PartColor part)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.ConfigureClone", RuleLog.StatusSeconds,
                $"ChestPainter.ConfigureClone(clone={clone}, original={original}, part={part})");
        }

        float alpha = original.GetColor(ChestDecorator.ColorProperty).a;
        Color rgb = part.Rgb;

        bool hasTexSlot = original.HasProperty(ChestDecorator.MainTexProperty);
        Texture originalTex = hasTexSlot ? original.GetTexture(ChestDecorator.MainTexProperty) : null;

        if (part.Mode == ColorMode.Full && originalTex != null &&
            NeutralTextures.TryGet(originalTex, out NeutralTextureEntry neutral))
        {
            clone.SetTexture(ChestDecorator.MainTexProperty, neutral.Texture);
            rgb = new Color(rgb.r * neutral.Gain, rgb.g * neutral.Gain, rgb.b * neutral.Gain, 1f);
        }
        else if (hasTexSlot)
        {
            // (re)store the real texture, the clone may have been in Full mode before
            clone.SetTexture(ChestDecorator.MainTexProperty, originalTex);
        }
        else
        {
            // no texture slot: the colour alone tints the material
        }

        clone.SetColor(ChestDecorator.ColorProperty, new Color(rgb.r, rgb.g, rgb.b, alpha));
    }

    /// <summary>The one shared bake buffer, grown to <paramref name="length" /> pixels when needed.</summary>
    private static Color32[] BakeBuffer(int length)
    {
        if (_bakeBuffer == null || _bakeBuffer.Length != length)
        {
            _bakeBuffer = new Color32[length];
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.BakeBuffer", RuleLog.StatusSeconds,
                $"ChestPainter.BakeBuffer: returns {_bakeBuffer.Length} pixel(s)");
        }

        return _bakeBuffer;
    }

    private Material GetClone(Material original)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.GetClone", RuleLog.StatusSeconds, $"ChestPainter.GetClone(original={original})");
        }

        if (!_clones.TryGetValue(original, out Material clone) || clone == null)
        {
            clone = new Material(original);
            clone.name = original.name + " (ChestDecor)";
            _clones[original] = clone;
        }

        {
            Material returnedAt183 = clone;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ChestPainter.GetClone:183", RuleLog.StatusSeconds,
                    $"ChestPainter.GetClone: returns {returnedAt183} (line 183)");
            }

            return returnedAt183;
        }
    }

    internal void DestroyClones()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ChestPainter.DestroyClones: destroying {_clones.Count} clone(s)");
        }

        foreach (Material clone in _clones.Values)
        {
            if (clone != null)
            {
                Object.Destroy(clone);
            }
        }

        _clones.Clear();

        foreach (Texture2D baked in _baked.Values)
        {
            if (baked != null)
            {
                Object.Destroy(baked);
            }
        }

        _baked.Clear();
    }
}
