// CameraSpot.cs - one frame's chest and the checks for a camera spot around it

using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Camera.Infrastructure;

/// <summary>One frame's chest and the checks for a camera spot around it.</summary>
internal sealed class CameraSpot
{
    private const float MinRayLength = 1e-4f; // two points closer than this have nothing between them
    private static int _blockMask;
    private static readonly RaycastHit[] Hits = new RaycastHit[16];
    private static readonly Collider[] Overlaps = new Collider[16];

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
    ///     Where the camera would be for these angles and zoom, and whether it is free there (see the class comment).
    ///     Expected outcome: true exactly when every hard limit holds; `why` names the first one broken.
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
    ///     The first solid thing between two points (not the chest, not the player), described for the log, or null.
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
}
