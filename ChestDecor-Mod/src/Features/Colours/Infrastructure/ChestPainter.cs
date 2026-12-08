// ChestPainter.cs - the colours on a chest's materials (split from ChestDecorator, class-size rule): material ...

using System.Collections.Generic;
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
        if (RuleLog.IsOn())
        {
            ModLog.Every("ChestPainter.Paint", RuleLog.StatusSeconds, $"ChestPainter.Paint(colors={colors})");
        }

        var usedOriginals = new HashSet<Material>();
        // every original material is configured only once per call, however many renderers share it
        var replacements = new Dictionary<Material, Material>();

        foreach (ChestDecoratorRendererInfo info in _renderers)
        {
            if (info.Renderer == null)
            {
                continue;
            }

            Material[] result = null;
            for (int i = 0; i < info.Keys.Length; i++)
            {
                string key = info.Keys[i];
                if (key == null || colors == null)
                {
                    continue;
                }

                Material original = info.Original[i];
                if (!replacements.TryGetValue(original, out Material replacement))
                {
                    replacement = BuildReplacement(key, original, colors);
                    replacements[original] = replacement;
                }

                if (replacement == null)
                {
                    continue;
                }

                usedOriginals.Add(original);
                if (result == null)
                {
                    result = (Material[])info.Original.Clone();
                }

                result[i] = replacement;
            }

            info.Renderer.sharedMaterials = result ?? info.Original;
        }

        // free clones (and baked textures) that are no longer in use
        List<Material> unused = null;
        foreach (KeyValuePair<Material, Material> kv in _clones)
        {
            if (usedOriginals.Contains(kv.Key))
            {
                continue;
            }

            (unused ?? (unused = new List<Material>())).Add(kv.Key);
        }

        if (unused != null)
        {
            foreach (Material key in unused)
            {
                if (_clones[key] != null)
                {
                    Object.Destroy(_clones[key]);
                }

                _clones.Remove(key);

                if (_baked.TryGetValue(key, out Texture2D baked))
                {
                    if (baked != null)
                    {
                        Object.Destroy(baked);
                    }

                    _baked.Remove(key);
                }
            }
        }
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
            PartColor? zone0 = null, zone1 = null;
            if (colors.TryGetValue(ChestDecorator.ZoneKey(key, 0), out PartColor base0))
            {
                zone0 = base0;
            }

            if (colors.TryGetValue(ChestDecorator.ZoneKey(key, 1), out PartColor trim1))
            {
                zone1 = trim1;
            }

            // a colour stored under the material's own key (not a base / trim key) applies to the whole material
            if (!zone0.HasValue && !zone1.HasValue && colors.TryGetValue(key, out PartColor whole))
            {
                zone0 = whole;
                zone1 = whole;
            }

            if (!zone0.HasValue && !zone1.HasValue)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("ChestPainter.BuildReplacement:97", RuleLog.StatusSeconds,
                        $"ChestPainter.BuildReplacement: returns null (line 97) - inputs (key={key}, " +
                        $"original={original}, colors={colors})");
                }

                return null;
            }

            Material zoneClone = GetClone(original);
            ConfigureBaked(zoneClone, original, map, zone0, zone1);
            {
                Material returnedAt101 = zoneClone;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("ChestPainter.BuildReplacement:101", RuleLog.StatusSeconds,
                        $"ChestPainter.BuildReplacement: returns {returnedAt101} (line 101)");
                }

                return returnedAt101;
            }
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

        if (_bakeBuffer == null || _bakeBuffer.Length != map.Pixels.Length)
        {
            _bakeBuffer = new Color32[map.Pixels.Length];
        }

        Color originalColor = original.GetColor(ChestDecorator.ColorProperty);
        map.Bake(zone0, zone1, new Color(originalColor.r, originalColor.g, originalColor.b, 1f), _bakeBuffer);

        texture.SetPixels32(_bakeBuffer);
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

        clone.SetColor(ChestDecorator.ColorProperty, new Color(rgb.r, rgb.g, rgb.b, alpha));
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
