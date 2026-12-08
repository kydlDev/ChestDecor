// TestHooks.cs - kydlCore D-084: hooks for DrakesTestLab (ChestDecor-Tests/TestLab/suites/ChestDecor)

using System;
using System.Collections.Generic;
using System.Linq;
using ChestDecor.Bootstrap;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Colours.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using ChestDecor.Presentation.Editor;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChestDecor.Testing.TestHooks;

/// <summary>
///     KydlCore D-084: hooks for DrakesTestLab (ChestDecor-Tests/TestLab/suites/ChestDecor). They call the REAL
///     ChestDecorator code (Save, SaveAttachments, Load...), not a copy. A chest is passed as a GameObject tag (`"as":
///     "chest"` on the `spawn` step) or found again with `chestdecor.nearestChest` after a relog.
/// </summary>
internal static class TestHooks
{
    private static ChestDecorator Of(GameObject chest)
    {
        if (chest == null)
        {
            throw new InvalidOperationException("no chest");
        }

        ChestDecorator d = chest.GetComponentInChildren<ChestDecorator>();
        if (d == null)
        {
            throw new InvalidOperationException(chest.name + " has no ChestDecorator");
        }

        return d;
    }

    [TestHook("chestdecor.arena")]
    private static string Arena()
    {
        return TestArena.MovePlayer();
    }

    /// <summary>Is the feature (decoration, colours, attachments, camera) running in the FeatureRegistry?</summary>
    [TestHook("chestdecor.featureRunning")]
    private static bool FeatureRunning(string id)
    {
        return ModInstaller.Current != null && ModInstaller.Current.Features.IsRunning(id);
    }

    [TestHook("chestdecor.selftest")]
    private static string SelfTest()
    {
        return TestLabSupport.RunInGameTests(typeof(InGameTests));
    }

    /// <summary>The ChestDecorator nearest to the player within 30 m (after a relog the old tag is gone).</summary>
    [TestHook("chestdecor.nearestChest")]
    private static GameObject NearestChest()
    {
        Player p = Player.m_localPlayer;
        if (p == null)
        {
            throw new InvalidOperationException("no player");
        }

        ChestDecorator best = null;
        float bd = 30f;
        foreach (ChestDecorator d in Object.FindObjectsByType<ChestDecorator>(FindObjectsSortMode.None))
        {
            float dist = Vector3.Distance(d.transform.position, p.transform.position);
            if (dist < bd)
            {
                bd = dist;
                best = d;
            }
        }

        if (best == null)
        {
            throw new InvalidOperationException("no chest within 30 m");
        }

        return best.gameObject;
    }

    /// <summary>Number of colour parts the chest has (0 = nothing to colour: the decorator did not scan it).</summary>
    [TestHook("chestdecor.slotCount")]
    private static int SlotCount(GameObject chest)
    {
        return Of(chest).Slots.Count;
    }

    [TestHook("chestdecor.canBeDecorated")]
    private static bool CanBeDecorated(GameObject chest)
    {
        return Of(chest).CanBeDecorated;
    }

    /// <summary>
    ///     Colours every part with the hex colour (RRGGBB) through ChestDecorator.Save. Returns the number of parts
    ///     saved.
    /// </summary>
    [TestHook("chestdecor.paint")]
    private static int Paint(GameObject chest, string hex, string mode = "Full")
    {
        ChestDecorator d = Of(chest);
        Color c;
        if (!ColorUtility.TryParseHtmlString("#" + hex.TrimStart('#'), out c))
        {
            throw new InvalidOperationException("bad colour " + hex);
        }

        var colours = new Dictionary<string, PartColor>();
        foreach (ChestDecorator.Slot s in d.Slots)
        {
            colours[s.Key] = new PartColor(c, mode == "Tint" ? ColorMode.Tint : ColorMode.Full);
        }

        if (!d.Save(colours))
        {
            throw new InvalidOperationException("Save returned false");
        }

        return colours.Count;
    }

    /// <summary>The shown names of the chest's colour parts, joined with ", " (in scan order).</summary>
    [TestHook("chestdecor.partNames")]
    private static string PartNames(GameObject chest)
    {
        string names = string.Join(", ", Of(chest).Slots.Select(sl => sl.DisplayName));
        ModLog.Verbose($"TestHooks.PartNames: returns {names}");
        return names;
    }

    /// <summary>
    ///     Colours ONE part (by its shown name) with the hex colour in Tint mode through ChestDecorator.Save; the
    ///     others keep their look. Returns the key of the painted part.
    /// </summary>
    [TestHook("chestdecor.paintPart")]
    private static string PaintPart(GameObject chest, string part, string hex)
    {
        ChestDecorator d = Of(chest);
        Color c;
        if (!ColorUtility.TryParseHtmlString("#" + hex.TrimStart('#'), out c))
        {
            throw new InvalidOperationException("bad colour " + hex);
        }

        ChestDecorator.Slot slot = d.Slots.FirstOrDefault(sl => sl.DisplayName == part);
        if (slot == null)
        {
            throw new InvalidOperationException("no part '" + part + "' - parts: " + PartNames(chest));
        }

        if (!d.Save(new Dictionary<string, PartColor> { { slot.Key, new PartColor(c, ColorMode.Tint) } }))
        {
            throw new InvalidOperationException("Save returned false");
        }

        ModLog.Verbose($"TestHooks.PaintPart: {part} ({slot.Key}) painted {hex}");
        return slot.Key;
    }

    /// <summary>
    ///     What a split renderer (body + decoration submesh) shows now: "decor RRGGBB body RRGGBB" (the material
    ///     colours), or "no split renderer". Proves the decoration got its own colour and the body kept its own.
    /// </summary>
    [TestHook("chestdecor.decorTint")]
    private static string DecorTint(GameObject chest)
    {
        foreach (Renderer r in chest.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            if (mats.Length == 2 && mats[1] != null && mats[1].name.Contains(" decor") && mats[0] != null)
            {
                string text = "decor " + ColorUtility.ToHtmlStringRGB(mats[1].color) + " body " +
                              ColorUtility.ToHtmlStringRGB(mats[0].color);
                ModLog.Verbose($"TestHooks.DecorTint: returns {text} - renderer '{r.name}'");
                return text;
            }
        }

#pragma warning disable S4055 // D-030: a log / hook text, not a UI string
        ModLog.Verbose("TestHooks.DecorTint: returns no split renderer");
#pragma warning restore S4055
        return "no split renderer";
    }

    /// <summary>Number of parts that have a saved colour (read back from the chest's ZDO).</summary>
    [TestHook("chestdecor.savedCount")]
    private static int SavedCount(GameObject chest)
    {
        return Of(chest).LoadSaved().Count;
    }

    /// <summary>The saved colour of the first part as RRGGBB ("" = none saved).</summary>
    [TestHook("chestdecor.savedHex")]
    private static string SavedHex(GameObject chest)
    {
        Dictionary<string, PartColor> saved = Of(chest).LoadSaved();
        return saved.Count == 0 ? "" : ColorUtility.ToHtmlStringRGB(saved.Values.First().Rgb);
    }

    /// <summary>Removes all saved colours (Save with an empty set). Returns the number of parts left.</summary>
    [TestHook("chestdecor.resetColours")]
    private static int ResetColours(GameObject chest)
    {
        ChestDecorator d = Of(chest);
        d.Save(new Dictionary<string, PartColor>());
        return d.LoadSaved().Count;
    }

    /// <summary>
    ///     Attaches one default item (prefab name) through SaveAttachments; returns the number of attachments saved
    ///     afterwards.
    /// </summary>
    [TestHook("chestdecor.attach")]
    private static int Attach(GameObject chest, string prefab)
    {
        ChestDecorator d = Of(chest);
        List<ChestAttachment> list = d.LoadSavedAttachments();
        list.Add(d.CreateDefault(prefab, list.Count));
        if (!d.SaveAttachments(list))
        {
            throw new InvalidOperationException("SaveAttachments returned false");
        }

        return d.LoadSavedAttachments().Count;
    }

    [TestHook("chestdecor.attachCount")]
    private static int AttachCount(GameObject chest)
    {
        return Of(chest).LoadSavedAttachments().Count;
    }

    /// <summary>Prefab of attachment `index` ("" = none).</summary>
    [TestHook("chestdecor.attachPrefab")]
    private static string AttachPrefab(GameObject chest, int index)
    {
        List<ChestAttachment> l = Of(chest).LoadSavedAttachments();
        return index >= 0 && index < l.Count ? l[index].Prefab : "";
    }

    /// <summary>Serialise then parse an attachment list: the round trip must keep the count and the prefabs.</summary>
    [TestHook("chestdecor.attachRoundTrip")]
    private static bool AttachRoundTrip(GameObject chest)
    {
        List<ChestAttachment> l = Of(chest).LoadSavedAttachments();
        List<ChestAttachment> back = ChestAttachment.Parse(ChestAttachment.Serialize(l));
        return ChestAttachment.Same(l, back);
    }

    /// <summary>Edit lock: true when this player can take the chest's editor lock.</summary>
    [TestHook("chestdecor.lock")]
    private static string Lock(GameObject chest)
    {
        ChestDecorator d = Of(chest);
        string holder;
        ChestDecorator.LockResult r = d.TryLock(Player.m_localPlayer, out holder);
        return r + (d.HoldsLock() ? " (held)" : "");
    }

    /// <summary>The editor window is open (KyUi window of the mod).</summary>
    [TestHook("chestdecor.editorOpen")]
    private static bool EditorOpen()
    {
        return KyUi.IsOpen(Plugin.ModGuid, "editor");
    }

    /// <summary>
    ///     Opens the editor window for the chest through ChestDecorUI.Open (what the decorate key does after it has
    ///     found the chest under the crosshair).
    /// </summary>
    [TestHook("chestdecor.openEditor")]
    private static bool OpenEditor(GameObject chest)
    {
        ChestDecorator d = Of(chest);
        string holder;
        d.TryLock(Player.m_localPlayer,
            out holder); // the decorate key takes the editor lock first, then opens the window
        ChestDecorUI.Open(d);
        return EditorOpen();
    }

    [TestHook("chestdecor.closeEditor")]
    private static bool CloseEditor()
    {
        ChestDecorUI.Close();
        return KyUi.AnyOpen;
    }

    [TestHook("chestdecor.unlock")]
    private static bool Unlock(GameObject chest)
    {
        Of(chest).Unlock();
        return !Of(chest).HoldsLock();
    }
}
