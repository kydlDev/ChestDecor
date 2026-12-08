// AttachVisualPart.cs - class AttachVisualPart

using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

internal sealed class AttachVisualPart
{
    public Matrix4x4 Local; // relative to the prefab root
    public Material[] Materials;
    public Mesh Mesh;
}
