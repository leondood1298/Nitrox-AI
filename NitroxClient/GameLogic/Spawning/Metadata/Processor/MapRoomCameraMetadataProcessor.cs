using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.FMOD;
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
        if (camera.lightsParent.activeSelf != metadata.LightOn)
        {
            camera.lightsParent.SetActive(metadata.LightOn);
            using (FMODSystem.SuppressSendingSounds())
            {
                FMODUWE.PlayOneShot(metadata.LightOn ? camera.lightOnSound : camera.lightOffSound, camera.transform.position);
            }
        }
        liveMixinManager.SyncRemoteHealth(camera.liveMixin, metadata.Health);
    }
}
