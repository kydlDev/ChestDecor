// PlantInfo.cs - one plant or bush that can be attached to a chest: what is shown, and what "planting" it costs

using UnityEngine;

namespace ChestDecor.Features.Attachments.Infrastructure;

/// <summary>One plant or bush that can be attached to a chest: what is shown, and what "planting" it costs.</summary>
internal sealed class PlantInfo
{
    internal int CostAmount;
    internal GameObject CostItem; // the seed or fruit it is planted with, or Wood when it has neither
    internal Sprite Icon;

    internal GameObject
        Object; // the prefab whose model is shown (the grown plant, or the sapling when that has no model)

    internal string SharedName; // translation key (or plain text) of its name
    internal string Source; // where it comes from, for the catalog dump only
}
