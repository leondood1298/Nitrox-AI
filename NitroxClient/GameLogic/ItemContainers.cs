using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Helper;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class ItemContainers
{
    private readonly IPacketSender packetSender;
    private readonly EntityMetadataManager entityMetadataManager;
    private readonly Items items;
    private readonly Entities entities;
    private readonly Trashcans trashcans;
    private readonly RecreatedInventoryItems recreatedItems = new();

    public ItemContainers(IPacketSender packetSender, EntityMetadataManager entityMetadataManager, Items items, Entities entities, Trashcans trashcans)
    {
        this.packetSender = packetSender;
        this.entityMetadataManager = entityMetadataManager;
        this.items = items;
        this.entities = entities;
        this.trashcans = trashcans;
    }

    public void BroadcastItemAdd(Pickupable pickupable, Transform containerTransform, ItemsContainer container)
    {
        // We don't want to broadcast that event if it's from another player's inventory
        if (containerTransform.GetComponentInParent<RemotePlayerIdentifier>(true))
        {
            return;
        }

        if (!InventoryContainerHelper.TryGetOwnerId(containerTransform, out NitroxId ownerId))
        {
            // Error logging is done in the try function
            return;
        }

        // For planters, we'll always forcefully recreate the entity to ensure there's no desync
        if (container.containerType == ItemsContainerType.LandPlants || container.containerType == ItemsContainerType.WaterPlants)
        {
            items.MovedIntoInventory(pickupable.gameObject, ownerId);
            return;
        }

        if (!pickupable.TryGetIdOrWarn(out NitroxId itemId))
        {
            return;
        }

        // Calls from Inventory.Pickup etc. are managed by Items.PickedUp
        if (items.PickingUpCount > 0)
        {
            return;
        }

        if (containerTransform.GetComponentInParent<Trashcan>(true))
        {
            trashcans.ItemPutIn(itemId);
        }

        // If the entity existed but was deleted (for example by module remove), fall back to respawning. An item known as
        // something else than an inventory item (a power cell taken out of a slot, an item shot into a locker by a
        // propulsion cannon) is respawned too: moved as it was, it would keep its old kind on the server, and the others
        // would leave it in its slot or in the world.
        if (!entities.IsKnownEntity(itemId) || entities.RequireEntityType(itemId) != typeof(InventoryItemEntity))
        {
            items.MovedIntoInventory(pickupable.gameObject, ownerId);
            return;
        }

        if (recreatedItems.TakeArrival(itemId, ownerId))
        {
            return;
        }

        if (packetSender.Send(new EntityReparented(itemId, ownerId)))
        {
            Log.Debug($"Sent: Added item ({itemId}) of type {pickupable.GetTechType()} to container {containerTransform.gameObject.GetFullHierarchyPath()}");
        }
    }

    public void AddItem(GameObject item, NitroxId containerId)
    {
        Optional<GameObject> owner = NitroxEntity.GetObjectFrom(containerId);
        if (!owner.HasValue)
        {
            Log.Error($"Unable to find inventory container with id {containerId} for {item.name}");
            return;
        }
        Optional<ItemsContainer> opContainer = InventoryContainerHelper.TryGetContainerByOwner(owner.Value);
        if (!opContainer.HasValue)
        {
            Log.Error($"Could not find container field on GameObject {owner.Value.GetFullHierarchyPath()}");
            return;
        }

        ItemsContainer container = opContainer.Value;
        Pickupable pickupable = item.RequireComponent<Pickupable>();

        using (PacketSuppressor<EntityReparented>.Suppress())
        {
            container.UnsafeAdd(new InventoryItem(pickupable));
            Log.Debug($"Received: Added item {pickupable.GetTechType()} to container {owner.Value.GetFullHierarchyPath()}");
        }
    }

    public void BroadcastBatteryAdd(GameObject battery, EnergyMixin energyMixin, TechType techType)
    {
        if (!battery.TryGetIdOrWarn(out NitroxId id))
        {
            return;
        }

        NitroxEntity parent = energyMixin.gameObject.FindAncestor<NitroxEntity>();
        if (!parent)
        {
            Log.Warn($"Battery entity {id} is not attached to an entity");
            return;
        }

        EnergyMixin[] components = parent.gameObject.GetAllComponentsInChildren<EnergyMixin>();
        int componentIndex = 0;
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i] == energyMixin)
            {
                componentIndex = i;
                break;
            }
        }

        Optional<EntityMetadata> metadata = entityMetadataManager.Extract(battery);

        InstalledBatteryEntity installedBattery = new(componentIndex, id, techType.ToDto(), metadata.OrNull(), parent.Id, []);
        entities.MarkAsSpawned(installedBattery);

        EntitySpawnedByClient spawnedPacket = new(installedBattery);
        packetSender.Send(spawnedPacket);
    }

    /// <summary>
    ///     Called after a battery or power cell left the slot of a tool or vehicle in this game. The player took it: it goes
    ///     to this player's inventory, and the others take it out of the slot. Said before anything is put into the slot
    ///     instead, so that the server does not find the slot taken.
    /// </summary>
    public void BatteryRemoved(EnergyMixin energyMixin, InventoryItem item)
    {
        NitroxEntity parent = energyMixin.gameObject.FindAncestor<NitroxEntity>();
        if (parent)
        {
            BatteryChildEntityHelper.ForgetPendingInstalledBattery(energyMixin, parent.Id);
        }

        Pickupable battery = item?.item;
        // A battery destroyed with its tool, or one removed because the server said so, was not taken by this player
        if (!battery || battery.isDestroyed || PacketSuppressor<EntitySpawnedByClient>.IsSuppressed || !Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted)
        {
            return;
        }
        if (!battery.TryGetNitroxId(out NitroxId batteryId) || !entities.IsKnownEntity(batteryId) || !Player.main || !Player.main.TryGetNitroxId(out NitroxId playerId))
        {
            return;
        }
        items.MovedIntoInventory(battery.gameObject, playerId);
        // The game puts it into the inventory next: that is this same move
        recreatedItems.Remember(batteryId, playerId);
    }
}
