// CameraInput.cs - one frame's camera input and the key axes

using ChestDecor.Core;
using KydlCore.Common;
using UnityEngine;

namespace ChestDecor.Features.Camera.Infrastructure;

/// <summary>One frame's camera input.</summary>
internal sealed class CameraInput
{
    internal const float Tolerance = 0.001f; // scroll below this is no input

    internal bool Fast; // Shift: 3x faster
    internal Vector3 Keys; // see ReadKeys
    internal Vector2 Look; // mouse drag since the last frame, pixels
    internal bool Reset; // F: back to the game camera
    internal float Scroll; // mouse wheel, outside the window

    internal bool Any => Look.sqrMagnitude > 0f || Keys.sqrMagnitude > 0f || Mathf.Abs(Scroll) > Tolerance;

    /// <summary>x = circle right (+) / left (-), y = up (+) / down (-), z = zoom in (+) / out (-).</summary>
    internal static Vector3 ReadKeys()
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
}
