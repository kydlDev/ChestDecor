// ChestDecoratorRendererInfo.cs - class ChestDecoratorRendererInfo

using UnityEngine;

namespace ChestDecor;

internal sealed class ChestDecoratorRendererInfo
{
    public string[] Keys; // null entry => not tintable
    public Material[] Original;
    public Renderer Renderer;
}
