using System.Collections.Generic;
using System.Linq;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class PlayerMetadataProcessor : EntityMetadataProcessor<PlayerMetadata>
{
    private NitroxId? localPlayerId;
    public override void ProcessMetadata(GameObject gameObject, PlayerMetadata metadata)
    {
        if (!gameObject.TryGetIdOrWarn(out NitroxId id))
        {
            return;
        }

        // The local player id should be static, therefor we can cache the id for performance
        if (localPlayerId == null && !Player.main.TryGetIdOrWarn(out localPlayerId))
        {
            return;
        }


        if (id == localPlayerId)
        {
            UpdateForLocalPlayer(metadata);
        }
        else
        {
            UpdateForRemotePlayer(gameObject, metadata);
        }
    }

    private static void UpdateForLocalPlayer(PlayerMetadata metadata)
    {
        ItemsContainer currentItems = Inventory.Get().container;
        Equipment equipment = Inventory.main.equipment;

        // A list of nothing worn can be read back as null
        foreach (PlayerMetadata.EquippedItem equippedItem in metadata.EquippedItems ?? [])
        {
            InventoryItem inventoryItem = currentItems.FirstOrDefault(item => item.item.TryGetNitroxId(out NitroxId id) && equippedItem.Id == id);

            // It is OK if we don't find the item, this could be a rebroadcast and we've already equipped the item.
            if (inventoryItem != null)
            {
                EquipmentSlots.PutOnLocalPlayer(equipment, inventoryItem.item, equippedItem.Slot);
            }
        }
    }

    private static void UpdateForRemotePlayer(GameObject gameObject, PlayerMetadata metadata)
    {
        RemotePlayerIdentifier remotePlayerId = gameObject.RequireComponent<RemotePlayerIdentifier>();

        remotePlayerId.RemotePlayer.UpdateEquipmentVisibility((metadata.EquippedItems ?? []).Select(item => new KeyValuePair<string, TechType>(item.Slot, item.TechType.ToUnity())).ToList());
    }
}
