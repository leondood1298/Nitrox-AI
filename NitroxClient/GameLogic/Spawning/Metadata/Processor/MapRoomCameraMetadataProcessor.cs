using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

/// <summary>
///     Services are looked up when needed: processors outlive the session-scoped services they hand the state to.
/// </summary>
public class MapRoomCameraMetadataProcessor : EntityMetadataProcessor<MapRoomCameraMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, MapRoomCameraMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out MapRoomCamera camera) || !gameObject.TryGetNitroxId(out NitroxId cameraId))
        {
            Log.Warn($"[{nameof(MapRoomCameraMetadataProcessor)}] {gameObject.name} has camera state but is no camera with an id");
            return;
        }

        // Before MapRoomCamera.Start, which numbers a camera without one by the local list
        if (metadata.CameraNumber > 0 && MapRoomCameraStates.SetCameraNumber(camera, metadata.CameraNumber))
        {
            Resolve<MapRoomCameraPreviews>().ShowPending();
        }
        Resolve<MapRoomCameraDocks>().ApplyDockingIndex(camera, metadata.DockingIndex);
        Resolve<MapRoomCameraStates>().Apply(camera, cameraId, metadata);
        Resolve<MapRoomCameras>().CameraSpawned(cameraId);
        Resolve<MapRoomCameraPreviews>().ShowPending();
    }
}
