// NeutralTextureEntry.cs - multiply the chosen colour by this when applying it, so that the average pixel of the ...

using UnityEngine;

namespace ChestDecor.Features.Colours.Infrastructure;

internal sealed class NeutralTextureEntry
{
    /// <summary>
    ///     Multiply the chosen colour by this when applying it, so that the average pixel of the neutral texture times
    ///     the colour equals the colour the player picked.
    /// </summary>
    public float Gain;

    public Texture2D Texture;
}
