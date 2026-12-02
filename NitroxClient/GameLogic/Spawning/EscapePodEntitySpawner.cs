using System.Collections;
using Nitrox.Model.DataStructures;
using NitroxClient.Communication;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.GameLogic.Spawning.Abstract;
using NitroxClient.GameLogic.Spawning.Metadata.Processor;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.CinematicController;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning;

public class EscapePodEntitySpawner : SyncEntitySpawner<EscapePodEntity>
{
    /*
     * When creating additional escape pods (multiple users with multiple pods)
     * we want to suppress the escape pod's awake method so it doesn't override
     * EscapePod.main to the new escape pod.
     */
    public static bool SuppressEscapePodAwakeMethod;

    private const float ESCAPE_POD_WAIT_SECONDS = 30;

    private readonly LocalPlayer localPlayer;

    public EscapePodEntitySpawner(LocalPlayer localPlayer)
    {
        this.localPlayer = localPlayer;
    }

    protected override IEnumerator SpawnAsync(EscapePodEntity entity, TaskResult<Optional<GameObject>> result)
    {
        // The game's own Lifepod is the one used, and the entities can come before its scene has woken it
        float giveUpAt = Time.realtimeSinceStartup + ESCAPE_POD_WAIT_SECONDS;
        yield return new WaitUntil(() => EscapePod.main || Time.realtimeSinceStartup > giveUpAt);
        if (!EscapePod.main)
        {
            Log.Error($"[{nameof(EscapePodEntitySpawner)}] The game's Lifepod was still missing after {ESCAPE_POD_WAIT_SECONDS} seconds; Lifepod {entity.Id} is not spawned");
            yield break;
        }
        SpawnSync(entity, result);
    }

    protected override bool SpawnSync(EscapePodEntity entity, TaskResult<Optional<GameObject>> result)
    {
        if (!EscapePod.main)
        {
            return false;
        }

        // Left set by a failed spawn, the flag would keep every later Lifepod, a next session's included, from
        // becoming EscapePod.main
        bool wasSuppressed = SuppressEscapePodAwakeMethod;
        SuppressEscapePodAwakeMethod = true;
        try
        {
            result.Set(Optional.Of(CreateNewEscapePod(entity)));
            return true;
        }
        finally
        {
            SuppressEscapePodAwakeMethod = wasSuppressed;
        }
    }

    protected override bool SpawnsOwnChildren(EscapePodEntity entity) => false;

    private GameObject CreateNewEscapePod(EscapePodEntity escapePodEntity)
    {
        // TODO: When we want to implement multiple escape pods, instantiate the prefab. Backlog task: #1945
        //       This will require some work as instantiating the prefab as-is will not make it visible.
        //GameObject escapePod = Object.Instantiate(EscapePod.main.gameObject);
        GameObject escapePod = EscapePod.main.gameObject;
        EscapePod pod = escapePod.GetComponent<EscapePod>();

        Object.DestroyImmediate(escapePod.GetComponent<NitroxEntity>()); // if template has a pre-existing NitroxEntity, remove.
        NitroxEntity.SetNewId(escapePod, escapePodEntity.Id);

        if (escapePod.TryGetComponent(out Rigidbody rigidbody))
        {
            rigidbody.constraints = RigidbodyConstraints.FreezeAll;
        }
        else
        {
            Log.Error("Escape pod did not have a rigid body!");
        }

        pod.anchorPosition = escapePod.transform.position = escapePodEntity.Transform.Position.ToUnity();

        pod.ForceSkyApplier();
        pod.escapePodCinematicControl.StopAll();

        // Player is not new and has completed the intro cinematic. If not EscapePod repair status is handled by the intro cinematic.
        if (escapePodEntity.Metadata is EscapePodMetadata metadata && localPlayer.IntroCinematicMode == IntroCinematicMode.COMPLETED)
        {
            using FMODSoundSuppressor soundSuppressor = FMODSystem.SuppressSubnauticaSounds();
            using PacketSuppressor<EntityMetadataUpdate> packetSuppressor = PacketSuppressor<EntityMetadataUpdate>.Suppress();

            Radio radio = pod.radioSpawner.spawnedObj.GetComponent<Radio>();
            EscapePodMetadataProcessor.ProcessInitialSyncMetadata(pod, radio, metadata);
            // NB: Entities.SpawnBatchAsync (which is the function calling the current spawner)
            // will still apply the metadata another time but we don't care as it's not destructive
        }

        FixStartMethods(escapePod);

        return escapePod;
    }

    /// <summary>
    ///     The pod's Start methods ran while its scene loaded, before Nitrox had set it up, and are not run again: the pod
    ///     is a lightmapped scene prefab, which LightmappedPrefabs.Update deactivates and ActivateLoadedPrefab activates
    ///     right after the scene has loaded. That deactivation also stopped the coroutines those Starts began. So the
    ///     components with patches in Start are called here, and the cells' refill is started again.
    /// </summary>
    private static void FixStartMethods(GameObject escapePod)
    {
        foreach (RegeneratePowerSource regeneratePowerSource in escapePod.GetComponentsInChildren<RegeneratePowerSource>(true))
        {
            EscapePodCellRegeneration.EnsureOn(regeneratePowerSource);
        }


        foreach (FMOD_CustomEmitter customEmitter in escapePod.GetComponentsInChildren<FMOD_CustomEmitter>(true))
        {
            customEmitter.Start();
        }

        foreach (FMOD_StudioEventEmitter studioEventEmitter in escapePod.GetComponentsInChildren<FMOD_StudioEventEmitter>(true))
        {
            studioEventEmitter.Start();
        }

        MultiplayerCinematicReference reference = escapePod.EnsureComponent<MultiplayerCinematicReference>();
        foreach (PlayerCinematicController controller in escapePod.GetComponentsInChildren<PlayerCinematicController>(true))
        {
            reference.AddController(controller);
        }
    }
}
