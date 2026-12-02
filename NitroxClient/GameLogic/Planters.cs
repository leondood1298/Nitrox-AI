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
///     Two players who plant in the same free slot at the same moment: the server keeps the first seed in it and tells the
///     game of the later one (<see cref="PlanterSlotTaken" />), which moves its seed to the next free slot, or gives it
///     back to its player when the planter is full.
/// </summary>
public class Planters(Items items)
{
    private const float NO_GROWTH = -1f;
    private const float GROWN_MARGIN_SECONDS = 1f;

    private readonly Items items = items;

    public void SlotTaken(NitroxId plantableId, int slotId)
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

        // The seed still holds the slot here, so the planter gives another one
        int freeSlot = planter.GetFreeSlotID(plantable.size == Plantable.PlantSize.Large);
        if (freeSlot >= 0)
        {
            using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
            {
                // By slot: the seed stays in the planter's container while it changes slot
                planter.RemoveItem(slotId);
                planter.AddItem(plantable, freeSlot);
            }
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
