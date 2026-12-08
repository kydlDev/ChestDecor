// CameraOrbit.cs - the maths of the orbit camera (user, 2026-10-26: "make the directional keys always rotate ...

using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Camera.Infrastructure;

/// <summary>
///     The maths of the orbit camera (user, 2026-10-26: "make the directional keys always rotate around the chest ...
///     self centre around the chest from the distance set by zoom, minimum 1 m"; after the 2nd test: "hit a hard limit
///     1 m before the chest so I can't go into it"). Pure: no engine calls (unit tested); FreeCamera does the input and
///     the physics. Angles in degrees: yaw = compass direction the camera LOOKS (0 = +z), pitch = how far it looks DOWN
///     (positive = camera above the chest). The zoom is the camera's distance from the chest's BOX (its nearest side /
///     edge / corner), never from its middle.
/// </summary>
internal static class CameraOrbit
{
    /// <summary>Hard limit: the camera is never closer than this to the chest's box, whatever else happens.</summary>
    internal const float MinDistance = 1f;

    /// <summary>x, y and z.</summary>
    private const int Axes = 3;

    /// <summary>Halvings of the search range: more than a float can tell apart.</summary>
    private const int BisectionSteps = 32;

    /// <summary>
    ///     Looking up at the chest from below the floor shows nothing; looking straight down is allowed up to here.
    /// </summary>
    internal const float MinPitch = -60f;

    internal const float MaxPitch = 85f;

    /// <summary>
    ///     Radius around the camera that must be free of walls, ceilings and floors (else the near clip plane shows
    ///     through them).
    /// </summary>
    internal const float Clearance = 0.3f;

    /// <summary>
    ///     Unit vector from the orbit centre to the camera. Expected: length 1, pointing opposite to where the camera
    ///     looks.
    /// </summary>
    internal static Vector3 Offset(float yaw, float pitch)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraOrbit.Offset", RuleLog.StatusSeconds, $"CameraOrbit.Offset(yaw={yaw}, pitch={pitch})");
        }

        float y = yaw * Mathf.Deg2Rad, p = pitch * Mathf.Deg2Rad, cp = Mathf.Cos(p);
        {
            var returnedAt29 = new Vector3(-Mathf.Sin(y) * cp, Mathf.Sin(p), -Mathf.Cos(y) * cp);
            if (RuleLog.IsOn())
            {
                ModLog.Every("CameraOrbit.Offset:29", RuleLog.StatusSeconds,
                    $"CameraOrbit.Offset: returns {returnedAt29} (line 29)");
            }

            return returnedAt29;
        }
    }

    /// <summary>
    ///     Yaw of a camera at <paramref name="offset" /> from the centre, looking at it (the inverse of
    ///     <see cref="Offset" />).
    /// </summary>
    internal static float YawOf(Vector3 offset)
    {
        float returnedAt62 = Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraOrbit.YawOf:62", RuleLog.StatusSeconds, $"CameraOrbit.YawOf: returns {returnedAt62}");
        }

        return returnedAt62;
    }

    /// <summary>
    ///     Pitch of a camera at <paramref name="offset" /> from the centre, looking at it, inside the allowed pitch.
    /// </summary>
    internal static float PitchOf(Vector3 offset)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraOrbit.PitchOf", RuleLog.StatusSeconds, $"CameraOrbit.PitchOf(offset={offset})");
        }

        float len = offset.magnitude;
        // Stryker disable once Equality : < vs <= differ only at a length of exactly 1e-5 (both give 0 there)
        {
            float returnedAt41 = len < 1e-5f
                ? 0f
                : ClampPitch(Mathf.Asin(Mathf.Clamp(offset.y / len, -1f, 1f)) * Mathf.Rad2Deg);
            if (RuleLog.IsOn())
            {
                ModLog.Every("CameraOrbit.PitchOf:41", RuleLog.StatusSeconds,
                    $"CameraOrbit.PitchOf: returns {returnedAt41} (line 41)");
            }

            return returnedAt41;
        }
    }

    internal static float ClampPitch(float pitch)
    {
        float returnedAt92 = Mathf.Clamp(pitch, MinPitch, MaxPitch);
        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraOrbit.ClampPitch:92", RuleLog.StatusSeconds,
                $"CameraOrbit.ClampPitch: returns {returnedAt92}");
        }

        return returnedAt92;
    }

    /// <summary>
    ///     The zoom (distance from the chest's box) kept between <see cref="MinDistance" /> and the configured maximum.
    /// </summary>
    internal static float ClampDistance(float distance, float max)
    {
        float returnedAt100 = Mathf.Clamp(distance, MinDistance, Mathf.Max(MinDistance, max));
        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraOrbit.ClampDistance:100", RuleLog.StatusSeconds,
                $"CameraOrbit.ClampDistance: returns {returnedAt100}");
        }

        return returnedAt100;
    }

    /// <summary>Distance from a point to a box (0 inside it): to its nearest side, edge or corner.</summary>
    internal static float BoxDistance(Bounds box, Vector3 p)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraOrbit.BoxDistance", RuleLog.StatusSeconds,
                $"CameraOrbit.BoxDistance(box={box}, p={p})");
        }

        float sum = 0f;
        for (int k = 0; k < Axes; k++)
        {
            float d = Mathf.Max(Mathf.Max(box.min[k] - p[k], 0f), p[k] - box.max[k]);
            sum += d * d;
        }

        {
            float returnedAt59 = Mathf.Sqrt(sum);
            if (RuleLog.IsOn())
            {
                ModLog.Every("CameraOrbit.BoxDistance:59", RuleLog.StatusSeconds,
                    $"CameraOrbit.BoxDistance: returns {returnedAt59} (line 59)");
            }

            return returnedAt59;
        }
    }

    /// <summary>
    ///     How far from the box's middle the camera must be, along the unit direction <paramref name="dir" />, to be
    ///     exactly <paramref name="gap" /> from the box. The box distance only grows along such a ray, so a bisection
    ///     finds it. Expected outcome: BoxDistance(centre + dir * result) == gap (within a millimetre).
    /// </summary>
    internal static float ReachFor(Bounds box, Vector3 dir, float gap)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("CameraOrbit.ReachFor", RuleLog.StatusSeconds,
                $"CameraOrbit.ReachFor(box={box}, dir={dir}, gap={gap})");
        }

        float lo = 0f, hi = box.extents.magnitude + gap + 0.01f;
        // Stryker disable once Equality : one bisection step more or less is below float precision here
        for (int i = 0; i < BisectionSteps; i++)
        {
            float mid = (lo + hi) * 0.5f;
            // Stryker disable once all : a box is symmetric about its middle (so + / - dir give the same distance) and
            // '<' vs '<=' only differ at exactly 'gap'
            if (BoxDistance(box, box.center + dir * mid) < gap)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }

        {
            float returnedAt78 = hi;
            if (RuleLog.IsOn())
            {
                ModLog.Every("CameraOrbit.ReachFor:78", RuleLog.StatusSeconds,
                    $"CameraOrbit.ReachFor: returns {returnedAt78} (line 78)");
            }

            return returnedAt78;
        }
    }
}
