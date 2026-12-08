// CatalogBuilder.cs - part of the attachment catalog: collects, names, sorts and filters the entries of one build.

using System;
using System.Collections.Generic;
using System.Linq;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using UnityEngine;
using static ChestDecor.Features.Attachments.Infrastructure.AttachCatalog;
using static ChestDecor.Features.Attachments.Infrastructure.CatalogEntries;
using static ChestDecor.Features.Attachments.Infrastructure.CatalogSources;
using static ChestDecor.Features.Attachments.Infrastructure.FoodSources;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Part of the attachment catalog (split from AttachCatalog.EnsureBuilt, method-size rule): one catalog build -
///     collect every candidate (items, decorative pieces, plants, extra prefabs, KY-Items), name and sort them, decide
///     which are listed, tell look-alike rows apart and log the totals.
/// </summary>
internal static class CatalogBuilder
{
    /// <summary>The source text of food that comes from the food preparation table.</summary>
    private const string PreparedSource = "food preparation table";

    /// <summary>
    ///     Every candidate of the item database <paramref name="db" />, named and sorted; <paramref name="byName" />
    ///     gets all of them (listed or not), so an attachment saved earlier still finds its name and refund. A failure
    ///     part-way keeps what was collected until then.
    /// </summary>
    internal static List<AttachEntry> Collect(ObjectDB db, Dictionary<string, AttachEntry> byName)
    {
        var entries = new List<AttachEntry>();
        try
        {
            Dictionary<string, int> prices = CollectTraderPrices(out NameLists sellers);
            Dictionary<string, Recipe> recipes = CollectRecipes(db);
            Dictionary<string, AttachPieceInfo> pieces = CollectBuildPieces(db, recipes);
            NameLists mobDrops = CollectMobDrops();
            Dictionary<string, string> rawFood = CollectRawFood(db, out Dictionary<string, CastInfo> castItems);
            ProduceInfo produce = ProduceCatalog.Collect(db, Excluded);
            var lookups = new ItemLookups
            {
                Prices = prices,
                Recipes = recipes,
                MobDrops = mobDrops,
                Sellers = sellers,
                Produce = produce,
                RawFood = rawFood,
                CastItems = castItems
            };

            AddItems(db, lookups, entries, byName);
            AddPieces(pieces, entries, byName);
            AddPlants(produce, entries, byName);

            // extra prefabs from the config count as decorative; the user's own items and pieces (other com.kydldev.*
            // mods, the KY-Items build category) get KY-Items on top of their normal category
            CatalogExtras.AddExtras(entries, byName, prices, recipes, pieces);
            CatalogExtras.AddKyItems(entries, byName, prices, recipes, pieces);
        }
        catch (Exception e)
        {
            ModLog.Warn($"Building the attachment list failed ({e.GetType().FullName}: {e.Message}) in " +
                        $"CatalogBuilder.Collect - the list keeps the {entries.Count} entries collected so far. {e}");
        }

        NameAndSort(entries);
        ModLog.Verbose($"CatalogBuilder.Collect: returns {entries.Count} candidate(s)");
        return entries;
    }

    /// <summary>
    ///     The entries that are listed. Listed: things with a recipe the player can follow, plus the items that match
    ///     an inclusion rule. The hidden items are never listed; test items only while the "Show Test Items" setting is
    ///     on. Rows that look identical (same name, same icon, same recipe) are listed once, but only among
    ///     recipe-based rows: an item that was asked for by rule (a trophy, a mob drop, ...) is always listed, because
    ///     each prefab was wanted by name.
    /// </summary>
    internal static List<AttachEntry> Listed(List<AttachEntry> entries)
    {
        bool showTest = ModSettings.ShowTestItems != null && ModSettings.ShowTestItems.Value;
        var listed = new List<AttachEntry>();
        var seenRows = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (AttachEntry entry in entries.Where(e => e.Listed))
        {
            string reason = NotListedReason(entry, showTest, seenRows);
            if (reason == null)
            {
                listed.Add(entry);
                continue;
            }

            entry.Listed = false;
            if (reason.Length > 0)
            {
                Excluded.Add($"{entry.Prefab}: {reason}");
            }
        }

        LabelLookAlikes(listed);
        ModLog.Verbose($"CatalogBuilder.Listed: returns {listed.Count} of {entries.Count} (test items {showTest})");
        return listed;
    }

    /// <summary>
    ///     Logs the totals of the finished list. Expected outcome: returns how many listed entries carry the KyItems
    ///     flag (the KY-Items filter button is shown only when this is above 0).
    /// </summary>
    internal static int LogSummary(List<AttachEntry> entries)
    {
        int kyListed = CountOf(entries, AttachCategory.KyItems);
        if (kyListed > 0)
        {
            ModLog.Info(
                $"Attachment list: {kyListed} KY-Items from the user's other mods are listed (filter button shown)");
        }
        else
        {
            ModLog.Verbose(
                $"Attachment list: no KY-Items listed (no other com.kydldev.* mod with items is loaded) - filter " +
                $"button hidden ({entries.Count} entries in the list)");
        }

        int plants = entries.Count(e => e.IsPlant);
        int prepared = entries.Count(IsPrepared);
        ModLog.Info(
            $"Attachment list: {entries.Count} entries ({CountOf(entries, AttachCategory.Trophy)} trophies, " +
            $"{CountOf(entries, AttachCategory.Trader)} trader items / valuables, " +
            $"{CountOf(entries, AttachCategory.Produce)} produce incl. {plants} plants, " +
            $"{CountOf(entries, AttachCategory.Ammo)} arrows / bolts, {CountOf(entries, AttachCategory.Food)} food " +
            $"({prepared} from the food preparation table), {CountOf(entries, AttachCategory.Drop)} mob drops, " +
            $"{CountOf(entries, AttachCategory.Weapon)} weapons, {CountOf(entries, AttachCategory.Armor)} armor, " +
            $"{CountOf(entries, AttachCategory.Decor)} decorative); {Excluded.Count} candidates left out");
        return kyListed;
    }

    /// <summary>
    ///     Items: trophies, trader items (and gems / valuables), ammo, food, mob drops, produce, weapons, armor.
    /// </summary>
    private static void AddItems(ObjectDB db, ItemLookups lookups, List<AttachEntry> entries,
        Dictionary<string, AttachEntry> byName)
    {
        foreach (GameObject go in db.m_items)
        {
            AttachEntry entry = MakeItemEntry(go, lookups);
            bool usable = entry != null && entry.Categories != AttachCategory.None && !byName.ContainsKey(entry.Prefab);
            if (usable)
            {
                entries.Add(entry);
                byName[entry.Prefab] = entry;
            }
        }

        ModLog.Verbose($"CatalogBuilder.AddItems: {entries.Count} entries after {db.m_items.Count} item prefab(s)");
    }

    /// <summary>
    ///     Decorative pieces: the hammer's "Furniture" category, and every light source whatever its category.
    /// </summary>
    private static void AddPieces(Dictionary<string, AttachPieceInfo> pieces, List<AttachEntry> entries,
        Dictionary<string, AttachEntry> byName)
    {
        foreach (AttachPieceInfo info in pieces.Values)
        {
            bool decorative = (info.Furniture || info.Light) && !byName.ContainsKey(info.Object.name);
            AttachEntry entry = decorative ? MakePieceEntry(info.Object, info.Listed) : null;
            if (entry != null)
            {
                entries.Add(entry);
                byName[entry.Prefab] = entry;
            }
        }

        ModLog.Verbose($"CatalogBuilder.AddPieces: {entries.Count} entries after {pieces.Count} build piece(s)");
    }

    /// <summary>Plants and bushes (produce): not items and not hammer pieces.</summary>
    private static void AddPlants(ProduceInfo produce, List<AttachEntry> entries,
        Dictionary<string, AttachEntry> byName)
    {
        foreach (PlantInfo plant in produce.Plants)
        {
            if (plant.Object != null && !byName.ContainsKey(plant.Object.name))
            {
                AttachEntry entry = MakePlantEntry(plant);
                entries.Add(entry);
                byName[entry.Prefab] = entry;
            }
        }

        ModLog.Verbose($"CatalogBuilder.AddPlants: {entries.Count} entries after {produce.Plants.Count} plant(s)");
    }

    /// <summary>The shown names ("Carrot (plant)" tells the plant from the carrot item), then sorted by them.</summary>
    private static void NameAndSort(List<AttachEntry> entries)
    {
        foreach (AttachEntry entry in entries)
        {
            entry.DisplayName = AttachText.Localize(entry.SharedName, entry.Prefab);
            if (entry.IsPlant)
            {
                entry.DisplayName += " (plant)";
            }
        }

        entries.Sort(CompareRows);
        ModLog.Verbose($"CatalogBuilder.NameAndSort: {entries.Count} entries named and sorted");
    }

    /// <summary>By shown name, then by prefab name.</summary>
    private static int CompareRows(AttachEntry a, AttachEntry b)
    {
        int byText = string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase);
        int order = byText != 0 ? byText : string.Compare(a.Prefab, b.Prefab, StringComparison.OrdinalIgnoreCase);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogBuilder.CompareRows", RuleLog.StatusSeconds,
                $"CatalogBuilder.CompareRows: returns {order} ({a.Prefab} / {b.Prefab})");
        }

        return order;
    }

    /// <summary>
    ///     Why <paramref name="entry" /> is not listed: null = it is listed, "" = a look-alike of a row already listed
    ///     (not reported). The user's own items are never hidden by the name list (CargoToGo's crates contain "Cargo"):
    ///     they were asked for by mod. Nothing to show means nothing to attach: items that match an inclusion rule were
    ///     checked when they were collected; recipe-based weapons / armor, hammer pieces and extra prefabs were not.
    /// </summary>
    private static string NotListedReason(AttachEntry entry, bool showTest, HashSet<string> seenRows)
    {
        string reason;
        if ((entry.Categories & AttachCategory.KyItems) == 0 && AttachFilters.IsHiddenEntry(entry))
        {
            reason = "hidden item, never listed";
        }
        else if (!showTest && AttachFilters.IsTestEntry(entry))
        {
            reason = "test item (listed only when the 'Show Test Items' setting is on)";
        }
        else if (!AttachVisuals.GetModel(entry.Object).Valid)
        {
            reason = "no physical model to show";
        }
        else
        {
            bool lookAlike = !entry.Qualified && !seenRows.Add(AttachText.RowSignature(entry));
            reason = lookAlike ? "" : null;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogBuilder.NotListedReason", RuleLog.StatusSeconds,
                $"CatalogBuilder.NotListedReason: returns '{reason ?? "<listed>"}' for {entry.Prefab}");
        }

        return reason;
    }

    /// <summary>
    ///     Two different prefabs can share one shown name (TrophyDraugr / TrophyDraugrFem both read "Draugr Trophy").
    ///     Rule-based rows in such a group get their prefab name appended so they can be told apart.
    /// </summary>
    private static void LabelLookAlikes(List<AttachEntry> entries)
    {
        var byLabel = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (AttachEntry entry in entries)
        {
            entry.RowLabel = entry.DisplayName;
            byLabel[entry.DisplayName] = byLabel.TryGetValue(entry.DisplayName, out int n) ? n + 1 : 1;
        }

        int labelled = 0;
        foreach (AttachEntry entry in entries.Where(e => e.Qualified && byLabel[e.DisplayName] > 1))
        {
            entry.RowLabel = entry.DisplayName + " (" + entry.Prefab + ")";
            labelled++;
        }

        ModLog.Verbose($"CatalogBuilder.LabelLookAlikes: {labelled} row(s) got their prefab name appended");
    }

    private static int CountOf(List<AttachEntry> entries, AttachCategory category)
    {
        int count = entries.Count(e => (e.Categories & category) != 0);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogBuilder.CountOf", RuleLog.StatusSeconds,
                $"CatalogBuilder.CountOf: returns {count} for {category}");
        }

        return count;
    }

    /// <summary>Food that comes from the food preparation table (its source text says so).</summary>
    private static bool IsPrepared(AttachEntry entry)
    {
        bool food = (entry.Categories & AttachCategory.Food) != 0 && !string.IsNullOrEmpty(entry.Sources);
        bool prepared = food && entry.Sources.IndexOf(PreparedSource, StringComparison.OrdinalIgnoreCase) >= 0;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogBuilder.IsPrepared", RuleLog.StatusSeconds,
                $"CatalogBuilder.IsPrepared: returns {prepared} for {entry.Prefab}");
        }

        return prepared;
    }
}
