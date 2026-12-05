using System.Collections.Generic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Every update carries the whole Cyclops metadata. The helm controls are the pilot's (or, with nobody at the helm, the
///     simulating player's); health and destruction are the simulating player's.
/// </summary>
internal static class CyclopsMetadataAuthority
{
    public static CyclopsMetadata Merge(CyclopsMetadata? stored, CyclopsMetadata requested, bool senderSimulatesCyclops, bool senderControlsHelm)
    {
        // A wreck stays a wreck: an update sent before the explosion must not bring the Cyclops back
        bool keepsWreck = stored != null && stored.IsDestroyed && !requested.IsDestroyed;
        if (stored == null || (senderSimulatesCyclops && senderControlsHelm && !keepsWreck))
        {
            return requested;
        }
        CyclopsMetadata helm = senderControlsHelm ? requested : stored;
        CyclopsMetadata hull = senderSimulatesCyclops ? requested : stored;
        bool isDestroyed = hull.IsDestroyed || stored.IsDestroyed;
        return new CyclopsMetadata(helm.SilentRunningOn, helm.ShieldOn, helm.SonarOn, helm.EngineOn, helm.EngineMode, hull.Health, isDestroyed);
    }

    public static bool HelmWasRefused(CyclopsMetadata requested, CyclopsMetadata accepted)
    {
        return requested.SilentRunningOn != accepted.SilentRunningOn || requested.ShieldOn != accepted.ShieldOn || requested.SonarOn != accepted.SonarOn ||
               requested.EngineOn != accepted.EngineOn || requested.EngineMode != accepted.EngineMode;
    }

    public static bool IsNewlyDestroyed(CyclopsMetadata? stored, CyclopsMetadata accepted)
    {
        return accepted.IsDestroyed && (stored == null || !stored.IsDestroyed);
    }

    // In the game docked vehicles die with the Cyclops (its OnKill reaches them)
    public static List<VehicleEntity> FindDockedVehicles(Entity cyclops)
    {
        List<VehicleEntity> found = [];
        Stack<Entity> toVisit = new(cyclops.ChildEntities);
        while (toVisit.Count > 0)
        {
            Entity entity = toVisit.Pop();
            if (entity is VehicleEntity vehicle)
            {
                found.Add(vehicle);
                continue;
            }
            foreach (Entity child in entity.ChildEntities)
            {
                toVisit.Push(child);
            }
        }
        return found;
    }
}
