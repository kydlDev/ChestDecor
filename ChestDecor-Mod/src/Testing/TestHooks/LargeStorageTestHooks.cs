// LargeStorageTestHooks.cs - TEST ONLY: a storage room of decorated chests, what does a frame cost?

using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Colours.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using KydlCore.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChestDecor.Testing.TestHooks;

/// <summary>
///     TEST ONLY (user 2026-12-23: every mod gets a test with large amounts): builds many chests, colours each of them
///     and puts items on them, and measures the frame time before and after.
/// </summary>
internal static class LargeStorageTestHooks
{
    private const int Columns = 20;
    private const float FirstRowMetres = 5f;
    private const float SpacingMetres = 2f;
    private const float MillisecondsPerSecond = 1000f;

    private static readonly List<GameObject> Built = new();
    private static readonly List<float> Frames = new();

    /// Puts `count` pieces of the prefab on the ground in front of the player. Expected outcome: "built N".
    [TestHook("chestdecor.largeBuild")]
    private static string Build(string prefab, int count)
    {
        GameObject source = ZNetScene.instance != null ? ZNetScene.instance.GetPrefab(prefab) : null;
        for (int i = 0; source != null && i < count; i++)
        {
            int place = Built.Count;
            float dx = (place % Columns - Columns / 2f) * SpacingMetres;
            float dz = FirstRowMetres + place / Columns * SpacingMetres;
            Built.Add(Object.Instantiate(source, TestArena.InFront(dx, dz), Quaternion.identity));
        }

        string text = source != null ? "built " + count : "Failed: no prefab " + prefab;
        ModLog.Info($"LargeStorage: {text}, {Built.Count} in all");
        return text;
    }

    /// Takes every built piece away again. Expected outcome: "cleared N".
    [TestHook("chestdecor.largeClear")]
    private static string Clear()
    {
        List<GameObject> left = Built.Where(go => go != null).ToList();
        left.ForEach(ZNetScene.instance.Destroy);
        Built.Clear();
        ModLog.Info($"LargeStorage: cleared {left.Count} piece(s)");
        return "cleared " + left.Count;
    }

    /// Colours every built chest and puts `items` copies of the item on it. Expected outcome: "decorated N".
    [TestHook("chestdecor.largeDecorate")]
    private static string Decorate(string prefab, int items)
    {
        int done = 0;
        var watch = Stopwatch.StartNew();
        foreach (ChestDecorator chest in Built.Select(go => go.GetComponentInChildren<ChestDecorator>())
                     .Where(chest => chest != null))
        {
            bool painted = chest.Save(chest.Slots.ToDictionary(s => s.Key,
                _ => new PartColor(Color.cyan, ColorMode.Tint)));
            var list = new List<ChestAttachment>();
            for (int i = 0; i < items; i++)
            {
                list.Add(chest.CreateDefault(prefab, i));
            }

            done += painted && chest.SaveAttachments(list) ? 1 : 0;
        }

        ModLog.Info(string.Format(CultureInfo.InvariantCulture,
            "LargeStorage result: decorated {0} chest(s) with {1} item(s) each in {2:0.0} ms", done, items,
            watch.Elapsed.TotalMilliseconds));
        return "decorated " + done;
    }

    /// How many items are saved on all built chests together.
    [TestHook("chestdecor.largeItems")]
    private static int Items()
    {
        int items = Built.Select(go => go.GetComponentInChildren<ChestDecorator>()).Where(chest => chest != null)
            .Sum(chest => chest.LoadSavedAttachments().Count);
        ModLog.Info($"LargeStorage: {items} item(s) saved on {Built.Count} chest(s)");
        return items;
    }

    /// Measures the frame time for some seconds. Ask "chestdecor.largeFrame" afterwards. Expected outcome: "watching".
    [TestHook("chestdecor.largeWatch")]
    private static string Watch(int seconds)
    {
        Player.m_localPlayer.StartCoroutine(WatchFrames(seconds));
        ModLog.Verbose($"LargeStorage.Watch: {seconds} s");
        return "watching";
    }

    /// The mean and the longest frame of the last watch, with the name of the phase for the log.
    [TestHook("chestdecor.largeFrame")]
    private static string Frame(string phase)
    {
        string text = Frames.Count == 0
            ? "no frames"
            : string.Format(CultureInfo.InvariantCulture, "{0}: {1:0.00} ms per frame, longest {2:0.0} ms", phase,
                Frames.Average(), Frames.Max());
        ModLog.Info("LargeStorage result, " + text);
        return text;
    }

    private static IEnumerator WatchFrames(int seconds)
    {
        Frames.Clear();
        float end = Time.unscaledTime + seconds;
        while (Time.unscaledTime < end)
        {
            yield return null;
            Frames.Add(Time.unscaledDeltaTime * MillisecondsPerSecond);
        }

        ModLog.Verbose($"LargeStorage.WatchFrames: {Frames.Count} frames");
    }
}
