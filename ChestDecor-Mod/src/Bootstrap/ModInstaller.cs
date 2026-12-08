// ModInstaller.cs - composition root: the mod's KY hub page (title + settings tab) and its features in the ...

using BepInEx.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Attachments.Infrastructure;
using ChestDecor.Features.Camera.Infrastructure;
using ChestDecor.Features.Colours.Infrastructure;
using ChestDecor.Features.Decoration.Infrastructure;
using ChestDecor.Presentation.Hub.Registration;
using KydlCore.Common;
using KydlCore.Core;

namespace ChestDecor.Bootstrap;

/// <summary>
///     Composition root: the mod's KY hub page (title + settings tab) and its features in the FeatureRegistry
///     (MIGRATION_DECISIONS A4).
/// </summary>
internal sealed class ModInstaller
{
    private readonly ConfigFile _config;

    internal ModInstaller(ConfigFile config)
    {
        _config = config;
        Features = new FeatureRegistry(line => ModLog.Verbose(line));
    }

    internal static ModInstaller Current { get; private set; }
    internal FeatureRegistry Features { get; }

    internal bool Install()
    {
        Current = this;
        bool page = HubTabs.RegisterModPage(_config);
        bool added = true;
        foreach (IFeature feature in new IFeature[]
                     { new DecorationFeature(), new ColoursFeature(), new AttachmentsFeature(), new CameraFeature() })
        {
            OperationResponse<int> add = Features.Add(feature);
            if (!add.IsSuccess)
            {
                added = false;
                ModLog.Error("ModInstaller: " + add.Reason);
            }
        }

        {
            bool returnedAt31 = page && added && Refresh();
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModInstaller.Install: returns {returnedAt31} (line 31)");
            }

            return returnedAt31;
        }
    }

    internal bool Refresh()
    {
        OperationResponse<int> r = Features.Refresh();
        if (r.Status == ResponseStatus.Failed)
        {
            ModLog.Warn("ModInstaller: " + r.Reason);
        }
        else
        {
            ModLog.Verbose("ModInstaller: refresh - " + r);
        }

        return r.IsSuccess;
    }

    internal bool Uninstall()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"ModInstaller.Uninstall: this is the current installer={Current == this}");
        }

        OperationResponse<int> r = Features.StopAll();
        bool gone = HubTabs.UnregisterModPage();
        if (Current == this)
        {
            Current = null;
        }

        {
            bool returnedAt47 = r.IsSuccess && gone;
            if (RuleLog.IsOn())
            {
                ModLog.Verbose($"ModInstaller.Uninstall: returns {returnedAt47} (line 47)");
            }

            return returnedAt47;
        }
    }
}
