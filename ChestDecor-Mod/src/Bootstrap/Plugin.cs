using System;
using System.IO;
using System.Reflection;
using BepInEx;
using ChestDecor.Bootstrap;
using ChestDecor.Ui;
using HarmonyLib;
using KydlCore.Common;
using UnityEngine;
using ChestDecor.Core;

namespace ChestDecor;

/// <summary>
/// ChestDecor: decorate chests (colours, attached items, positions). Cosmetic only.
/// Entry point. Order in Awake matters: log first, then the config (player settings), then text, then everything that uses them.
/// </summary>
[BepInPlugin(ModGuid, ModName, ModVersion)]
[BepInDependency(KydlCore.Bootstrap.Plugin.ModGuid, "1.2.0")]     // the UI (hub, windows, input lock) and the KY-Items registry (manifest: KydlDev-KydlCore-1.1.1, same version)
// Purely cosmetic: players without the mod can still join (they see the normal chest); when both sides have it the version must match.
// Network check: ModSync.cs (KydlCore 1.2.0 KyNetwork, ClientOnly; no Jotunn - MIGRATION_PLAN part 0).
public class Plugin : BaseUnityPlugin
{
    // ModGuid never changes (it is the config file name of 1.0.0: BepInEx/config/com.kydldev.chestdecor.cfg).
    // ModVersion = manifest.json version_number = newest CHANGELOG heading (tests check it).
    public const string ModGuid = "com.kydldev.chestdecor";
    public const string ModName = "ChestDecor";
    public const string ModVersion = "2.0.2";

    internal static Plugin Instance;
    Harmony _harmony;
    ConfigReloader _cfgWatcher;
    ModInstaller _installer;

    void Awake()
    {
        Instance = this;
        ModLog.Init(Logger, ModName, () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value);
        ModLog.Info(ModName + " " + ModVersion + " loaded (dll built " + File.GetLastWriteTime(Assembly.GetExecutingAssembly().Location).ToString("yyyy-MM-dd HH:mm:ss") + ")");
        ChestDecor.Core.RuleLog.Sink = ModLog.Verbose;   // the pure code logs through ModLog (PROJECT_RULES 8, KydlCore D-103)
        ChestDecor.Core.RuleLog.DebugOn = () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value;

        // The UI kit (KydlCore.Ui), its log sinks, the one UI root and the input lock belong to KydlCore (2.0.0): nothing is set up here.
        ModSettings.Bind(Config);
        int adminShared = ModSync.ShareAdminOnly(Config);     // network check + server-decided settings (KydlCore KyNetwork)
        _cfgWatcher = new ConfigReloader(Config);
        Loc.Register(UiText.En);

        _installer = new ModInstaller(Config);
        bool installed = _installer.Install();
        Config.SettingChanged += (s, e) => { if (_installer != null) _installer.Refresh(); };
        ModLog.Verbose("Plugin: ModInstaller " + (installed ? "installed" : "reported a problem"));

        _harmony = new Harmony(ModGuid);
        int failed = PatchInstaller.Apply(_harmony);
        ModLog.Info(ModName + " ready: customize hotkey " + ModSettings.Hotkey.Value + (failed > 0 ? ", " + failed + " patch(es) missing" : ""));
    }

    /// A setting that decides what the Attach items tab lists changed: rebuild the list, also in an open window.
    internal static void OnCatalogSettingChanged(string what)
    {
        ModLog.Verbose("Plugin: '" + what + "' changed - attachment list rebuilt on next use");
        AttachCatalog.Invalidate();
        ChestDecorUI.CatalogChanged();
    }

    void Update()
    {
        if (RuleLog.IsOn()) ModLog.Every("Plugin.Update", 2d, $"Plugin.Update: tick - cfgWatcher={(_cfgWatcher != null)}, mod on={ModSettings.On}");
        if (_cfgWatcher != null) _cfgWatcher.Tick();
        DecorOpener.WatchWorld();
        if (!ModSettings.On) { if (RuleLog.IsOn()) ModLog.Every("Plugin.Update:72", 2d, $"Plugin.Update: returns (line 72) - when !ModSettings.On: ModSettings.On={(ModSettings.On)}"); return; }
        DecorOpener.Tick();
    }

    void OnDestroy()
    {
        if (_cfgWatcher != null) { _cfgWatcher.Dispose(); _cfgWatcher = null; }
        if (_installer != null) { _installer.Uninstall(); _installer = null; }
        DecorOpener.Shutdown();
        _harmony?.UnpatchSelf();
        NeutralTextures.Clear();
        ZoneMap.Clear();
        AttachCatalog.Invalidate();
        AttachVisuals.ClearCache();
        AttachCost.ClearCache();
        ModLog.Verbose($"Plugin: destroyed (patches removed, caches cleared) - cfgWatcher={(_cfgWatcher != null)}");
    }
}
