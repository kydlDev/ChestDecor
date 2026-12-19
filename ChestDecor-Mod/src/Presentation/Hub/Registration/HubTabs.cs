// HubTabs.cs - what ChestDecor declares to the KY hub (F6, MIGRATION_DECISIONS B11): its title and its settings ...

using BepInEx.Configuration;
using ChestDecor.Bootstrap;
using ChestDecor.Core;
using KydlCore.Common;
using KydlCore.Features.Hub.Contracts;

namespace ChestDecor.Presentation.Hub.Registration;

/// <summary>
///     What ChestDecor declares to the KY hub (F6, MIGRATION_DECISIONS B11): its title and its settings tab (every
///     config entry).
/// </summary>
internal static class HubTabs
{
    internal const string SettingsId = "settings";

    internal static bool RegisterModPage(ConfigFile config)
    {
        KyHub.SetModTitle(Plugin.ModGuid, "Chest Decor");
        KyConfigText.RegisterTabs("Settings"); // the tab title is translatable through English.json (1.3.0)
        KyTab tab = KyHub.AddTab(Plugin.ModGuid, SettingsId, "Settings", () => KyHub.ConfigEntries(config));
        ModLog.Verbose("HubTabs: settings tab " + (tab != null ? "registered" : "FAILED"));
        return tab != null;
    }

    internal static bool UnregisterModPage()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose(
                $"HubTabs.UnregisterModPage: tab present before={KyHub.HasTab(Plugin.ModGuid, SettingsId)}");
        }

        KyHub.RemoveTab(Plugin.ModGuid, SettingsId);
        {
            bool unregisterModPage = !KyHub.HasTab(Plugin.ModGuid, SettingsId);
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"HubTabs.UnregisterModPage: returns {unregisterModPage} (line 24)");
            }

            return unregisterModPage;
        }
    }
}
