// ConfigTextTestHooks.cs - TestLab hooks: every shown setting of the mod has its texts (the check itself is KydlCore's)

using BepInEx.Bootstrap;
using BepInEx.Configuration;
using ChestDecor.Bootstrap;
using KydlCore.Common;

namespace ChestDecor.Testing.TestHooks;

/// <summary>TestLab hooks: every shown setting of the mod has its texts. The check itself is KydlCore's.</summary>
internal static class ConfigTextTestHooks
{
    private static ConfigFile Config => Chainloader.PluginInfos[Plugin.ModGuid].Instance.Config;

    /// <summary>How many texts are missing (0 = all there).</summary>
    [TestHook("chestdecor.cfgTextMissing")]
    private static int CfgTextMissing()
    {
        return TestLabSupport.ConfigTextsMissing(Config);
    }

    /// <summary>True when the mod's settings have at least `min` texts.</summary>
    [TestHook("chestdecor.cfgTextCountAtLeast")]
    private static bool CfgTextCountAtLeast(int min)
    {
        return TestLabSupport.ConfigTextCount(Config) >= min;
    }

    /// <summary>The text shown for a part of a setting: kind = section, name or desc.</summary>
    [TestHook("chestdecor.cfgTextShown")]
    private static string CfgTextShown(string section, string key, string kind)
    {
        return TestLabSupport.ConfigTextShown(Config, section, key, kind);
    }
}
