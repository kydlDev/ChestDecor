// ZoneMap.cs - most Valheim chests use ONE material and ONE small texture atlas for everything (wood, hinges, ...

using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Colours.Domain;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChestDecor.Features.Colours.Infrastructure;

/// <summary>
///     Most Valheim chests use ONE material and ONE small texture atlas for everything (wood, hinges, bands), so there
///     is no material boundary to colour separately. This class looks at the texture itself and splits it into two
///     colour regions ("zones"): zone 0 = the larger one (base), zone 1 = the smaller one (trim). Each pixel gets a
///     soft membership weight, so a chest can be re-baked with a different colour per zone. The textures are tiny
///     (128-256px) so baking is cheap enough to do live while dragging the colour wheel. The split is a 2-means
///     clustering on brightness and colourfulness (wood is brown and colourful, iron is grey), and is only accepted if
///     the two clusters are clearly separate; otherwise the texture stays one part.
/// </summary>
internal sealed class ZoneMap
{
    private const int MaxSize = 512;
    private const float ChromaWeight = 2.5f; // colourfulness counts this much more than brightness
    private const int MinSolidTexels = 64; // fewer opaque texels: too small to split
    private const int MinOpaqueAlpha = 26; // ~10 %: (nearly) transparent texels are ignored
    private const float ByteMax = 255f;
    private const int Levels = 256; // 8-bit brightness levels
    private const int LumaR = 54; // Rec. 709 luma weights in 1/256
    private const int LumaG = 183;
    private const int LumaB = 19;
    private const int LumaShift = 8;
    private const double FlatLuma = 0.004; // a zone this dark has no brightness detail to keep
    private const double MinGainMean = 0.01;
    private const double MinZoneWeight = 1e-3;
    private const float MinBakeWeight = 0.001f; // a zone weighing less than this is not computed for the texel
    private const int ZoneCount = 2;
    private const float HalfStep = 0.5f; // rounds to the nearest byte

    private static readonly Dictionary<int, ZoneMap> Cache = new();

    /// <summary>Average original colour of each zone (a good starting colour for the picker).</summary>
    internal readonly Color[] Average = new Color[ZoneCount];

    private readonly float[][] _curve = new float[ZoneCount][]; // Full colour: brightness response per zone
    private readonly float[] _gain = new float[ZoneCount]; // Full colour: colour multiplier per zone

    private byte[] _luma; // 8 bit brightness per pixel
    private float[] _w1; // membership of zone 1 (zone 0 = 1 - w1)
    internal int Height { get; private set; }
    internal Color32[] Pixels { get; private set; }

    internal string TextureName { get; private set; }
    internal int Width { get; private set; }

    /// <summary>1 = could not be split, 2 = split into base (0) and trim (1).</summary>
    internal int Zones { get; private set; } = 1;

    /// <summary>Forgets every analysed texture (the world was left, or the plugin is being unloaded).</summary>
    internal static void Clear()
    {
        int was = Cache.Count;
        Cache.Clear();
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ZoneMap.Clear: {was} split(s) dropped");
        }
    }

    /// <summary>Returns the 2-zone split of this texture, or null if it is a single part / can't be read.</summary>
    internal static ZoneMap TryGetSplit(Texture source)
    {
        var tex = source as Texture2D;
        if (tex == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ZoneMap.TryGetSplit: returns null (line 54) - inputs (source={source})");
            }

            return null;
        }

        int id = tex.GetInstanceID();
        if (!Cache.TryGetValue(id, out ZoneMap map))
        {
            try
            {
                map = Build(tex);
            }
            catch (Exception e)
            {
                ModLog.Warn($"Could not analyse texture '{tex.name}' for parts: {e.Message}");
                map = null;
            }

            Cache[id] = map; // also remembers failures so we don't retry every time
        }

        {
            ZoneMap returnedAt71 = map != null && map.Zones == ZoneCount ? map : null;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ZoneMap.TryGetSplit: returns {returnedAt71} (line 71)");
            }

            return returnedAt71;
        }
    }

    // ------------------------------------------------------------------------------------------------ Analysis
    // ------------------------------------------------------------------------------------------------

    private static ZoneMap Build(Texture2D tex)
    {
        Color32[] pixels = NeutralTextures.ReadPixels(tex, MaxSize, out int w, out int h);
        var map = new ZoneMap { TextureName = tex.name, Width = w, Height = h, Pixels = pixels };
        int n = pixels.Length;
        float[] fx = new float[n]; // feature 1: brightness
        float[] fy = new float[n]; // feature 2: colourfulness (weighted)
        bool[] solid = new bool[n];
        map._luma = ReadFeatures(pixels, fx, fy, solid);

        SplitResult split = TwoMeansSplit.Cluster(fx, fy, solid);
        if (split.SolidCount < MinSolidTexels)
        {
            Finish(map, "texture too small / transparent (" + split.SolidCount + " opaque texels)", null);
        }
        else if (!TwoMeansSplit.IsClear(split))
        {
            Finish(map, "no clear second region (" + split + ")", null);
        }
        else
        {
            float[] w1 = TwoMeansSplit.Membership(fx, fy, split);
            map._w1 = w1;
            SplitZones(map, solid, w1, split);
        }

        ModLog.Verbose($"ZoneMap.Build: returns '{map.TextureName}' {w}x{h} with {map.Zones} zone(s) - {split}");
        return map;
    }

    /// <summary>
    ///     Fills brightness and colourfulness per texel and marks the opaque ones. Expected outcome: returns the 8-bit
    ///     brightness per texel.
    /// </summary>
    private static byte[] ReadFeatures(Color32[] pixels, float[] fx, float[] fy, bool[] solid)
    {
        byte[] luma = new byte[pixels.Length];
        int opaque = 0;
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 p = pixels[i];
            int l = (LumaR * p.r + LumaG * p.g + LumaB * p.b) >> LumaShift;
            luma[i] = (byte)l;
            fx[i] = l / ByteMax;
            int hi = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
            int lo = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
            fy[i] = (hi - lo) / ByteMax * ChromaWeight;
            solid[i] = p.a >= MinOpaqueAlpha;
            opaque += solid[i] ? 1 : 0;
        }

        ModLog.Verbose($"ZoneMap.ReadFeatures: returns {luma.Length} brightness value(s), {opaque} opaque");
        return luma;
    }

    /// <summary>
    ///     Average colour and Full colour brightness response per zone. Expected outcome: returns whether both zones
    ///     got texels (the map then has 2 zones).
    /// </summary>
    private static bool SplitZones(ZoneMap map, bool[] solid, float[] w1, SplitResult split)
    {
        var stats = new ZoneStats[ZoneCount];
        for (int z = 0; z < ZoneCount; z++)
        {
            stats[z] = new ZoneStats();
        }

        for (int i = 0; i < solid.Length; i++)
        {
            if (solid[i])
            {
                stats[0].Add(map.Pixels[i], map._luma[i], 1.0 - w1[i]);
                stats[1].Add(map.Pixels[i], map._luma[i], w1[i]);
            }
        }

        for (int z = 0; z < ZoneCount; z++)
        {
            if (stats[z].Weight < MinZoneWeight)
            {
                Finish(map, "a region ended up empty (" + split + ")", null);
                ModLog.Verbose($"ZoneMap.SplitZones: returns false - zone {z} weight {stats[z].Weight}");
                return false;
            }

            map.Average[z] = stats[z].Average();
            map._curve[z] = stats[z].Curve(out float gain);
            map._gain[z] = gain;
        }

        map.Zones = ZoneCount;
        int solidCount = split.SolidCount;
        Finish(map,
            $"split into 2 parts ({split}; base {stats[0].Weight / solidCount:P0} avg " +
            $"#{ColorUtility.ToHtmlStringRGB(map.Average[0])}, " +
            $"trim {stats[1].Weight / solidCount:P0} avg #{ColorUtility.ToHtmlStringRGB(map.Average[1])})", w1);
        ModLog.Verbose($"ZoneMap.SplitZones: returns {map.Zones == ZoneCount} - {map.Zones} zones");
        return map.Zones == ZoneCount;
    }

    private static void Finish(ZoneMap map, string message, float[] w1)
    {
        ModLog.Info($"Texture '{map.TextureName}' {map.Width}x{map.Height}: {message}");
        if (ModSettings.DumpTextures.Value)
        {
            Dump(map, w1);
        }
    }

    // ------------------------------------------------------------------------------------------------ Baking
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    ///     Writes the recoloured texture into <paramref name="output" /> (same size as <see cref="Pixels" />). A null
    ///     zone colour keeps that zone's original look. <paramref name="baseMul" /> is the material's original _Color,
    ///     applied to untouched zones so they look exactly as before.
    /// </summary>
    internal void Bake(PartColor? zone0, PartColor? zone1, Color baseMul, Color32[] output)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ZoneMap.Bake", RuleLog.StatusSeconds,
                $"ZoneMap.Bake(zone0={zone0}, zone1={zone1}, baseMul={baseMul}, output={output})");
        }

        bool has0 = zone0.HasValue;
        bool has1 = zone1.HasValue;
        Color c0 = has0 ? zone0.Value.Rgb : Color.white;
        Color c1 = has1 ? zone1.Value.Rgb : Color.white;
        ColorMode m0 = has0 ? zone0.Value.Mode : ColorMode.Tint;
        ColorMode m1 = has1 ? zone1.Value.Mode : ColorMode.Tint;

        for (int i = 0; i < Pixels.Length; i++)
        {
            Color32 p = Pixels[i];
            var src = new Color(p.r / ByteMax, p.g / ByteMax, p.b / ByteMax);
            float w1 = _w1[i];
            float w0 = 1f - w1;

            Color z0 = w0 > MinBakeWeight ? ZoneColor(0, has0, m0, c0, src, _luma[i], baseMul) : default;
            Color z1 = w1 > MinBakeWeight ? ZoneColor(1, has1, m1, c1, src, _luma[i], baseMul) : default;

            output[i] = new Color32(
                ToByte(z0.r * w0 + z1.r * w1),
                ToByte(z0.g * w0 + z1.g * w1),
                ToByte(z0.b * w0 + z1.b * w1),
                p.a);
        }
    }

    private Color ZoneColor(int zone, bool has, ColorMode mode, Color rgb, Color src, int luma, Color baseMul)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ZoneMap.ZoneColor", RuleLog.StatusSeconds,
                $"ZoneMap.ZoneColor(zone={zone}, has={has}, mode={mode}, rgb={rgb}, src={src}, luma={luma}, " +
                $"baseMul={baseMul})");
        }

        if (!has)
        {
            var returnedAt328 = new Color(src.r * baseMul.r, src.g * baseMul.g, src.b * baseMul.b);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ZoneMap.ZoneColor:328", RuleLog.StatusSeconds,
                    $"ZoneMap.ZoneColor: returns {returnedAt328} (line 328)");
            }

            return returnedAt328;
        }

        if (mode == ColorMode.Full)
        {
            // brightness detail only, scaled so the zone's average comes out as the picked colour
            float k = _gain[zone] * _curve[zone][luma];
            {
                var returnedAt333 = new Color(rgb.r * k, rgb.g * k, rgb.b * k);
                if (RuleLog.IsOn())
                {
                    ModLog.Every("ZoneMap.ZoneColor:333", RuleLog.StatusSeconds,
                        $"ZoneMap.ZoneColor: returns {returnedAt333} (line 333)");
                }

                return returnedAt333;
            }
        }

        {
            var returnedAt335 = new Color(src.r * rgb.r, src.g * rgb.g, src.b * rgb.b);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ZoneMap.ZoneColor:335", RuleLog.StatusSeconds,
                    $"ZoneMap.ZoneColor: returns {returnedAt335} (line 335)");
            }

            return returnedAt335;
        }
    }

    private static byte ToByte(float v)
    {
        byte returnedAt524 = (byte)(Mathf.Clamp01(v) * ByteMax + HalfStep);
        if (RuleLog.IsOn())
        {
            ModLog.Every("ZoneMap.ToByte:524", RuleLog.StatusSeconds, $"ZoneMap.ToByte: returns {returnedAt524}");
        }

        return returnedAt524;
    }

    // ------------------------------------------------------------------------------------------------ Debug dump
    // ------------------------------------------------------------------------------------------------

    private static void Dump(ZoneMap map, float[] w1)
    {
        try
        {
            // <profile>/BepInEx/cache/ChestDecorDump (BepInEx's own cache folder, so it follows the active profile)
            string dir = Path.Combine(Paths.CachePath, "ChestDecorDump");
            Directory.CreateDirectory(dir);

            string name = map.TextureName;
            foreach (char bad in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(bad, '_');
            }

            WritePng(Path.Combine(dir, name + "_src.png"), map.Pixels, map.Width, map.Height);

            if (w1 != null)
            {
                var mask = new Color32[w1.Length];
                for (int i = 0; i < w1.Length; i++)
                {
                    byte v = ToByte(w1[i]);
                    mask[i] = new Color32(v, v, v, byte.MaxValue);
                }

                WritePng(Path.Combine(dir, name + "_mask.png"), mask, map.Width, map.Height);
            }
        }
        catch (Exception e)
        {
            ModLog.Verbose($"Texture dump failed: {e.Message}");
        }
    }

    private static void WritePng(string path, Color32[] pixels, int w, int h)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ZoneMap.WritePng", RuleLog.StatusSeconds,
                $"ZoneMap.WritePng(path={path}, pixels={pixels}, w={w}, h={h})");
        }

        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        try
        {
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }
        finally
        {
            Object.Destroy(tex);
        }
    }

    /// <summary>Weighted colour sums and brightness histogram of one zone.</summary>
    private sealed class ZoneStats
    {
        private readonly double[] _hist = new double[Levels];
        private double _r, _g, _b;
        internal double Weight { get; private set; }

        internal void Add(Color32 p, int luma, double w)
        {
            _hist[luma] += w;
            _r += w * p.r;
            _g += w * p.g;
            _b += w * p.b;
            Weight += w;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ZoneMap.ZoneStats.Add", RuleLog.StatusSeconds,
                    $"ZoneMap.ZoneStats.Add: luma {luma}, weight {w:F3}, zone weight now {Weight:F1}");
            }
        }

        internal Color Average()
        {
            var c = new Color((float)(_r / Weight / ByteMax), (float)(_g / Weight / ByteMax),
                (float)(_b / Weight / ByteMax), 1f);
            ModLog.Verbose($"ZoneMap.ZoneStats.Average: returns {c} - weight {Weight:F1}");
            return c;
        }

        /// <summary>
        ///     Full colour brightness response per level, and the gain that brings the zone's average back to the
        ///     picked colour. Expected outcome: 256 values in 0..1.
        /// </summary>
        internal float[] Curve(out float gain)
        {
            double lumaSum = 0;
            for (int b = 0; b < Levels; b++)
            {
                lumaSum += _hist[b] * (b / ByteMax);
            }

            double meanLuma = lumaSum / Weight;
            bool flat = meanLuma < FlatLuma;
            float[] curve = new float[Levels];
            double gSum = 0;
            for (int b = 0; b < Levels; b++)
            {
                float x = flat ? 1f : (float)(b / ByteMax / meanLuma);
                curve[b] = x / (x + NeutralTextures.Knee);
                gSum += _hist[b] * curve[b];
            }

            double gMean = gSum / Weight;
            gain = gMean > MinGainMean ? Mathf.Clamp((float)(1.0 / gMean), 1f, NeutralTextures.MaxGain) : 1f;
            ModLog.Verbose($"ZoneMap.ZoneStats.Curve: returns {curve.Length} level(s) - mean luma {meanLuma:F3}, " +
                           $"flat {flat}, gain {gain:F2}");
            return curve;
        }
    }
}
