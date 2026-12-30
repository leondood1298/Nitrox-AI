using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class MapRoomCameraMetadataProcessor(LiveMixinManager liveMixinManager) : EntityMetadataProcessor<MapRoomCameraMetadata>
{
    private readonly LiveMixinManager liveMixinManager = liveMixinManager;

    public override void ProcessMetadata(GameObject gameObject, MapRoomCameraMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out MapRoomCamera camera))
        {
            Log.Warn($"[{nameof(MapRoomCameraMetadataProcessor)}] No MapRoomCamera component found on {gameObject.name}");
            return;
        }

        camera.cameraNumber = metadata.CameraNumber;
        // MapRoomCamera.Start applies lightState
        camera.lightState = metadata.LightOn;
        camera.lightsParent.SetActive(metadata.LightOn);
        liveMixinManager.SyncRemoteHealth(camera.liveMixin, metadata.Health);
    }
}
