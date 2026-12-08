// AttachPieceInfo.cs - class AttachPieceInfo

using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

internal sealed class AttachPieceInfo
{
    internal bool Furniture; // hammer "Furniture" category, not a container
    internal bool Light; // a light source (torch, brazier, lantern, ...), whatever hammer category it is in
    internal bool Listed; // the player can build it
    internal GameObject Object;
}
