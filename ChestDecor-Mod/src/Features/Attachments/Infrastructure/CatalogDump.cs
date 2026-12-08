// CatalogDump.cs - part of the attachment catalog (split from AttachCatalog, class-size rule): the DumpCatalog ...

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using static ChestDecor.Features.Attachments.Infrastructure.AttachCatalog;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Part of the attachment catalog (split from AttachCatalog, class-size rule): the DumpCatalog file for checking
///     the list.
/// </summary>
internal static class CatalogDump
{
    /// <summary>
    ///     Writes every listed entry (with its categories, cost and where it comes from) and every candidate that was
    ///     left out (with the reason) to BepInEx/cache/ChestDecorDump/AttachCatalog.txt, so the list can be checked
    ///     against what was asked for. Does nothing when the "Dump Catalog" setting is off.
    /// </summary>
    internal static void WriteDump(List<AttachEntry> entries)
    {
        if (ModSettings.DumpCatalog == null || !ModSettings.DumpCatalog.Value)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CatalogDump.WriteDump:27", RuleLog.StatusSeconds,
                    $"CatalogDump.WriteDump: returns (line 27) - inputs (entries={entries})");
            }

            return;
        }

        try
        {
            string dir = Path.Combine(Paths.CachePath, "ChestDecorDump");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "AttachCatalog.txt");
#pragma warning disable S6354 // D-030: dump file stamp: a real clock reading by design
            File.WriteAllText(file, Render(entries, DateTimeOffset.UtcNow));
#pragma warning restore S6354
            ModLog.Info("Attachment list written to " + file);
        }
        catch (Exception e)
        {
            ModLog.Warn($"Could not write the attachment list dump: {e.Message}");
        }
    }

    /// <summary>The dump text: a header, one line per listed entry, then every left-out candidate.</summary>
    private static string Render(List<AttachEntry> entries, DateTimeOffset stamp)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Chest Decor attachment list, {stamp:yyyy-MM-dd HH:mm:ss} UTC");
        sb.AppendLine($"{entries.Count} listed entries, {Excluded.Count} candidates left out.");
        sb.AppendLine();
        sb.AppendLine("== Listed ==   prefab | shown name | categories | cost | where it comes from");
        foreach (AttachEntry e in entries)
        {
            sb.Append(e.Prefab).Append(" | ").Append(e.DisplayName).Append(" | ").Append(e.Categories)
                .Append(" | ").Append(CostText(e));
            if (!string.IsNullOrEmpty(e.Sources))
            {
                sb.Append(" | ").Append(e.Sources);
            }

            sb.AppendLine();
        }

        sb.AppendLine();
        sb.AppendLine("== Left out ==");
        foreach (string line in Excluded)
        {
            sb.AppendLine(line);
        }

        ModLog.Verbose($"CatalogDump.Render: returns {sb.Length} character(s) - {entries.Count} entries");
        return sb.ToString();
    }

    /// <summary>What the entry costs, as the dump shows it.</summary>
    private static string CostText(AttachEntry e)
    {
        string text = e.Cost switch
        {
            CostKind.Coins => e.CoinPrice + " coins",
            CostKind.Item => "the item itself",
            CostKind.Material => e.CostAmount + "x " + (e.CostItem != null ? e.CostItem.name : "?"),
            CostKind.Piece => "build cost",
            _ => "recipe"
        };
        if (RuleLog.IsOn())
        {
            ModLog.Every("CatalogDump.CostText", RuleLog.StatusSeconds,
                $"CatalogDump.CostText: returns {text} - prefab={e.Prefab}");
        }

        return text;
    }
}
