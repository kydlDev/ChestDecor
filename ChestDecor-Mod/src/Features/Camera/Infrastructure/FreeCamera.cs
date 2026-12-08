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
    private const float SearchPitchStep = 5f; // finding a free spot: degrees tried upwards
    private const float SearchZoomStep = 0.5f; // finding a free spot: metres tried closer
    private const int MaxFaultStreak = 3; // this many windows in a row switch it off for the session
    private const float Tolerance = 0.001f; // scroll below this is no input; loop bounds allow this much rounding
    private const float ZoomLogSteps = 2f; // the zoom is logged when it crosses a half metre
    private const float MinRayLength = 1e-4f; // two points closer than this have nothing between them

    private static bool _engaged; // we are driving the camera instead of the game
    private static bool _looking; // right mouse button drag in progress
    private static bool _faulted; // it kept failing (or its patch is missing): stay off for the rest of the session
    private static bool _windowFaulted; // it threw in the window that is open, or was last open
    private static int _faultStreak; // windows in a row in which it threw
    private static bool _hintShown;

    private static Vector3 _lastMouse;
    private static float _yaw; // the last accepted (free) spot
    private static float _pitch;
    private static float _zoom; // metres from the chest's box
    private static string _stoppedBy; // for the log: what the last refused move ran into (null = moving freely)
    private static int _blockMask;
    private static readonly RaycastHit[] Hits = new RaycastHit[16];
    private static readonly Collider[] Overlaps = new Collider[16];
    private static readonly Spot Current = new(); // this frame's chest (one instance: nothing allocated per frame)
    private static readonly FrameInput Frame = new(); // this frame's camera input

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
        _engaged = false;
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
        if (_engaged)
        {
            ModLog.Verbose($"FreeCamera: released to the game camera (armed={IsArmed}, looking={_looking})");
        }

        IsArmed = false;
        _engaged = false;
        _looking = false;
    }

    /// <summary>
    ///     The camera patch could not be applied: never arm (no hint, no captured keys) for the whole session.
    /// </summary>
    internal static void Unavailable()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Verbose($"FreeCamera.Unavailable: faulted={_faulted}, engaged={_engaged}");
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
            if (_engaged)
            {
                ModLog.Verbose($"FreeCamera: F - back to the game camera (yaw {_yaw:0}, zoom {_zoom:0.0})");
            }

            _engaged = false; // hand the camera back to the game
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
                $"(idle: {idle ?? "no"}, engaged {_engaged})");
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
            _engaged = false;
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
    private static void ReadInput(FrameInput input)
    {
        Vector3 mouse = Input.mousePosition;
        Vector3 mouseDelta = mouse - _lastMouse; // in pixels
        _lastMouse = mouse;
        bool overWindow = ChestDecorUI.PointerOverWindow();
        ReleaseFocusOnClick(overWindow);
        bool typing = ChestDecorUI.IsTyping;
        _looking = UpdateLooking(overWindow);
        input.Reset = !typing && Input.GetKeyDown(KeyCode.F);
        input.Look = _looking ? new Vector2(mouseDelta.x, mouseDelta.y) : Vector2.zero;
        input.Keys = typing ? Vector3.zero : ReadKeys();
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
            ChestDecorUI.ReleaseTextFocus();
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
    private static Vector3? Drive(Transform cam, FrameInput input, float max)
    {
        bool engaged = _engaged || (input.Any && Engage(cam, Current, max));
        Vector3? pos = engaged ? Move(input, max) : null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("FreeCamera.Drive", RuleLog.StatusSeconds,
                $"FreeCamera.Drive: returns {pos?.ToString() ?? "null"} (engaged {engaged}, input {input.Any})");
        }

        return pos;
    }

    /// <summary>The move asked for: circle (mouse drag, keys) and zoom, placed where the camera is free.</summary>
    private static Vector3? Move(FrameInput input, float max)
    {
        float mult = input.Fast ? FastMultiplier : 1f;
        float dt = Time.unscaledDeltaTime;
        float sens = ModSettings.FreeCameraLookSpeed.Value;
        float speed = ModSettings.FreeCameraSpeed.Value;
        float degrees = speed * DegreesPerSpeed * mult * dt;

        // A (x = -1) moves the camera to its left around the chest; W (y = +1) goes up and looks down more
        float yaw = _yaw + input.Look.x * sens - input.Keys.x * degrees;
        float pitch = CameraOrbit.ClampPitch(_pitch - input.Look.y * sens + input.Keys.y * degrees);
        float zoom = CameraOrbit.ClampDistance(
            _zoom - (input.Scroll * ZoomStep * mult + input.Keys.z * speed * mult * dt),
            max);
        Vector3? pos = Place(yaw, pitch, zoom, max);
        if (RuleLog.IsOn())
        {
            ModLog.Every("FreeCamera.Move", RuleLog.StatusSeconds,
                $"FreeCamera.Move: returns {pos?.ToString() ?? "null"} for yaw {yaw:0}, pitch {pitch:0}, " +
                $"zoom {zoom:0.0}");
        }

        return pos;
    }

    /// <summary>
    ///     Takes the wanted view only where the camera is free; otherwise the part that is possible (the zoom alone, or
    ///     the circling alone), otherwise it stays (a hard stop).
    /// </summary>
    private static Vector3? Place(float yaw, float pitch, float zoom, float max)
    {
        bool free = Current.TryPlace(yaw, pitch, zoom, out Vector3 pos, out string why);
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
            ModLog.Every("FreeCamera.Place", RuleLog.StatusSeconds,
                $"FreeCamera.Place: returns {placed?.ToString() ?? "null"} (whole move free {free}, why: {why})");
        }

        return placed;
    }

    /// <summary>Only the zoom, or only the circling, of a move that is not possible as a whole.</summary>
    private static Vector3? PlacePart(float yaw, float pitch, float zoom, string why)
    {
        bool turned = !Mathf.Approximately(yaw, _yaw) || !Mathf.Approximately(pitch, _pitch);
        Vector3? placed = null;
        if (!Mathf.Approximately(zoom, _zoom) && Current.TryPlace(_yaw, _pitch, zoom, out Vector3 zoomed, out _))
        {
            Stopped(why);
            Accept(_yaw, _pitch, zoom);
            placed = zoomed;
        }
        else if (turned && Current.TryPlace(yaw, pitch, _zoom, out Vector3 circled, out _))
        {
            Stopped(why);
            Accept(yaw, pitch, _zoom);
            placed = circled;
        }
        else
        {
            // neither part of the move is possible
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("FreeCamera.PlacePart", RuleLog.StatusSeconds,
                $"FreeCamera.PlacePart: returns {placed?.ToString() ?? "null"} (turned {turned})");
        }

        return placed;
    }

    /// <summary>
    ///     The camera stays where it is, or moves to the nearest free spot when something was built / moved into its
    ///     spot. No free spot left: back to the game camera (null).
    /// </summary>
    private static Vector3? Stay(float max, string why)
    {
        float zoom = CameraOrbit.ClampDistance(_zoom, max);
        Vector3? placed = null;
        if (Current.TryPlace(_yaw, _pitch, zoom, out Vector3 here, out string stay))
        {
            Stopped(why);
            _zoom = zoom;
            placed = here;
        }
        else if (FindFreeSpot(Current, _yaw, _pitch, zoom, out Vector3 free))
        {
            placed = free;
        }
        else
        {
            ModLog.Info("FreeCamera: no free spot around the chest any more (" + stay + "), back to the game camera");
            _engaged = false;
        }

        if (RuleLog.IsOn())
        {
            ModLog.Every("FreeCamera.Stay", RuleLog.StatusSeconds,
                $"FreeCamera.Stay: returns {placed?.ToString() ?? "null"} (zoom {zoom:0.0})");
        }

        return placed;
    }

    /// <summary>True when the wanted view differs from the current one (rounding noise ignored).</summary>
    private static bool Moved(float yaw, float pitch, float zoom)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("FreeCamera.Moved", RuleLog.StatusSeconds,
                $"FreeCamera.Moved(yaw={yaw}, pitch={pitch}, zoom={zoom})");
        }

        {
            bool returnedAt207 = !Mathf.Approximately(yaw, _yaw) || !Mathf.Approximately(pitch, _pitch) ||
                                 !Mathf.Approximately(zoom, _zoom);
            if (RuleLog.IsOn())
            {
                ModLog.Every("FreeCamera.Moved:207", RuleLog.StatusSeconds,
                    $"FreeCamera.Moved: returns {returnedAt207} (line 207)");
            }

            return returnedAt207;
        }
    }

    private static void Accept(float yaw, float pitch, float zoom)
    {
        if (!Mathf.Approximately(Mathf.Floor(zoom * ZoomLogSteps), Mathf.Floor(_zoom * ZoomLogSteps)))
        {
            ModLog.Verbose("FreeCamera: zoom " + zoom.ToString("0.0") + " m from the chest");
        }

        _yaw = yaw;
        _pitch = pitch;
        _zoom = zoom;
    }

    /// <summary>The whole asked move was possible: logs once that nothing stops the camera any more.</summary>
    private static void Free()
    {
        if (_stoppedBy == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("FreeCamera.Free:219", RuleLog.StatusSeconds,
                    $"FreeCamera.Free: returns (line 219) - when _stoppedBy == null: _stoppedBy={_stoppedBy}");
            }

            return;
        }

        _stoppedBy = null;
        ModLog.Verbose($"FreeCamera: moving freely again (engaged={_engaged})");
    }

    /// <summary>Logs (once per obstacle) that a move was refused.</summary>
    private static void Stopped(string why)
    {
        if (why == _stoppedBy)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("FreeCamera.Stopped:227", RuleLog.StatusSeconds,
                    $"FreeCamera.Stopped: returns (line 227) - inputs (why={why})");
            }

            return;
        }

        _stoppedBy = why;
        ModLog.Verbose("FreeCamera: stopped - " + why);
    }

    /// <summary>
    ///     Start from the direction the game camera looks at the chest from. Expected outcome: true when a free spot
    ///     was found.
    /// </summary>
    private static bool Engage(Transform cam, Spot spot, float max)
    {
        Vector3 offset = cam.position - spot.Centre;
        float yaw = CameraOrbit.YawOf(offset);
        float pitch = CameraOrbit.PitchOf(offset);
        float zoom =
            CameraOrbit.ClampDistance(CameraOrbit.BoxDistance(spot.Box, spot.Root.InverseTransformPoint(cam.position)),
                max);
        _stoppedBy = null;
        if (!FindFreeSpot(spot, yaw, pitch, zoom, out _))
        {
            ModLog.Info(
                $"FreeCamera: no free spot 1 m or more from the chest (walls / ceiling / floor too close) - the game " +
                $"camera stays (zoom={zoom}, yaw={yaw}, pitch={pitch})");
            ChestDecorUI.Toast(ChestDecorUI.T("chestdecor_toast_no_camera_room"));
            _engaged = false;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("FreeCamera.Engage:245", RuleLog.StatusSeconds,
                        $"FreeCamera.Engage: returns false (line 245) - inputs (cam={cam}, spot={spot}, max={max})");
                }

                return false;
            }
        }

        _engaged = true;
        ModLog.Verbose("FreeCamera: took over (yaw " + _yaw.ToString("0") + ", pitch " + _pitch.ToString("0") + ", " +
                       _zoom.ToString("0.0") + " m from the chest)");
        return true;
    }

    /// <summary>
    ///     The nearest free spot: the given one, else higher up (5 degree steps), else closer (0.5 m steps, never under
    ///     1 m). Expected outcome: true and the spot accepted when one is free.
    /// </summary>
    private static bool FindFreeSpot(Spot spot, float yaw, float pitch, float zoom, out Vector3 pos)
    {
        for (float z = zoom; z >= CameraOrbit.MinDistance - Tolerance; z -= SearchZoomStep)
        {
            for (float p = pitch; p <= CameraOrbit.MaxPitch + Tolerance; p += SearchPitchStep)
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

                _yaw = yaw;
                _pitch = tryPitch;
                _zoom = z;
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("FreeCamera.FindFreeSpot:265", RuleLog.StatusSeconds,
                            $"FreeCamera.FindFreeSpot: returns true (line 265) - inputs (spot={spot}, yaw={yaw}, " +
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
                ModLog.Every("FreeCamera.FindFreeSpot:268", RuleLog.StatusSeconds,
                    $"FreeCamera.FindFreeSpot: returns false (line 268) - inputs (spot={spot}, yaw={yaw}, " +
                    $"pitch={pitch}, zoom={zoom})");
            }

            return false;
        }
    }

    private static int Mask()
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Spot.Mask", RuleLog.StatusSeconds, $"Spot.Mask: cached mask={_blockMask}");
        }

        if (_blockMask == 0)
        {
            _blockMask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain", "vehicle");
        }

        {
            int returnedAt336 = _blockMask;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Spot.Mask:336", RuleLog.StatusSeconds, $"Spot.Mask: returns {returnedAt336} (line 336)");
            }

            return returnedAt336;
        }
    }

    /// <summary>"'wood_floor' (layer piece)": the building piece (or root object) a collider belongs to.</summary>
    private static string Describe(Collider c)
    {
        if (RuleLog.IsOn())
        {
            ModLog.Every("Spot.Describe", RuleLog.StatusSeconds, $"Spot.Describe(c={c})");
        }

        Piece piece = c.GetComponentInParent<Piece>();
        string name = piece != null ? piece.name : c.transform.root.name;
        {
            string returnedAt345 = "'" + name.Replace("(Clone)", "") + "' (layer " +
                                   LayerMask.LayerToName(c.gameObject.layer) + ")";
            if (RuleLog.IsOn())
            {
                ModLog.Every("Spot.Describe:345", RuleLog.StatusSeconds,
                    $"Spot.Describe: returns {returnedAt345} (line 345)");
            }

            return returnedAt345;
        }
    }

    /// <summary>x = circle right (+) / left (-), y = up (+) / down (-), z = zoom in (+) / out (-).</summary>
    private static Vector3 ReadKeys()
    {
        var move = new Vector3(
            Axis(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow),
            Axis(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow),
            Axis(KeyCode.E, KeyCode.None, KeyCode.Q, KeyCode.None));
        if (RuleLog.IsOn())
        {
            ModLog.Every("Spot.ReadKeys:359", RuleLog.StatusSeconds, $"Spot.ReadKeys: returns {move}");
        }

        return move;
    }

    /// <summary>+1 while a plus key is held, -1 while a minus key is held, 0 for both or neither.</summary>
    private static float Axis(KeyCode plus, KeyCode plusAlt, KeyCode minus, KeyCode minusAlt)
    {
        float up = Input.GetKey(plus) || Input.GetKey(plusAlt) ? 1f : 0f;
        float down = Input.GetKey(minus) || Input.GetKey(minusAlt) ? 1f : 0f;
        float axis = up - down;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Spot.Axis", RuleLog.StatusSeconds, $"Spot.Axis: returns {axis} ({plus} / {minus})");
        }

        return axis;
    }

    /// <summary>One frame's camera input.</summary>
    private sealed class FrameInput
    {
        internal bool Fast; // Shift: 3x faster
        internal Vector3 Keys; // see ReadKeys
        internal Vector2 Look; // mouse drag since the last frame, pixels
        internal bool Reset; // F: back to the game camera
        internal float Scroll; // mouse wheel, outside the window

        internal bool Any => Look.sqrMagnitude > 0f || Keys.sqrMagnitude > 0f || Mathf.Abs(Scroll) > Tolerance;
    }

    /// <summary>One frame's chest and the checks for a camera spot around it.</summary>
    private sealed class Spot
    {
        internal Bounds Box { get; private set; } // the chest, in Root's space
        internal Vector3 Centre { get; private set; } // the chest's middle, world
        internal Transform Player { get; private set; }
        internal Transform Root { get; private set; }

        internal void Set(Transform root, Bounds box, Transform player)
        {
            Root = root;
            Box = box;
            Player = player;
            Centre = root.TransformPoint(box.center);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Spot.Set", RuleLog.StatusSeconds, $"Spot.Set(root={root}, box={box}, player={player})");
            }
        }

        /// <summary>
        ///     Where the camera would be for these angles and zoom, and whether it is free there (see the class
        ///     comment). Expected outcome: true exactly when every hard limit holds; `why` names the first one broken.
        /// </summary>
        internal bool TryPlace(float yaw, float pitch, float zoom, out Vector3 pos, out string why)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Spot.TryPlace", RuleLog.StatusSeconds,
                    $"Spot.TryPlace(yaw={yaw}, pitch={pitch}, zoom={zoom})");
            }

            Vector3 dirLocal = Root.InverseTransformDirection(CameraOrbit.Offset(yaw, pitch)).normalized;
            pos = Root.TransformPoint(Box.center + dirLocal * CameraOrbit.ReachFor(Box, dirLocal, zoom));

            ZoneSystem zones = ZoneSystem.instance;
            if (zones != null && zones.GetGroundHeight(pos, out float ground) && pos.y < ground + CameraOrbit.Clearance)
            {
                why = "the terrain (" + (pos.y - ground).ToString("0.00") + " m above it)";
                {
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Spot.TryPlace:300", RuleLog.StatusSeconds,
                            $"Spot.TryPlace: returns false (line 300) - inputs (yaw={yaw}, pitch={pitch}, " +
                            $"zoom={zoom})");
                    }

                    return false;
                }
            }

            why = Blocker(Centre, pos) ?? Blocker(pos, Centre) ?? Crowded(pos);
            {
                bool returnedAt303 = why == null;
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Spot.TryPlace:303", RuleLog.StatusSeconds,
                        $"Spot.TryPlace: returns {returnedAt303} (line 303)");
                }

                return returnedAt303;
            }
        }

        /// <summary>
        ///     The first solid thing between two points (not the chest, not the player), described for the log, or
        ///     null.
        /// </summary>
        private string Blocker(Vector3 from, Vector3 to)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Spot.Blocker", RuleLog.StatusSeconds, $"Spot.Blocker(from={from}, to={to})");
            }

            Vector3 dir = to - from;
            float length = dir.magnitude;
            if (length < MinRayLength)
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Spot.Blocker:312", RuleLog.StatusSeconds,
                        $"Spot.Blocker: returns null (line 312) - inputs (from={from}, to={to})");
                }

                return null;
            }

            int n = Physics.RaycastNonAlloc(from, dir / length, Hits, length + CameraOrbit.Clearance, Mask(),
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Counts(Hits[i].collider))
                {
                    string returnedAt315 = Describe(Hits[i].collider) + " between the camera and the chest";
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Spot.Blocker:315", RuleLog.StatusSeconds,
                            $"Spot.Blocker: returns {returnedAt315} (line 315)");
                    }

                    return returnedAt315;
                }
            }

            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Spot.Blocker:316", RuleLog.StatusSeconds,
                        $"Spot.Blocker: returns null (line 316) - inputs (from={from}, to={to})");
                }

                return null;
            }
        }

        /// <summary>
        ///     Something solid within the clearance radius of the camera spot, described for the log, or null.
        /// </summary>
        private string Crowded(Vector3 pos)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Spot.Crowded", RuleLog.StatusSeconds, $"Spot.Crowded(pos={pos})");
            }

            int n = Physics.OverlapSphereNonAlloc(pos, CameraOrbit.Clearance, Overlaps, Mask(),
                QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Counts(Overlaps[i]))
                {
                    string returnedAt325 = Describe(Overlaps[i]) + " closer than " +
                                           (CameraOrbit.Clearance * 100f).ToString("0") + " cm to the camera";
                    if (RuleLog.IsOn())
                    {
                        ModLog.Every("Spot.Crowded:325", RuleLog.StatusSeconds,
                            $"Spot.Crowded: returns {returnedAt325} (line 325)");
                    }

                    return returnedAt325;
                }
            }

            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("Spot.Crowded:326", RuleLog.StatusSeconds,
                        $"Spot.Crowded: returns null (line 326) - inputs (pos={pos})");
                }

                return null;
            }
        }

        private bool Counts(Collider c)
        {
            bool returnedAt710 = c != null && !c.transform.IsChildOf(Root) && !c.transform.IsChildOf(Player);
            if (RuleLog.IsOn())
            {
                ModLog.Every("Spot.Counts:710", RuleLog.StatusSeconds, $"Spot.Counts: returns {returnedAt710}");
            }

            return returnedAt710;
        }
    }
}
