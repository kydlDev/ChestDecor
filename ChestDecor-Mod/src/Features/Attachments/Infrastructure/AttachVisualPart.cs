// AttachVisualPart.cs - class AttachVisualPart

using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

internal sealed class AttachVisualPart
{
    internal Matrix4x4 Local; // relative to the prefab root
    internal Material[] Materials;
    internal Mesh Mesh;
}
