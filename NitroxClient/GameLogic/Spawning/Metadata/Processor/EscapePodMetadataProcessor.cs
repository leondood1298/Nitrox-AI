using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using NitroxClient.Communication;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class EscapePodMetadataProcessor : EntityMetadataProcessor<EscapePodMetadata>
{
    // For metadata changes outside initial sync we only care about broken -> repaired
    public override void ProcessMetadata(GameObject gameObject, EscapePodMetadata metadata)
    {
        using PacketSuppressor<EntityMetadataUpdate> packetSuppressor = PacketSuppressor<EntityMetadataUpdate>.Suppress();
        if (!gameObject.TryGetComponent(out EscapePod pod))
        {
            Log.Error($"[{nameof(EscapePodMetadataProcessor)}] Could not get the EscapePod component from the provided gameobject.");
            return;
        }

        // Kept for the end of the intro, which damages the pod and radio locally once more (EscapePod.StopIntroCinematic).
        if (pod.TryGetNitroxId(out NitroxId podId))
        {
            Resolve<EscapePodRepairState>().Remember(podId, metadata);
        }

        if (!pod.liveMixin.IsFullHealth() && metadata.PodRepaired)
        {
            pod.liveMixin.health = pod.liveMixin.maxHealth;
            pod.healthScalar = 1;
            pod.damageEffectsShowing = true;
            pod.UpdateDamagedEffects();
            // Not EscapePod.OnRepair: the repairing client triggers the repair goal, which reaches every client
            // While joining or in the intro a repaired state is the stored one, not a remote player's repair
            if (Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted && Resolve<LocalPlayer>().IntroCinematicMode == IntroCinematicMode.COMPLETED)
            {
                pod.fixPanelPowerUp.Play();
            }
        }

        if (!pod.radioSpawner.spawnedObj.TryGetComponent(out Radio radio))
        {
            Log.Error($"[{nameof(EscapePodMetadataProcessor)}] Could not get Radio from EscapePod.");
            return;
        }

        if (!radio.liveMixin.IsFullHealth() && metadata.RadioRepaired)
        {
            radio.liveMixin.AddHealth(radio.liveMixin.maxHealth);
        }
    }

    /// <summary>
    /// Applies repaired state without animations and minimal audio playback
    /// </summary>
    public static void ProcessInitialSyncMetadata(EscapePod pod, Radio radio, EscapePodMetadata metadata)
    {
        if (metadata.PodRepaired)
        {
            pod.liveMixin.health = pod.liveMixin.maxHealth;
            pod.healthScalar = 1;
            pod.damageEffectsShowing = true; // Needs to be set to true for UpdateDamagedEffects() to function
            pod.UpdateDamagedEffects();
            pod.vfxSpawner.SpawnManual(); // Spawn vfx to instantly disable it so no smoke is fading after player has joined
            pod.vfxSpawner.spawnedObj.SetActive(false);
            pod.lightingController.SnapToState(0);
        }
        else
        {
            IntroLifepodDirector introLifepodDirector = pod.GetComponent<IntroLifepodDirector>();
            introLifepodDirector.OnProtoDeserializeObjectTree(null);
            introLifepodDirector.ToggleActiveObjects(false);
            pod.lightingController.SnapToState(2);
        }

        if (metadata.RadioRepaired)
        {
            radio.liveMixin.health = radio.liveMixin.maxHealth;
            if (radio.liveMixin.loopingDamageEffectObj)
            {
                Object.Destroy(radio.liveMixin.loopingDamageEffectObj);
            }
        }
        else
        {
            pod.DamageRadio();
        }
    }
}
