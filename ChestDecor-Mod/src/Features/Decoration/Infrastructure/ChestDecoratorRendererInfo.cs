// ChestDecoratorRendererInfo.cs - class ChestDecoratorRendererInfo

using UnityEngine;

namespace ChestDecor.Features.Decoration.Infrastructure;

internal sealed class ChestDecoratorRendererInfo
{
    internal string[] Keys; // null entry => not tintable
    internal Material[] Original;
    internal Renderer Renderer;
}
