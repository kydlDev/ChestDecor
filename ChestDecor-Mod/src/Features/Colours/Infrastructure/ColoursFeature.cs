// ColoursFeature.cs - colour a chest (tint / texture, per part)

using ChestDecor.Configuration;
using ChestDecor.Core;
using KydlCore.Common;
using KydlCore.Core;

namespace ChestDecor.Features.Colours.Infrastructure;

/// <summary>
///     Colour a chest (tint / texture, per part). Gate: ModSettings.On && ModSettings.ColoursEnable.Value.
/// </summary>
internal sealed class ColoursFeature : IFeature
{
    internal const string FeatureId = "colours";
    internal static bool Running { get; private set; }
    public string Id => FeatureId;

    public bool IsEnabled()
    {
        bool returnedAt17 = ModSettings.On && ModSettings.ColoursEnable.Value;
        if (RuleLog.IsOn())
        {
            ModLog.Every("ColoursFeature.IsEnabled:17", RuleLog.StatusSeconds,
                $"ColoursFeature.IsEnabled: returns {returnedAt17}");
        }

        return returnedAt17;
    }

    public bool Start()
    {
        Running = true;
        ModLog.Verbose($"ColoursFeature: started (running={Running})");
        return Running;
    }

    public bool Stop()
    {
        Running = false;
        ModLog.Verbose($"ColoursFeature: stopped (running={Running})");
        return !Running;
    }
}
