// AttachPieceInfo.cs - class AttachPieceInfo

using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

internal sealed class AttachPieceInfo
{
    public bool Furniture; // hammer "Furniture" category, not a container
    public bool Light; // a light source (torch, brazier, lantern, ...), whatever hammer category it is in
    public bool Listed; // the player can build it
    public GameObject Object;
}
