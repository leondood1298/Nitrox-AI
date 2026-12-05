using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

// A Lava Larva must not load attached to a vehicle that is gone
internal static class LavaLarvaAttachments
{
    // Called once the saved world is in the entity registry and before any player can connect
    public static List<Entity> DetachFromMissingVehicles(EntityRegistry entityRegistry)
    {
        List<Entity> detached = [];
        foreach (Entity larva in entityRegistry.GetAllEntities().Where(entity => entity.Metadata is LavaLarvaMetadata { Attached: true }))
        {
            LavaLarvaMetadata state = (LavaLarvaMetadata)larva.Metadata;
            if (state.VehicleId == null || !entityRegistry.TryGetEntityById(state.VehicleId, out Entity _))
            {
                larva.Metadata = state.Detached();
                detached.Add(larva);
            }
        }
        return detached;
    }
}
