using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class EquipmentSlots
{
    private readonly IPacketSender packetSender;
    private readonly Entities entities;
    private readonly EntityMetadataManager entityMetadataManager;

    public EquipmentSlots(IPacketSender packetSender, Entities entities, EntityMetadataManager entityMetadataManager)
    {
        this.packetSender = packetSender;
        this.entities = entities;
        this.entityMetadataManager = entityMetadataManager;
    }

    public void BroadcastEquip(Pickupable pickupable, GameObject owner, string slot)
    {
        if (!owner.TryGetIdOrWarn(out NitroxId ownerId))
        {
            return;
        }
        if (!pickupable.TryGetIdOrWarn(out NitroxId itemId))
        {
            return;
        }

        if (owner.TryGetComponent(out Player player))
        {
            ReportPlayerEquipment(player, ownerId);
        }
        else
        {
            string classId = pickupable.RequireComponent<PrefabIdentifier>().ClassId;
            NitroxTechType techType = pickupable.GetTechType().ToDto();
            EntityMetadata metadata = entityMetadataManager.Extract(pickupable.gameObject).OrNull();

            InstalledModuleEntity moduleEntity = new(slot, classId, itemId, techType, metadata, ownerId, [.. Items.GetStoredItems(pickupable.gameObject, itemId, entityMetadataManager)]);
            entities.MarkAsSpawned(moduleEntity);

            if (packetSender.Send(new EntitySpawnedByClient(moduleEntity, true)))
            {
                Log.Debug($"Sent: Added module {pickupable.GetTechType()} ({itemId}) to equipment {owner.GetFullHierarchyPath()} in slot {slot}");
            }
        }
    }

    public void BroadcastUnequip(Pickupable pickupable, GameObject owner)
    {
        if (!pickupable.TryGetIdOrWarn(out NitroxId itemId))
        {
            return;
        }
        if (!owner.TryGetIdOrWarn(out NitroxId ownerId))
        {
            return;
        }

        bool ownerIsPlayer = owner.TryGetComponent(out Player player);

        // Sync oxygen tank metadata when unequipped
        if (pickupable.TryGetComponent(out Oxygen oxygen) && (!ownerIsPlayer || InRunningGame))
        {
            entities.EntityMetadataChanged(oxygen, itemId);
        }

        if (ownerIsPlayer)
        {
            ReportPlayerEquipment(player, ownerId);
        }
        else
        {
            entities.RemoveEntity(itemId);
            packetSender.Send(new EntityDestroyed(itemId));
        }
    }

    // Not while the player is put together on joining or taken apart on leaving
    internal static bool IsPlayersOwnChange(bool sessionJoined, bool initialSyncCompleted) => sessionJoined && initialSyncCompleted;

    private static bool InRunningGame => IsPlayersOwnChange(Multiplayer.Joined, Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted);

    private void ReportPlayerEquipment(Player player, NitroxId playerId)
    {
        if (!InRunningGame)
        {
            return;
        }
        entities.EntityMetadataChanged(player, playerId);
    }

    public static void PutOnLocalPlayer(Equipment equipment, Pickupable pickupable, string slot)
    {
        // Both PlayerMetadataProcessor and the join's list of worn items put the items on; a second time would first take it off
        if (equipment.equipment.TryGetValue(slot, out InventoryItem worn) && worn != null && worn.item == pickupable)
        {
            return;
        }

        using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
        using (PacketSuppressor<EntitySpawnedByClient>.Suppress())
        {
            InventoryItem inventoryItem = new(pickupable);
            inventoryItem.container = equipment;
            pickupable.Reparent(equipment.tr);

            equipment.equipment[slot] = inventoryItem;
            equipment.UpdateCount(pickupable.GetTechType(), true);
            Equipment.SendEquipmentEvent(pickupable, 0, equipment.owner, slot);
            equipment.NotifyEquip(slot, inventoryItem);
        }
    }
}
