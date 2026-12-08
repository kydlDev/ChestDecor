// CameraPlacement.cs - Where the orbit camera goes: takes the wanted view only where it is free, else part of it, else
// stays.

using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Camera.Infrastructure;

/// <summary>
///     Where the orbit camera goes: takes the wanted view only where it is free, else part of it, else stays.
/// </summary>
internal static class CameraPlacement
{
    /// <summary>
    ///     Takes the wanted view only where the camera is free; otherwise the part that is possible (the zoom alone, or
    ///     the circling alone), otherwise it stays (a hard stop).
    /// </summary>
    internal static Vector3? Place(float yaw, float pitch, float zoom, float max)
    {
        bool free = FreeCamera.Current.TryPlace(yaw, pitch, zoom, out Vector3 pos, out string why);
        if (free)
        {
            if (Moved(yaw, pitch, zoom))
            {
                Free();
            }

            Accept(yaw, pitch, zoom);
        }

        Vector3? placed = free ? pos : PlacePart(yaw, pitch, zoom, why) ?? Stay(max, why);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraPlacement.Place", RuleLog.StatusSeconds,
                $"CameraPlacement.Place: returns {placed?.ToString() ?? "null"} (whole move free {free}, why: {why})");
        }

        return placed;
    }

    /// <summary>Only the zoom, or only the circling, of a move that is not possible as a whole.</summary>
    private static Vector3? PlacePart(float yaw, float pitch, float zoom, string why)
    {
        bool turned = !Mathf.Approximately(yaw, FreeCamera.ViewYaw) ||
                      !Mathf.Approximately(pitch, FreeCamera.ViewPitch);
        Vector3? placed = null;
        if (!Mathf.Approximately(zoom, FreeCamera.ViewZoom) &&
            FreeCamera.Current.TryPlace(FreeCamera.ViewYaw, FreeCamera.ViewPitch, zoom, out Vector3 zoomed, out _))
        {
            Stopped(why);
            Accept(FreeCamera.ViewYaw, FreeCamera.ViewPitch, zoom);
            placed = zoomed;
        }
        else if (turned && FreeCamera.Current.TryPlace(yaw, pitch, FreeCamera.ViewZoom, out Vector3 circled, out _))
        {
            Stopped(why);
            Accept(yaw, pitch, FreeCamera.ViewZoom);
            placed = circled;
        }
        else
        {
            // neither part of the move is possible
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraPlacement.PlacePart", RuleLog.StatusSeconds,
                $"CameraPlacement.PlacePart: returns {placed?.ToString() ?? "null"} (turned {turned})");
        }

        return placed;
    }

    /// <summary>
    ///     The camera stays where it is, or moves to the nearest free spot when something was built / moved into its
    ///     spot. No free spot left: back to the game camera (null).
    /// </summary>
    private static Vector3? Stay(float max, string why)
    {
        float zoom = CameraOrbit.ClampDistance(FreeCamera.ViewZoom, max);
        Vector3? placed = null;
        if (FreeCamera.Current.TryPlace(FreeCamera.ViewYaw, FreeCamera.ViewPitch, zoom, out Vector3 here,
                out string stay))
        {
            Stopped(why);
            FreeCamera.ViewZoom = zoom;
            placed = here;
        }
        else if (FindFreeSpot(FreeCamera.Current, FreeCamera.ViewYaw, FreeCamera.ViewPitch, zoom, out Vector3 free))
        {
            placed = free;
        }
        else
        {
            ModLog.Info("FreeCamera: no free spot around the chest any more (" + stay + "), back to the game camera");
            FreeCamera.IsEngaged = false;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraPlacement.Stay", RuleLog.StatusSeconds,
                $"CameraPlacement.Stay: returns {placed?.ToString() ?? "null"} (zoom {zoom:0.0})");
        }

        return placed;
    }

    /// <summary>True when the wanted view differs from the current one (rounding noise ignored).</summary>
    private static bool Moved(float yaw, float pitch, float zoom)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraPlacement.Moved", RuleLog.StatusSeconds,
                $"CameraPlacement.Moved(yaw={yaw}, pitch={pitch}, zoom={zoom})");
        }

        {
            bool returnedAt207 = !Mathf.Approximately(yaw, FreeCamera.ViewYaw) ||
                                 !Mathf.Approximately(pitch, FreeCamera.ViewPitch) ||
                                 !Mathf.Approximately(zoom, FreeCamera.ViewZoom);
            if (RuleLog.IsOn())
            {
                ModLog.Every("CameraPlacement.Moved:207", RuleLog.StatusSeconds,
                    $"CameraPlacement.Moved: returns {returnedAt207} (line 207)");
            }

            return returnedAt207;
        }
    }

    private static void Accept(float yaw, float pitch, float zoom)
    {
        if (!Mathf.Approximately(Mathf.Floor(zoom * FreeCamera.ZoomLogSteps),
                Mathf.Floor(FreeCamera.ViewZoom * FreeCamera.ZoomLogSteps)))
        {
            ModLog.Verbose("FreeCamera: zoom " + zoom.ToString("0.0") + " m from the chest");
        }

        FreeCamera.ViewYaw = yaw;
        FreeCamera.ViewPitch = pitch;
        FreeCamera.ViewZoom = zoom;
    }

    /// <summary>The whole asked move was possible: logs once that nothing stops the camera any more.</summary>
    private static void Free()
    {
        if (FreeCamera.StoppedBy == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CameraPlacement.Free:219", RuleLog.StatusSeconds,
                    $"CameraPlacement.Free: returns (line 219) - when StoppedBy == null: " +
                    $"StoppedBy={FreeCamera.StoppedBy}");
            }

            return;
        }

        FreeCamera.StoppedBy = null;
        ModLog.Verbose($"FreeCamera: moving freely again (engaged={FreeCamera.IsEngaged})");
    }

    /// <summary>Logs (once per obstacle) that a move was refused.</summary>
    private static void Stopped(string why)
    {
        if (why == FreeCamera.StoppedBy)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CameraPlacement.Stopped:227", RuleLog.StatusSeconds,
                    $"CameraPlacement.Stopped: returns (line 227) - inputs (why={why})");
            }

            return;
        }

        FreeCamera.StoppedBy = why;
        ModLog.Verbose("FreeCamera: stopped - " + why);
    }

    /// <summary>
    ///     The nearest free spot: the given one, else higher up (5 degree steps), else closer (0.5 m steps, never under
    ///     1 m). Expected outcome: true and the spot accepted when one is free.
    /// </summary>
    internal static bool FindFreeSpot(CameraSpot spot, float yaw, float pitch, float zoom, out Vector3 pos)
    {
        for (float z = zoom; z >= CameraOrbit.MinDistance - FreeCamera.Tolerance; z -= FreeCamera.SearchZoomStep)
        {
            for (float p = pitch; p <= CameraOrbit.MaxPitch + FreeCamera.Tolerance; p += FreeCamera.SearchPitchStep)
            {
                float tryPitch = Mathf.Min(p, CameraOrbit.MaxPitch);
                if (!spot.TryPlace(yaw, tryPitch, z, out pos, out _))
                {
                    continue;
                }

                if (!Mathf.Approximately(tryPitch, pitch) || !Mathf.Approximately(z, zoom))
                {
                    ModLog.Verbose("FreeCamera: moved to a free spot (pitch " + tryPitch.ToString("0") + ", " +
                                   z.ToString("0.0") + " m)");
                }

                FreeCamera.ViewYaw = yaw;
                FreeCamera.ViewPitch = tryPitch;
                FreeCamera.ViewZoom = z;
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("CameraPlacement.FindFreeSpot:265", RuleLog.StatusSeconds,
                            $"CameraPlacement.FindFreeSpot: returns true (line 265) - inputs (spot={spot}, " +
                            $"yaw={yaw}, " +
                            $"pitch={pitch}, zoom={zoom})");
                    }

                    return true;
                }
            }
        }

        pos = Vector3.zero;
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("CameraPlacement.FindFreeSpot:268", RuleLog.StatusSeconds,
                    $"CameraPlacement.FindFreeSpot: returns false (line 268) - inputs (spot={spot}, yaw={yaw}, " +
                    $"pitch={pitch}, zoom={zoom})");
            }

            return false;
        }
    }
}
