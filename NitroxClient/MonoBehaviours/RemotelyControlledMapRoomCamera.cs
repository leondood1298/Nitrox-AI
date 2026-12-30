using FMOD.Studio;
using Nitrox.Model.DataStructures;
using Nitrox.Model.GameLogic.FMOD;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
/// Plays the sounds of a <see cref="MapRoomCamera"/> while another player controls it.
/// </summary>
public class RemotelyControlledMapRoomCamera : RemotelyControlled
{
    // See MapRoomCamera.HandleInput
    private const float ENGINE_SOUND_SPEED = 2f;

    private SimulationOwnership simulationOwnership;
    private MapRoomCamera mapRoomCamera;
    private float idleSoundRadius;
    private float engineSoundRadius;

    public new void Awake()
    {
        base.Awake();
        simulationOwnership = this.Resolve<SimulationOwnership>();
        mapRoomCamera = GetComponent<MapRoomCamera>();
        this.Resolve<FMODWhitelist>().IsWhitelisted(mapRoomCamera.droneIdle.asset.path, out idleSoundRadius);
        this.Resolve<FMODWhitelist>().IsWhitelisted(mapRoomCamera.engineSound.asset.path, out engineSoundRadius);
        mapRoomCamera.droneIdle.followParent = true;
        mapRoomCamera.engineSound.followParent = true;
    }

    public void Update()
    {
        // The local player just took control, the game takes care of the sounds
        if (mapRoomCamera.active)
        {
            return;
        }
        bool isControlled = this.TryGetNitroxId(out NitroxId id) && simulationOwnership.IsHeldExclusivelyByAnotherPlayer(id);
        UpdateSound(mapRoomCamera.droneIdle, isControlled, idleSoundRadius);
        UpdateSound(mapRoomCamera.engineSound, isControlled && rigidbody.velocity.magnitude > ENGINE_SOUND_SPEED, engineSoundRadius);
    }

    public new void OnDestroy()
    {
        base.OnDestroy();
        if (mapRoomCamera)
        {
            ResetSound(mapRoomCamera.droneIdle);
            ResetSound(mapRoomCamera.engineSound);
        }
    }

    private void UpdateSound(FMOD_CustomLoopingEmitter sound, bool isPlaying, float radius)
    {
        if (!isPlaying)
        {
            sound.Stop();
            return;
        }
        sound.Play();
        float distanceToPlayer = Vector3.Distance(Player.main.transform.position, transform.position);
        sound.GetEventInstance().setVolume(SoundHelper.CalculateVolume(distanceToPlayer, radius, 1f));
    }

    private void ResetSound(FMOD_CustomLoopingEmitter sound)
    {
        if (!mapRoomCamera.active)
        {
            sound.Stop(STOP_MODE.IMMEDIATE);
        }
        sound.GetEventInstance().setVolume(1f);
    }
}
