// AttachEntry.cs - one thing that can be attached to a chest

using ChestDecor.Features.Attachments.Domain;
using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>One thing that can be attached to a chest.</summary>
internal sealed class AttachEntry
{
    internal AttachCategory Categories { get; set; }
    internal int CoinPrice { get; set; }
    internal CostKind Cost { get; set; }
    internal int CostAmount { get; set; }

    /// <summary>For <see cref="CostKind.Material" />: the item that is taken, and how many.</summary>
    internal GameObject CostItem { get; set; }

    internal string DisplayName { get; set; } // localised
    internal Sprite Icon { get; set; }

    internal bool IsPiece { get; set; }

    /// <summary>
    ///     True for a plant or bush (Produce), shown as "Name (plant)". It is not an item and not a hammer piece.
    /// </summary>
    internal bool IsPlant { get; set; }

    /// <summary>
    ///     True when the entry is shown in the Attach tab: the player can craft it (an enabled recipe at a station that
    ///     can be built) or build it (a hammer piece). Unlisted entries stay in the catalog only so an item that is
    ///     already attached to a chest still resolves its name and refund.
    /// </summary>
    internal bool Listed { get; set; }

    internal GameObject Object { get; set; }
    internal Piece Piece { get; set; }
    internal string Prefab { get; set; }

    /// <summary>
    ///     True when the entry is here because it matches one of the inclusion rules (trophy, gem / valuable, sold by a
    ///     trader, craftable arrow / bolt, food, mob drop, produce, light source) rather than because it has a recipe.
    ///     Such entries are listed even without a recipe, and are never merged with look-alike rows.
    /// </summary>
    internal bool Qualified { get; set; }

    internal Recipe Recipe { get; set; }

    // what the list shows: DisplayName, plus the prefab when two rows share a name
    internal string RowLabel { get; set; }

    internal string SharedName { get; set; } // localisation key of the item / piece
    internal string Sources { get; set; } // where it comes from (traders / mobs), for the catalog dump only

    internal Piece.Requirement[] Requirements
    {
        get
        {
            // without the ingredients that are only needed for upgrades (see IgnoredIngredients)
            if (IsPiece)
            {
                return IgnoredIngredients.Filter(Piece != null ? Piece.m_resources : null);
            }

            return IgnoredIngredients.Filter(Recipe != null ? Recipe.m_resources : null);
        }
    }
}
