using System;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     The cut state of something sealed (a wreck's door, a sealed supply crate), which several players can cut with laser
///     cutters at the same moment. Each game sends what it cut (see <see cref="Nitrox.Model.Subnautica.Packets.SealedCut" />);
///     here the cuts add up, as two cutters on one door in one game would, and the total decides when it is open.
///     <list type="bullet">
///         <item>The total only grows, up to the amount at which the thing is open.</item>
///         <item>Once open, it stays open: a game that has not heard of the opening yet cannot seal it again.</item>
///     </list>
///     The cut state lives in the metadata of the door or crate it belongs to (one metadata slot per entity).
/// </summary>
internal static class SealedCutAuthority
{
    /// <summary>
    ///     Adds <paramref name="amount" /> to the cut state.
    /// </summary>
    /// <param name="stored">The server's metadata of the entity, if any.</param>
    /// <param name="sent">
    ///     The cutting game's own metadata of it after this cut, used when the server has no cut state stored yet.
    /// </param>
    /// <param name="opened">True if this cut completed the total.</param>
    /// <returns>The new metadata, or null when there is nothing to cut (not sealed metadata, or already open).</returns>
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

    /// <summary>
    ///     A metadata update of a door or crate from a game, which carries that game's cut state: the stored cut state is
    ///     kept where it is further along (more cut, or open).
    /// </summary>
    /// <returns>The update with the cut state merged, or the update itself when either has no cut state.</returns>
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
