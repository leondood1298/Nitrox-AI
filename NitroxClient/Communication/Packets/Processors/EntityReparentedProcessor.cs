using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Helper;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class EntityReparentedProcessor(Entities entities) : IClientPacketProcessor<EntityReparented>
{
    private readonly Entities entities = entities;

    public Task Process(ClientProcessorContext context, EntityReparented packet)
    {
        if (!NitroxEntity.TryGetObjectFrom(packet.Id, out GameObject gameObject))
        {
            // In some cases, the affected entity may be pending spawning or out of range.
            // we only require the parent (in this case, the visible entity is undergoing
            // some change that must be shown, and if not is an error).
            return Task.CompletedTask;
        }

        if (!NitroxEntity.TryGetObjectFrom(packet.NewParentId, out GameObject newParent))
        {
            Log.Warn($"[{nameof(EntityReparentedProcessor)}] New parent {packet.NewParentId} of {packet.Id} is not loaded here");
            return Task.CompletedTask;
        }

        bool isPickupable = gameObject.TryGetComponent(out Pickupable pickupable);
        if (isPickupable)
        {
            WaterParkItem waterParkItem = pickupable.GetComponent<WaterParkItem>();
            // If the entity is being parented to a WaterPark
            if (newParent.TryGetComponent(out WaterPark waterPark))
            {
                // If the entity is already in a WaterPark
                if (waterParkItem.currentWaterPark)
                {
                    waterParkItem.SetWaterPark(waterPark);
                    return Task.CompletedTask;
                }
                pickupable.SetVisible(false);
                pickupable.Activate(false);
                waterPark.AddItem(pickupable);
                // The reparenting is automatic here so we don't need to continue
                return Task.CompletedTask;
            }
            // If the entity was parented to a WaterPark but is picked up by someone
            if (waterParkItem)
            {
                pickupable.Deactivate();
                waterParkItem.SetWaterPark(null);
            }
        }

        if (!entities.IsKnownEntity(packet.Id))
        {
            // Usually being spawned again (its old object is not destroyed yet): the new one is spawned where the server has it
            Log.Warn($"[{nameof(EntityReparentedProcessor)}] {packet.Id} is not known as spawned here (respawning?); its move to {packet.NewParentId} is left to the spawn");
            return Task.CompletedTask;
        }

        using (PacketSuppressor<EntityReparented>.Suppress())
        {
            if (isPickupable && InventoryContainerHelper.TryGetContainerByOwner(newParent) is { HasValue: true, Value: ItemsContainer container })
            {
                // A packet replayed after the loading screen may describe a move the snapshot already has
                if (!IsAlreadyIn(pickupable.inventoryItem?.container, container))
                {
                    container.UnsafeAdd(new InventoryItem(pickupable));
                }
            }
            else
            {
                gameObject.transform.SetParent(newParent.transform, false);
            }
        }
        return Task.CompletedTask;
    }

    internal static bool IsAlreadyIn(IItemsContainer? currentContainer, IItemsContainer newContainer) => currentContainer != null && ReferenceEquals(currentContainer, newContainer);
}
