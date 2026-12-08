// ContainerAttacher.cs - decides which game containers are chests and gives them a ChestDecorator

using System;
using ChestDecor.Core;
using KydlCore.Common;

namespace ChestDecor.Features.Decoration.Infrastructure;

/// <summary>
///     Decides which game containers are chests (split from ChestDecorator, dependency rule) and adds the
///     ChestDecorator to them. Called from the Container.Awake patch.
/// </summary>
internal static class ContainerAttacher
{
    /// <summary>
    ///     Called from the Container.Awake patch. Only chests: carts, ships (cargo hold), incinerators and cargo crates
    ///     have a Container too, but they are vehicles / machines / loose cargo, not chests. Placement ghosts have no
    ///     valid network view. Whether a chest was built by a player is checked when it is used (CanBeDecorated),
    ///     because the game only stamps the creator on a freshly placed piece after Awake has already run.
    /// </summary>
    internal static void Attach(Container container)
    {
        bool candidate = container != null && container.GetComponent<ChestDecorator>() == null && IsChest(container);
        ZNetView nview = candidate ? container.GetComponentInParent<ZNetView>() : null;
        bool placed = nview != null && nview.IsValid() && container.GetComponentInParent<Piece>() != null;
        if (!placed)
        {
            if (RuleLog.IsOn())
            {
                ModLog.Every("Slot.Attach:skipped", RuleLog.StatusSeconds,
                    $"Slot.Attach: returns, not a placed chest (container={container}, candidate={candidate})");
            }

            return;
        }

        container.gameObject.AddComponent<ChestDecorator>();
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.Attach", RuleLog.StatusSeconds, $"Slot.Attach: decorator added to {container.name}");
        }
    }

    /// <summary>
    ///     False for containers that belong to something that is not a chest (see <see cref="Attach" />).
    /// </summary>
    private static bool IsChest(Container container)
    {
        bool machine = container.GetComponentInParent<Incinerator>() != null;
        bool chest = !IsVehicle(container) && !machine && !IsCargoCrate(container);
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.IsChest", RuleLog.StatusSeconds,
                $"Slot.IsChest: returns {chest} (incinerator {machine}) - container={container}");
        }

        return chest;
    }

    /// <summary>A cart (wagon) or the cargo hold of a boat / raft.</summary>
    private static bool IsVehicle(Container container)
    {
        bool cart = container.m_wagon != null || container.GetComponentInParent<Vagon>() != null;
        bool vehicle = cart || container.GetComponentInParent<Ship>() != null;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.IsVehicle", RuleLog.StatusSeconds,
                $"Slot.IsVehicle: returns {vehicle} (cart {cart}) - container={container}");
        }

        return vehicle;
    }

    /// <summary>A loose cargo crate (its piece or object name contains "cargocrate").</summary>
    private static bool IsCargoCrate(Container container)
    {
        Piece root = container.GetComponentInParent<Piece>();
        string name = root != null ? root.gameObject.name : container.gameObject.name;
        bool crate = name.IndexOf("cargocrate", StringComparison.OrdinalIgnoreCase) >= 0;
        if (RuleLog.IsOn())
        {
            ModLog.Every("Slot.IsCargoCrate", RuleLog.StatusSeconds,
                $"Slot.IsCargoCrate: returns {crate} for '{name}'");
        }

        return crate;
    }
}
