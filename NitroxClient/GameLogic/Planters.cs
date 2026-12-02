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
///     Two seeds planted into one slot at once: the server keeps the first and gives the later one the first free slot of
///     its size (<see cref="PlanterSlotTaken" />), or it goes back to its player when the planter is full.
/// </summary>
public class Planters(Items items)
{
    private const float NO_GROWTH = -1f;
    private const float GROWN_MARGIN_SECONDS = 1f;

    private readonly Items items = items;

    public enum SeedMove
    {
        TO_SERVER_SLOT,

        TO_FREE_SLOT_REPORTED,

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

    // The server's slot is taken here only by another seed of ours it has not heard of; it then decides again on our choice.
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

    // A remote seed waits while our own seed, about to move, still occupies the slot.
    public static bool CanTakeSlot(bool slotOccupied, bool heldBySameSeed) => !slotOccupied || heldBySameSeed;

    // Only a grown plant has fruit or a health to report.
    public static bool HasGrown(PlantableMetadata metadata) => metadata.FruitPlantMetadata != null || metadata.Health > 0f;

    // Growth follows the local fast grow cheat's speed, so a plant grown under it would grow anew once it is off.
    // As in single player, a plant the server knows as grown stays grown.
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
