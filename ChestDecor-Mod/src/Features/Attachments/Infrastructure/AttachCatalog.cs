// AttachCatalog.cs - builds (once per world load) the list of prefabs that may be attached to a chest

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Domain;
using KydlCore.Common;
using UnityEngine;
using static ChestDecor.Features.Attachments.Infrastructure.CatalogDump;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Builds (once per world load) the list of prefabs that may be attached to a chest. Two kinds of entries are
///     listed:
///     * things the player can craft or build by following a recipe: weapons, armor, decorative furniture (and
///     anything else with a craftable recipe that falls in one of the categories below);
///     * items that match an inclusion rule, whether or not they have a recipe (see <see cref="AttachCategory" />):
///     trophies, everything traders sell plus gems and trader valuables, craftable arrows and bolts, food (including
///     flour and the uncooked / food preparation items), everything mobs drop when they die, produce (fruits,
///     vegetables, seeds, and the plants and bushes they grow on, see <see cref="ProduceCatalog" />) and every light
///     source (see <see cref="LightSources" />), which is listed under Decor, and the casts that a cooking station
///     turns into weapons / armor, which are listed under Weapons / Armor. Mob equipment and attacks (weapons a mob
///     carries, "attack" items, FW_ / SP_ loadout copies) are not listed unless that very item is also in a mob's drop
///     table.
/// </summary>
internal static class AttachCatalog
{
    // Things traders list that are not items (the Wider / Deeper Pockets inventory upgrades): they have no physical
    // form, so they are never listed. Matched on the trade entry's name and its prefab name.
    internal const string NonPhysicalWord = "pocket";

    // ItemType names are matched as text so a renamed enum member in a future game version can't break the build.
    internal static readonly HashSet<string> WeaponTypes = new()
    {
        "OneHandedWeapon", "TwoHandedWeapon", "TwoHandedWeaponLeft", "Bow", "Shield", "Attach_Atgeir"
    };

    internal static readonly HashSet<string> ArmorTypes = new()
    {
        "Helmet", "Chest", "Legs", "Shoulder", "Cape", "Trinket"
    };

    // The nine items of the wiki's "List of valuables" (traders buy them). Compared against the prefab name and the
    // shown name with everything but letters and digits removed, and they must match completely (so "Ruby" does not
    // pull in a "RubyStaff"). Prefabs whose name contains "gem" (the four ancient gemstones) are valuables too.
    // Valuables are listed under the Trader filter.
    internal static readonly HashSet<string> ValuableNames = new()
    {
        "amber", "amberpearl", "ruby", "silvernecklace", "ancientcoin",
        "grimvarn", "solryth", "veydris", "draumyx"
    };

    // Prefab-name words that make an item count as food even when it has no food stats (raw meat, mead, flour: both the
    // barley flour and the plain flour have no food stats). "seed", "berry", "oat" and "barley" used to be here too;
    // seeds, berries and grains are Produce now (see ProduceCatalog), so the name rules for them are gone and nothing
    // is listed twice because of a name. Items that really feed the player (an eatable berry, a carrot) are still food
    // through the food-stats rule.
    internal static readonly string[] FoodWords = { "meat", "mead", "flour" };

    // Why candidates were left out, for the catalog dump.
    internal static readonly List<string> Excluded = new();

    private static ObjectDB _builtFor;

    // The scene whose prefabs the trader prices and mob drops were read from. The item database can exist before the
    // scene does (the main menu, a world that is still loading); a list built then has no trader or drop information,
    // so it counts as stale as soon as a different scene (or the first one) shows up.
    private static ZNetScene _builtForScene;
    private static List<AttachEntry> _entries = new();
    private static Dictionary<string, AttachEntry> _byName = new(StringComparer.OrdinalIgnoreCase);
    internal static readonly Dictionary<string, GameObject> PrefabCache = new(StringComparer.OrdinalIgnoreCase);

    // Items that are not test items but must never be listed, whatever the settings say. Matched on the prefab name and
    // the shown name, ignoring case, spaces, underscores and symbols ("Draugr_Axe" = "Draugr Axe").
    internal static readonly string[] HiddenNames =
    {
        "DeerWhite", "CargoCrate", "Cargo", "Skeleton_Bow_Meadows", "KnifeVoid", "Draugr_Axe",
        // light sources that are not for decorating: the Wisp Torch piece and its item, the goblins' torches
        // ("GoblinTorch" also covers GoblinTorchDeepNorth) and the Elaking's attack lantern
        "piece_groundtorch_mist", "TorchMist", "GoblinTorch", "GoblinTorchDeepNorth", "Elaking_AttackLantern",
        "DvergerStaffFire", "DvergerStaffHeal", "DvergerStaffIce", "MushroomBlue", "piece_barber"
    };

    private static string[] _hiddenTokens;

    /// <summary>
    ///     How many listed entries carry the KyItems flag (the KY-Items filter button is shown only when this is above
    ///     0).
    /// </summary>
    internal static int KyListed { get; private set; }

    /// <summary>True when the list has at least one of the user's own items (builds the list if needed).</summary>
    internal static bool HasKyItems
    {
        get
        {
            EnsureBuilt();
            return KyListed > 0;
        }
    }

    internal static IReadOnlyList<AttachEntry> Entries
    {
        get
        {
            EnsureBuilt();
            return _entries;
        }
    }

    /// <summary>
    ///     True once the catalog has been built for the current item database (see <see cref="FindIfBuilt" />).
    /// </summary>
    internal static bool IsBuilt
    {
        get
        {
            ObjectDB db = ObjectDB.instance;
            return db != null && _builtFor == db && _byName.Count > 0 && SceneReady();
        }
    }

    internal static AttachEntry Find(string prefab)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.Find", RuleLog.StatusSeconds, $"AttachCatalog.Find(prefab={prefab})");
        }

        if (string.IsNullOrEmpty(prefab))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.Find:94", RuleLog.StatusSeconds,
                    $"AttachCatalog.Find: returns null (line 94) - inputs (prefab={prefab})");
            }

            return null;
        }

        EnsureBuilt();
        {
            AttachEntry returnedAt96 = _byName.TryGetValue(prefab, out AttachEntry entry) ? entry : null;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.Find:96", RuleLog.StatusSeconds,
                    $"AttachCatalog.Find: returns {returnedAt96} (line 96)");
            }

            return returnedAt96;
        }
    }

    /// <summary>
    ///     Like <see cref="Find" />, but never builds the catalog. For work that must not trigger a build at an
    ///     arbitrary moment (e.g. while a world is still loading). Returns null when it isn't built yet, so check
    ///     <see cref="IsBuilt" /> first to tell "not built yet" from "not in the catalog".
    /// </summary>
    internal static AttachEntry FindIfBuilt(string prefab)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"AttachCatalog.FindIfBuilt(prefab={prefab})");
        }

        if (string.IsNullOrEmpty(prefab) || !IsBuilt)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"AttachCatalog.FindIfBuilt: returns null (line 117) - inputs (prefab={prefab})");
            }

            return null;
        }

        {
            AttachEntry returnedAt118 = _byName.TryGetValue(prefab, out AttachEntry entry) ? entry : null;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"AttachCatalog.FindIfBuilt: returns {returnedAt118} (line 118)");
            }

            return returnedAt118;
        }
    }

    /// <summary>
    ///     True for developer / test items ("test" anywhere in the prefab name or the shown name). They are kept in the
    ///     catalog (so an item that is already attached still resolves its name and refund) but are only listed while
    ///     the "Show Test Items" setting is on.
    /// </summary>
    internal static bool IsTestEntry(AttachEntry entry)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.IsTestEntry", RuleLog.StatusSeconds,
                $"AttachCatalog.IsTestEntry(entry={entry})");
        }

        if (entry == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.IsTestEntry:129", RuleLog.StatusSeconds,
                    $"AttachCatalog.IsTestEntry: returns false (line 129) - inputs (entry={entry})");
            }

            return false;
        }

        {
            bool returnedAt130 = Contains(entry.Prefab, "test") || Contains(entry.DisplayName, "test");
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.IsTestEntry:130", RuleLog.StatusSeconds,
                    $"AttachCatalog.IsTestEntry: returns {returnedAt130} (line 130)");
            }

            return returnedAt130;
        }
    }

    /// <summary>
    ///     True for the items that are never listed (see <see cref="HiddenNames" />). Like test items they stay in the
    ///     catalog, so an item that is already attached still resolves its name and refund.
    /// </summary>
    internal static bool IsHiddenEntry(AttachEntry entry)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.IsHiddenEntry", RuleLog.StatusSeconds,
                $"AttachCatalog.IsHiddenEntry(entry={entry})");
        }

        if (entry == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.IsHiddenEntry:153", RuleLog.StatusSeconds,
                    $"AttachCatalog.IsHiddenEntry: returns false (line 153) - inputs (entry={entry})");
            }

            return false;
        }

        string prefab = Normalize(entry.Prefab);
        string shown = Normalize(entry.DisplayName);
        bool hidden = HiddenTokens().Any(token => prefab.Contains(token) || shown.Contains(token));
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.IsHiddenEntry:returns", RuleLog.StatusSeconds,
                $"AttachCatalog.IsHiddenEntry: returns {hidden} - inputs (entry={entry})");
        }

        return hidden;
    }

    /// <summary>
    ///     The <see cref="HiddenNames" /> normalized once (see <see cref="Normalize" />), empty ones dropped.
    /// </summary>
    private static string[] HiddenTokens()
    {
        _hiddenTokens ??= HiddenNames.Select(Normalize).Where(token => token.Length > 0).ToArray();
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.HiddenTokens", RuleLog.StatusSeconds,
                $"AttachCatalog.HiddenTokens: returns {_hiddenTokens.Length} token(s)");
        }

        return _hiddenTokens;
    }

    internal static bool Contains(string text, string part)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.Contains", RuleLog.StatusSeconds,
                $"AttachCatalog.Contains(text={text}, part={part})");
        }

        {
            bool returnedAt176 = !string.IsNullOrEmpty(text) &&
                                 text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.Contains:176", RuleLog.StatusSeconds,
                    $"AttachCatalog.Contains: returns {returnedAt176} (line 176)");
            }

            return returnedAt176;
        }
    }

    internal static void Invalidate()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"AttachCatalog.Invalidate: forgetting {_byName.Count} entries, built for a " +
                $"database={_builtFor != null}");
        }

        _builtFor = null;
        _builtForScene = null;
        KyListed = 0;
        _entries = new List<AttachEntry>();
        _byName = new Dictionary<string, AttachEntry>(StringComparer.OrdinalIgnoreCase);
        PrefabCache.Clear();
        AttachCost.ClearCache();
    }

    /// <summary>
    ///     Finds a prefab by name without needing the catalog (used when only showing saved attachments).
    /// </summary>
    internal static GameObject ResolvePrefab(string name)
    {
        GameObject found = string.IsNullOrEmpty(name) ? null : CachedOrFound(name);
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.ResolvePrefab", RuleLog.StatusSeconds,
                $"AttachCatalog.ResolvePrefab: returns {found} for '{name}'");
        }

        return found;
    }

    /// <summary>
    ///     The cached prefab for <paramref name="name" />, else the scene's or the item database's one (then cached).
    /// </summary>
    private static GameObject CachedOrFound(string name)
    {
        if (PrefabCache.TryGetValue(name, out GameObject cached) && cached != null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.CachedOrFound:cached", RuleLog.StatusSeconds,
                    $"AttachCatalog.CachedOrFound: returns cached {cached} for '{name}'");
            }

            return cached;
        }

        ZNetScene scene = ZNetScene.instance;
        GameObject found = scene != null ? scene.GetPrefab(name) : null;
        if (found == null)
        {
            found = ItemPrefabNamed(name);
        }

        if (found != null)
        {
            PrefabCache[name] = found;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.CachedOrFound:found", RuleLog.StatusSeconds,
                $"AttachCatalog.CachedOrFound: returns {found} for '{name}', scene ready {scene != null}");
        }

        return found;
    }

    /// <summary>The item prefab of the item database with this name (ignoring case), or null.</summary>
    private static GameObject ItemPrefabNamed(string name)
    {
        List<GameObject> items = ObjectDB.instance != null ? ObjectDB.instance.m_items : null;
        GameObject found = items?.FirstOrDefault(go =>
            go != null && string.Equals(go.name, name, StringComparison.OrdinalIgnoreCase));
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.ItemPrefabNamed", RuleLog.StatusSeconds,
                $"AttachCatalog.ItemPrefabNamed: returns {found} for '{name}' ({items?.Count ?? 0} items)");
        }

        return found;
    }

    // ------------------------------------------------------------------------------------------------

    /// <summary>
    ///     True when the scene is up and is the one the current list was built from, i.e. the list has the trader
    ///     prices and mob drops. (Unity equality: a destroyed scene compares equal to null.)
    /// </summary>
    internal static bool SceneReady()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"AttachCatalog.SceneReady: scene={ZNetScene.instance != null}, built for a " +
                $"scene={_builtForScene != null}");
        }

        ZNetScene scene = ZNetScene.instance;
        {
            bool returnedAt229 = scene != null && scene == _builtForScene;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"AttachCatalog.SceneReady: returns {returnedAt229} (line 229)");
            }

            return returnedAt229;
        }
    }

    internal static void EnsureBuilt()
    {
        ObjectDB db = ObjectDB.instance;
        if (db == null || db.m_items == null || db.m_items.Count == 0)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.EnsureBuilt:235", RuleLog.StatusSeconds,
                    $"AttachCatalog.EnsureBuilt: returns (line 235) - when db == null || db.m_items == null || " +
                    $"db.m_items.Count == 0: db={db}");
            }

            return;
        }

        // Built for this item database, and (once a scene exists) from that scene's prefabs: nothing to do. While there
        // is no scene the list stays as it is; it is rebuilt the moment one appears.
        bool sceneSame = ZNetScene.instance == null || ZNetScene.instance == _builtForScene;
        if (_builtFor == db && _byName.Count > 0 && sceneSame)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.EnsureBuilt:240", RuleLog.StatusSeconds,
                    $"AttachCatalog.EnsureBuilt: returns (line 240) - already built, {_byName.Count} entries");
            }

            return;
        }

        _builtFor = db;
        _builtForScene = ZNetScene.instance;
        PrefabCache.Clear();
        AttachVisuals.ClearCache();
        AttachCost.ClearCache();
        Excluded.Clear();
        var byName = new Dictionary<string, AttachEntry>(StringComparer.OrdinalIgnoreCase);
        List<AttachEntry> entries = CatalogBuilder.Listed(CatalogBuilder.Collect(db, byName));
        _entries = entries;
        _byName = byName;
        KyListed = CatalogBuilder.LogSummary(entries);
        WriteDump(entries);
    }

    internal static string Localize(string key, string fallback)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.Localize", RuleLog.StatusSeconds,
                $"AttachCatalog.Localize(key={key}, fallback={fallback})");
        }

        if (string.IsNullOrEmpty(key))
        {
            string returnedAt412 = fallback;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.Localize:412", RuleLog.StatusSeconds,
                    $"AttachCatalog.Localize: returns {returnedAt412} (line 412)");
            }

            return returnedAt412;
        }

        try
        {
            string text = Localization.instance.Localize(key);
            {
                string returnedAt416 = string.IsNullOrEmpty(text) ? fallback : text;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCatalog.Localize:416", RuleLog.StatusSeconds,
                        $"AttachCatalog.Localize: returns {returnedAt416} (line 416)");
                }

                return returnedAt416;
            }
        }
        catch (Exception ex)
        {
            ModLog.Verbose(
                $"AttachCatalog.Localize: {ex.GetType().FullName}: {ex.Message} while localising {key} - using the " +
                $"fallback text");
            {
                string returnedAt418 = fallback;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCatalog.Localize:418", RuleLog.StatusSeconds,
                        $"AttachCatalog.Localize: returns {returnedAt418} (line 418)");
                }

                return returnedAt418;
            }
        }
    }

    /// <summary>
    ///     What a row looks like to the player: its name, icon and recipe. Equal signatures are duplicates.
    /// </summary>
    internal static string RowSignature(AttachEntry entry)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.RowSignature", RuleLog.StatusSeconds,
                $"AttachCatalog.RowSignature(entry={entry})");
        }

        var sb = new StringBuilder();
        sb.Append(entry.DisplayName).Append('|');
        sb.Append(entry.Icon != null ? entry.Icon.GetInstanceID().ToString() : entry.Prefab).Append('|');

        Piece.Requirement[] reqs = entry.Requirements;
        if (reqs != null)
        {
            foreach (Piece.Requirement req in reqs)
            {
                if (req == null || req.m_resItem == null || req.m_amount <= 0 || IgnoredIngredients.IsIgnored(req))
                {
                    continue;
                }

                sb.Append(req.m_resItem.gameObject.name).Append('x').Append(req.m_amount).Append(',');
            }
        }

        {
            string returnedAt437 = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.RowSignature:437", RuleLog.StatusSeconds,
                    $"AttachCatalog.RowSignature: returns {returnedAt437} (line 437)");
            }

            return returnedAt437;
        }
    }

    internal static string Normalize(string text)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.Normalize", RuleLog.StatusSeconds, $"AttachCatalog.Normalize(text={text})");
        }

        if (string.IsNullOrEmpty(text))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.Normalize:443", RuleLog.StatusSeconds,
                    $"AttachCatalog.Normalize: returns \"\" (line 443) - inputs (text={text})");
            }

            return "";
        }

        var sb = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }

        {
            string returnedAt448 = sb.ToString();
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.Normalize:448", RuleLog.StatusSeconds,
                    $"AttachCatalog.Normalize: returns {returnedAt448} (line 448)");
            }

            return returnedAt448;
        }
    }

    internal static string Shorten(List<string> names, int max)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.Shorten", RuleLog.StatusSeconds,
                $"AttachCatalog.Shorten(names={names}, max={max})");
        }

        if (names.Count <= max)
        {
            string returnedAt454 = string.Join(", ", names);
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.Shorten:454", RuleLog.StatusSeconds,
                    $"AttachCatalog.Shorten: returns {returnedAt454} (line 454)");
            }

            return returnedAt454;
        }

        {
            string returnedAt455 = string.Join(", ", names.GetRange(0, max)) + $" +{names.Count - max} more";
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.Shorten:455", RuleLog.StatusSeconds,
                    $"AttachCatalog.Shorten: returns {returnedAt455} (line 455)");
            }

            return returnedAt455;
        }
    }
}
