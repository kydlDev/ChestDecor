// AttachmentsFeature.cs - attach items to a chest (catalog, cost and refund, placement)

using ChestDecor.Configuration;
using ChestDecor.Core;
using KydlCore.Common;
using KydlCore.Core;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>
///     Attach items to a chest (catalog, cost and refund, placement). Gate: ModSettings.On &&
///     ModSettings.AttachmentsEnable.Value.
/// </summary>
internal sealed class AttachmentsFeature : IFeature
{
    internal const string FeatureId = "attachments";
    internal static bool Running { get; private set; }
    public string Id => FeatureId;

    public bool IsEnabled()
    {
        bool returnedAt18 = ModSettings.On && ModSettings.AttachmentsEnable.Value;
        if (RuleLog.IsOn())
        {
            ModLog.Every("AttachmentsFeature.IsEnabled:18", RuleLog.StatusSeconds,
                $"AttachmentsFeature.IsEnabled: returns {returnedAt18}");
        }

        return returnedAt18;
    }

    public bool Start()
    {
        Running = true;
        ModLog.Verbose($"AttachmentsFeature: started (running={Running})");
        return Running;
    }

    public bool Stop()
    {
        Running = false;
        ModLog.Verbose($"AttachmentsFeature: stopped (running={Running})");
        return !Running;
    }
}
