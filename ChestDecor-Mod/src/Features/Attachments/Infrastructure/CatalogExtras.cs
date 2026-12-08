// CatalogExtras.cs - The extra catalog entries: items named in the extras list and the KY-Items.

using System;
using System.Collections.Generic;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using UnityEngine;
using static ChestDecor.Features.Attachments.Infrastructure.AttachCatalog;
using static ChestDecor.Features.Attachments.Infrastructure.CatalogSources;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     The extra catalog entries: items named in the extras list and the KY-Items.
/// </summary>
internal static class CatalogExtras
{
    internal static void AddExtras(List<AttachEntry> entries, Dictionary<string, AttachEntry> byName,
        Dictionary<string, int> prices, Dictionary<string, Recipe> recipes, Dictionary<string, AttachPieceInfo> pieces)
    {
        string text = ModSettings.ExtraDecorPrefabs.Value;
        if (string.IsNullOrWhiteSpace(text))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogExtras.AddExtras:none", RuleLog.StatusSeconds,
                    $"CatalogExtras.AddExtras: nothing to add (Extra Decorative Prefabs = '{text}')");
            }

            return;
        }

        var set = new CatalogEntries.EntrySet(entries, byName, prices, recipes, pieces);
        foreach (string raw in text.Split(CatalogEntries.ExtraSeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            string name = raw.Trim();
            if (name.Length > 0)
            {
                AddExtra(name, set);
            }
        }

        ModLog.Verbose($"CatalogEntries: Extra Decorative Prefabs '{text}' - {entries.Count} entr(ies) now");
    }

    /// <summary>
    ///     The user's own items and pieces (see <see cref="ModItems" />): an entry that is already in the list (it
    ///     matched a normal rule) gets the KyItems flag on top; any other one is added with KyItems as its category,
    ///     listed by rule (an item costs its recipe, or the item itself; a piece its build cost). Expected outcome:
    ///     returns how many entries carry the KyItems flag afterwards.
    /// </summary>
    internal static int AddKyItems(List<AttachEntry> entries, Dictionary<string, AttachEntry> byName,
        Dictionary<string, int> prices, Dictionary<string, Recipe> recipes, Dictionary<string, AttachPieceInfo> pieces)
    {
        var set = new CatalogEntries.EntrySet(entries, byName, prices, recipes, pieces);
        Dictionary<string, ModItems.Found> found = ModItems.Collect();
        int tagged = 0, added = 0;
        foreach (KeyValuePair<string, ModItems.Found> pair in found)
        {
            CatalogEntries.KyOutcome outcome = AddKyItem(pair.Value, set);
            tagged += outcome == CatalogEntries.KyOutcome.Tagged ? 1 : 0;
            added += outcome == CatalogEntries.KyOutcome.Added ? 1 : 0;
        }

        ModLog.Verbose(
            $"CatalogEntries: KY-Items - {tagged} already listed entr(ies) tagged, {added} " +
            $"added, {found.Count - tagged - added} left out");
        return tagged + added;
    }

    private static void AddExtra(string name, CatalogEntries.EntrySet set)
    {
        if (set.ByName.TryGetValue(name, out AttachEntry existing))
        {
            existing.Categories |= AttachCategory.Decor;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogExtras.AddExtra:listed", RuleLog.StatusSeconds,
                    $"CatalogExtras.AddExtra: {name} already listed, Decor added ({existing.Categories})");
            }

            return;
        }

        // a piece that is not furniture (so not collected above) but is in a build table
        AttachEntry entry = ExtraPiece(name, set.Pieces) ?? ExtraPrefab(name, set);
        if (entry != null)
        {
            set.Add(entry);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogExtras.AddExtra", RuleLog.StatusSeconds,
                $"CatalogExtras.AddExtra: {name} -> {entry?.Prefab ?? "not added"}");
        }
    }

    private static AttachEntry ExtraPiece(string name, Dictionary<string, AttachPieceInfo> pieces)
    {
        bool known = pieces.TryGetValue(name, out AttachPieceInfo info);
        AttachEntry entry = known ? CatalogEntries.MakePieceEntry(info.Object, info.Listed) : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogExtras.ExtraPiece", RuleLog.StatusSeconds,
                $"CatalogExtras.ExtraPiece: returns {entry?.Prefab ?? "null"} (in a build table {known})");
        }

        return entry;
    }

    private static AttachEntry ExtraPrefab(string name, CatalogEntries.EntrySet set)
    {
        GameObject go = ResolvePrefab(name);
        if (go == null)
        {
            ModLog.Warn($"Extra decor prefab '{name}' was not found.");
            return null;
        }

        // a piece that is not in any build table: the player can't build it
        AttachEntry entry = CatalogEntries.ItemEntry(go, set, AttachCategory.Decor, false) ??
                            CatalogEntries.MakePieceEntry(go, false);
        if (entry == null)
        {
            ModLog.Warn($"Extra decor prefab '{name}' is neither an item nor a piece, ignored.");
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogExtras.ExtraPrefab", RuleLog.StatusSeconds,
                $"CatalogExtras.ExtraPrefab: returns {entry?.Prefab ?? "null"} for '{name}'");
        }

        return entry;
    }

    private static CatalogEntries.KyOutcome AddKyItem(ModItems.Found item, CatalogEntries.EntrySet set)
    {
        GameObject go = item.Prefab;
        string source = "KY-Items (" + item.Mod + ")";
        if (set.ByName.TryGetValue(go.name, out AttachEntry existing))
        {
            TagKyItem(existing, go.name, set.Pieces, source);
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogExtras.AddKyItem:tagged", RuleLog.StatusSeconds,
                    $"CatalogExtras.AddKyItem: {go.name} already listed, tagged ({existing.Categories})");
            }

            return CatalogEntries.KyOutcome.Tagged;
        }

        if (!AttachVisuals.GetModel(go).Valid)
        {
            Excluded.Add($"{go.name}: KY-Items from {item.Mod}, but no physical model to show");
            ModLog.Verbose($"CatalogExtras.AddKyItem: {go.name} from {item.Mod} left out, no physical model");
            return CatalogEntries.KyOutcome.LeftOut;
        }

        AttachEntry entry = CatalogEntries.ItemEntry(go, set, AttachCategory.KyItems, true) ??
                            KyPieceEntry(go, set.Pieces);
        if (entry == null)
        {
            Excluded.Add($"{go.name}: KY-Items from {item.Mod}, but neither an item nor a piece");
            ModLog.Verbose($"CatalogExtras.AddKyItem: {go.name} from {item.Mod} left out, neither item nor piece");
            return CatalogEntries.KyOutcome.LeftOut;
        }

        entry.Sources = source;
        set.Add(entry);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogExtras.AddKyItem:added", RuleLog.StatusSeconds,
                $"CatalogExtras.AddKyItem: {go.name} added (cost {entry.Cost}, listed {entry.Listed})");
        }

        return CatalogEntries.KyOutcome.Added;
    }

    /// <summary>
    ///     An entry a normal rule already listed gets the KyItems flag on top: asked for by mod, so always listed (a
    ///     piece only when its build table lists it) and never merged with a look-alike row.
    /// </summary>
    private static void TagKyItem(AttachEntry existing, string name, Dictionary<string, AttachPieceInfo> pieces,
        string source)
    {
        existing.Categories |= AttachCategory.KyItems;
        existing.Qualified = true;
        pieces.TryGetValue(name, out AttachPieceInfo known);
        bool buildable = known != null && known.Listed;
        existing.Listed |= !existing.IsPiece || buildable;
        existing.Sources = Join(existing.Sources, source);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogExtras.TagKyItem", RuleLog.StatusSeconds,
                $"CatalogExtras.TagKyItem: {name} listed {existing.Listed} (piece {existing.IsPiece}, " +
                $"buildable {buildable})");
        }
    }

    /// <summary>A KY-Items piece: listed when its build table lists it, or when it has a build cost.</summary>
    private static AttachEntry KyPieceEntry(GameObject go, Dictionary<string, AttachPieceInfo> pieces)
    {
        Piece piece = go.GetComponent<Piece>();
        if (piece == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogExtras.KyPieceEntry:noPiece", RuleLog.StatusSeconds,
                    $"CatalogExtras.KyPieceEntry: returns null, {go.name} has no Piece");
            }

            return null;
        }

        bool known = pieces.TryGetValue(go.name, out AttachPieceInfo info);
        bool listed = known ? info.Listed : HasIngredients(piece.m_resources);
        AttachEntry entry = CatalogEntries.MakePieceEntry(go, listed);
        entry.Categories = AttachCategory.KyItems;
        entry.Qualified = true;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogExtras.KyPieceEntry", RuleLog.StatusSeconds,
                $"CatalogExtras.KyPieceEntry: returns {go.name} (listed {listed}, in a build table {known})");
        }

        return entry;
    }

    private static string Join(string a, string b)
    {
        string result = string.IsNullOrEmpty(a) ? b : a + "; " + b;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogExtras.Join:returns", RuleLog.StatusSeconds,
                $"CatalogExtras.Join: returns {result}");
        }

        return result;
    }
}
