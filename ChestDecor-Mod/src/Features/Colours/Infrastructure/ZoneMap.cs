// ZoneMap.cs - most Valheim chests use ONE material and ONE small texture atlas for everything (wood, hinges, ...

using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChestDecor;

/// <summary>
///     Most Valheim chests use ONE material and ONE small texture atlas for everything (wood, hinges, bands), so there
///     is no material boundary to colour separately. This class looks at the texture itself and splits it into two
///     colour regions ("zones"): zone 0 = the larger one (base), zone 1 = the smaller one (trim). Each pixel gets a
///     soft membership weight, so a chest can be re-baked with a different colour per zone. The textures are tiny
///     (128-256px) so baking is cheap enough to do live while dragging the colour wheel. The split is a 2-means
///     clustering on brightness and colourfulness (wood is brown and colourful, iron is grey), and is only accepted if
///     the two clusters are clearly separate; otherwise the texture stays one part.
/// </summary>
internal class ZoneMap
{
    private const int MaxSize = 512;
    private const float ChromaWeight = 2.5f; // colourfulness counts this much more than brightness
    private const float MinSeparation = 0.25f; // min distance between the two cluster centres
    private const float MinSeparationRatio = 3f; // centre distance / typical spread inside a cluster
    private const float MinShare = 0.03f; // smaller cluster must cover at least this much

    private static readonly Dictionary<int, ZoneMap> Cache = new();

    /// <summary>Average original colour of each zone (a good starting colour for the picker).</summary>
    public readonly Color[] Average = new Color[2];

    private readonly float[][] _curve = new float[2][]; // Full colour: brightness response per zone
    private readonly float[] _gain = new float[2]; // Full colour: colour multiplier per zone
    public int Height;
    public Color32[] Pixels;

    public string TextureName;
    public int Width;

    /// <summary>1 = could not be split, 2 = split into base (0) and trim (1).</summary>
    public int Zones = 1;

    private byte[] _luma; // 8 bit brightness per pixel
    private float[] _w1; // membership of zone 1 (zone 0 = 1 - w1)

    /// <summary>Forgets every analysed texture (the world was left, or the plugin is being unloaded).</summary>
    public static void Clear()
    {
        int was = Cache.Count;
        Cache.Clear();
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ZoneMap.Clear: {was} split(s) dropped");
        }
    }

    /// <summary>Returns the 2-zone split of this texture, or null if it is a single part / can't be read.</summary>
    public static ZoneMap TryGetSplit(Texture source)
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
            ZoneMap returnedAt71 = map != null && map.Zones == 2 ? map : null;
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
        if (RuleLog.IsOn())
        {
            ModLog.Every("ZoneMap.Build", RuleLog.StatusSeconds, $"ZoneMap.Build(tex={tex})");
        }

        Color32[] pixels = NeutralTextures.ReadPixels(tex, MaxSize, out int w, out int h);
        var map = new ZoneMap { TextureName = tex.name, Width = w, Height = h, Pixels = pixels };

        int n = pixels.Length;
        byte[] luma = new byte[n];
        float[] fx = new float[n]; // feature 1: brightness
        float[] fy = new float[n]; // feature 2: colourfulness (weighted)
        bool[] solid = new bool[n];
        int solidCount = 0;
        double meanX = 0, meanY = 0;

        for (int i = 0; i < n; i++)
        {
            Color32 p = pixels[i];
            int l = (54 * p.r + 183 * p.g + 19 * p.b) >> 8;
            luma[i] = (byte)l;
            fx[i] = l / 255f;
            int hi = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
            int lo = Mathf.Min(p.r, Mathf.Min(p.g, p.b));
            fy[i] = (hi - lo) / 255f * ChromaWeight;

            if (p.a < 26)
            {
                continue; // ignore (nearly) transparent texels
            }

            solid[i] = true;
            solidCount++;
            meanX += fx[i];
            meanY += fy[i];
        }

        map._luma = luma;

        if (solidCount < 64)
        {
            Finish(map, "texture too small / transparent", null);
            {
                ZoneMap returnedAt113 = map;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("ZoneMap.Build:113", RuleLog.StatusSeconds,
                        $"ZoneMap.Build: returns {returnedAt113} (line 113)");
                }

                return returnedAt113;
            }
        }

        meanX /= solidCount;
        meanY /= solidCount;

        // farthest-first initial cluster centres
        int ia = -1, ib = -1;
        float best = -1f;
        for (int i = 0; i < n; i++)
        {
            if (!solid[i])
            {
                continue;
            }

            float d = Sq(fx[i] - (float)meanX) + Sq(fy[i] - (float)meanY);
            if (d > best)
            {
                best = d;
                ia = i;
            }
        }

        float ax = fx[ia], ay = fy[ia];

        best = -1f;
        for (int i = 0; i < n; i++)
        {
            if (!solid[i])
            {
                continue;
            }

            float d = Sq(fx[i] - ax) + Sq(fy[i] - ay);
            if (d > best)
            {
                best = d;
                ib = i;
            }
        }

        float bx = fx[ib], by = fy[ib];

        // Lloyd iterations
        for (int iter = 0; iter < 20; iter++)
        {
            double sax = 0, say = 0, sbx = 0, sby = 0;
            int na = 0, nb = 0;
            for (int i = 0; i < n; i++)
            {
                if (!solid[i])
                {
                    continue;
                }

                float da = Sq(fx[i] - ax) + Sq(fy[i] - ay);
                float db = Sq(fx[i] - bx) + Sq(fy[i] - by);
                if (da <= db)
                {
                    sax += fx[i];
                    say += fy[i];
                    na++;
                }
                else
                {
                    sbx += fx[i];
                    sby += fy[i];
                    nb++;
                }
            }

            if (na == 0 || nb == 0)
            {
                break;
            }

            float nax = (float)(sax / na), nay = (float)(say / na);
            float nbx = (float)(sbx / nb), nby = (float)(sby / nb);
            float moved = Mathf.Abs(nax - ax) + Mathf.Abs(nay - ay) + Mathf.Abs(nbx - bx) + Mathf.Abs(nby - by);
            ax = nax;
            ay = nay;
            bx = nbx;
            by = nby;
            if (moved < 1e-4f)
            {
                break;
            }
        }

        // quality of the split
        double within = 0;
        int countA = 0, countB = 0;
        for (int i = 0; i < n; i++)
        {
            if (!solid[i])
            {
                continue;
            }

            float da = Sq(fx[i] - ax) + Sq(fy[i] - ay);
            float db = Sq(fx[i] - bx) + Sq(fy[i] - by);
            if (da <= db)
            {
                countA++;
                within += da;
            }
            else
            {
                countB++;
                within += db;
            }
        }

        within = Math.Sqrt(within / solidCount);

        float dx = bx - ax;
        float dy = by - ay;
        float separation = Mathf.Sqrt(dx * dx + dy * dy);
        float ratio = (float)(separation / Math.Max(within, 1e-4));
        float minShare = Mathf.Min(countA, countB) / (float)solidCount;
        string stats = $"separation {separation:F2}, ratio {ratio:F1}, smaller share {minShare:P0}";

        if (separation < MinSeparation || ratio < MinSeparationRatio || minShare < MinShare)
        {
            Finish(map, "no clear second region (" + stats + ")", null);
            {
                ZoneMap returnedAt184 = map;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("ZoneMap.Build:184", RuleLog.StatusSeconds,
                        $"ZoneMap.Build: returns {returnedAt184} (line 184)");
                }

                return returnedAt184;
            }
        }

        // zone 0 = larger cluster
        if (countA < countB)
        {
            (ax, bx) = (bx, ax);
            (ay, by) = (by, ay);
            dx = bx - ax;
            dy = by - ay;
        }

        // soft membership along the axis between the two centres
        float d2 = dx * dx + dy * dy;
        float[] w1 = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = ((fx[i] - ax) * dx + (fy[i] - ay) * dy) / d2;
            w1[i] = Smooth(0.35f, 0.65f, t);
        }

        map._w1 = w1;

        // per zone: average colour + Full colour brightness response
        double[][] hist = new[] { new double[256], new double[256] };
        double[] sumR = new double[2];
        double[] sumG = new double[2];
        double[] sumB = new double[2];
        double[] weight = new double[2];
        for (int i = 0; i < n; i++)
        {
            if (!solid[i])
            {
                continue;
            }

            Color32 p = pixels[i];
            for (int z = 0; z < 2; z++)
            {
                double wz = z == 0 ? 1.0 - w1[i] : w1[i];
                hist[z][luma[i]] += wz;
                sumR[z] += wz * p.r;
                sumG[z] += wz * p.g;
                sumB[z] += wz * p.b;
                weight[z] += wz;
            }
        }

        for (int z = 0; z < 2; z++)
        {
            if (weight[z] < 1e-3)
            {
                Finish(map, "a region ended up empty (" + stats + ")", null);
                {
                    ZoneMap returnedAt232 = map;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("ZoneMap.Build:232", RuleLog.StatusSeconds,
                            $"ZoneMap.Build: returns {returnedAt232} (line 232)");
                    }

                    return returnedAt232;
                }
            }

            map.Average[z] = new Color(
                (float)(sumR[z] / weight[z] / 255.0),
                (float)(sumG[z] / weight[z] / 255.0),
                (float)(sumB[z] / weight[z] / 255.0), 1f);

            double lumaSum = 0;
            for (int b = 0; b < 256; b++)
            {
                lumaSum += hist[z][b] * (b / 255.0);
            }

            double meanLuma = lumaSum / weight[z];
            bool flat = meanLuma < 0.004;

            float[] curve = new float[256];
            double gSum = 0;
            for (int b = 0; b < 256; b++)
            {
                float g;
                if (flat)
                {
                    g = 1f / (1f + NeutralTextures.Knee);
                }
                else
                {
                    float x = (float)(b / 255.0 / meanLuma);
                    g = x / (x + NeutralTextures.Knee);
                }

                curve[b] = g;
                gSum += hist[z][b] * g;
            }

            double gMean = gSum / weight[z];
            map._curve[z] = curve;
            map._gain[z] = gMean > 0.01 ? Mathf.Clamp((float)(1.0 / gMean), 1f, NeutralTextures.MaxGain) : 1f;
        }

        map.Zones = 2;
        Finish(map,
            $"split into 2 parts ({stats}; base {weight[0] / solidCount:P0} avg " +
            $"#{ColorUtility.ToHtmlStringRGB(map.Average[0])}, " +
            $"trim {weight[1] / solidCount:P0} avg #{ColorUtility.ToHtmlStringRGB(map.Average[1])})", w1);
        {
            ZoneMap returnedAt268 = map;
            if (RuleLog.IsOn())
            {
                ModLog.Every("ZoneMap.Build:268", RuleLog.StatusSeconds,
                    $"ZoneMap.Build: returns {returnedAt268} (line 268)");
            }

            return returnedAt268;
        }
    }

    private static void Finish(ZoneMap map, string message, float[] w1)
    {
        ModLog.Info($"Texture '{map.TextureName}' {map.Width}x{map.Height}: {message}");
        if (ModSettings.DumpTextures.Value)
        {
            Dump(map, w1);
        }
    }

    private static float Sq(float v)
    {
        float returnedAt413 = v * v;
        if (RuleLog.IsOn())
        {
            ModLog.Every("ZoneMap.Sq:413", RuleLog.StatusSeconds, $"ZoneMap.Sq: returns {returnedAt413}");
        }

        return returnedAt413;
    }

    private static float Smooth(float a, float b, float x)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("ZoneMap.Smooth", RuleLog.StatusSeconds, $"ZoneMap.Smooth(a={a}, b={b}, x={x})");
        }

        float t = Mathf.Clamp01((x - a) / (b - a));
        {
            float returnedAt283 = t * t * (3f - 2f * t);
            if (RuleLog.IsOn())
            {
                ModLog.Every("ZoneMap.Smooth:283", RuleLog.StatusSeconds,
                    $"ZoneMap.Smooth: returns {returnedAt283} (line 283)");
            }

            return returnedAt283;
        }
    }

    // ------------------------------------------------------------------------------------------------ Baking
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    ///     Writes the recoloured texture into <paramref name="output" /> (same size as <see cref="Pixels" />). A null
    ///     zone colour keeps that zone's original look. <paramref name="baseMul" /> is the material's original _Color,
    ///     applied to untouched zones so they look exactly as before.
    /// </summary>
    public void Bake(PartColor? zone0, PartColor? zone1, Color baseMul, Color32[] output)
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
            var src = new Color(p.r / 255f, p.g / 255f, p.b / 255f);
            float w1 = _w1[i];
            float w0 = 1f - w1;

            Color z0 = w0 > 0.001f ? ZoneColor(0, has0, m0, c0, src, _luma[i], baseMul) : default;
            Color z1 = w1 > 0.001f ? ZoneColor(1, has1, m1, c1, src, _luma[i], baseMul) : default;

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
        byte returnedAt524 = (byte)(Mathf.Clamp01(v) * 255f + 0.5f);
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
                    mask[i] = new Color32(v, v, v, 255);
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
}
