using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Helper;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class Items
{
    private readonly IPacketSender packetSender;
    private readonly Entities entities;
    public static GameObject? PickingUpObject { get; private set; }
    private readonly EntityMetadataManager entityMetadataManager;
    private readonly SimulationOwnership simulationOwnership;
    private readonly MapRoomScans mapRoomScans;
    private readonly ItemSources itemSources;

    /// <summary>
    /// Whether or not <see cref="Inventory.Pickup"/> or a similar method is running (if greater than 0).
    /// It's useful to make the distinction between picking up items and normal item container transfers.
    /// </summary>

    public int PickingUpCount;

    public Items(IPacketSender packetSender, Entities entities, EntityMetadataManager entityMetadataManager, SimulationOwnership simulationOwnership,
        MapRoomScans mapRoomScans, ItemSources itemSources)
    {
        this.mapRoomScans = mapRoomScans;
        this.itemSources = itemSources;
        this.packetSender = packetSender;
        this.entities = entities;
        this.entityMetadataManager = entityMetadataManager;
        this.simulationOwnership = simulationOwnership;
    }

    public void PickedUpByPlayer(GameObject gameObject, TechType techType)
    {
        // Newly created objects are normally placed into the player's inventory.
        // PickedUp was designed for this, but also works when an item is being moved into e.g. a vehicle's storage.
        // Consider making a new packet type if PickedUp is found to be impractical for this case.

        if (!Player.main.TryGetNitroxId(out NitroxId playerId))
        {
            Log.ErrorOnce($"[{nameof(Items)}] Player has no id! Could not set parent of picked up item {gameObject.name}.");
            return;
        }

        PickedUp(gameObject, techType, playerId);
    }

    public void PickedUp(GameObject gameObject, TechType techType, NitroxId containerId)
    {
        PickingUpObject = gameObject;
        Vector3 pickupPosition = gameObject.transform.position;

        // Try catch to avoid blocking PickingUpObject with a non-null value outside the current context
        try
        {
            ItemSource? source = IsNewItem(gameObject) ? itemSources.Take(techType, ItemSourceUse.PICKUP) : null;
            InventoryItemEntity inventoryItemEntity = ConvertToInventoryEntityUntracked(gameObject, containerId);

            if (inventoryItemEntity.TechType.ToUnity() != SyncedTechType(gameObject, techType))
            {
                Log.Warn($"Provided TechType: {techType} is different than the one automatically attributed to the item {inventoryItemEntity.TechType}");
            }
            // Inventory.Pickup secures an item picked up in a base or vehicle right after this
            if (PickingUpCount > 0 && Utils.GetSubRoot())
            {
                inventoryItemEntity.DestroyOnDeath = false;
            }

            PickupItem pickupItem = new(inventoryItemEntity, source);

            if (packetSender.Send(pickupItem))
            {
                mapRoomScans.RemoveResource(inventoryItemEntity.Id, techType, pickupPosition);
                Log.Debug($"Picked up item {inventoryItemEntity}");
            }
        }
        catch (Exception exception)
        {
            Log.Error(exception);
        }
        PickingUpObject = null;
    }

    public void MovedIntoInventory(GameObject gameObject, NitroxId parentId)
    {
        ItemSource? source = IsNewItem(gameObject) ? itemSources.Take(CraftData.GetTechType(gameObject), ItemSourceUse.PICKUP) : null;
        InventoryItemEntity inventoryItemEntity = ConvertToInventoryEntityUntracked(gameObject, parentId);

        if (packetSender.Send(new EntitySpawnedByClient(inventoryItemEntity, true, source: source)))
        {
            Log.Debug($"Recreated item {inventoryItemEntity} (planted or moved out of equipment)");
        }
    }

    /// <summary>
    /// Tracks the object (as dropped) and notifies the server to spawn the item for other players.
    /// </summary>
    public void Dropped(GameObject gameObject, TechType? techType = null)
    {
        techType = SyncedTechType(gameObject, techType ?? CraftData.GetTechType(gameObject));
        // there is a theoretical possibility of a stray remote tracking packet that re-adds the monobehavior, this is purely a safety call.
        RemoveAnyRemoteControl(gameObject);

        // WaterParkCreatures need at least one ManagedUpdate to run so their data is correctly refreshed (isMature and timeNextBreed)
        if (gameObject.TryGetComponent(out WaterParkCreature waterParkCreature))
        {
            waterParkCreature.ManagedUpdate();
        }

        // Before it is given an id: an object with an id is taken for one that is shared, whose own code only its
        // simulating game runs, and this one never gets a simulating game
        PrefabIdentifier prefabIdentifier = gameObject.GetComponent<PrefabIdentifier>();
        if (!prefabIdentifier)
        {
            Log.Error($"[{nameof(Items)}] Cannot sync dropped object '{gameObject.name}': missing PrefabIdentifier");
            return;
        }
        bool isNewItem = IsNewItem(gameObject);
        NitroxId id = NitroxEntity.GetIdOrGenerateNew(gameObject);
        Optional<EntityMetadata> metadata = entityMetadataManager.Extract(gameObject);
        ItemSource? source = isNewItem ? itemSources.Take(techType.Value, ItemSourceUse.DROP) : null;
        string classId = prefabIdentifier.ClassId;
        int level = gameObject.TryGetComponent(out LargeWorldEntity largeWorldEntity) ? (int)largeWorldEntity.cellLevel : 0;

        WorldEntity droppedItem;
        List<Entity> childrenEntities = GetPrefabChildren(gameObject, id, entityMetadataManager).Concat(GetStoredItems(gameObject, id, entityMetadataManager)).ToList();
        // Reflects the tool's actual current battery state (if any); never assumes a default one, since a dropped item always already exists.
        // A Scanner Room camera's battery is not an entity of its own: its energy is synced with the camera itself
        // (see Battery_charge_set_Patch), so it must not be announced as a child here.
        if (!gameObject.GetComponent<MapRoomCamera>())
        {
            BatteryChildEntityHelper.TryPopulateInstalledBattery(gameObject, childrenEntities, id, entityMetadataManager, allowDefaultBattery: false);
        }

        // If the item is dropped in a WaterPark we need to handle it differently
        NitroxId parentId = null;
        if (IsGlobalRootObject(gameObject) || (gameObject.GetComponent<Pickupable>() && TryGetParentWaterParkId(gameObject.transform.parent, out parentId)))
        {
            // We cast it to an entity type that is always seeable by clients
            // therefore, the packet will be redirected to everyone
            droppedItem = new GlobalRootEntity(gameObject.transform.ToLocalDto(), level, classId, true, id, techType.Value.ToDto(), metadata.OrNull(), parentId, childrenEntities);
        }
        else if (gameObject.TryGetComponent(out OxygenPipe oxygenPipe))
        {
            // We can't spawn an OxygenPipe without its parent and root
            // Dropped patch is called in OxygenPipe.PlaceInWorld which is why OxygenPipe.ghostModel is valid
            IPipeConnection parentConnection = OxygenPipe.ghostModel.GetParent();
            if (parentConnection == null || !parentConnection.GetGameObject() ||
                !parentConnection.GetGameObject().TryGetNitroxId(out NitroxId parentPipeId))
            {
                Log.Error($"Couldn't find a valid reference to the OxygenPipe's parent pipe");
                return;
            }
            IPipeConnection rootConnection = parentConnection.GetRoot();
            if (rootConnection == null || !rootConnection.GetGameObject() ||
                !rootConnection.GetGameObject().TryGetNitroxId(out NitroxId rootPipeId))
            {
                Log.Error($"Couldn't find a valid reference to the OxygenPipe's root pipe");
                return;
            }

            // Updating the local pipe's references to replace the UniqueIdentifier's id by their NitroxEntity's id
            oxygenPipe.rootPipeUID = rootPipeId.ToString();
            oxygenPipe.parentPipeUID = parentPipeId.ToString();

            droppedItem = new OxygenPipeEntity(gameObject.transform.ToWorldDto(), level, classId, true, id, techType.Value.ToDto(), metadata.OrNull(), null,
                                              childrenEntities, parentPipeId, rootPipeId, parentConnection.GetAttachPoint().ToDto());
        }
        else
        {
            // Generic case
            droppedItem = new(gameObject.transform.ToWorldDto(), level, classId, false, id, techType.Value.ToDto(), metadata.OrNull(), null, childrenEntities);
        }

        bool changesPosition = SimulationWhitelist.ShouldSimulateEntityMovement(droppedItem);
        simulationOwnership.TakeOwnership(id, SimulationLockType.TRANSIENT, changesPosition);
        if (packetSender.Send(new EntitySpawnedByClient(droppedItem, true, true, source)))
        {
            Log.Debug($"Dropping item: {droppedItem}");
        }

        // Pickupable.Drop leaves the player's smell, which a Stalker that picks the item up befriends (see StalkerFriendships)
        if (gameObject.TryGetComponent(out Smell smell) && Player.mainObject && smell.owner == Player.mainObject && Player.mainObject.TryGetNitroxId(out NitroxId playerId))
        {
            packetSender.Send(new DroppedItemSmell(id, playerId, smell.strength, smell.falloff));
        }
    }

    /// <summary>
    /// Handles objects placed as figures and posters, or LEDLights so that we can spawn them accordingly afterwards.
    /// </summary>
    public void Placed(GameObject gameObject, TechType techType)
    {
        RemoveAnyRemoteControl(gameObject);

        NitroxId id = NitroxEntity.GetIdOrGenerateNew(gameObject);
        Optional<EntityMetadata> metadata = entityMetadataManager.Extract(gameObject);
        string classId = gameObject.GetComponent<PrefabIdentifier>().ClassId;
        int level = gameObject.TryGetComponent(out LargeWorldEntity largeWorldEntity) ? (int)largeWorldEntity.cellLevel : 0;

        List<Entity> childrenEntities = GetPrefabChildren(gameObject, id, entityMetadataManager).ToList();
        // A placed object with a battery keeps it as its installed battery, as a dropped one does
        BatteryChildEntityHelper.TryPopulateInstalledBattery(gameObject, childrenEntities, id, entityMetadataManager, allowDefaultBattery: false);
        WorldEntity placedItem;

        // If the object is dropped in the water, it'll be parented to a CellRoot so we let it as WorldEntity (see Items.Dropped)
        // PlaceTool's object is located under GlobalRoot or under a CellRoot (we differentiate both by giving a different type)
        // Because objects under CellRoots must only spawn when visible while objects under GlobalRoot must be spawned at all times
        switch (gameObject.AliveOrNull())
        {
            case not null when IsGlobalRootObject(gameObject):
                placedItem = new GlobalRootEntity(gameObject.transform.ToWorldDto(), level, classId, true, id, techType.ToDto(), metadata.OrNull(), null, childrenEntities);
                break;
            case not null when Player.main.AliveOrNull()?.GetCurrentSub().AliveOrNull()?.TryGetNitroxId(out NitroxId parentId) == true:
                placedItem = new GlobalRootEntity(gameObject.transform.ToLocalDto(), level, classId, true, id, techType.ToDto(), metadata.OrNull(), parentId, childrenEntities);
                break;
            default:
                // If the object is not under a SubRoot nor in GlobalRoot, it'll be under a CellRoot but we still want to remember its state
                placedItem = new PlacedWorldEntity(gameObject.transform.ToWorldDto(), level, classId, true, id, techType.ToDto(), metadata.OrNull(), null, childrenEntities);
                break;
        }

        if (packetSender.Send(new EntitySpawnedByClient(placedItem, true)))
        {
            Log.Debug($"Placed object: {placedItem}");
        }
    }

    // This function will record any notable children of the dropped item as a PrefabChildEntity.  In this case, a 'notable'
    // child is one that UWE has tagged with a PrefabIdentifier (class id) and has entity metadata that can be extracted.
    // A battery in a tool's battery slot is not one of them: it is the tool's InstalledBatteryEntity (BatteryChildEntityHelper).
    // Recorded here too, the server would keep two children with the battery's id, one of which would not receive the
    // charge and give the tool a stale charge after a rejoin.
    public static IEnumerable<Entity> GetPrefabChildren(GameObject gameObject, NitroxId parentId, EntityMetadataManager entityMetadataManager)
    {
        HashSet<GameObject> installedBatteries = GetInstalledBatteries(gameObject);
        foreach (IGrouping<string, PrefabIdentifier> prefabGroup in gameObject.GetAllComponentsInChildren<PrefabIdentifier>()
                                                                              .Where(prefab => prefab.gameObject != gameObject && !installedBatteries.Contains(prefab.gameObject))
                                                                              .GroupBy(prefab => prefab.classId))
        {
            int indexInGroup = 0;

            foreach (PrefabIdentifier prefab in prefabGroup)
            {
                NitroxId id = NitroxEntity.GetIdOrGenerateNew(prefab.gameObject); // We do this here bc a MetadataExtractor could be requiring the id to increment or so
                Optional<EntityMetadata> metadata = entityMetadataManager.Extract(prefab.gameObject);

                if (metadata.HasValue)
                {
                    if (MapRoomCameraBatteryChildPolicy.IsRedundant(gameObject.GetComponent<MapRoomCamera>(), metadata.Value))
                    {
                        continue;
                    }
                    TechTag techTag = prefab.gameObject.GetComponent<TechTag>();
                    TechType techType = techTag ? techTag.type : TechType.None;

                    yield return new PrefabChildEntity(id, prefab.classId, techType.ToDto(), indexInGroup, metadata.Value, parentId);

                    indexInGroup++;
                }
            }
        }
    }

    /// <summary>
    ///     The batteries sitting in the battery slots of <paramref name="gameObject" /> and its children.
    /// </summary>
    private static HashSet<GameObject> GetInstalledBatteries(GameObject gameObject)
    {
        HashSet<GameObject> batteries = [];
        foreach (EnergyMixin energyMixin in gameObject.GetAllComponentsInChildren<EnergyMixin>())
        {
            InventoryItem storedItem = energyMixin.batterySlot != null ? energyMixin.batterySlot.storedItem : null;
            if (storedItem != null && storedItem.item)
            {
                batteries.Add(storedItem.item.gameObject);
            }
        }
        return batteries;
    }

    /// <summary>
    ///     Called after the game set an item aside for its player until the inventory has room (Inventory.AddPending). The
    ///     server keeps it in the player's inventory meanwhile, so it is not lost if the player leaves first; the game
    ///     picks it up for real once there is room.
    /// </summary>
    public void Pending(Pickupable pickupable)
    {
        if (pickupable && Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted)
        {
            PickedUpByPlayer(pickupable.gameObject, pickupable.GetTechType());
        }
    }

    /// <summary>
    ///     Called after the game secured everything the player carries (entering a base or vehicle): the server keeps it, so
    ///     that the items are safe on death after a rejoin too.
    /// </summary>
    public void InventorySecured()
    {
        if (Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted)
        {
            packetSender.Send(new PlayerItemsSecured());
        }
    }

    /// <summary>
    ///     An item this game just made, which the server does not know yet (a crafted item, a picked fruit, a resource
    ///     of a broken outcrop).
    /// </summary>
    private bool IsNewItem(GameObject gameObject)
    {
        return !gameObject.TryGetNitroxId(out NitroxId id) || !entities.IsKnownEntity(id);
    }

    /// <summary>
    /// Overloads <see cref="ConvertToInventoryItemEntity"/> and removes any tracking on <paramref name="gameObject"/>
    /// </summary>
    private InventoryItemEntity ConvertToInventoryEntityUntracked(GameObject gameObject, NitroxId parentId)
    {
        // Entities that are already known by the server were already spawned before (e.g. dropped and picked back up), so their
        // actual current battery state (which can be empty) must be preserved instead of assuming a freshly filled default battery.
        bool isExistingEntity = gameObject.TryGetNitroxId(out NitroxId existingId) && entities.IsKnownEntity(existingId);
        InventoryItemEntity inventoryItemEntity = ConvertToInventoryItemEntity(gameObject, parentId, entityMetadataManager, !isExistingEntity);

        // Some picked up entities are not known by the server for several reasons.  First it can be picked up via a spawn item command.  Another
        // example is that some obects are not 'real' objects until they are clicked and end up spawning a prefab.  For example, the fire extinguisher
        // in the escape pod (mono: IntroFireExtinguisherHandTarget) or Creepvine seeds (mono: PickupPrefab).  When clicked, these spawn new prefabs
        // directly into the player's inventory.  These will ultimately be registered server side with the above inventoryItemEntity.
        entities.MarkAsSpawned(inventoryItemEntity);

        // We want to remove any remote tracking immediately on pickup as it can cause weird behavior like holding a ghost item still in the world.
        RemoveAnyRemoteControl(gameObject);
        EntityPositionBroadcaster.Instance.StopWatchingEntity(inventoryItemEntity.Id);

        return inventoryItemEntity;
    }

    public static InventoryItemEntity ConvertToInventoryItemEntity(GameObject gameObject, NitroxId parentId, EntityMetadataManager entityMetadataManager, bool allowDefaultBattery = true)
    {
        NitroxId itemId = NitroxEntity.GetIdOrGenerateNew(gameObject); // id may not exist, create if missing
        string classId = gameObject.RequireComponent<PrefabIdentifier>().ClassId;
        TechType techType = SyncedTechType(gameObject, gameObject.RequireComponent<Pickupable>().GetTechType());
        Optional<EntityMetadata> metadata = entityMetadataManager.Extract(gameObject);
        List<Entity> children = GetPrefabChildren(gameObject, itemId, entityMetadataManager).ToList();

        children.AddRange(GetStoredItems(gameObject, itemId, entityMetadataManager));
        InventoryItemEntity inventoryItemEntity = new(itemId, classId, techType.ToDto(), metadata.OrNull(), parentId, children, gameObject.GetComponent<Pickupable>().destroyOnDeath);
        BatteryChildEntityHelper.TryPopulateInstalledBattery(gameObject, inventoryItemEntity.ChildEntities, itemId, entityMetadataManager, allowDefaultBattery);

        return inventoryItemEntity;
    }

    /// <summary>
    ///     The items stored in an item: the torpedoes in a torpedo module or a Prawn Suit torpedo arm (which come with two
    ///     when crafted). They go wherever the item goes; without them, a module put into a vehicle or taken out of it would
    ///     arrive empty on the server, for the other players and after a restart.
    /// </summary>
    public static IEnumerable<Entity> GetStoredItems(GameObject gameObject, NitroxId parentId, EntityMetadataManager entityMetadataManager)
    {
        if (!gameObject.TryGetComponent(out SeamothStorageContainer storage) || storage.container == null)
        {
            yield break;
        }
        foreach (InventoryItem stored in storage.container)
        {
            if (stored?.item && stored.item.GetComponent<PrefabIdentifier>())
            {
                yield return ConvertToInventoryItemEntity(stored.item.gameObject, parentId, entityMetadataManager, false);
            }
        }
    }

    /// <summary>
    /// Some items might be remotely simulated if they were dropped by other players.  We'll want to remove
    /// any remote tracking when we actively handle the item.
    /// </summary>
    private void RemoveAnyRemoteControl(GameObject gameObject)
    {
        UnityEngine.Object.Destroy(gameObject.GetComponent<RemotelyControlled>());
    }

    /// <summary>
    ///     The kind an item is kept as. An egg whose creature the player does not know yet shows as an unknown egg
    ///     (CreatureEgg.Awake overrides its kind locally); kept as such, the entity carried that name for everybody even
    ///     once the creature was known. Every game works out the shown name itself from what its player knows.
    /// </summary>
    public static TechType SyncedTechType(GameObject gameObject, TechType shownTechType)
    {
        return gameObject.TryGetComponent(out CreatureEgg creatureEgg) && creatureEgg.eggType != TechType.None ? creatureEgg.eggType : shownTechType;
    }

    /// <param name="parent">Parent of the GameObject to check</param>
    /// <param name="waterPark">The waterpark, if known for the parent</param>
    public static bool TryGetParentWaterPark(Transform parent, [NotNullWhen(true)] out WaterPark? waterPark)
    {
        // NB: When dropped in a WaterPark, items are placed under WaterPark/items_root/
        // So we need to search two steps higher to find the WaterPark
        if (parent && parent.parent && parent.parent.TryGetComponent(out waterPark))
        {
            return true;
        }

        waterPark = null;
        return false;
    }

    /// <inheritdoc cref="TryGetParentWaterPark" />
    private static bool TryGetParentWaterParkId(Transform parent, out NitroxId? waterParkId)
    {
        if (TryGetParentWaterPark(parent, out WaterPark? waterPark) && waterPark.TryGetNitroxId(out waterParkId))
        {
            return true;
        }

        waterParkId = null;
        return false;
    }

    public static List<InstalledModuleEntity> GetEquipmentModuleEntities(Equipment equipment, NitroxId equipmentId, EntityMetadataManager entityMetadataManager)
    {
        List<InstalledModuleEntity> entities = new();
        foreach (KeyValuePair<string, InventoryItem> itemEntry in equipment.equipment)
        {
            InventoryItem item = itemEntry.Value;
            if (item != null)
            {
                Pickupable pickupable = item.item;
                string classId = pickupable.RequireComponent<PrefabIdentifier>().ClassId;
                NitroxId itemId = NitroxEntity.GetIdOrGenerateNew(pickupable.gameObject);
                Optional<EntityMetadata> metadata = entityMetadataManager.Extract(pickupable.gameObject);
                List<Entity> children = GetPrefabChildren(pickupable.gameObject, itemId, entityMetadataManager).Concat(GetStoredItems(pickupable.gameObject, itemId, entityMetadataManager)).ToList();

                entities.Add(new(itemEntry.Key, classId, itemId, pickupable.GetTechType().ToDto(), metadata.OrNull(), equipmentId, children));
            }
        }
        return entities;
    }

    private static bool IsGlobalRootObject(GameObject gameObject)
    {
        return gameObject.TryGetComponent(out LargeWorldEntity largeWorldEntity) &&
            largeWorldEntity.initialCellLevel == LargeWorldEntity.CellLevel.Global;
    }
}
