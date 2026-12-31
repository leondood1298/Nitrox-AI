using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

// Scanner rooms used to be saved without docks, with the docked cameras directly in the room, and cameras without a battery
internal static class MapRoomParts
{
    // Called once the saved world is in the entity registry and before any player can connect
    public static void RepairAfterLoad(EntityRegistry entityRegistry)
    {
        int lastCameraNumber = entityRegistry.GetAllEntities().Select(entity => (entity.Metadata as MapRoomCameraMetadata)?.CameraNumber ?? 0).DefaultIfEmpty().Max();
        foreach (MapRoomEntity mapRoom in entityRegistry.GetEntities<MapRoomEntity>())
        {
            if (mapRoom.ChildEntities.OfType<PathBasedChildEntity>().Any(part => part.Path.StartsWith("dockingPoint", StringComparison.Ordinal)))
            {
                continue;
            }

            int dockedCameras = mapRoom.ChildEntities.OfType<GlobalRootEntity>().Count();
            foreach (Entity oldPart in mapRoom.ChildEntities.Where(child => child is GlobalRootEntity or PathBasedChildEntity).ToList())
            {
                entityRegistry.RemoveEntity(oldPart.Id);
            }
            List<Entity> parts = MapRoomEntity.CreateDefaultChildren(mapRoom.Id, lastCameraNumber);
            // The cameras which were not docked are still in the world or in an inventory
            foreach (Entity emptyDock in parts.Skip(dockedCameras))
            {
                emptyDock.ChildEntities.Clear();
            }
            parts.ForEach(entityRegistry.AddOrUpdate);
            lastCameraNumber += dockedCameras;
        }

        foreach (Entity camera in entityRegistry.GetAllEntities().Where(entity => entity.TechType?.Name == "MapRoomCamera" && !entity.ChildEntities.OfType<InstalledBatteryEntity>().Any()))
        {
            entityRegistry.AddOrUpdate(new InstalledBatteryEntity(0, new NitroxId(), new NitroxTechType("Battery"), null, camera.Id, []));
        }
    }
}
