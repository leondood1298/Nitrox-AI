using System.Collections;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic.Helper;
using NitroxClient.GameLogic.Spawning.Abstract;
using NitroxClient.GameLogic.Spawning.WorldEntities;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning;

public class InstalledModuleEntitySpawner : SyncEntitySpawner<InstalledModuleEntity>
{
    protected override IEnumerator SpawnAsync(InstalledModuleEntity entity, TaskResult<Optional<GameObject>> result)
    {
        if (!CanSpawn(entity, out GameObject parentObject, out Equipment equipment, out string errorLog))
        {
            Log.Info(errorLog);
            result.Set(Optional.Empty);
            yield break;
        }

        TaskResult<GameObject> gameObjectResult = new();
        yield return DefaultWorldEntitySpawner.CreateGameObject(entity.TechType.ToUnity(), entity.ClassId, entity.Id, gameObjectResult);
        GameObject gameObject = gameObjectResult.Get();

        SetupObject(entity, gameObject, parentObject, equipment);

        result.Set(Optional.Of(gameObject));
    }

    protected override bool SpawnSync(InstalledModuleEntity entity, TaskResult<Optional<GameObject>> result)
    {
        if (!DefaultWorldEntitySpawner.TryGetCachedPrefab(out GameObject prefab, entity.TechType.ToUnity(), entity.ClassId))
        {
            return false;
        }
        if (!CanSpawn(entity, out GameObject parentObject, out Equipment equipment, out string errorLog))
        {
            Log.Error(errorLog);
            return true;
        }

        GameObject gameObject = GameObjectExtensions.SpawnFromPrefab(prefab, entity.Id);

        SetupObject(entity, gameObject, parentObject, equipment);

        result.Set(gameObject);
        return true;
    }

    protected override bool SpawnsOwnChildren(InstalledModuleEntity entity) => false;

    private bool CanSpawn(InstalledModuleEntity entity, out GameObject parentObject, out Equipment equipment, out string errorLog)
    {
        if (!NitroxEntity.TryGetObjectFrom(entity.ParentId, out parentObject))
        {
            equipment = null;
            errorLog = $"Unable to find inventory container with id {entity.Id} for {entity}";
            return false;
        }
        // The game considers modules as vehicle equipment.  Get the container and install it into the required slot.
        Optional<Equipment> opEquipment = EquipmentHelper.FindEquipmentComponent(parentObject);
        if (!opEquipment.HasValue)
        {
            equipment = null;
            errorLog = $"Unable to find equipment container inside {parentObject}";
            return false;
        }

        equipment = opEquipment.Value;
        errorLog = null;
        return true;
    }

    private void SetupObject(InstalledModuleEntity entity, GameObject gameObject, GameObject parentObject, Equipment equipment)
    {
        Pickupable pickupable = gameObject.RequireComponent<Pickupable>();
        pickupable.Initialize();

        InventoryItem inventoryItem = new(pickupable)
        {
            container = equipment
        };
        inventoryItem.item.Reparent(equipment.tr);

        // A decoy tube opens its slots only once the Cyclops has run its upgrades (CyclopsDecoyLoadingTube.UnlockDefaultModuleSlots),
        // and destroys what a slot it closes holds (Equipment.RemoveSlot). While the Cyclops is still being made, decoys can
        // arrive before the Decoy Tube Upgrade, so a decoy for a slot not open yet waits for it.
        if (parentObject.GetComponent<CyclopsDecoyLoadingTube>() && !equipment.equipment.ContainsKey(entity.Slot))
        {
            PlaceWhenSlotOpens(entity, gameObject, parentObject, equipment, inventoryItem);
            return;
        }

        Place(entity, gameObject, parentObject, equipment, inventoryItem);
    }

    private static void PlaceWhenSlotOpens(InstalledModuleEntity entity, GameObject gameObject, GameObject parentObject, Equipment equipment, InventoryItem inventoryItem)
    {
        Equipment.OnAddSlot onAddSlot = null;
        onAddSlot = slot =>
        {
            if (slot != entity.Slot)
            {
                return;
            }
            equipment.onAddSlot -= onAddSlot;
            // Launched or removed by another player meanwhile
            if (!gameObject)
            {
                return;
            }
            Place(entity, gameObject, parentObject, equipment, inventoryItem);
        };
        equipment.onAddSlot += onAddSlot;
    }

    private static void Place(InstalledModuleEntity entity, GameObject gameObject, GameObject parentObject, Equipment equipment, InventoryItem inventoryItem)
    {
        Pickupable pickupable = inventoryItem.item;

        // The server gives a slot to one item. Another one still in it here is this game's own that lost the slot (its
        // way back is on its way from the server) or one whose removal this game has not heard of: it is removed so
        // that it is not left behind, out of the slot and out of reach.
        if (equipment.equipment.TryGetValue(entity.Slot, out InventoryItem occupant) && occupant != null && occupant.item && occupant.item.gameObject != gameObject)
        {
            Log.Info($"Slot {entity.Slot} of {parentObject.GetFullHierarchyPath()} still held {occupant.item.GetTechType()}, removed for {pickupable.GetTechType()} ({entity.Id})");
            Entities.DestroyObject(occupant.item.gameObject);
        }

        equipment.equipment[entity.Slot] = inventoryItem;
        SlotSwapGuard.MarkArrived(gameObject);

        equipment.UpdateCount(pickupable.GetTechType(), true);
        Equipment.SendEquipmentEvent(pickupable, 0, parentObject, entity.Slot);
        equipment.NotifyEquip(entity.Slot, inventoryItem);

        Log.Debug($"Received: Added module {pickupable.GetTechType()} ({entity.Id}) to equipment {parentObject.GetFullHierarchyPath()} in slot {entity.Slot}");
    }
}
