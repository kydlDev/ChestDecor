// NeutralTextures.cs - builds grey "neutral" copies of chest textures so Full colour mode can hit any picked colour.

using System;
using System.Collections.Generic;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChestDecor.Features.Colours.Infrastructure;

/// <summary>
///     Builds "neutral" copies of a material's main texture for <see cref="ColorMode.Full" />. A normal tint multiplies
///     the texture by a colour, so a dark texture stays dark whatever colour is picked. The neutral copy keeps only the
///     texture's light/dark detail (grain, scratches, shading) and rescales it so its average brightness is the same
///     for every texture. Multiplying THAT by the chosen colour makes the part's average colour match the pick, even if
///     the original was nearly black. Copies are generated once per source texture and shared by every chest. They are
///     dropped when the world is left (see DecorOpener.WatchWorld) and when the plugin unloads.
/// </summary>
internal static class NeutralTextures
{
    /// <summary>
    ///     Brightness response: g = x / (x + Knee), where x is the pixel's brightness relative to the texture's
    ///     average. Smooth, never exceeds 1, keeps detail in both dark and bright areas.
    /// </summary>
    internal const float Knee = 1f / 3f;

    internal const float MaxGain = 2.5f;

    /// <summary>Larger source textures are scaled down to this before processing (memory / speed).</summary>
    private const int MaxSize = 1024;

    /// <summary>Smallest side of the read-back copy in pixels.</summary>
    private const int MinSide = 4;

    /// <summary>Texels with less alpha than this (about 10 %) are ignored when measuring brightness.</summary>
    private const byte AlphaCutoff = 26;

    /// <summary>Number of 8-bit brightness levels.</summary>
    private const int Levels = 256;

    /// <summary>The highest 8-bit value.</summary>
    private const int MaxByte = Levels - 1;

    /// <summary>Luma weights of red, green and blue (sum = 256, so the result shifts back by 8 bits).</summary>
    private const int LumaRed = 54;

    private const int LumaGreen = 183;
    private const int LumaBlue = 19;
    private const int LumaShift = 8;

    /// <summary>A mean brightness below this is "practically black": no usable detail, a flat grey is used.</summary>
    private const double BlackMean = 0.004;

    /// <summary>The output brightness assumed when no texel is visible.</summary>
    private const double EmptyOutMean = 0.75;

    /// <summary>An output mean below this does not get a gain (division by almost zero).</summary>
    private const double MinOutMean = 0.01;

    private static readonly Dictionary<int, NeutralTextureEntry> Cache = new();
    private static readonly HashSet<int> Failed = new();

    /// <summary>Gets (building it on first use) the neutral copy of <paramref name="source" />.</summary>
    internal static bool TryGet(Texture source, out NeutralTextureEntry entry)
    {
        entry = null;
        var tex = source as Texture2D;
        if (tex == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("NeutralTextures.TryGet:notTexture2D", RuleLog.StatusSeconds,
                    $"NeutralTextures.TryGet: returns false, not a Texture2D - source={source}");
            }

            return entry != null;
        }

        int id = tex.GetInstanceID();
        entry = Cached(id);
        if (entry == null && !Failed.Contains(id))
        {
            entry = TryBuild(tex, id);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("NeutralTextures.TryGet:returns", RuleLog.StatusSeconds,
                $"NeutralTextures.TryGet: returns {entry != null} (failed before {Failed.Contains(id)}) - " +
                $"source={source}");
        }

        return entry != null;
    }

    internal static void Clear()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("NeutralTextures.Clear", RuleLog.StatusSeconds,
                $"NeutralTextures.Clear: dropping {Cache.Count} cached neutral texture(s)");
        }

        foreach (NeutralTextureEntry entry in Cache.Values)
        {
            if (entry != null && entry.Texture != null)
            {
                Object.Destroy(entry.Texture);
            }
        }

        Cache.Clear();
        Failed.Clear();
    }

    /// <summary>
    ///     Reads a texture's pixels through a render texture, which works even when the texture was not imported as
    ///     readable (most game textures).
    /// </summary>
    internal static Color32[] ReadPixels(Texture2D source, int maxSize, out int w, out int h)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("NeutralTextures.ReadPixels", RuleLog.StatusSeconds,
                $"NeutralTextures.ReadPixels(source={source}, maxSize={maxSize})");
        }

        float scale = Mathf.Min(1f, (float)maxSize / Mathf.Max(source.width, source.height));
        w = Mathf.Max(MinSide, Mathf.RoundToInt(source.width * scale));
        h = Mathf.Max(MinSide, Mathf.RoundToInt(source.height * scale));

        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture previous = RenderTexture.active;
        Texture2D readable = null;
        try
        {
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;

            readable = new Texture2D(w, h, TextureFormat.RGBA32, false);
            readable.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
            Color32[] pixels = readable.GetPixels32();
            if (RuleLog.IsOn())
            {
                ModLog.Every("NeutralTextures.ReadPixels:result", RuleLog.StatusSeconds,
                    $"NeutralTextures.ReadPixels: returns {pixels.Length} pixels - size={w}x{h}");
            }

            return pixels;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            if (readable != null)
            {
                Object.Destroy(readable);
            }
        }
    }

    /// <summary>
    ///     The cached copy of texture <paramref name="id" />, or null (a copy destroyed elsewhere is dropped).
    /// </summary>
    private static NeutralTextureEntry Cached(int id)
    {
        if (!Cache.TryGetValue(id, out NeutralTextureEntry entry))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("NeutralTextures.Cached:miss", RuleLog.StatusSeconds,
                    $"NeutralTextures.Cached: returns null, texture {id} not cached yet");
            }

            return null;
        }

        if (entry != null && entry.Texture != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("NeutralTextures.Cached:hit", RuleLog.StatusSeconds,
                    $"NeutralTextures.Cached: returns the copy of texture {id} (gain {entry.Gain:F2})");
            }

            return entry;
        }

        Cache.Remove(id); // destroyed behind our back, rebuild
        ModLog.Verbose($"NeutralTextures.Cached: texture {id} was destroyed elsewhere - rebuilding it");
        return null;
    }

    /// <summary>
    ///     Builds and caches the copy; a texture that cannot be processed is remembered and tinted instead.
    /// </summary>
    private static NeutralTextureEntry TryBuild(Texture2D tex, int id)
    {
        try
        {
            NeutralTextureEntry entry = Build(tex);
            Cache[id] = entry;
            if (RuleLog.IsOn())
            {
                ModLog.Every("NeutralTextures.TryBuild", RuleLog.StatusSeconds,
                    $"NeutralTextures.TryBuild: returns the new copy of {tex.name} (id {id})");
            }

            return entry;
        }
        catch (Exception e)
        {
            Failed.Add(id);
            ModLog.Warn($"Full colour mode: could not process texture '{tex.name}' ({e.GetType().FullName}: " +
                        $"{e.Message}) in NeutralTextures.TryBuild - using the plain tint for it instead.");
            return null;
        }
    }

    private static NeutralTextureEntry Build(Texture2D source)
    {
        Color32[] pixels = ReadPixels(source, MaxSize, out int w, out int h);
        byte[] lumas = Lumas(pixels);
        long[] hist = Histogram(pixels, lumas, out long count);
        double mean = count > 0 ? WeightedMean(hist, i => i / (double)MaxByte) / count : 0d;
        byte[] lut = Lookup(mean);
        double outMean = count > 0 ? WeightedMean(hist, i => lut[i] / (double)MaxByte) / count : EmptyOutMean;
        float gain = Mathf.Clamp(outMean > MinOutMean ? (float)(1d / outMean) : 1f, 1f, MaxGain);

        Texture2D texture = MakeTexture(source, w, h, Apply(pixels, lumas, lut));
        ModLog.Verbose(
            $"Full colour mode: built neutral texture for '{source.name}' ({w}x{h}, avg {mean:F3}, gain {gain:F2})");
        var entry = new NeutralTextureEntry { Texture = texture, Gain = gain };
        if (RuleLog.IsOn())
        {
            ModLog.Every("NeutralTextures.Build", RuleLog.StatusSeconds,
                $"NeutralTextures.Build: returns {entry} - visible={count}, mean={mean:F3}, outMean={outMean:F3}");
        }

        return entry;
    }

    /// <summary>
    ///     8-bit brightness of every texel (weights sum to 256), measured once for the histogram and the copy.
    /// </summary>
    private static byte[] Lumas(Color32[] pixels)
    {
        byte[] lumas = new byte[pixels.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 p = pixels[i];
            lumas[i] = (byte)((LumaRed * p.r + LumaGreen * p.g + LumaBlue * p.b) >> LumaShift);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("NeutralTextures.Lumas", RuleLog.StatusSeconds,
                $"NeutralTextures.Lumas: returns {lumas.Length} brightness values");
        }

        return lumas;
    }

    /// <summary>
    ///     Brightness histogram of the visible texels; <paramref name="count" /> = how many were counted.
    /// </summary>
    private static long[] Histogram(Color32[] pixels, byte[] lumas, out long count)
    {
        long[] hist = new long[Levels];
        count = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            if (pixels[i].a >= AlphaCutoff) // (nearly) transparent texels are ignored
            {
                hist[lumas[i]]++;
                count++;
            }
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("NeutralTextures.Histogram", RuleLog.StatusSeconds,
                $"NeutralTextures.Histogram: returns {Levels} levels, {count} of {pixels.Length} texels visible");
        }

        return hist;
    }

    /// <summary>Sum over the levels of histogram count times <paramref name="value" /> of the level.</summary>
    private static double WeightedMean(long[] hist, Func<int, double> value)
    {
        double sum = 0d;
        for (int i = 0; i < Levels; i++)
        {
            sum += hist[i] * value(i);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("NeutralTextures.WeightedMean", RuleLog.StatusSeconds,
                $"NeutralTextures.WeightedMean: returns {sum:F3}");
        }

        return sum;
    }

    /// <summary>
    ///     Brightness -> output lookup table for a texture of average brightness <paramref name="mean" />.
    /// </summary>
    private static byte[] Lookup(double mean)
    {
        byte[] lut = new byte[Levels];
        bool flat = mean < BlackMean;
        for (int i = 0; i < Levels; i++)
        {
            // flat: the value a pixel of average brightness gets
            float g = flat ? 1f / (1f + Knee) : Response((float)(i / (double)MaxByte / mean));
            lut[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(g * MaxByte), 0, MaxByte);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("NeutralTextures.Lookup", RuleLog.StatusSeconds,
                $"NeutralTextures.Lookup: returns a {Levels}-level table (mean {mean:F3}, flat {flat})");
        }

        return lut;
    }

    /// <summary>The brightness response curve (see <see cref="Knee" />); called once per brightness level.</summary>
    private static float Response(float x)
    {
        float g = x / (x + Knee);
        if (RuleLog.IsOn())
        {
            ModLog.Every("NeutralTextures.Response", RuleLog.StatusSeconds,
                $"NeutralTextures.Response: returns {g:F3} for relative brightness {x:F3}");
        }

        return g;
    }

    private static Color32[] Apply(Color32[] pixels, byte[] lumas, byte[] lut)
    {
        var result = new Color32[pixels.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            byte v = lut[lumas[i]];
            result[i] = new Color32(v, v, v, pixels[i].a); // keep alpha (cut-outs etc.)
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("NeutralTextures.Apply", RuleLog.StatusSeconds,
                $"NeutralTextures.Apply: returns {result.Length} neutral texels");
        }

        return result;
    }

    private static Texture2D MakeTexture(Texture2D source, int w, int h, Color32[] pixels)
    {
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, true)
        {
            name = source.name + "_ChestDecorNeutral",
            wrapMode = source.wrapMode,
            filterMode = source.filterMode,
            anisoLevel = source.anisoLevel,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(true, true); // build mip maps, free the CPU copy
        if (RuleLog.IsOn())
        {
            ModLog.Every("NeutralTextures.MakeTexture", RuleLog.StatusSeconds,
                $"NeutralTextures.MakeTexture: returns {texture.name} ({w}x{h})");
        }

        return texture;
    }
}
