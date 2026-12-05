using FMOD.Studio;
using Nitrox.Model.GameLogic.FMOD;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
///     Moves a Scanner Room camera a remote player flies; its sounds are played from what the camera does, without
///     packets (as in <see cref="Vehicles.SeamothMovementReplicator" />).
/// </summary>
public class MapRoomCameraMovementReplicator : MovementReplicator
{
    // From MapRoomCamera.HandleInput
    internal const float ENGINE_SOUND_SPEED = 2f;

    private MapRoomCamera mapRoomCamera;
    private float idleSoundRadius;
    private float engineSoundRadius;

    public new void Awake()
    {
        base.Awake();
        mapRoomCamera = GetComponent<MapRoomCamera>();

        FMODWhitelist whitelist = this.Resolve<FMODWhitelist>();
        whitelist.TryGetSoundData(mapRoomCamera.droneIdle.asset.path, out SoundData idleSound);
        idleSoundRadius = idleSound.Radius;
        whitelist.TryGetSoundData(mapRoomCamera.engineSound.asset.path, out SoundData engineSound);
        engineSoundRadius = engineSound.Radius;
        mapRoomCamera.droneIdle.followParent = true;
        mapRoomCamera.engineSound.followParent = true;

        // The game only starts this loop on the controlling client
        mapRoomCamera.droneIdle.Play();
        UpdateSoundVolumes();
    }

    public new void Update()
    {
        Vector3 positionBefore = transform.position;
        base.Update();

        if (EngineRuns(positionBefore, transform.position, Time.deltaTime))
        {
            mapRoomCamera.engineSound.Play();
        }
        else
        {
            mapRoomCamera.engineSound.Stop();
        }
        UpdateSoundVolumes();
    }

    public new void OnDestroy()
    {
        base.OnDestroy();
        if (!mapRoomCamera)
        {
            return;
        }
        // The local player may have taken control in the frame the other player let go; the game's sounds then stay
        if (!mapRoomCamera.active)
        {
            // A fade out would play at the full volume set below
            mapRoomCamera.droneIdle.Stop(STOP_MODE.IMMEDIATE);
            mapRoomCamera.engineSound.Stop(STOP_MODE.IMMEDIATE);
        }
        SetVolume(mapRoomCamera.droneIdle, 1f);
        SetVolume(mapRoomCamera.engineSound, 1f);
    }

    public override void ApplyNewMovementData(MovementData newMovementData)
    {
    }

    // The game asks the rigidbody for its speed, which says nothing on a camera placed where its pilot reports it
    internal static bool EngineRuns(Vector3 positionBefore, Vector3 positionAfter, float seconds) =>
        seconds > 0f && Vector3.Distance(positionBefore, positionAfter) / seconds > ENGINE_SOUND_SPEED;

    private void UpdateSoundVolumes()
    {
        float distanceToPlayer = Vector3.Distance(Player.main.transform.position, transform.position);
        SetVolume(mapRoomCamera.droneIdle, SoundHelper.CalculateVolume(distanceToPlayer, idleSoundRadius, 1f));
        SetVolume(mapRoomCamera.engineSound, SoundHelper.CalculateVolume(distanceToPlayer, engineSoundRadius, 1f));
    }

    private static void SetVolume(FMOD_CustomEmitter emitter, float volume)
    {
        EventInstance sound = emitter.GetEventInstance();
        if (sound.hasHandle())
        {
            sound.setVolume(volume);
        }
    }
}
