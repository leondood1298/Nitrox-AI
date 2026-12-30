using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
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
        Optional<GameObject> entity = NitroxEntity.GetObjectFrom(packet.Id);

        if (!entity.HasValue)
        {
            // In some cases, the affected entity may be pending spawning or out of range.
            // we only require the parent (in this case, the visible entity is undergoing
            // some change that must be shown, and if not is an error).
            // A pending one is spawned at its new parent, e.g. a camera which docks the moment it is dropped.
            Entity? pendingEntity = entities.EntitiesToSpawn.Find(pending => pending.Id.Equals(packet.Id));
            if (pendingEntity != null)
            {
                pendingEntity.ParentId = packet.NewParentId;
            }
            return Task.CompletedTask;
        }

        if (packet.NewParentId == null)
        {
            using (PacketSuppressor<EntityReparented>.Suppress())
            {
                RemoveFromParent(entity.Value);
            }
            return Task.CompletedTask;
        }

        if (!NitroxEntity.TryGetObjectFrom(packet.NewParentId, out GameObject newParent))
        {
            Log.Warn($"[{nameof(EntityReparentedProcessor)}] New parent {packet.NewParentId} of {packet.Id} is not loaded here");
            return Task.CompletedTask;
        }

        if (entity.Value.TryGetComponent(out Pickupable pickupable))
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
            Type entityType = entities.RequireEntityType(packet.Id);

            // Move this to a resolver if there ends up being a lot of custom reparenting logic
            // The dock comes first because a camera remains known as an InventoryItemEntity to the player who last carried it
            if (newParent.TryGetComponent(out MapRoomCameraDocking dockingPoint))
            {
                EntityPositionBroadcaster.Instance.RemoveEntityMovementControl(entity.Value, packet.Id);
                dockingPoint.DockCamera(entity.Value.RequireComponent<MapRoomCamera>());
            }
            else if (entityType == typeof(InventoryItemEntity))
            {
                InventoryItemReparented(entity.Value, newParent);
            }
            else
            {
                PerformDefaultReparenting(entity.Value, newParent);
            }
        }
        return Task.CompletedTask;
    }

    private void InventoryItemReparented(GameObject entity, GameObject newParent)
    {
        Optional<ItemsContainer> opContainer = InventoryContainerHelper.TryGetContainerByOwner(newParent);

        if (!opContainer.HasValue)
        {
            Log.Error($"Could not find container field on GameObject {newParent.GetFullHierarchyPath()}");
            return;
        }

        Pickupable pickupable = entity.RequireComponent<Pickupable>();

        ItemsContainer container = opContainer.Value;
        // A packet replayed after the loading screen may describe a move the snapshot already has
        if (IsAlreadyIn(pickupable.inventoryItem?.container, container))
        {
            return;
        }
        container.UnsafeAdd(new InventoryItem(pickupable));
    }

    internal static bool IsAlreadyIn(IItemsContainer? currentContainer, IItemsContainer newContainer) => currentContainer != null && ReferenceEquals(currentContainer, newContainer);

    private void RemoveFromParent(GameObject entity)
    {
        if (!entity.TryGetComponent(out MapRoomCamera camera))
        {
            Log.Error($"[{nameof(EntityReparentedProcessor)}] {entity.GetFullHierarchyPath()} can't be removed from its parent");
            return;
        }

        if (camera.dockingPoint)
        {
            camera.dockingPoint.UndockCamera();
        }
    }

    private void PerformDefaultReparenting(GameObject entity, GameObject newParent)
    {
        entity.transform.SetParent(newParent.transform, false);
    }
}
