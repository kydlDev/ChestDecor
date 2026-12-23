// Plugin.cs - chestDecor: decorate chests (colours, attached items, positions)

using System;
using System.IO;
using BepInEx;
using ChestDecor.Configuration;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Colours.Infrastructure;
using ChestDecor.Integrations.Harmony;
using ChestDecor.Presentation.Editor;
using ChestDecor.Ui;
using HarmonyLib;
using KydlCore.Common;

namespace ChestDecor.Bootstrap;

/// <summary>
///     ChestDecor: decorate chests (colours, attached items, positions). Cosmetic only. Entry point. Order in Awake
///     matters: log first, then the config (player settings), then text, then everything that uses them.
/// </summary>
[BepInPlugin(ModGuid, ModName, ModVersion)]
// the UI (hub, windows, input lock) and the KY-Items registry (manifest: KydlDev-KydlCore, same version)
[BepInDependency("com.kydldev.KydlCore", "1.3.0")]
// Purely cosmetic: players without the mod can still join (they see the normal chest); when both sides have it the
// version must match. Network check: ModSync.cs (KydlCore 1.2.3 KyNetwork, ClientOnly - MIGRATION_PLAN part 0).
public sealed class Plugin : BaseUnityPlugin, IDisposable
{
    // ModGuid never changes (it is the config file name of 1.0.0: BepInEx/config/com.kydldev.chestdecor.cfg).
    // ModVersion = manifest.json version_number = newest CHANGELOG heading (tests check it).
    internal const string ModGuid = "com.kydldev.chestdecor";
    internal const string ModName = "ChestDecor";
    internal const string ModVersion = "2.0.4";

    private ConfigReloader _cfgWatcher;
    private Harmony _harmony;
    private ModInstaller _installer;

    private void Awake()
    {
        ModLog.Init(Logger, ModName, () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value);
        ModLog.Info(ModName + " " + ModVersion + " loaded (dll built " +
                    File.GetLastWriteTime(typeof(Plugin).Assembly.Location).ToString("yyyy-MM-dd HH:mm:ss") +
                    ")");
        RuleLog.Sink = ModLog.Verbose; // the pure code logs through ModLog (PROJECT_RULES 8, KydlCore D-103)
        RuleLog.DebugOn = () => ModSettings.DebugLog != null && ModSettings.DebugLog.Value;

        // The UI kit (KydlCore.Ui), its log sinks, the one UI root and the input lock belong to KydlCore (2.0.0):
        // nothing is set up here.
        ModSettings.Bind(Config);
        int adminShared =
            KyNetwork.ShareAdminOnly(ModSync.Sync,
                Config); // network check + server-decided settings (KydlCore KyNetwork)
        _cfgWatcher = new ConfigReloader(Config);
        Loc.Register(UiText.En);

        _installer = new ModInstaller(Config);
        bool installed = _installer.Install();
        KyConfigText.Register(Config); // after the last Bind: F6 / F1 texts come from English.json (1.3.0)
        Config.SettingChanged += (s, e) =>
        {
            if (_installer != null)
            {
                _installer.Refresh();
            }
        };
        ModLog.Verbose("Plugin: ModInstaller " + (installed ? "installed" : "reported a problem"));

        _harmony = new Harmony(ModGuid);
        int failed = PatchInstaller.Apply(_harmony);
        ModLog.Info(ModName + " ready: customize hotkey " + ModSettings.Hotkey.Value +
                    (failed > 0 ? ", " + failed + " patch(es) missing" : ""));
    }

    private void Update()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Plugin.Update", RuleLog.StatusSeconds,
                $"Plugin.Update: tick - cfgWatcher={_cfgWatcher != null}, mod on={ModSettings.On}");
        }

        if (_cfgWatcher != null)
        {
            _cfgWatcher.Tick();
        }

        DecorOpener.WatchWorld();
        if (!ModSettings.On)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Plugin.Update:72", RuleLog.StatusSeconds,
                    $"Plugin.Update: returns (line 72) - when !ModSettings.On: ModSettings.On={ModSettings.On}");
            }

            return;
        }

        DecorOpener.Tick();
    }

    /// <summary>Unity calls it when the plugin goes away: everything <see cref="Dispose" /> releases.</summary>
    private void OnDestroy()
    {
        Dispose();
        ModLog.Verbose($"Plugin.OnDestroy: done - cfgWatcher={_cfgWatcher != null}");
    }

    /// <summary>Stops the config watcher, removes the patches and clears every cache (safe to call twice).</summary>
    public void Dispose()
    {
        if (_cfgWatcher != null)
        {
            _cfgWatcher.Dispose();
            _cfgWatcher = null;
        }

        if (_installer != null)
        {
            _installer.Uninstall();
            _installer = null;
        }

        DecorOpener.Shutdown();
        _harmony?.UnpatchSelf();
        _harmony = null;
        NeutralTextures.Clear();
        ZoneMap.Clear();
        AttachCatalog.Invalidate();
        AttachVisuals.ClearCache();
        AttachCost.ClearCache();
        ModLog.Verbose($"Plugin: destroyed (patches removed, caches cleared) - cfgWatcher={_cfgWatcher != null}");
    }

    /// A setting that decides what the Attach items tab lists changed: rebuild the list, also in an open window.
    internal static void OnCatalogSettingChanged(string what)
    {
        ModLog.Verbose("Plugin: '" + what + "' changed - attachment list rebuilt on next use");
        AttachCatalog.Invalidate();
        ChestDecorUI.CatalogChanged();
    }
}
