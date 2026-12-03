using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.Helper;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Two players who plant at the same moment into one slot, or a large and a small seed over each other: the server
///     keeps the first seed where it was planted and gives the later one the first free slot of its size. It tells the game
///     of the later one (<see cref="PlanterSlotTaken" />), which moves its seed there, or gives it back to its player when
///     the planter is full. The other games get the seed in that slot from the server.
/// </summary>
public class Planters(Items items)
{
    private const float NO_GROWTH = -1f;
    private const float GROWN_MARGIN_SECONDS = 1f;

    private readonly Items items = items;

    public enum SeedMove
    {
        /// <summary>Into the slot the server gave it, which every game uses.</summary>
        TO_SERVER_SLOT,

        /// <summary>Into a free slot this game picks, reported to the server, which decides again.</summary>
        TO_FREE_SLOT_REPORTED,

        /// <summary>Back to its player: the planter is full.</summary>
        GIVE_BACK
    }

    public void SlotTaken(NitroxId plantableId, int slotId, int newSlotId)
    {
        if (!NitroxEntity.TryGetComponentFrom(plantableId, out Plantable plantable) || !plantable.currentPlanter || plantable.GetSlotID() != slotId)
        {
            return;
        }
        Planter planter = plantable.currentPlanter;
        if (!InventoryContainerHelper.TryGetOwnerId(planter.storageContainer.container.tr, out NitroxId planterId))
        {
            return;
        }

        Planter.PlantSlot newSlot = newSlotId >= 0 ? planter.GetSlotByID(newSlotId) : null;
        SeedMove move = MoveOf(newSlotId, newSlot != null && !newSlot.isOccupied);
        if (move == SeedMove.TO_SERVER_SLOT)
        {
            MoveSeed(planter, plantable, slotId, newSlotId);
            return;
        }
        // The seed still holds the slot here, so the planter gives another one
        int freeSlot = move == SeedMove.TO_FREE_SLOT_REPORTED ? planter.GetFreeSlotID(plantable.size == Plantable.PlantSize.Large) : -1;
        if (freeSlot >= 0)
        {
            MoveSeed(planter, plantable, slotId, freeSlot);
            items.MovedIntoInventory(plantable.gameObject, planterId);
            return;
        }

        Pickupable pickupable = plantable.pickupable;
        planter.RemoveItem(plantable);
        if (!Inventory.main.Pickup(pickupable))
        {
            pickupable.Drop(Player.main.transform.position + MainCamera.camera.transform.forward);
        }
        ErrorMessage.AddMessage(Language.main.Get("Nitrox_PlanterFull"));
    }

    /// <summary>
    ///     Where this game puts its seed that lost its slot. The server's slot is free here too unless this game planted
    ///     yet another seed there that the server has not heard of; the server then decides again on this game's choice.
    /// </summary>
    public static SeedMove MoveOf(int newSlotId, bool newSlotFreeHere)
    {
        if (newSlotId == PlanterSlotTaken.PLANTER_FULL)
        {
            return SeedMove.GIVE_BACK;
        }
        return newSlotId >= 0 && newSlotFreeHere ? SeedMove.TO_SERVER_SLOT : SeedMove.TO_FREE_SLOT_REPORTED;
    }

    private static void MoveSeed(Planter planter, Plantable plantable, int fromSlotId, int toSlotId)
    {
        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        {
            // By slot: the seed stays in the planter's container while it changes slot
            planter.RemoveItem(fromSlotId);
            planter.AddItem(plantable, toSlotId);
        }
    }

    /// <summary>
    ///     Whether a seed received from another player can take the slot it was planted in, here. It cannot while this
    ///     game's own seed still holds it: the server kept the other seed there, and this game's seed is about to move.
    /// </summary>
    public static bool CanTakeSlot(bool slotOccupied, bool heldBySameSeed) => !slotOccupied || heldBySameSeed;

    /// <summary>
    ///     Whether the server knows the plant as grown: only a grown plant has fruit or a health to report.
    /// </summary>
    public static bool HasGrown(PlantableMetadata metadata) => metadata.FruitPlantMetadata != null || metadata.Health > 0f;

    /// <summary>
    ///     The growth start this game uses for a plant. A plant grows by the game time passed since it was planted, at the
    ///     speed of this game's fast grow cheat, so a plant that grew under the cheat counts as not grown once the cheat is
    ///     off (the server does not keep it over a restart). It then grew anew in front of the player, with new fruit and
    ///     full health that replaced the server's (the first join of the second live test). In single player a grown plant
    ///     stays grown, so one the server knows as grown starts early enough to be grown now.
    /// </summary>
    public static float TimeStartGrowth(PlantableMetadata metadata, float now, float growthDuration)
    {
        if (!HasGrown(metadata))
        {
            return metadata.TimeStartGrowth;
        }
        // The game spawns the grown plant only at a progress of exactly 1, which rounding must not miss
        float grownBy = now - growthDuration - GROWN_MARGIN_SECONDS;
        return metadata.TimeStartGrowth == NO_GROWTH ? grownBy : Math.Min(metadata.TimeStartGrowth, grownBy);
    }
}
