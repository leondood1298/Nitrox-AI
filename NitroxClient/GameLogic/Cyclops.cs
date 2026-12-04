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
        /// <summary>What a game that does not simulate a Cyclops shows of a hit on its hull.</summary>
        public enum HitReplay
        {
            /// <summary>Nothing: this game took the hit itself, or the Cyclops is already a wreck here.</summary>
            NONE,

            /// <summary>
            ///     The hull's own reaction (SubRoot.OnTakeDamage): shield flash, leaks, the abandon-ship countdown at zero
            ///     so that the Cyclops explodes here when it does in the simulating player's game. Its voices only play
            ///     aboard, its camera shake only near the hull, as in the game.
            /// </summary>
            HULL,

            /// <summary>
            ///     The hull's reaction and the crew's warnings (SubFire.OnTakeDamage): creature-attack alarm, siren, sound
            ///     and camera shake, or the collision reaction. Interior effects, for a player aboard.
            /// </summary>
            HULL_AND_CREW
        }

        private readonly Entities entities;
        private readonly EntityMetadataManager entityMetadataManager;
        private readonly IPacketSender packetSender;
        private readonly SimulationOwnership simulationOwnership;

        /// <summary>
        ///     True while a hit taken in the simulating player's game is replayed here (see <see cref="ReplayHit" />), so
        ///     that SubRoot.OnTakeDamage runs in a game that does not simulate the Cyclops.
        /// </summary>
        public bool IsReplayingHit { get; private set; }

        public Cyclops(IPacketSender packetSender, EntityMetadataManager entityMetadataManager, Entities entities, SimulationOwnership simulationOwnership)
        {
            this.packetSender = packetSender;
            this.entities = entities;
            this.entityMetadataManager = entityMetadataManager;
            this.simulationOwnership = simulationOwnership;
        }

        /// <summary>
        ///     Whether SubRoot.OnTakeDamage's shock of the shield on the attacker is dealt only by this game: in the simulating game's own
        ///     run. A replayed hit carries no attacker, so the others never shock.
        /// </summary>
        public static bool IsShieldShockDealtOnlyHere(bool simulatedHere, bool replayingHit) => simulatedHere && !replayingHit;

        /// <summary>
        ///     Whether a Cyclops' voice manager (VoiceNotificationManager) is left unable to speak again. After a voice it waits
        ///     (ready false) for TryPlayNext, which the game plans 5 s later; when the player is not aboard at that moment,
        ///     TryPlayNext empties the queue and returns without making it ready again, and no later call plans another one.
        ///     Every voice that is not forced (creature attack, hull damage, hull low, fire) then stays silent in that game for
        ///     good. One player alone rarely leaves within 5 s of a voice; a passenger whose game plays every hit of the
        ///     Cyclops, and who boards and leaves on their own, does: in the re-check the passenger heard none of these while
        ///     the pilot heard them all.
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

        /// <summary>
        ///     True from the moment the Cyclops explodes (<see cref="CyclopsDestructionEvent.DestroyCyclops" />): the game
        ///     sets <see cref="SubRoot.subDestroyed" /> only when it swaps to the wreck's model a few seconds later.
        /// </summary>
        public static bool IsDestroyedOrExploding(SubRoot subRoot)
        {
            if (subRoot.subDestroyed)
            {
                return true;
            }
            CyclopsDestructionEvent destructionEvent = subRoot.GetComponent<CyclopsDestructionEvent>();
            return destructionEvent && destructionEvent.IsInvoking(nameof(CyclopsDestructionEvent.SwapToDamagedModels));
        }

        /// <summary>
        ///     The simulating player's game took a hit on the hull (SubRoot.OnTakeDamage); the others show its consequences.
        /// </summary>
        public void BroadcastHit(NitroxId id, SubRoot subRoot, DamageInfo damageInfo)
        {
            packetSender.Send(new CyclopsDamaged(id, subRoot.live.health, damageInfo.damage, (int)damageInfo.type, damageInfo.position.ToDto()));
        }

        /// <summary>
        ///     Runs here what the game runs on a hit on the hull (LiveMixin.TakeDamage notifies SubRoot and SubFire), with the
        ///     hull's health as it was right after that hit in the simulating player's game. Nothing the hit creates is
        ///     created here: breaches and fires come from the simulating player (their patches refuse them here), and the
        ///     shield's shock needs the attacker, which is not sent.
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

        /// <summary>
        ///     Another player launched a decoy from this Cyclops: the voice line and the button's cooldown. The decoy itself
        ///     is made in that player's game only and shown here as a copy (see <see cref="CyclopsDecoys" />).
        /// </summary>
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
                // The helm's buttons are inactive in the game of every player who is not at the helm: their Start, which
                // takes the cooldown from the Cyclops, may not have run, and a cooldown of 0 let the button back at once
                CyclopsDecoyLaunchButton decoyLaunchButton = cyclops.RequireComponentInChildren<CyclopsDecoyLaunchButton>(true);
                decoyLaunchButton.cooldown = decoyManager.subRoot.decoyCD;
                decoyLaunchButton.StartCooldown();
            }
        }

        public void StartFireSuppression(NitroxId id)
        {
            GameObject cyclops = NitroxEntity.RequireObjectFrom(id);
            // The helm's buttons are inactive in the game of every player who is not at the helm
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

        /// <summary>
        ///     The leak effect of a damage point, which CyclopsExternalDamageManager.CreatePoint picks at random: taken from
        ///     the point's place among the Cyclops' damage points instead, which every client knows, so all show the same.
        /// </summary>
        public static int GetDamagePointEffectIndex(int damagePointIndex, int effectCount) => damagePointIndex % effectCount;

        /// <returns>The effect for the point, or null when the point is not one of the manager's.</returns>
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
