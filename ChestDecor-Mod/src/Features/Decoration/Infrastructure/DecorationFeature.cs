// DecorationFeature.cs - chests get the decorator, the Decorate hotkey / hover hint and the editor window

using ChestDecor.Configuration;
using ChestDecor.Core;
using KydlCore.Common;
using KydlCore.Core;

namespace ChestDecor.Features.Decoration.Infrastructure;

/// <summary>
///     Chests get the decorator, the Decorate hotkey / hover hint and the editor window. Gate: ModSettings.On.
/// </summary>
internal sealed class DecorationFeature : IFeature
{
    internal const string FeatureId = "decoration";
    internal static bool Running { get; private set; }
    public string Id => FeatureId;

    public bool IsEnabled()
    {
        bool returnedAt17 = ModSettings.On;
        if (RuleLog.IsOn())
        {
            ModLog.Every("DecorationFeature.IsEnabled:17", RuleLog.StatusSeconds,
                $"DecorationFeature.IsEnabled: returns {returnedAt17}");
        }

        return returnedAt17;
    }

    public bool Start()
    {
        Running = true;
        ModLog.Verbose($"DecorationFeature: started (running={Running})");
        return Running;
    }

    public bool Stop()
    {
        Running = false;
        ModLog.Verbose($"DecorationFeature: stopped (running={Running})");
        return !Running;
    }
}
