// AttachCostText.cs - The texts of an attachment cost: the line the player reads in the catalog and the editor.

using System;
using System.Text;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using ChestDecor.Presentation.Editor;
using KydlCore.Common;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     The texts of an attachment cost: the line the player reads in the catalog and the editor.
/// </summary>
internal static class AttachCostText
{
    internal static string Describe(AttachEntry entry)
    {
        string text;
        if (entry == null)
        {
            text = string.Empty;
        }
        else if (AttachCost.IsFree(Player.m_localPlayer))
        {
            text = FreeText(); // the setting or the no-cost cheat, like Evaluate / Pay
        }
        else
        {
            text = DescribeCost(entry);
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostText.Describe", RuleLog.StatusSeconds,
                $"AttachCostText.Describe: returns '{text}' - entry={entry}, cost kind {entry?.Cost}");
        }

        return text;
    }

    /// <summary>The cost text of an entry that is not free: coins, the item itself, a material or a recipe.</summary>
    private static string DescribeCost(AttachEntry entry)
    {
        string text;
        switch (entry.Cost)
        {
            case CostKind.Coins:
                text = entry.CoinPrice + " " + Loc(AttachCost.CoinsName);
                break;
            case CostKind.Item:
                text = "1x " + entry.DisplayName;
                break;
            case CostKind.Material:
                string name = AttachCost.LooseName(entry);
                text = entry.CostAmount + "x " + (string.IsNullOrEmpty(name) ? AttachCost.UnknownName : Loc(name));
                break;
            default:
                text = DescribeRequirements(entry.Requirements);
                break;
        }

        ModLog.Verbose($"AttachCostText.DescribeCost: returns '{text}' - {entry.Cost}");
        return text;
    }

    /// <summary>"2x Wood, 1x Resin" for a recipe or build cost, the free text when it has no real ingredient.</summary>
    private static string DescribeRequirements(Piece.Requirement[] reqs)
    {
        var sb = new StringBuilder();
        if (reqs != null)
        {
            foreach (Piece.Requirement req in reqs)
            {
                if (req == null || req.m_resItem == null || req.m_amount <= 0)
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.Append(", ");
                }

                sb.Append(req.m_amount).Append("x ").Append(Loc(req.m_resItem.m_itemData.m_shared.m_name));
            }
        }

        string text = sb.Length > 0 ? sb.ToString() : FreeText();
        ModLog.Verbose($"AttachCostText.DescribeRequirements: returns '{text}' - {reqs?.Length ?? 0} requirement(s)");
        return text;
    }

    /// <summary>The "Free" cost text, from the mod's English text table.</summary>
    private static string FreeText()
    {
        string text = ChestDecorUI.T(AttachCost.FreeKey);
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostText.FreeText", RuleLog.StatusSeconds, $"AttachCostText.FreeText: returns {text}");
        }

        return text;
    }

    internal static string Loc(string key)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCostText.Loc", RuleLog.StatusSeconds, $"AttachCostText.Loc(key={key})");
        }

        try
        {
            {
                string returnedAt339 = Localization.instance.Localize(key);
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCostText.Loc:339", RuleLog.StatusSeconds,
                        $"AttachCostText.Loc: returns {returnedAt339} (line 339)");
                }

                return returnedAt339;
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"AttachCostText.Loc: {ex.GetType().FullName}: {ex.Message} while localising {key} - using the key " +
                $"as " +
                $"text");
            {
                string returnedAt340 = key;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCostText.Loc:340", RuleLog.StatusSeconds,
                        $"AttachCostText.Loc: returns {returnedAt340} (line 340)");
                }

                return returnedAt340;
            }
        }
    }
}
