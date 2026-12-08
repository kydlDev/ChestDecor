// AttachCatalog.cs - builds (once per world load) the list of prefabs that may be attached to a chest

using System;
using System.Collections.Generic;
using System.Text;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;
using static ChestDecor.CatalogDump;
using static ChestDecor.CatalogEntries;
using static ChestDecor.CatalogSources;
using static ChestDecor.FoodSources;

namespace ChestDecor;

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

    internal static ObjectDB _builtFor;

    // The scene whose prefabs the trader prices and mob drops were read from. The item database can exist before the
    // scene does (the main menu, a world that is still loading); a list built then has no trader or drop information,
    // so it counts as stale as soon as a different scene (or the first one) shows up.
    internal static ZNetScene _builtForScene;
    internal static List<AttachEntry> _entries = new();
    internal static Dictionary<string, AttachEntry> _byName = new(StringComparer.OrdinalIgnoreCase);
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

    internal static string[] _hiddenTokens;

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

    public static IReadOnlyList<AttachEntry> Entries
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
    public static bool IsBuilt
    {
        get
        {
            ObjectDB db = ObjectDB.instance;
            return db != null && _builtFor == db && _byName.Count > 0 && SceneReady();
        }
    }

    public static AttachEntry Find(string prefab)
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
    public static AttachEntry FindIfBuilt(string prefab)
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
    public static bool IsTestEntry(AttachEntry entry)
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
    public static bool IsHiddenEntry(AttachEntry entry)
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

        if (_hiddenTokens == null)
        {
            var tokens = new List<string>(HiddenNames.Length);
            foreach (string name in HiddenNames)
            {
                string token = Normalize(name);
                if (token.Length > 0)
                {
                    tokens.Add(token);
                }
            }

            _hiddenTokens = tokens.ToArray();
        }

        string prefab = Normalize(entry.Prefab);
        string shown = Normalize(entry.DisplayName);
        foreach (string token in _hiddenTokens)
        {
            if (prefab.Contains(token) || shown.Contains(token))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCatalog.IsHiddenEntry:169", RuleLog.StatusSeconds,
                        $"AttachCatalog.IsHiddenEntry: returns true (line 169) - inputs (entry={entry})");
                }

                return true;
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.IsHiddenEntry:170", RuleLog.StatusSeconds,
                    $"AttachCatalog.IsHiddenEntry: returns false (line 170) - inputs (entry={entry})");
            }

            return false;
        }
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

    public static void Invalidate()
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
    public static GameObject ResolvePrefab(string name)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachCatalog.ResolvePrefab", RuleLog.StatusSeconds,
                $"AttachCatalog.ResolvePrefab(name={name})");
        }

        if (string.IsNullOrEmpty(name))
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.ResolvePrefab:195", RuleLog.StatusSeconds,
                    $"AttachCatalog.ResolvePrefab: returns null (line 195) - inputs (name={name})");
            }

            return null;
        }

        if (PrefabCache.TryGetValue(name, out GameObject cached) && cached != null)
        {
            GameObject returnedAt197 = cached;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.ResolvePrefab:197", RuleLog.StatusSeconds,
                    $"AttachCatalog.ResolvePrefab: returns {returnedAt197} (line 197)");
            }

            return returnedAt197;
        }

        GameObject found = null;
        ZNetScene scene = ZNetScene.instance;
        if (scene != null)
        {
            found = scene.GetPrefab(name);
        }

        if (found == null && ObjectDB.instance != null && ObjectDB.instance.m_items != null)
        {
            foreach (GameObject go in ObjectDB.instance.m_items)
            {
                if (go != null && string.Equals(go.name, name, StringComparison.OrdinalIgnoreCase))
                {
                    found = go;
                    break;
                }
            }
        }

        if (found != null)
        {
            PrefabCache[name] = found;
        }

        {
            GameObject returnedAt216 = found;
            if (RuleLog.IsOn())
            {
                ModLog.Every("AttachCatalog.ResolvePrefab:216", RuleLog.StatusSeconds,
                    $"AttachCatalog.ResolvePrefab: returns {returnedAt216} (line 216)");
            }

            return returnedAt216;
        }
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
        if (_builtFor == db && _byName.Count > 0 &&
            (ZNetScene.instance == null || ZNetScene.instance == _builtForScene))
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
        var entries = new List<AttachEntry>();
        var byName = new Dictionary<string, AttachEntry>(StringComparer.OrdinalIgnoreCase);

        try
        {
            Dictionary<string, int> prices = CollectTraderPrices(out Dictionary<string, List<string>> sellers);
            Dictionary<string, Recipe> recipes = CollectRecipes(db);
            Dictionary<string, AttachPieceInfo> pieces = CollectBuildPieces(db, recipes);
            Dictionary<string, List<string>> mobDrops = CollectMobDrops();
            Dictionary<string, string> rawFood = CollectRawFood(db, out Dictionary<string, CastInfo> castItems);
            ProduceInfo produce = ProduceCatalog.Collect(db, Excluded);

            // --- items: trophies, trader items (and gems / valuables), ammo, food, mob drops, produce, weapons, armor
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
            foreach (GameObject go in db.m_items)
            {
                AttachEntry entry = MakeItemEntry(go, lookups);
                if (entry == null || entry.Categories == AttachCategory.None)
                {
                    continue;
                }

                if (byName.ContainsKey(entry.Prefab))
                {
                    continue;
                }

                entries.Add(entry);
                byName[entry.Prefab] = entry;
            }

            // --- decorative pieces (hammer "Furniture" category, and every light source whatever its category)
            foreach (AttachPieceInfo info in pieces.Values)
            {
                if (!info.Furniture && !info.Light)
                {
                    continue;
                }

                if (byName.ContainsKey(info.Object.name))
                {
                    continue;
                }

                AttachEntry entry = MakePieceEntry(info.Object, info.Listed);
                if (entry == null)
                {
                    continue;
                }

                entries.Add(entry);
                byName[entry.Prefab] = entry;
            }

            // --- plants and bushes (produce): not items and not hammer pieces
            foreach (PlantInfo plant in produce.Plants)
            {
                if (plant.Object == null || byName.ContainsKey(plant.Object.name))
                {
                    continue;
                }

                AttachEntry entry = MakePlantEntry(plant);
                entries.Add(entry);
                byName[entry.Prefab] = entry;
            }

            // --- extra prefabs from the config count as decorative
            AddExtras(entries, byName, prices, recipes, pieces);

            // --- the user's own items and pieces (other com.kydldev.* mods, the KY-Items build category): KY-Items +
            // their normal category
            AddKyItems(entries, byName, prices, recipes, pieces);
        }
        catch (Exception e)
        {
            ModLog.Warn($"Building the attachment list failed: {e}");
        }

        foreach (AttachEntry entry in entries)
        {
            entry.DisplayName = Localize(entry.SharedName, entry.Prefab);
            if (entry.IsPlant)
            {
                entry.DisplayName += " (plant)"; // tells "Carrot (plant)" from the carrot item
            }
        }

        entries.Sort((a, b) =>
        {
            int byText = string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase);
            {
                int returnedAt316 = byText != 0
                    ? byText
                    : string.Compare(a.Prefab, b.Prefab, StringComparison.OrdinalIgnoreCase);
                if (RuleLog.IsOn())
                {
                    ModLog.Every("AttachCatalog.EnsureBuilt:316", RuleLog.StatusSeconds,
                        $"AttachCatalog.EnsureBuilt: returns {returnedAt316} (line 316)");
                }

                return returnedAt316;
            }
        });

        // Listed: things with a recipe the player can follow, plus the items that match an inclusion rule. The hidden
        // items are never listed; test items only while the "Show Test Items" setting is on. Rows that look identical
        // (same name, same icon, same recipe) are listed once, but only among recipe-based rows: an item that was asked
        // for by rule (a trophy, a mob drop, ...) is always listed, because each prefab was wanted by name. Everything
        // stays in byName so an attachment saved earlier still finds its name and refund.
        bool showTest = ModSettings.ShowTestItems != null && ModSettings.ShowTestItems.Value;
        var listed = new List<AttachEntry>();
        var seenRows = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (AttachEntry entry in entries)
        {
            if (!entry.Listed)
            {
                continue;
            }

            // the user's own items are never hidden by the name list (CargoToGo's crates contain "Cargo"): they were
            // asked for by mod
            if ((entry.Categories & AttachCategory.KyItems) == 0 && IsHiddenEntry(entry))
            {
                entry.Listed = false;
                Excluded.Add($"{entry.Prefab}: hidden item, never listed");
                continue;
            }

            if (!showTest && IsTestEntry(entry))
            {
                entry.Listed = false;
                Excluded.Add($"{entry.Prefab}: test item (listed only when the 'Show Test Items' setting is on)");
                continue;
            }

            // Nothing to show means nothing to attach. Items that match an inclusion rule were checked when they were
            // collected; recipe-based weapons / armor, hammer pieces and extra prefabs were not, and would otherwise
            // sit in the list with an enabled Attach button that can only answer "no model".
            if (!AttachVisuals.GetModel(entry.Object).Valid)
            {
                entry.Listed = false;
                Excluded.Add($"{entry.Prefab}: no physical model to show");
                continue;
            }

            if (!entry.Qualified && !seenRows.Add(RowSignature(entry)))
            {
                entry.Listed = false;
                continue;
            }

            listed.Add(entry);
        }

        entries = listed;

        // Two different prefabs can share one shown name (TrophyDraugr / TrophyDraugrFem both read "Draugr Trophy").
        // Rule-based rows in such a group get their prefab name appended so they can be told apart.
        var byLabel = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (AttachEntry entry in entries)
        {
            entry.RowLabel = entry.DisplayName;
            byLabel[entry.DisplayName] = byLabel.TryGetValue(entry.DisplayName, out int n) ? n + 1 : 1;
        }

        foreach (AttachEntry entry in entries)
        {
            if (entry.Qualified && byLabel[entry.DisplayName] > 1)
            {
                entry.RowLabel = entry.DisplayName + " (" + entry.Prefab + ")";
            }
        }

        _entries = entries;
        _byName = byName;

        KyListed = 0;
        int trophies = 0,
            weapons = 0,
            armor = 0,
            trader = 0,
            decor = 0,
            ammo = 0,
            food = 0,
            drops = 0,
            produceCount = 0,
            plants = 0,
            prepared = 0;
        foreach (AttachEntry item in entries)
        {
            if ((item.Categories & AttachCategory.Trophy) != 0)
            {
                trophies++;
            }

            if ((item.Categories & AttachCategory.Weapon) != 0)
            {
                weapons++;
            }

            if ((item.Categories & AttachCategory.Armor) != 0)
            {
                armor++;
            }

            if ((item.Categories & AttachCategory.Trader) != 0)
            {
                trader++;
            }

            if ((item.Categories & AttachCategory.Decor) != 0)
            {
                decor++;
            }

            if ((item.Categories & AttachCategory.Produce) != 0)
            {
                produceCount++;
            }

            if (item.IsPlant)
            {
                plants++;
            }

            if ((item.Categories & AttachCategory.Ammo) != 0)
            {
                ammo++;
            }

            if ((item.Categories & AttachCategory.Food) != 0)
            {
                food++;
            }

            if ((item.Categories & AttachCategory.Food) != 0 && !string.IsNullOrEmpty(item.Sources) &&
                item.Sources.IndexOf("food preparation table", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                prepared++;
            }

            if ((item.Categories & AttachCategory.Drop) != 0)
            {
                drops++;
            }

            if ((item.Categories & AttachCategory.KyItems) != 0)
            {
                KyListed++;
            }
        }

        if (KyListed > 0)
        {
            ModLog.Info(
                $"Attachment list: {KyListed} KY-Items from the user's other mods are listed (filter button shown)");
        }
        else
        {
            ModLog.Verbose(
                $"Attachment list: no KY-Items listed (no other com.kydldev.* mod with items is loaded) - filter " +
                $"button hidden ({entries.Count} entries in the list)");
        }

        ModLog.Info(
            $"Attachment list: {entries.Count} entries ({trophies} trophies, {trader} trader items / valuables, " +
            $"{produceCount} produce incl. {plants} plants, " +
            $"{ammo} arrows / bolts, {food} food ({prepared} from the food preparation table), {drops} mob " +
            $"drops, {weapons} weapons, {armor} armor, {decor} decorative); " +
            $"{Excluded.Count} candidates left out");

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
