// CameraFeature.cs - free camera while the editor is open

using ChestDecor.Configuration;
using ChestDecor.Core;
using KydlCore.Common;
using KydlCore.Core;

namespace ChestDecor.Features.Camera.Infrastructure;

/// <summary>
///     Free camera while the editor is open. Gate: ModSettings.On && ModSettings.FreeCameraEnabled.Value.
/// </summary>
internal sealed class CameraFeature : IFeature
{
    internal const string FeatureId = "camera";
    internal static bool Running { get; private set; }
    public string Id => FeatureId;

    public bool IsEnabled()
    {
        bool returnedAt17 = ModSettings.On && ModSettings.FreeCameraEnabled.Value;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraFeature.IsEnabled:17", RuleLog.StatusSeconds,
                $"CameraFeature.IsEnabled: returns {returnedAt17}");
        }

        return returnedAt17;
    }

    public bool Start()
    {
        Running = true;
        ModLog.Verbose($"CameraFeature: started (running={Running})");
        return Running;
    }

    public bool Stop()
    {
        Running = false;
        ModLog.Verbose($"CameraFeature: stopped (running={Running})");
        return !Running;
    }
}
