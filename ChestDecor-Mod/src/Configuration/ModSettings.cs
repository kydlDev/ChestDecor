// ModSettings.cs - all settings in one place (user rule, every mod): * PLAYER CONFIG (BepInEx entries below, bound ...

using System.Collections;
using System.Globalization;
using System.Reflection;
using BepInEx.Configuration;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor;

/// <summary>
///     All settings in one place (user rule, every mod):
///     * PLAYER CONFIG (BepInEx entries below, bound once from Plugin.Awake): only what a player should change. Clear
///     descriptions, ranges, drop-downs (enums). Sections and key names are the ones ChestDecor 1.0.0 used, so players
///     keep their settings.
///     * DEV-ONLY values (Tunable fields below): fixed values, NOT in the player's file. KydlTools (F7) finds every
///     static Tunable here. Every value is read where it is used (.Value), so a change applies live (PROJECT_RULES 17).
/// </summary>
internal static class ModSettings
{
    // [General]
    public static ConfigEntry<bool> EnableMod;
    public static ConfigEntry<KeyboardShortcut> Hotkey;

    /// Gamepad combo (KydlCore D-177) for the same action as Hotkey. "None" = off.
    public static KyPadCombo DecorPad;

    public static ConfigEntry<bool> RequireAccess;
    public static ConfigEntry<bool> OnlyPlayerBuilt;

    public static ConfigEntry<bool> ShowHoverHint;

    // [Colours]
    public static ConfigEntry<bool> ColoursEnable;
    public static ConfigEntry<bool> LivePreview;
    public static ConfigEntry<ColorMode> DefaultMode;

    public static ConfigEntry<bool> SplitParts;

    // [Attachments]
    public static ConfigEntry<bool> AttachmentsEnable;
    public static ConfigEntry<int> MaxAttachments;
    public static ConfigEntry<bool> FreeAttachments;
    public static ConfigEntry<bool> RequireKnown;
    public static ConfigEntry<bool> RefundOnRemove;
    public static ConfigEntry<string> ExtraDecorPrefabs;
    public static ConfigEntry<bool> IncludeTreeSaplings;

    public static ConfigEntry<string> IgnoredIngredientsSetting;

    // [Camera]
    public static ConfigEntry<bool> FreeCameraEnabled; // [Camera] Enable
    public static ConfigEntry<float> FreeCameraMaxDistance;
    public static ConfigEntry<float> FreeCameraSpeed;

    public static ConfigEntry<float> FreeCameraLookSpeed;

    // [DebugLog]
    public static ConfigEntry<bool> DebugLog;

    // --- dev-only values (Tunables; the [Debug] entries of 1.0.0 live here now): KydlTools changes them for testing
    // ------------------------
    public static readonly Tunable<bool> DumpTextures = new("Debug", "DumpTextures", false,
        "Writes the chest textures and the detected part masks as PNG files to BepInEx/cache/ChestDecorDump (once " +
        "per texture per game start).");

    public static readonly Tunable<bool> DumpCatalog = new("Debug", "DumpCatalog", false,
        "Writes the attachable items (categories, costs, sources) and the left-out candidates (with the reason) to " +
        "BepInEx/cache/ChestDecorDump/AttachCatalog.txt whenever the list is built.");

    public static readonly Tunable<bool> VerboseModelDiagnostics = new("Debug", "VerboseModelDiagnostics", false,
        "Logs renderer / LOD filtering details for prefabs that have no usable model (why an item is left out).");

    public static readonly Tunable<bool> ShowTestItems = new("Debug", "ShowTestItems", false,
        "Lists developer / test items (\"test\" in the prefab or shown name) in the Attach items tab. Applies at " +
        "once.");

    public static readonly Tunable<bool> LogPartScan = new("Debug", "LogPartScan", false,
        "Writes a one-time report per chest type listing every renderer and material and which became colourable " +
        "parts.");

    public static readonly Tunable<float> MaxWindowDistance = new("Window", "MaxWindowDistance", 10f, 3f, 30f,
        "The decorate window closes when the player is further than this from the chest (metres).");

    public static readonly Tunable<float> AttachRefreshSeconds = new("Window", "AttachRefreshSeconds", 1.5f, 0.25f, 10f,
        "How often the Attach items rows re-check what the player can afford (seconds).");

    public static readonly Tunable<int> AttachRowsPerPage = new("Window", "AttachRowsPerPage", 8, 4, 20,
        "Rows on one page of the Attach items list (the window scrolls when they do not fit).");

    /// Is the mod switched on ([General] Enable Mod)? Off = inert: no hotkey, no hint, no window; decorated chests keep
    /// their look.
    public static bool On => EnableMod == null || EnableMod.Value;

    /// Each functionality works only when EnableMod AND its own Enable are on (PROJECT_RULES 11); off = does nothing,
    /// its UI is hidden.
    public static bool ColoursOn => Functions.IsOn(On, ColoursEnable == null || ColoursEnable.Value);

    public static bool AttachmentsOn => Functions.IsOn(On, AttachmentsEnable == null || AttachmentsEnable.Value);
    public static bool CameraOn => Functions.IsOn(On, FreeCameraEnabled == null || FreeCameraEnabled.Value);

    /// The window has something to show (colours or attachments).
    public static bool AnyEditorPage => ColoursOn || AttachmentsOn;

    /// The float the player had in one entry that was renamed (still in the file as an orphan before DropRemoved
    /// deletes it);
    /// the default when there is none.
    private static float OldFloat(ConfigFile c, string section, string key, float fallback)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.OldFloat(c={c}, section={section}, key={key}, fallback={fallback})");
        }

        PropertyInfo orphans = typeof(ConfigFile).GetProperty("OrphanedEntries",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        IDictionary dict = orphans != null ? orphans.GetValue(c, null) as IDictionary : null;
        var def = new ConfigDefinition(section, key);
        float v;
        if (dict != null && dict.Contains(def) && float.TryParse((dict[def] as string ?? "").Trim(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out v))
        {
            {
                float returnedAt83 = v;
                if (RuleLog.IsOn())
                {
                    ModLog.Verbose($"ModSettings.OldFloat: returns {returnedAt83} (line 83)");
                }

                return returnedAt83;
            }
        }

        {
            float returnedAt86 = fallback;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModSettings.OldFloat: returns {returnedAt86} (line 86)");
            }

            return returnedAt86;
        }
    }

    /// The value the player had in an entry that moved (still in the file as an orphan before DropRemoved deletes it):
    /// the first of the given (section, key, section, key, ...) pairs that holds a bool; true when there is none.
    private static bool Old(ConfigFile c, params string[] sectionAndKey)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModSettings.Old(c={c})");
        }

        // OrphanedEntries is not a public member of every BepInEx 5 build (ConfigTools.DropRemoved reaches it the same
        // way)
        PropertyInfo orphans = typeof(ConfigFile).GetProperty("OrphanedEntries",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        IDictionary dict = orphans != null ? orphans.GetValue(c, null) as IDictionary : null;
        for (int i = 0; dict != null && i + 1 < sectionAndKey.Length; i += 2)
        {
            var def = new ConfigDefinition(sectionAndKey[i], sectionAndKey[i + 1]);
            bool b;
            if (dict.Contains(def) && bool.TryParse((dict[def] as string ?? "").Trim(), out b))
            {
                {
                    bool returnedAt103 = b;
                    if (RuleLog.IsOn())
                    {
                        ModLog.Verbose($"ModSettings.Old: returns {returnedAt103} (line 103)");
                    }

                    return returnedAt103;
                }
            }
        }

        {
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModSettings.Old: returns true (line 107) - inputs (c={c})");
            }

            return true;
        }
    }

    /// Expected outcome: every player entry is bound (returns that check).
    public static bool Bind(ConfigFile c)
    {
        string[]
            savedLines =
                ConfigTools.Capture(c); // before the first Bind: every Bind saves the file with what BepInEx parsed

        EnableMod = c.Bind("General", "Enable Mod", Old(c, "General", "Enable mod", "General", "EnableAll"),
            ConfigOrder.First(
                "Switches Chest Decor on / off while playing. Off: no hotkey, no hover hint and no window; decorated " +
                "chests keep their look."));
        Hotkey = c.Bind("General", "Customize Hotkey", new KeyboardShortcut(KeyCode.K),
            "Look at a chest and press this key to open the decorate window (colours, attachments, positions).");
        DecorPad = KyPadCombo.Bind(c, "General", "Customize Pad", "JoyLTrigger+JoyLBumper+JoyButtonY",
            "Gamepad combo (hold LT + LB, press Y): look at a chest and open the decorate window (same as the " +
            "Customize Hotkey).");
        RequireAccess = c.Bind("General", "Require Chest Access", true,
            "Only allow decorating chests you could also open (private chests, wards).");
        OnlyPlayerBuilt = c.Bind("General", "Only Player Built Chests", true,
            "Only allow decorating chests that players built (not world-generated loot chests).");
        ShowHoverHint = c.Bind("General", "Show Hover Hint", true,
            "Add a '[key] Decorate chest' line to the chest hover text.");
        ColoursEnable = c.Bind("General", "Enable Colours", Old(c, "Colours", "Enable"),
            "The Colours page of the decorate window (colour the parts of a chest). Off: the page is hidden. Needs " +
            "EnableMod to be on as well.");
        LivePreview = c.Bind("Colours", "Live Preview", false,
            "Apply colour changes to the chest immediately while editing, instead of only when pressing Preview.");
        DefaultMode = c.Bind("Colours", "Default Colour Mode", ColorMode.Tint,
            "Colour mode used for parts that have no colour yet. Tint multiplies the chest's existing texture (dark " +
            "textures stay dark). " +
            "Full repaints the texture so dark chests change colour too. You can still switch per part in the editor.");
        SplitParts = c.Bind("Colours", "Split Texture Into Parts", true,
            "Most chests use one material and one texture for both wood and metal. When enabled, the texture is " +
            "analysed and split into two " +
            "colour regions (base / trim) that can be coloured separately. Disable to colour each material as a " +
            "single part.");

        AttachmentsEnable = c.Bind("General", "Enable Attachments", Old(c, "Attachments", "Enable"),
            "The Attach items and Position items pages of the decorate window (attach decorations to a chest). Off: " +
            "the pages are hidden; " +
            "attachments already on chests stay visible. Needs EnableMod to be on as well.");
        MaxAttachments = c.Bind("Attachments", "Max Attachments Per Chest", 5,
            new ConfigDescription("How many items can be attached to one chest.", new AcceptableValueRange<int>(1, 8)));
        FreeAttachments = c.Bind("Attachments", "Free Attachments", false,
            "Attaching costs nothing. Mostly useful for admins / testing. Items attached while this is on are " +
            "remembered as free and are never " +
            "refunded, even after you turn it off. Items that were paid for are still refunded (exactly what was " +
            "paid) when removed.");
        RequireKnown = c.Bind("Attachments", "Require Known Recipe", true,
            "Only allow attaching things whose recipe / piece you have already unlocked.");
        RefundOnRemove = c.Bind("Attachments", "Refund On Remove", true,
            "Removing an attachment drops the materials it cost at your feet: crafted items and furniture are broken " +
            "down into their ingredients, " +
            "trader goods give back the coins. The finished item is never returned. Each attachment remembers " +
            "exactly what was paid, so recipe or " +
            "config changes made afterwards do not change the refund.");
        ExtraDecorPrefabs = c.Bind("Attachments", "Extra Decorative Prefabs", "",
            "Comma separated prefab names (items or pieces) to list under 'Decor' in addition to the hammer's " +
            "Furniture category, " +
            "e.g. 'Cloudberry,Pickable_Mushroom'. Takes effect immediately.");
        IncludeTreeSaplings = c.Bind("Attachments", "Include Tree Saplings", true,
            "List the small saplings of trees (Beech, Birch, Oak, Fir, Pine, ...) under 'Produce', planted with the " +
            "tree's seed, cone or acorn. " +
            "Only the sapling is ever shown, never the grown tree. Off: no trees at all (the seeds, cones and acorns " +
            "stay listed). Takes effect immediately.");
        IgnoredIngredientsSetting = c.Bind("Attachments", "Ignored Ingredients", "BattleIdol,ProtectionIdol",
            "Comma separated ingredient names that are left out of every attachment cost, e.g. items some recipes " +
            "list only for upgrading. " +
            "The Battle / Protection Idols (Upgrader1..7Weapon / Armor) are always left out. Matches the prefab or " +
            "item name, ignoring case, " +
            "spaces and symbols. Takes effect immediately.");

        FreeCameraEnabled = c.Bind("General", "Enable Camera", Old(c, "Camera", "Enable"),
            "While the decorate window is open, let the camera circle the chest (WASD / arrows or hold right mouse " +
            "to circle, mouse wheel " +
            "or E / Q to zoom, F to go back to the normal camera). Needs no admin rights.");
        FreeCameraMaxDistance = c.Bind("Camera", "Camera Max Distance", 5f,
            new ConfigDescription(
                "Furthest the camera may zoom out from the chest, in metres (closest is always 1 m from it).",
                new AcceptableValueRange<float>(3f, 10f)));
        FreeCameraSpeed = c.Bind("Camera", "Camera Speed", 3f,
            new ConfigDescription(
                "How fast the keys circle (x 30 degrees per second) and zoom (metres per second); hold Shift for 3x.",
                new AcceptableValueRange<float>(0.5f, 20f)));
        FreeCameraLookSpeed = c.Bind("Camera", "Camera Turn Sensitivity",
            OldFloat(c, "Camera", "Camera Look Sensitivity", 0.2f),
            new ConfigDescription(
                "How far the camera circles per pixel of mouse movement (right mouse drag), in degrees.",
                new AcceptableValueRange<float>(0.02f, 1f)));

        DebugLog = c.Bind("DebugLog", "Enable", false,
            "Writes detailed lines about everything the mod does to the BepInEx log (for bug reports). Leave off " +
            "while playing normally.");

        ConfigTools.ApplyCommaFix(c, savedLines); // after every Bind: "3,5" typed by hand means 3.5, not 35
        // settings are grouped by functionality now: the player's values of the old places are kept
        ConfigMigration.Move(c, "General", "Live Preview", LivePreview);
        ConfigMigration.Move(c, "General", "Default Colour Mode", DefaultMode);
        ConfigMigration.Move(c, "General", "Split Texture Into Parts", SplitParts);
        ConfigMigration.Move(c, "Camera", "Free Camera", FreeCameraEnabled);
        // the 1.0.0 [Debug] entries are Tunables now, the moved entries are gone from the file
        ConfigTools.DropRemoved(c);

        EnableMod.SettingChanged += (s, e) =>
        {
            ModLog.Info("Config: Enable Mod = " + EnableMod.Value + (EnableMod.Value
                ? ", Chest Decor is on"
                : ", Chest Decor is inert (no hotkey, hint or window)"));
            if (!EnableMod.Value)
            {
                ChestDecorUI.Close();
            }
        };
        // a functionality switched off while the window is open: close it, it shows the pages again when it is opened
        // next
        ColoursEnable.SettingChanged += (s, e) =>
        {
            ModLog.Info("Config: [Colours] Enable = " + ColoursEnable.Value);
            ChestDecorUI.Close();
        };
        AttachmentsEnable.SettingChanged += (s, e) =>
        {
            ModLog.Info("Config: [Attachments] Enable = " + AttachmentsEnable.Value);
            ChestDecorUI.Close();
        };
        FreeCameraEnabled.SettingChanged += (s, e) =>
        {
            ModLog.Info("Config: [Camera] Enable = " + FreeCameraEnabled.Value);
            ChestDecorUI.Close();
        }; // the footer hint follows it
        ShowTestItems.SettingChanged += (s, e) => Plugin.OnCatalogSettingChanged("ShowTestItems");
        ExtraDecorPrefabs.SettingChanged += (s, e) => Plugin.OnCatalogSettingChanged("Extra Decorative Prefabs");
        IncludeTreeSaplings.SettingChanged += (s, e) => Plugin.OnCatalogSettingChanged("Include Tree Saplings");
        IgnoredIngredientsSetting.SettingChanged += (s, e) =>
        {
            IgnoredIngredients.Invalidate();
            Plugin.OnCatalogSettingChanged("Ignored Ingredients");
        };
        MaxAttachments.SettingChanged += (s, e) => ChestDecorUI.SettingsChanged("Max Attachments Per Chest");
        FreeAttachments.SettingChanged += (s, e) => ChestDecorUI.SettingsChanged("Free Attachments");
        RequireKnown.SettingChanged += (s, e) => ChestDecorUI.SettingsChanged("Require Known Recipe");
        AttachRowsPerPage.SettingChanged += (s, e) => ChestDecorUI.SettingsChanged("AttachRowsPerPage");

        ModLog.Verbose("Config: bound (Enable Mod " + EnableMod.Value + ", hotkey " + Hotkey.Value +
                       ", max attachments " + MaxAttachments.Value +
                       ", colours " + ColoursEnable.Value + ", attachments " + AttachmentsEnable.Value + ", camera " +
                       FreeCameraEnabled.Value + ", debug log " + DebugLog.Value + ")");
        {
            bool returnedAt202 = EnableMod != null && Hotkey != null && FreeCameraLookSpeed != null && DebugLog != null;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModSettings.Bind: returns {returnedAt202} (line 202)");
            }

            return returnedAt202;
        }
    }
}
