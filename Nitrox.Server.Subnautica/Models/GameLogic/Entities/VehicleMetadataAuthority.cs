using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     Any player may rename or recolour a vehicle (with a higher NameVersion); health, the facility flag and the lights come
///     only from the simulating player.
/// </summary>
internal static class VehicleMetadataAuthority
{
    public static VehicleMetadata Merge(VehicleMetadata? stored, VehicleMetadata requested, bool senderSimulatesVehicle)
    {
        if (stored == null || stored.GetType() != requested.GetType())
        {
            return requested;
        }

        // From another player an equal version is a rename that crossed another one; the later wins
        bool takesName = requested.NameVersion > stored.NameVersion || (requested.NameVersion == stored.NameVersion && !senderSimulatesVehicle);
        VehicleMetadata nameSource = takesName ? requested : stored;
        VehicleMetadata stateSource = senderSimulatesVehicle ? requested : stored;

        if (takesName && senderSimulatesVehicle)
        {
            return requested;
        }

        return requested switch
        {
            SeamothMetadata => new SeamothMetadata(((SeamothMetadata)stateSource).LightsOn, stateSource.Health, stateSource.InPrecursor, nameSource.Name, nameSource.Colors, nameSource.NameVersion, stateSource.LastHitType),
            ExosuitMetadata => new ExosuitMetadata(stateSource.Health, stateSource.InPrecursor, nameSource.Name, nameSource.Colors, nameSource.NameVersion, stateSource.LastHitType),
            _ => requested
        };
    }
}
