using System;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Each client sends what it cut of a sealed door or crate, so several laser cutters add up. Once open, it stays open.
/// </summary>
internal static class SealedCutAuthority
{
    /// <param name="sent">The cutting client's metadata after this cut, used when the server has no cut state stored yet.</param>
    public static EntityMetadata? AddCut(EntityMetadata? stored, EntityMetadata? sent, float amount, float maxAmount, out bool opened)
    {
        opened = false;
        amount = Math.Max(0f, amount);
        bool fromStored = TryGetCutState(stored, out _, out _);
        EntityMetadata? current = fromStored ? stored : sent;
        if (!TryGetCutState(current, out bool isSealed, out float openedAmount) || !isSealed || maxAmount <= 0f)
        {
            return null;
        }
        if (!fromStored)
        {
            // The sender's state already holds this cut
            openedAmount = Math.Max(0f, openedAmount - amount);
        }
        float total = Math.Min(openedAmount + amount, maxAmount);
        opened = total >= maxAmount;
        return WithCutState(current!, !opened, total);
    }

    // The stored cut state is kept where it is further along (more cut, or open)
    public static EntityMetadata Merge(EntityMetadata? stored, EntityMetadata requested)
    {
        if (!TryGetCutState(stored, out bool storedSealed, out float storedAmount) || !TryGetCutState(requested, out bool requestedSealed, out float requestedAmount) ||
            stored!.GetType() != requested.GetType())
        {
            return requested;
        }
        bool isSealed = storedSealed && requestedSealed;
        float amount = Math.Max(storedAmount, requestedAmount);
        if (isSealed == requestedSealed && amount == requestedAmount)
        {
            return requested;
        }
        return WithCutState(requested, isSealed, amount);
    }

    public static bool TryGetCutState(EntityMetadata? metadata, out bool isSealed, out float openedAmount)
    {
        switch (metadata)
        {
            case StarshipDoorMetadata door:
                isSealed = door.Sealed;
                openedAmount = door.OpenedAmount;
                return true;
            case SupplyCrateMetadata crate:
                isSealed = crate.Sealed;
                openedAmount = crate.OpenedAmount;
                return true;
            case SealedDoorMetadata sealedObject:
                isSealed = sealedObject.Sealed;
                openedAmount = sealedObject.OpenedAmount;
                return true;
            default:
                isSealed = false;
                openedAmount = 0f;
                return false;
        }
    }

    private static EntityMetadata WithCutState(EntityMetadata metadata, bool isSealed, float openedAmount) => metadata switch
    {
        StarshipDoorMetadata door => new StarshipDoorMetadata(door.DoorLocked, door.DoorOpen, isSealed, openedAmount),
        SupplyCrateMetadata crate => new SupplyCrateMetadata(crate.Open, isSealed, openedAmount),
        SealedDoorMetadata => new SealedDoorMetadata(isSealed, openedAmount),
        _ => metadata
    };
}
