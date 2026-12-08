// FreeCamera.cs - an orbit camera that works while the decorate window is open, so the chest and its attachments ...

using System;
using ChestDecor.Configuration;
using ChestDecor.Core;
using ChestDecor.Features.Decoration.Infrastructure;
using ChestDecor.Presentation.Editor;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Camera.Infrastructure;

/// <summary>
///     An orbit camera that works while the decorate window is open, so the chest and its attachments can be looked at
///     from any side (user, 2026-10-26: it always circles the chest, aimed at its middle, at the distance set by the
///     zoom; replaces the free-flying camera of 1.0.0, which was hard to keep pointed at the chest). It needs no admin
///     rights or cheats. A / D (or Left / Right arrow) circle left / right around the chest W / S (or Up / Down arrow)
///     circle up / down (look from above / from lower) Hold right mouse button + move the mouse the same, with the
///     mouse (the drag must start outside the window) Mouse wheel (outside the window), E / Q zoom in / out: 1 m ..
///     Camera Max Distance from the chest's box Left / Right Shift 3x faster F back to the normal game camera HARD
///     LIMITS (user, after the 2nd test, 2026-10-26: "I can go into the flooring and into the chest"): a camera spot is
///     only taken when it is at least 1 m from the chest's box, has a free line of sight to the chest's middle (checked
///     both ways), has 30 cm of free space around it and is above the terrain. A move that would break one of these is
///     simply not made: the camera stops there, like against a wall. (The first orbit version pulled the camera closer
///     instead, which put it inside the chest and under the floor.) The camera only takes over on the first camera
///     input, starting from where the game camera is. The player never moves.
/// </summary>
internal static class FreeCamera
{
    private const float FastMultiplier = 3f;
    private const float ZoomStep = 0.4f; // metres per mouse wheel notch
    private const float DegreesPerSpeed = 30f; // keys circle at Camera Speed x 30 degrees per second (3 -> 90 deg/s)
    internal const float SearchPitchStep = 5f; // finding a free spot: degrees tried upwards
    internal const float SearchZoomStep = 0.5f; // finding a free spot: metres tried closer
    private const int MaxFaultStreak = 3; // this many windows in a row switch it off for the session
    internal const float Tolerance = 0.001f; // scroll below this is no input; loop bounds allow this much rounding
    internal const float ZoomLogSteps = 2f; // the zoom is logged when it crosses a half metre
    private static bool _looking; // right mouse button drag in progress
    private static bool _faulted; // it kept failing (or its patch is missing): stay off for the rest of the session
    private static bool _windowFaulted; // it threw in the window that is open, or was last open
    private static int _faultStreak; // windows in a row in which it threw
    private static bool _hintShown;

    private static Vector3 _lastMouse;

    internal static readonly CameraSpot
        Current = new(); // this frame's chest (one instance: nothing allocated per frame)

    private static readonly CameraInput Frame = new(); // this frame's camera input

    internal static bool IsEngaged { get; set; } // we are driving the camera instead of the game
    internal static float ViewYaw { get; set; } // the last accepted (free) spot
    internal static float ViewPitch { get; set; }
    internal static float ViewZoom { get; set; } // metres from the chest's box

    internal static string StoppedBy { get; set; } // last refused move ran into this (null = free)

    internal static bool IsArmed { get; private set; }

    /// <summary>Called when the decorate window opens.</summary>
    internal static void Begin()
    {
        // one error costs the camera only for the window it happened in; a window that went by without one starts the
        // count again
        if (!_windowFaulted)
        {
            _faultStreak = 0;
        }

        _windowFaulted = false;

        IsArmed = !_faulted;
        IsEngaged = false;
        _looking = false;
        _lastMouse = Input.mousePosition;

        if (IsArmed && ModSettings.CameraOn && !_hintShown)
        {
            _hintShown = true;
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_camera_hint"));
        }

        ModLog.Verbose("FreeCamera: armed " + IsArmed + " (orbit around the chest, 1 .. " +
                       ModSettings.FreeCameraMaxDistance.Value.ToString("0.#") + " m from it)");
    }

    /// <summary>Called when the window closes: the game camera takes over again on the next frame.</summary>
    internal static void End()
    {
        if (IsEngaged)
        {
            ModLog.Verbose($"FreeCamera: released to the game camera (armed={IsArmed}, looking={_looking})");
        }

        IsArmed = false;
        IsEngaged = false;
        _looking = false;
    }

    /// <summary>
    ///     The camera patch could not be applied: never arm (no hint, no captured keys) for the whole session.
    /// </summary>
    internal static void Unavailable()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"FreeCamera.Unavailable: faulted={_faulted}, engaged={IsEngaged}");
        }

        _faulted = true;
        End();
    }

    internal static void Fault(Exception e)
    {
        // Off for the rest of this window (the game's camera takes over and the error can't repeat every frame).
        End();
        _windowFaulted = true;
        _faultStreak++;

        if (_faultStreak >= MaxFaultStreak)
        {
            _faulted = true;
            ModLog.Warn(
                $"Free camera disabled for this session after errors in {MaxFaultStreak} windows in a row: {e}");
        }
        else
        {
            ModLog.Warn($"Free camera turned off for this window after an error (it is tried again next time): {e}");
        }
    }

    /// <summary>Runs every frame after the game has positioned its camera.</summary>
    internal static void Apply(Transform cam)
    {
        Player player = Player.m_localPlayer;
        ChestDecorator decor = ChestDecorUI.Decor;
        string idle = StandDown(cam, player, decor);
        if (idle == null)
        {
            ReadInput(Frame);
        }

        if (idle == null && Frame.Reset)
        {
            if (IsEngaged)
            {
                ModLog.Verbose($"FreeCamera: F - back to the game camera (yaw {ViewYaw:0}, zoom {ViewZoom:0.0})");
            }

            IsEngaged = false; // hand the camera back to the game
            idle = "F pressed";
        }

        Vector3? pos = null;
        if (idle == null)
        {
            Current.Set(decor.ModelRoot, decor.LocalBounds, player.transform);
            pos = Drive(cam, Frame, ModSettings.FreeCameraMaxDistance.Value);
        }

        if (pos.HasValue)
        {
            cam.SetPositionAndRotation(pos.Value, Quaternion.LookRotation(Current.Centre - pos.Value, Vector3.up));
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("FreeCamera.Apply", RuleLog.StatusSeconds,
                $"FreeCamera.Apply: camera {(pos.HasValue ? "placed at " + pos.Value : "left to the game")} " +
                $"(idle: {idle ?? "no"}, engaged {IsEngaged})");
        }
    }

    /// <summary>
    ///     Why the camera is not driven this frame (null = it is): not armed, no player or chest (the window is gone:
    ///     released), or off in the config / an admin is using the game's own free fly (don't interfere).
    /// </summary>
    private static string StandDown(Transform cam, Player player, ChestDecorator decor)
    {
        string reason = null;
        if (!IsArmed || cam == null)
        {
            reason = "not armed";
        }
        else if (player == null || decor == null)
        {
            End();
            reason = "no player or chest";
        }
        else if (!ModSettings.CameraOn || GameCamera.InFreeFly())
        {
            IsEngaged = false;
            _looking = false;
            reason = "camera off or free fly";
        }
        else
        {
            // armed, with a chest: the camera is driven
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("FreeCamera.StandDown", RuleLog.StatusSeconds,
                $"FreeCamera.StandDown: returns {reason ?? "<drive>"} (cam={cam})");
        }

        return reason;
    }

    /// <summary>
    ///     Reads this frame's camera input. Clicking out in the world takes the keyboard back from a hex / search box
    ///     that still has focus, otherwise W / A / S / D would be typed into it instead of moving the camera. A right
    ///     mouse drag only starts outside the window.
    /// </summary>
    private static void ReadInput(CameraInput input)
    {
        Vector3 mouse = Input.mousePosition;
        Vector3 mouseDelta = mouse - _lastMouse; // in pixels
        _lastMouse = mouse;
        bool overWindow = EditorPointer.PointerOverWindow();
        ReleaseFocusOnClick(overWindow);
        bool typing = ChestDecorUI.IsTyping;
        _looking = UpdateLooking(overWindow);
        input.Reset = !typing && Input.GetKeyDown(KeyCode.F);
        input.Look = _looking ? new Vector2(mouseDelta.x, mouseDelta.y) : Vector2.zero;
        input.Keys = typing ? Vector3.zero : CameraInput.ReadKeys();
        input.Scroll = overWindow ? 0f : Input.mouseScrollDelta.y;
        input.Fast = ShiftHeld();
        if (RuleLog.IsOn())
        {
            ModLog.Every("FreeCamera.ReadInput", RuleLog.StatusSeconds,
                $"FreeCamera.ReadInput: look {input.Look}, keys {input.Keys}, scroll {input.Scroll}, " +
                $"reset {input.Reset} (typing {typing}, over the window {overWindow})");
        }
    }

    /// <summary>Clicking out in the world takes the keyboard back from a text box that still has focus.</summary>
    private static void ReleaseFocusOnClick(bool overWindow)
    {
        bool clicked = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1);
        bool release = !overWindow && clicked;
        if (release)
        {
            EditorPointer.ReleaseTextFocus();
        }

        ModLog.Verbose($"FreeCamera.ReleaseFocusOnClick: released {release} (clicked {clicked}, over {overWindow})");
    }

    /// <summary>The right mouse button drag: goes on while held, starts only outside the window.</summary>
    private static bool UpdateLooking(bool overWindow)
    {
        bool started = Input.GetMouseButtonDown(1) && !overWindow;
        bool looking = Input.GetMouseButton(1) && (_looking || started);
        ModLog.Verbose($"FreeCamera.UpdateLooking: returns {looking} (started {started}, over {overWindow})");
        return looking;
    }

    /// <summary>True while either Shift key is held (the fast camera).</summary>
    private static bool ShiftHeld()
    {
        bool held = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        ModLog.Verbose($"FreeCamera.ShiftHeld: returns {held}");
        return held;
    }

    /// <summary>
    ///     Takes over on the first camera input, then moves as asked. Expected outcome: the camera position, or null
    ///     when the game camera stays (no input yet, no free spot to take over at, or no free spot left).
    /// </summary>
    private static Vector3? Drive(Transform cam, CameraInput input, float max)
    {
        bool engaged = IsEngaged || (input.Any && Engage(cam, Current, max));
        Vector3? pos = engaged ? Move(input, max) : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("FreeCamera.Drive", RuleLog.StatusSeconds,
                $"FreeCamera.Drive: returns {pos?.ToString() ?? "null"} (engaged {engaged}, input {input.Any})");
        }

        return pos;
    }

    /// <summary>The move asked for: circle (mouse drag, keys) and zoom, placed where the camera is free.</summary>
    private static Vector3? Move(CameraInput input, float max)
    {
        float mult = input.Fast ? FastMultiplier : 1f;
        float dt = Time.unscaledDeltaTime;
        float sens = ModSettings.FreeCameraLookSpeed.Value;
        float speed = ModSettings.FreeCameraSpeed.Value;
        float degrees = speed * DegreesPerSpeed * mult * dt;

        // A (x = -1) moves the camera to its left around the chest; W (y = +1) goes up and looks down more
        float yaw = ViewYaw + input.Look.x * sens - input.Keys.x * degrees;
        float pitch = CameraOrbit.ClampPitch(ViewPitch - input.Look.y * sens + input.Keys.y * degrees);
        float zoom = CameraOrbit.ClampDistance(
            ViewZoom - (input.Scroll * ZoomStep * mult + input.Keys.z * speed * mult * dt),
            max);
        Vector3? pos = CameraPlacement.Place(yaw, pitch, zoom, max);
        if (RuleLog.IsOn())
        {
            ModLog.Every("FreeCamera.Move", RuleLog.StatusSeconds,
                $"FreeCamera.Move: returns {pos?.ToString() ?? "null"} for yaw {yaw:0}, pitch {pitch:0}, " +
                $"zoom {zoom:0.0}");
        }

        return pos;
    }

    /// <summary>
    ///     Start from the direction the game camera looks at the chest from. Expected outcome: true when a free spot
    ///     was found.
    /// </summary>
    private static bool Engage(Transform cam, CameraSpot spot, float max)
    {
        Vector3 offset = cam.position - spot.Centre;
        float yaw = CameraOrbit.YawOf(offset);
        float pitch = CameraOrbit.PitchOf(offset);
        float zoom =
            CameraOrbit.ClampDistance(CameraOrbit.BoxDistance(spot.Box, spot.Root.InverseTransformPoint(cam.position)),
                max);
        StoppedBy = null;
        if (!CameraPlacement.FindFreeSpot(spot, yaw, pitch, zoom, out _))
        {
            ModLog.Info(
                $"FreeCamera: no free spot 1 m or more from the chest (walls / ceiling / floor too close) - the game " +
                $"camera stays (zoom={zoom}, yaw={yaw}, pitch={pitch})");
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_no_camera_room"));
            IsEngaged = false;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("FreeCamera.Engage:245", RuleLog.StatusSeconds,
                        $"FreeCamera.Engage: returns false (line 245) - inputs (cam={cam}, spot={spot}, max={max})");
                }

                return false;
            }
        }

        IsEngaged = true;
        ModLog.Verbose("FreeCamera: took over (yaw " + ViewYaw.ToString("0") + ", pitch " + ViewPitch.ToString("0") +
                       ", " +
                       ViewZoom.ToString("0.0") + " m from the chest)");
        return true;
    }
}
