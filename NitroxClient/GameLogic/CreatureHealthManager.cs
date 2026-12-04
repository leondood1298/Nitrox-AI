using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Makes the simulating player the only one to change a creature's health so that the damage of every player adds up:<br/>
///     - a player who doesn't simulate a creature doesn't change its health, the hits they cause are sent to the simulating player
///     (<see cref="DamageAction" />)<br/>
///     - the simulating player shares the resulting health (<see cref="CreatureHealthChanged" />), which the server keeps for later spawns
/// </summary>
/// <remarks>
///     The same routing holds for a vehicle or a Cyclops (<see cref="ShouldApplyVehicleDamage" />).
/// </remarks>
public class CreatureHealthManager
{
    private const float HEALTH_BROADCAST_INTERVAL = 0.2f;
    private const float HEALING_BROADCAST_INTERVAL = 1f;
    private const float HIT_BATCH_INTERVAL = 0.1f;
    private const float OUTGOING_HIT_IDLE_TIME = 5f;
    private const float FORWARDED_HIT_WAIT_TIME = 1f;

    private readonly IPacketSender packetSender;
    private readonly ThrottledPacketSender throttledPacketSender;
    private readonly SimulationOwnership simulationOwnership;

    private readonly Dictionary<(NitroxId CreatureId, DamageType Type), OutgoingHit> outgoingHits = [];
    private readonly List<(NitroxId CreatureId, DamageType Type)> idleOutgoingHitKeys = [];
    private readonly List<(DamageAction Packet, float ReceivedTime)> pendingHits = [];
    private readonly DamageInfo cosmeticDamageInfo = new();
    private readonly Dictionary<NitroxId, CreatureHealthChanged> healthForSpawn = [];
    private readonly HashSet<NitroxId> killedWhileSimulated = [];

    /// <summary>
    ///     Creature currently taking a hit from <see cref="TryApplyForwardedHit" />.
    /// </summary>
    private LiveMixin remoteDamageTarget;

    /// <summary>
    ///     Above 0 while a local attack that gives no dealer to LiveMixin.TakeDamage runs (Prawn suit claw and drill, a Reaper's hold).
    /// </summary>
    public int LocalAttackCount;

    public CreatureHealthManager(IPacketSender packetSender, ThrottledPacketSender throttledPacketSender, SimulationOwnership simulationOwnership)
    {
        this.packetSender = packetSender;
        this.throttledPacketSender = throttledPacketSender;
        this.simulationOwnership = simulationOwnership;
    }

    /// <summary>
    ///     Creatures whose health only changes for their simulating player. Their death must be replicable because only that player kills them
    ///     (CreatureDeath_OnKillAsync_Patch, or LiveMixin_Kill_Patch for destroyOnDeath).
    /// </summary>
    public static bool IsHealthSynced(LiveMixin liveMixin, [NotNullWhen(true)] out NitroxId? creatureId)
    {
        creatureId = null;
        return liveMixin.GetComponent<Creature>() &&
               (liveMixin.destroyOnDeath || liveMixin.GetComponent<CreatureDeath>()) &&
               liveMixin.TryGetNitroxId(out creatureId);
    }

    /// <returns>True if the damage must change the local health</returns>
    public bool ShouldApplyDamage(LiveMixin liveMixin, NitroxId creatureId, float originalDamage, Vector3 position, DamageType type, GameObject dealer)
    {
        // A hit forwarded to us, or our own hit sent back because nobody simulates the creature
        if (remoteDamageTarget == liveMixin)
        {
            return true;
        }

        HitSource source = GetHitSource(dealer, type);
        bool simulatedHere = simulationOwnership.HasAnyLockType(creatureId);
        // Not only RemotelyControlled: a creature that stays still sends no position
        bool simulatedElsewhere = !simulatedHere && IsSimulatedRemotely(liveMixin.gameObject);
        // A creature nobody simulates keeps being damaged locally instead of becoming immune
        HitOutcome outcome = Route(source, simulatedHere, simulatedElsewhere, changesWithoutSimulator: true);
        if (outcome == HitOutcome.Apply)
        {
            return true;
        }

        if (simulatedHere || !liveMixin.IsAlive() || liveMixin.invincible)
        {
            return false;
        }

        if (outcome == HitOutcome.Forward && originalDamage > 0f)
        {
            ForwardHit(liveMixin, creatureId, originalDamage, position, type, dealer);
        }

        // The health stays untouched but the creature still reacts locally like before (effects, flinch, a reaper releasing a grabbed vehicle)
        PlayCosmeticDamage(liveMixin, originalDamage, position, type, dealer);
        return false;
    }

    public bool ShouldApplyVehicleDamage(LiveMixin liveMixin, NitroxId vehicleId, float originalDamage, Vector3 position, DamageType type, GameObject dealer)
    {
        if (remoteDamageTarget == liveMixin)
        {
            return true;
        }

        // A vehicle's health only changes on its simulating client, whose health update plays the damage on every copy
        HitOutcome outcome = Route(GetHitSource(dealer, type), simulationOwnership.HasAnyLockType(vehicleId), true, changesWithoutSimulator: false);
        if (outcome == HitOutcome.Forward && originalDamage > 0f && liveMixin.IsAlive())
        {
            ForwardHit(liveMixin, vehicleId, originalDamage, position, type, dealer);
        }
        return outcome == HitOutcome.Apply;
    }

    public static HitOutcome Route(HitSource source, bool targetSimulatedHere, bool targetSimulatedElsewhere, bool changesWithoutSimulator)
    {
        if (targetSimulatedHere)
        {
            // The client simulating the dealer forwards this hit to us
            return source == HitSource.RemoteCopy ? HitOutcome.Ignore : HitOutcome.Apply;
        }
        if (source == HitSource.Local)
        {
            return HitOutcome.Forward;
        }
        return source == HitSource.World && !targetSimulatedElsewhere && changesWithoutSimulator ? HitOutcome.Apply : HitOutcome.Ignore;
    }

    public static HitSource GetCreatureAttackSource(bool creatureSimulatedHere, bool creatureSimulatedElsewhere)
    {
        if (creatureSimulatedHere)
        {
            return HitSource.Local;
        }
        return creatureSimulatedElsewhere ? HitSource.RemoteCopy : HitSource.World;
    }

    /// <returns>True if the heal must change the local health</returns>
    public bool ShouldApplyHeal(LiveMixin liveMixin, NitroxId creatureId)
    {
        return simulationOwnership.HasAnyLockType(creatureId) || !IsSimulatedRemotely(liveMixin.gameObject);
    }

    /// <summary>
    ///     Applies a hit that the server routed to us, whether or not we hold the lock: the server's routing decides,
    ///     and our own hit comes back when nobody simulates the creature.
    /// </summary>
    public void ReceiveForwardedHit(DamageAction packet)
    {
        if (!TryApplyForwardedHit(packet))
        {
            pendingHits.Add((packet, Time.time));
        }
    }

    /// <summary>
    ///     Called after a creature's local health changed (LiveMixin.TakeDamage and LiveMixin.AddHealth postfixes).
    /// </summary>
    public void OnHealthChanged(LiveMixin liveMixin) => ReportHealth(liveMixin, HEALTH_BROADCAST_INTERVAL);

    // The copies heal in step by themselves; this keeps the health the server stores for later spawns current
    public void OnTempDamageHealed(LiveMixin liveMixin) => ReportHealth(liveMixin, HEALING_BROADCAST_INTERVAL);

    private void ReportHealth(LiveMixin liveMixin, float interval)
    {
        if (!IsHealthSynced(liveMixin, out NitroxId creatureId))
        {
            return;
        }

        // Not the bare id: Entities.BroadcastMetadataUpdate throttles EntityMetadataUpdate with the id as key in the same sender
        object dedupeKey = (typeof(CreatureHealthChanged), creatureId);
        // Checked before the lock: CreatureDeath_OnKillAsync_Patch already released it during Kill
        if (!liveMixin.IsAlive())
        {
            throttledPacketSender.RemovePendingPackets(dedupeKey);
            return;
        }

        if (simulationOwnership.HasAnyLockType(creatureId))
        {
            // A fresh LiveMixin holds -1 (LiveMixin.defaultTempDamage)
            float tempDamage = Mathf.Max(0f, liveMixin.tempDamage);
            throttledPacketSender.SendThrottled(new CreatureHealthChanged(creatureId, liveMixin.health, tempDamage), _ => dedupeKey, interval);
        }
    }

    public void ApplyRemoteHealth(CreatureHealthChanged packet, bool spawningEntities)
    {
        // The simulating player's own value is the real one, which also makes it ignore late reports of the previous simulating player
        if (!(packet.Health > 0f) || simulationOwnership.HasAnyLockType(packet.CreatureId))
        {
            return;
        }

        bool objectExists = NitroxEntity.TryGetComponentFrom(packet.CreatureId, out LiveMixin liveMixin);
        // Reports come after the spawn packet, whose older health must not win (see EntityMetadataUpdateProcessor)
        if (spawningEntities || !objectExists)
        {
            healthForSpawn[packet.CreatureId] = packet;
        }

        // The id can belong to what the creature turned into (e.g. a cooked fish), and a dead creature only changes through RemoveCreatureCorpse
        if (!objectExists || !liveMixin.IsAlive() || !liveMixin.GetComponent<Creature>())
        {
            return;
        }
        // Picked up here: an item is out of the world, as for a forwarded hit
        if (liveMixin.TryGetComponent(out Pickupable pickupable) && pickupable.inventoryItem != null)
        {
            Log.Debug($"[{nameof(CreatureHealthManager)}] Dropped a health report of {packet.Health} on {packet.CreatureId}: it is held in an inventory here");
            return;
        }

        WriteHealth(liveMixin, packet.Health, packet.TempDamage);
    }

    public void ApplyStoredHealth(GameObject gameObject, EntityMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out LiveMixin liveMixin) || !IsHealthSynced(liveMixin, out NitroxId creatureId))
        {
            return;
        }

        // Also when we already simulate it: we have no value of our own yet
        if (healthForSpawn.TryGetValue(creatureId, out CreatureHealthChanged newer))
        {
            healthForSpawn.Remove(creatureId);
            WriteHealth(liveMixin, newer.Health, newer.TempDamage);
        }
        else if (metadata is CreatureMetadata creatureMetadata && CreatureMetadata.IsKnownHealth(creatureMetadata.Health))
        {
            WriteHealth(liveMixin, creatureMetadata.Health, creatureMetadata.TempDamage);
        }
    }

    public void ClearHealthForSpawn() => healthForSpawn.Clear();

    private static void WriteHealth(LiveMixin liveMixin, float health, float tempDamage)
    {
        // Written directly so that no damage receiver, effect or death runs. Never 0, otherwise RemoveCreatureCorpseProcessor would skip the death replay.
        liveMixin.health = Mathf.Min(health, liveMixin.maxHealth);
        // LiveMixin.HealTempDamage heals it back at the simulating client's rate
        liveMixin.tempDamage = tempDamage;
        // LiveMixin.OnEnable does it for an inactive creature
        if (liveMixin.isActiveAndEnabled)
        {
            liveMixin.SyncUpdatingState();
        }
    }

    /// <summary>
    ///     Called every frame by <see cref="Multiplayer" />.
    /// </summary>
    public void Update()
    {
        killedWhileSimulated.Clear();
        float now = Time.time;
        FlushOutgoingHits(now);
        RetryPendingHits(now);
    }

    public HitSource GetHitSource(GameObject dealer, DamageType type)
    {
        // Prawn suit claw and drill, punching a bleeder: no dealer (see the *_OnHit_Patch scopes)
        if (LocalAttackCount > 0)
        {
            return HitSource.Local;
        }
        if (!dealer)
        {
            return HitSource.World;
        }
        // Knife and thermoblade
        if (dealer == Player.mainObject)
        {
            return HitSource.Local;
        }
        // A remote player's own client deals its hits
        if (dealer.GetComponentInParent<RemotePlayerIdentifier>())
        {
            return HitSource.RemoteCopy;
        }
        // Seamoth perimeter defense: spawned under the seamoth for its pilot (SeaMoth.OnUpgradeModuleUse) and as a copy for the others (SeamothModuleActionProcessor)
        if (dealer.GetComponent<ElectricalDefense>())
        {
            Vehicle vehicle = dealer.GetComponentInParent<Vehicle>();
            return vehicle && IsSimulatedLocally(vehicle.gameObject) ? HitSource.Local : HitSource.RemoteCopy;
        }
        if (dealer.GetComponent<Creature>())
        {
            // A creature thrown with a propulsion cannon deals impact damage (always Collide) like any thrown object, its other attacks don't change
            if (type != DamageType.Collide || !dealer.GetComponent<PropulseCannonAmmoHandler>())
            {
                bool simulatedHere = IsSimulatedLocally(dealer);
                return GetCreatureAttackSource(simulatedHere, !simulatedHere && IsSimulatedRemotely(dealer));
            }
        }
        // Only the local player's repulsion cannon throws an object which we don't simulate (propulsion cannon grabs take the lock),
        // and this throw isn't replicated to the other players
        if (type == DamageType.Collide && dealer.GetComponent<PropulseCannonAmmoHandler>() && !IsSimulatedLocally(dealer))
        {
            return HitSource.Local;
        }
        // Impacts of vehicles, the Cyclops and thrown objects: DealDamageOnImpact passes its own game object
        if (dealer.GetComponent<DealDamageOnImpact>())
        {
            if (IsSimulatedLocally(dealer))
            {
                return HitSource.Local;
            }
            return IsSimulatedRemotely(dealer) ? HitSource.RemoteCopy : HitSource.World;
        }
        if (IsSimulatedLocally(dealer))
        {
            return HitSource.Local;
        }
        return IsSimulatedRemotely(dealer) ? HitSource.RemoteCopy : HitSource.World;
    }

    private bool IsSimulatedLocally(GameObject gameObject)
    {
        return gameObject.TryGetNitroxId(out NitroxId id) && simulationOwnership.HasAnyLockType(id);
    }

    private bool IsSimulatedRemotely(GameObject gameObject)
    {
        // Vehicles and the Cyclops simulated by another player are moved by a MovementReplicator, other entities by RemotelyControlled
        return gameObject.GetComponent<MovementReplicator>() || gameObject.GetComponent<RemotelyControlled>() ||
               (gameObject.TryGetNitroxId(out NitroxId id) && simulationOwnership.IsSimulatedByAnotherPlayer(id));
    }

    private void ForwardHit(LiveMixin liveMixin, NitroxId creatureId, float originalDamage, Vector3 position, DamageType type, GameObject dealer)
    {
        (NitroxId CreatureId, DamageType Type) key = (creatureId, type);
        if (!outgoingHits.TryGetValue(key, out OutgoingHit hit))
        {
            hit = new OutgoingHit();
            outgoingHits.Add(key, hit);
        }

        NitroxId? dealerId = null;
        if (dealer)
        {
            dealer.TryGetNitroxId(out dealerId);
        }

        hit.PendingDamage += originalDamage;
        // Like in LiveMixin.TakeDamage, no position means the creature's position
        hit.PendingLocalPosition = position == default(Vector3) ? Vector3.zero : liveMixin.transform.InverseTransformPoint(position);
        hit.PendingDealerId = dealerId;
    }

    // Before LiveMixin.NotifyCreatureDeathsOfCreatureAttack: on a remote creature the simulating client calls it after applying the forwarded hit
    public void OnCreatureAttack(LiveMixin liveMixin)
    {
        if (!liveMixin.IsAlive() || !IsHealthSynced(liveMixin, out NitroxId creatureId) || simulationOwnership.HasAnyLockType(creatureId))
        {
            return;
        }
        foreach (KeyValuePair<(NitroxId CreatureId, DamageType Type), OutgoingHit> pair in outgoingHits)
        {
            if (pair.Key.CreatureId == creatureId && pair.Value.PendingDamage > 0f)
            {
                pair.Value.PendingCreatureAttack = true;
            }
        }
    }

    public void OnKilledWhileSimulated(NitroxId creatureId) => killedWhileSimulated.Add(creatureId);

    // CreatureDeath.OnAttackByCreature runs after the death released the lock in this frame
    public bool DecidesDeath(NitroxId creatureId) => simulationOwnership.HasAnyLockType(creatureId) || killedWhileSimulated.Contains(creatureId);

    private void SendHit(NitroxId creatureId, DamageType type, OutgoingHit hit, float now)
    {
        Log.Debug($"[{nameof(CreatureHealthManager)}] Sending a hit of {hit.PendingDamage} ({type}) on {creatureId} to its simulating player");
        packetSender.Send(new DamageAction(creatureId, hit.PendingDamage, type, hit.PendingLocalPosition.ToDto(), Optional.OfNullable(hit.PendingDealerId), 0,
                                           hit.PendingCreatureAttack));
        hit.LastSendTime = now;
        hit.PendingDamage = 0f;
        hit.PendingDealerId = null;
        hit.PendingCreatureAttack = false;
    }

    private void FlushOutgoingHits(float now)
    {
        foreach (KeyValuePair<(NitroxId CreatureId, DamageType Type), OutgoingHit> pair in outgoingHits)
        {
            OutgoingHit hit = pair.Value;
            if (hit.PendingDamage > 0f)
            {
                if (now >= hit.LastSendTime + HIT_BATCH_INTERVAL)
                {
                    SendHit(pair.Key.CreatureId, pair.Key.Type, hit, now);
                }
            }
            else if (now >= hit.LastSendTime + OUTGOING_HIT_IDLE_TIME)
            {
                idleOutgoingHitKeys.Add(pair.Key);
            }
        }

        foreach ((NitroxId CreatureId, DamageType Type) key in idleOutgoingHitKeys)
        {
            outgoingHits.Remove(key);
        }
        idleOutgoingHitKeys.Clear();
    }

    private void RetryPendingHits(float now)
    {
        for (int i = pendingHits.Count - 1; i >= 0; i--)
        {
            (DamageAction packet, float receivedTime) = pendingHits[i];
            if (TryApplyForwardedHit(packet))
            {
                pendingHits.RemoveAt(i);
                continue;
            }
            // Its spawn may take longer than the wait; if it never comes, SimulationOwnership.ClearNewerSimulations gives the lock back
            if (now < receivedTime + FORWARDED_HIT_WAIT_TIME || simulationOwnership.IsAwaitingSpawn(packet.TargetId))
            {
                continue;
            }
            pendingHits.RemoveAt(i);
            Reroute(packet);
        }
    }

    private void Reroute(DamageAction packet)
    {
        if (packet.Hops >= DamageAction.MAX_HOPS)
        {
            Log.Debug($"[{nameof(CreatureHealthManager)}] Lost a hit of {packet.OriginalDamage} on {packet.TargetId}: it isn't loaded or simulated here");
            return;
        }

        packetSender.Send(new DamageAction(packet.TargetId, packet.OriginalDamage, packet.Type, packet.LocalPosition, packet.DealerId, (byte)(packet.Hops + 1),
                                           packet.ByCreatureAttack));
    }

    private bool TryApplyForwardedHit(DamageAction packet)
    {
        // Not spawned yet (the lock is deferred until SpawnEntities is done) or already unloaded
        if (!NitroxEntity.TryGetComponentFrom(packet.TargetId, out LiveMixin liveMixin))
        {
            return false;
        }

        if (!liveMixin.IsAlive())
        {
            return true;
        }
        bool isVehicle = LiveMixinManager.IsVehicleOrCyclops(liveMixin);
        if (!isVehicle && !liveMixin.GetComponent<Creature>())
        {
            return true;
        }
        // Picked up after the hit was sent: an item is out of the world, as in single player
        if (!isVehicle && liveMixin.TryGetComponent(out Pickupable pickupable) && pickupable.inventoryItem != null)
        {
            Log.Debug($"[{nameof(CreatureHealthManager)}] Dropped a hit of {packet.OriginalDamage} on {packet.TargetId}: it is held in an inventory here");
            return true;
        }
        if (isVehicle && !simulationOwnership.HasAnyLockType(packet.TargetId))
        {
            Reroute(packet);
            return true;
        }
        if (!isVehicle && !simulationOwnership.HasAnyLockType(packet.TargetId) && IsSimulatedRemotely(liveMixin.gameObject))
        {
            Reroute(packet);
            return true;
        }

        GameObject dealer = null;
        if (packet.DealerId.HasValue && NitroxEntity.TryGetObjectFrom(packet.DealerId.Value, out GameObject dealerObject))
        {
            dealer = dealerObject;
        }

        LiveMixin previousTarget = remoteDamageTarget;
        remoteDamageTarget = liveMixin;
        try
        {
            // A regular TakeDamage, NOT inside LiveMixinManager.IsRemoteHealthChanging: the creature reacts (FleeOnDamage, AggressiveOnDamage),
            // and a Cyclops runs SubRoot.OnTakeDamage (voice, damage points, the shield's shock on the dealer)
            liveMixin.TakeDamage(packet.OriginalDamage, liveMixin.transform.TransformPoint(packet.LocalPosition.ToUnity()), packet.Type, dealer);
            // As MeleeAttack.OnTouch does after its hit: CreatureDeath.OnAttackByCreature spawns the respawner
            if (packet.ByCreatureAttack && !isVehicle)
            {
                liveMixin.NotifyCreatureDeathsOfCreatureAttack();
            }
        }
        finally
        {
            remoteDamageTarget = previousTarget;
        }
        return true;
    }

    /// <summary>
    ///     What LiveMixin.TakeDamage does, without changing the health and without the low-health looping effect and Kill.
    /// </summary>
    private void PlayCosmeticDamage(LiveMixin liveMixin, float originalDamage, Vector3 position, DamageType type, GameObject dealer)
    {
        float damage = liveMixin.shielded ? 0f : DamageSystem.CalculateDamage(originalDamage, type, liveMixin.gameObject, dealer);
        Vector3 hitPosition = position == default(Vector3) ? liveMixin.transform.position : position;

        // The simulating player plays and broadcasts the real sounds
        using (FMODSystem.SuppressSendingSounds())
        {
            // DamageInfo.Clear doesn't reset the dealer
            cosmeticDamageInfo.Clear();
            cosmeticDamageInfo.originalDamage = originalDamage;
            cosmeticDamageInfo.damage = damage;
            cosmeticDamageInfo.position = hitPosition;
            cosmeticDamageInfo.type = type;
            cosmeticDamageInfo.dealer = dealer;
            liveMixin.NotifyAllAttachedDamageReceivers(cosmeticDamageInfo);

            if (liveMixin.shielded)
            {
                return;
            }

            if (liveMixin.damageClip && damage > 0f && damage >= liveMixin.minDamageForSound && type != DamageType.Radiation)
            {
                global::Utils.PlayEnvSound(liveMixin.damageClip, hitPosition, 20f);
            }
        }

        if (type == DamageType.Electrical)
        {
            if (liveMixin.electricalDamageEffect && Time.time > liveMixin.timeLastElecDamageEffect + 2.5f)
            {
                FixedBounds fixedBounds = liveMixin.GetComponent<FixedBounds>();
                Bounds bounds = fixedBounds ? fixedBounds.bounds : global::UWE.Utils.GetEncapsulatedAABB(liveMixin.gameObject, -1);
                GameObject effect = global::UWE.Utils.InstantiateWrap(liveMixin.electricalDamageEffect, bounds.center, Quaternion.identity);
                effect.transform.parent = liveMixin.transform;
                effect.transform.localScale = bounds.size * 0.65f;
                liveMixin.timeLastElecDamageEffect = Time.time;
            }
            return;
        }

        if (damage > 0f && liveMixin.damageEffect && Time.time > liveMixin.timeLastDamageEffect + 1f &&
            type is DamageType.Normal or DamageType.Collide or DamageType.Explosive or DamageType.Puncture or DamageType.LaserCutter or DamageType.Drill)
        {
            global::Utils.SpawnPrefabAt(liveMixin.damageEffect, liveMixin.transform, hitPosition);
            liveMixin.timeLastDamageEffect = Time.time;
        }
    }

    public enum HitSource
    {
        /// <summary>
        ///     Damage which the target's simulating player also gets on its side (environment, replicated torpedoes, creatures nobody simulates...).
        /// </summary>
        World,

        /// <summary>
        ///     Damage computed on our side only (the local player's attacks, what we simulate): sent to the target's simulating player.
        /// </summary>
        Local,

        /// <summary>
        ///     Our copy of something another player simulates, who sends its own version of the hit.
        /// </summary>
        RemoteCopy
    }

    public enum HitOutcome
    {
        Apply,
        Forward,
        Ignore
    }

    private sealed class OutgoingHit
    {
        public float LastSendTime = float.MinValue;
        public float PendingDamage;
        public Vector3 PendingLocalPosition;
        public NitroxId? PendingDealerId;
        public bool PendingCreatureAttack;
    }
}
