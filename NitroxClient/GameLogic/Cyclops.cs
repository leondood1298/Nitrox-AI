using System;
using System.Collections;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using NitroxClient.Unity.Helper;
using UnityEngine;
using static NitroxClient.GameLogic.Spawning.Metadata.Extractor.CyclopsMetadataExtractor;

namespace NitroxClient.GameLogic
{
    public class Cyclops
    {
        // What a client that does not simulate a Cyclops shows of a hit on its hull
        public enum HitReplay
        {
            NONE,

            // SubRoot.OnTakeDamage: shield flash, leaks, the abandon-ship countdown at zero
            HULL,

            // Also SubFire.OnTakeDamage: the crew's alarms and camera shake, for a player aboard
            HULL_AND_CREW
        }

        private readonly Entities entities;
        private readonly EntityMetadataManager entityMetadataManager;
        private readonly IPacketSender packetSender;
        private readonly SimulationOwnership simulationOwnership;

        public bool IsReplayingHit { get; private set; }

        public Cyclops(IPacketSender packetSender, EntityMetadataManager entityMetadataManager, Entities entities, SimulationOwnership simulationOwnership)
        {
            this.packetSender = packetSender;
            this.entities = entities;
            this.entityMetadataManager = entityMetadataManager;
            this.simulationOwnership = simulationOwnership;
        }

        public static bool IsShieldShockDealtOnlyHere(bool simulatedHere, bool replayingHit) => simulatedHere && !replayingHit;

        /// <summary>
        ///     VoiceNotificationManager.TryPlayNext, run 5 s after a voice, returns without making it ready again when the
        ///     player is not aboard; every voice that is not forced then stays silent for good.
        /// </summary>
        public static bool IsVoiceManagerStuck(bool ready, bool nextVoicePlanned) => !ready && !nextVoicePlanned;

        public static HitReplay GetHitReplay(bool simulatedHere, bool destroyedOrExploding, bool localPlayerAboard)
        {
            if (simulatedHere || destroyedOrExploding)
            {
                return HitReplay.NONE;
            }
            return localPlayerAboard ? HitReplay.HULL_AND_CREW : HitReplay.HULL;
        }

        // The game sets SubRoot.subDestroyed only when it swaps to the wreck's model, seconds after the explosion
        public static bool IsDestroyedOrExploding(SubRoot subRoot)
        {
            if (subRoot.subDestroyed)
            {
                return true;
            }
            CyclopsDestructionEvent destructionEvent = subRoot.GetComponent<CyclopsDestructionEvent>();
            return destructionEvent && destructionEvent.IsInvoking(nameof(CyclopsDestructionEvent.SwapToDamagedModels));
        }

        public void BroadcastHit(NitroxId id, SubRoot subRoot, DamageInfo damageInfo)
        {
            packetSender.Send(new CyclopsDamaged(id, subRoot.live.health, damageInfo.damage, (int)damageInfo.type, damageInfo.position.ToDto()));
        }

        /// <summary>
        ///     Replays the simulating client's hull hit with the health it had then. Breaches and fires come from the simulating client.
        /// </summary>
        public void ReplayHit(CyclopsDamaged packet)
        {
            if (!NitroxEntity.TryGetObjectFrom(packet.Id, out GameObject cyclops) || !cyclops.TryGetComponent(out SubRoot subRoot) || !subRoot.live)
            {
                return;
            }

            HitReplay replay = GetHitReplay(simulationOwnership.HasAnyLockType(packet.Id), IsDestroyedOrExploding(subRoot), Player.main.currentSub == subRoot);
            if (replay == HitReplay.NONE)
            {
                return;
            }

            LiveMixin live = subRoot.live;
            DamageInfo damageInfo = new()
            {
                originalDamage = packet.Damage,
                damage = packet.Damage,
                type = (DamageType)packet.DamageType,
                position = packet.Position.ToUnity()
            };

            // The hull's health itself comes with the Cyclops' metadata, which can arrive before or after this packet
            float health = live.health;
            live.health = packet.Health;
            IsReplayingHit = true;
            try
            {
                if (replay == HitReplay.HULL_AND_CREW)
                {
                    live.NotifyAllAttachedDamageReceivers(damageInfo);
                }
                else
                {
                    subRoot.OnTakeDamage(damageInfo);
                }
            }
            finally
            {
                IsReplayingHit = false;
                live.health = health;
            }
        }

        public void BroadcastMetadataChange(NitroxId id)
        {
            SubRoot subRoot = NitroxEntity.RequireObjectFrom(id).RequireComponent<SubRoot>();
            entities.EntityMetadataChanged(subRoot, id);
        }

        public void BroadcastLaunchDecoy(NitroxId id)
        {
            CyclopsDecoyLaunch packet = new(id);
            packetSender.Send(packet);
        }

        public void BroadcastActivateFireSuppression(NitroxId id)
        {
            CyclopsFireSuppression packet = new(id);
            packetSender.Send(packet);
        }

        // The decoy itself is shown through CyclopsDecoys
        public void LaunchDecoy(NitroxId id)
        {
            if (!NitroxEntity.TryGetObjectFrom(id, out GameObject cyclops))
            {
                return;
            }
            CyclopsDecoyManager decoyManager = cyclops.RequireComponent<CyclopsDecoyManager>();
            using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
            {
                decoyManager.decoyLaunchButton.UpdateText();
                decoyManager.subRoot.voiceNotificationManager.PlayVoiceNotification(decoyManager.subRoot.decoyNotification, false, true);
                decoyManager.subRoot.BroadcastMessage(nameof(CyclopsDecoyManager.UpdateTotalDecoys), decoyManager.decoyCount, SendMessageOptions.DontRequireReceiver);
                // The helm's buttons are inactive unless the local player is at the helm: their Start, which takes the
                // cooldown from the Cyclops, may not have run
                CyclopsDecoyLaunchButton decoyLaunchButton = cyclops.RequireComponentInChildren<CyclopsDecoyLaunchButton>(true);
                decoyLaunchButton.cooldown = decoyManager.subRoot.decoyCD;
                decoyLaunchButton.StartCooldown();
            }
        }

        public void StartFireSuppression(NitroxId id)
        {
            GameObject cyclops = NitroxEntity.RequireObjectFrom(id);
            // The helm's buttons are inactive unless the local player is at the helm
            CyclopsFireSuppressionSystemButton fireSuppButton = cyclops.RequireComponentInChildren<CyclopsFireSuppressionSystemButton>(true);
            using (PacketSuppressor<CyclopsFireSuppression>.Suppress())
            {
                // Infos from SubFire.StartSystem
                fireSuppButton.subFire.StartCoroutine(StartFireSuppressionSystem(fireSuppButton.subFire));
                // As for the decoy button: its Start may not have run here
                fireSuppButton.cooldown = fireSuppButton.subRoot.fireSuppressionCD;
                fireSuppButton.StartCooldown();
            }
        }

        // CyclopsExternalDamageManager.CreatePoint picks the effect at random; the point's index gives every client the same one
        public static int GetDamagePointEffectIndex(int damagePointIndex, int effectCount) => damagePointIndex % effectCount;

        public static GameObject GetDamagePointEffect(CyclopsExternalDamageManager damageManager, CyclopsDamagePoint damagePoint)
        {
            int index = Array.IndexOf(damageManager.damagePoints, damagePoint);
            if (index == -1 || damageManager.fxPrefabs.Length == 0)
            {
                return null;
            }
            return damageManager.fxPrefabs[GetDamagePointEffectIndex(index, damageManager.fxPrefabs.Length)];
        }

        public void OnCreateDamagePoint(SubRoot subRoot, CyclopsDamagePoint damagePoint, int damagePointIndex)
        {
            if (!subRoot.TryGetIdOrWarn(out NitroxId subId))
            {
                return;
            }

            LiveMixin subHealth = subRoot.gameObject.RequireComponent<LiveMixin>();
            if (subHealth.health <= 0)
            {
                return;
            }

            NitroxId id = NitroxEntity.GenerateNewId(damagePoint.gameObject);
            Optional<EntityMetadata> metadata = entityMetadataManager.Extract(damagePoint);
            CyclopsDamagePointEntity entity = new(damagePointIndex, id, metadata.OrNull(), subId);

            EntitySpawnedByClient packet = new(entity);
            packetSender.Send(packet);
        }

        public void OnDamagePointRepaired(CyclopsDamagePoint damagePoint)
        {
            if (!damagePoint.TryGetIdOrWarn(out NitroxId id))
            {
                return;
            }

            // Not NitroxEntity.RemoveFrom: the closing weld runs in an animation event (Welder.OnToolUseAnim), where its
            // DestroyImmediate is refused. The point keeps the component for its next opening (SetNewId).
            damagePoint.GetComponent<NitroxEntity>().Remove();

            EntityDestroyed packet = new(id);
            packetSender.Send(packet);
        }

        // Remake of the StartSystem Coroutine from original player. Some Methods are not used from the original coroutine
        // For example no temporaryClose as this will be initiated anyway from the originating Player
        // Also the fire extiguishing will not start cause the initial player is already extiguishing the fires. Else this could double/triple/... the extinguishing
        private IEnumerator StartFireSuppressionSystem(SubFire fire)
        {
            fire.subRoot.voiceNotificationManager.PlayVoiceNotification(fire.subRoot.fireSupressionNotification, false, true);
            yield return Yielders.WaitFor3Seconds;
            fire.fireSuppressionActive = true;
            fire.subRoot.fireSuppressionState = true;
            fire.subRoot.BroadcastMessage(nameof(SubFloodAlarm.NewAlarmState), null, SendMessageOptions.DontRequireReceiver);
            fire.Invoke(nameof(SubFire.CancelFireSuppression), fire.fireSuppressionSystemDuration);
            float doorCloseDuration = 30f;
            fire.gameObject.BroadcastMessage(nameof(Openable.TemporaryLock), doorCloseDuration, SendMessageOptions.DontRequireReceiver);
        }
    }
}
