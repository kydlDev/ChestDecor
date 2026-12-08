// FreeCamera.cs - an orbit camera that works while the decorate window is open, so the chest and its attachments ...

using System;
using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor;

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
            ChestDecorUI.Toast(
                "Camera: WASD / arrows or right mouse to circle the chest, wheel or E / Q to zoom, F to reset");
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
        if (!IsArmed || cam == null)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("FreeCamera.Apply:112", RuleLog.StatusSeconds,
                    $"FreeCamera.Apply: returns (line 112) - inputs (cam={cam})");
            }

            return;
        }

        Player player = Player.m_localPlayer;
        ChestDecorator decor = ChestDecorUI.Decor;
        if (player == null || decor == null)
        {
            End();
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("FreeCamera.Apply:119", RuleLog.StatusSeconds,
                        $"FreeCamera.Apply: returns (line 119) - inputs (cam={cam})");
                }

                return;
            }
        }

        // Off in the config, or an admin is using the game's own free fly: don't interfere.
        if (!ModSettings.CameraOn || GameCamera.InFreeFly())
        {
            _engaged = false;
            _looking = false;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("FreeCamera.Apply:127", RuleLog.StatusSeconds,
                        $"FreeCamera.Apply: returns (line 127) - inputs (cam={cam})");
                }

                return;
            }
        }

        // Mouse movement since last frame, in pixels.
        Vector3 mouse = Input.mousePosition;
        Vector3 mouseDelta = mouse - _lastMouse;
        _lastMouse = mouse;

        bool overWindow = ChestDecorUI.PointerOverWindow();

        // Clicking out in the world takes the keyboard back from a hex / search box that still has focus, otherwise W /
        // A / S / D would be typed into it instead of moving the camera.
        if (!overWindow && (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1)))
        {
            ChestDecorUI.ReleaseTextFocus();
        }

        bool typing = ChestDecorUI.IsTyping;

        if (!_looking && Input.GetMouseButtonDown(1) && !overWindow)
        {
            _looking = true;
        }

        if (_looking && !Input.GetMouseButton(1))
        {
            _looking = false;
        }

        if (!typing && Input.GetKeyDown(KeyCode.F))
        {
            if (_engaged)
            {
                ModLog.Verbose($"FreeCamera: F - back to the game camera (typing={typing})");
            }

            _engaged = false; // hand the camera back to the game
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("FreeCamera.Apply:151", RuleLog.StatusSeconds,
                        $"FreeCamera.Apply: returns (line 151) - inputs (cam={cam})");
                }

                return;
            }
        }

        Vector2 look = _looking ? new Vector2(mouseDelta.x, mouseDelta.y) : Vector2.zero;
        Vector3 keys = typing ? Vector3.zero : ReadKeys();
        float scroll = overWindow ? 0f : Input.mouseScrollDelta.y;

        var spot = new Spot(decor.ModelRoot, decor.LocalBounds, player.transform);
        float max = ModSettings.FreeCameraMaxDistance.Value;

        if (!_engaged)
        {
            bool anyInput = look.sqrMagnitude > 0f || keys.sqrMagnitude > 0f || Mathf.Abs(scroll) > 0.001f;
            if (!anyInput || !Engage(cam, spot, max))
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("FreeCamera.Apply:164", RuleLog.StatusSeconds,
                        $"FreeCamera.Apply: returns (line 164) - inputs (cam={cam})");
                }

                return;
            }
        }

        bool fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        float dt = Time.unscaledDeltaTime;
        float mult = fast ? FastMultiplier : 1f;

        // --- the move asked for: circle (mouse drag, keys) and zoom
        float yaw = _yaw, pitch = _pitch;
        if (look.sqrMagnitude > 0f)
        {
            float sens = ModSettings.FreeCameraLookSpeed.Value;
            yaw += look.x * sens;
            pitch -= look.y * sens;
        }

        float degrees = ModSettings.FreeCameraSpeed.Value * DegreesPerSpeed * mult * dt;
        yaw -= keys.x * degrees; // A (x = -1) moves the camera to its left around the chest
        pitch += keys.y * degrees; // W (y = +1) goes up and looks down more
        pitch = CameraOrbit.ClampPitch(pitch);
        float zoom =
            CameraOrbit.ClampDistance(
                _zoom - (scroll * ZoomStep * mult + keys.z * ModSettings.FreeCameraSpeed.Value * mult * dt), max);

        // --- take it only where the camera is free; otherwise the part that is possible, otherwise stay (a hard stop)
        Vector3 pos;
        string why;
        if (spot.TryPlace(yaw, pitch, zoom, out pos, out why))
        {
            if (Moved(yaw, pitch, zoom))
            {
                Free();
            }

            Accept(yaw, pitch, zoom);
        }
        else if (!Mathf.Approximately(zoom, _zoom) && spot.TryPlace(_yaw, _pitch, zoom, out pos, out _))
        {
            Stopped(why);
            Accept(_yaw, _pitch, zoom);
        }
        else if ((!Mathf.Approximately(yaw, _yaw) || !Mathf.Approximately(pitch, _pitch)) &&
                 spot.TryPlace(yaw, pitch, _zoom, out pos, out _))
        {
            Stopped(why);
            Accept(yaw, pitch, _zoom);
        }
        else if (spot.TryPlace(_yaw, _pitch, CameraOrbit.ClampDistance(_zoom, max), out pos, out string stay))
        {
            Stopped(why);
            _zoom = CameraOrbit.ClampDistance(_zoom, max);
        }
        else if (!FindFreeSpot(spot, _yaw, _pitch, CameraOrbit.ClampDistance(_zoom, max), out pos))
        {
            // something was built / moved into the camera's spot and there is no free spot left: hand back to the game
            // camera
            ModLog.Info("FreeCamera: no free spot around the chest any more (" + stay + "), back to the game camera");
            _engaged = false;
            {
                if (RuleLog.IsOn())
                {
                    ModLog.Every("FreeCamera.Apply:197", RuleLog.StatusSeconds,
                        $"FreeCamera.Apply: returns (line 197) - inputs (cam={cam})");
                }

                return;
            }
        }

        cam.SetPositionAndRotation(pos, Quaternion.LookRotation(spot.Centre - pos, Vector3.up));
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
        if (!Mathf.Approximately(Mathf.Floor(zoom * 2f), Mathf.Floor(_zoom * 2f)))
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
        for (float z = zoom; z >= CameraOrbit.MinDistance - 0.001f; z -= SearchZoomStep)
        {
            for (float p = pitch; p <= CameraOrbit.MaxPitch + 0.001f; p += SearchPitchStep)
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
        if (RuleLog.IsOn())
        {
            ModLog.Every("Spot.ReadKeys", RuleLog.StatusSeconds,
                $"Spot.ReadKeys: reading the camera keys, W={Input.GetKey(KeyCode.W)}, S={Input.GetKey(KeyCode.S)}");
        }

        Vector3 move = Vector3.zero;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow))
        {
            move.y += 1f;
        }

        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow))
        {
            move.y -= 1f;
        }

        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow))
        {
            move.x += 1f;
        }

        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow))
        {
            move.x -= 1f;
        }

        if (Input.GetKey(KeyCode.E))
        {
            move.z += 1f;
        }

        if (Input.GetKey(KeyCode.Q))
        {
            move.z -= 1f;
        }

        {
            Vector3 returnedAt359 = move;
            if (RuleLog.IsOn())
            {
                ModLog.Every("Spot.ReadKeys:359", RuleLog.StatusSeconds,
                    $"Spot.ReadKeys: returns {returnedAt359} (line 359)");
            }

            return returnedAt359;
        }
    }

    /// <summary>One frame's chest and the checks for a camera spot around it.</summary>
    private readonly struct Spot
    {
        public readonly Transform Root;
        public readonly Bounds Box; // the chest, in Root's space
        public readonly Transform Player;
        public readonly Vector3 Centre; // the chest's middle, world

        public Spot(Transform root, Bounds box, Transform player)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Spot.Spot", RuleLog.StatusSeconds, $"Spot.Spot(root={root}, box={box}, player={player})");
            }

            Root = root;
            Box = box;
            Player = player;
            Centre = root.TransformPoint(box.center);
        }

        /// <summary>
        ///     Where the camera would be for these angles and zoom, and whether it is free there (see the class
        ///     comment). Expected outcome: true exactly when every hard limit holds; `why` names the first one broken.
        /// </summary>
        public bool TryPlace(float yaw, float pitch, float zoom, out Vector3 pos, out string why)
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
            if (length < 1e-4f)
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
