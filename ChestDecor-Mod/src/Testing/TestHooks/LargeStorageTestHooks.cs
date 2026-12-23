// LargeStorageTestHooks.cs - TEST ONLY: a storage room of decorated chests, what does a frame cost?

using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Colours.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Testing.TestHooks;

/// <summary>
///     TEST ONLY (user 2026-12-23: every mod gets a test with large amounts): builds many chests, colours each of them
///     and puts items on them, and measures the frame time before and after.
/// </summary>
internal static class LargeStorageTestHooks
{
    private static readonly TestCrowd Crowd = new(20, 2f, 5f);

    /// Puts `count` pieces of the prefab on the ground in front of the player. Expected outcome: "built N".
    [TestHook("chestdecor.largeBuild")]
    private static string Build(string prefab, int count)
    {
        return Crowd.Build(prefab, count);
    }

    /// Takes every built piece away again. Expected outcome: "cleared N".
    [TestHook("chestdecor.largeClear")]
    private static string Clear()
    {
        return Crowd.Clear();
    }

    /// Colours every built chest and puts `items` copies of the item on it. Expected outcome: "decorated N".
    [TestHook("chestdecor.largeDecorate")]
    private static string Decorate(string prefab, int items)
    {
        int done = 0;
        var watch = Stopwatch.StartNew();
        foreach (ChestDecorator chest in Crowd.Built().Select(go => go.GetComponentInChildren<ChestDecorator>())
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
        int items = Crowd.Built().Select(go => go.GetComponentInChildren<ChestDecorator>()).Where(chest =>
                chest != null)
            .Sum(chest => chest.LoadSavedAttachments().Count);
        ModLog.Info($"LargeStorage: {items} item(s) saved on {Crowd.Built().Count} chest(s)");
        return items;
    }

    /// Measures the frame time for some seconds. Ask "chestdecor.largeFrame" afterwards. Expected outcome: "watching".
    [TestHook("chestdecor.largeWatch")]
    private static string Watch(int seconds)
    {
        return Crowd.Watch(seconds);
    }

    /// The mean and the longest frame of the last watch, with the name of the phase for the log.
    [TestHook("chestdecor.largeFrame")]
    private static string Frame(string phase)
    {
        return Crowd.Frames(phase);
    }
}
