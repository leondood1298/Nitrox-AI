using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace NitroxClient.GameLogic;

// A camera's energy is part of the camera's own metadata, so its battery is not an entity of its own
internal static class MapRoomCameraBatteryChildPolicy
{
    internal static bool IsRedundant(bool parentIsMapRoomCamera, EntityMetadata? metadata) =>
        parentIsMapRoomCamera && metadata is BatteryMetadata;
}
