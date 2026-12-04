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
///     (<see cref="DamageAction" />) who applies them like its own<br/>
///     - the simulating player shares the resulting health (<see cref="CreatureHealthChanged" />) so that the next simulating player continues from it;
///     the server keeps it in the creature's metadata for whoever spawns the creature later (<see cref="ApplyStoredHealth" />)
/// </summary>
/// <remarks>
///     The same routing holds for a vehicle or a Cyclops (<see cref="ShouldApplyVehicleDamage" />): a hit only one game deals (a
///     bite of a creature it simulates, a Reaper's hold, its own vehicle ramming, its pilot's claw) is sent to the game that
///     simulates the vehicle, which applies it and shares the health as metadata (<see cref="LiveMixinManager" />). A hit every
///     game deals on its own copy (crush depth, lava, fire, a torpedo's explosion) is applied by the simulating game only, as before.
///     Deaths are still replicated by RemoveCreatureCorpse (or EntityDestroyed).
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
    ///     Above 0 while an attack that only this game deals and that gives no dealer to LiveMixin.TakeDamage runs (Prawn suit claw and drill,
    ///     punching a bleeder, the hold of a Reaper or Sea Dragon this game simulates).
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
        // Not only RemotelyControlled: a creature that stays still sends no position, and its copy would keep its own damage, which
        // the simulating player never sends back (its health only goes out when it changes there)
        bool simulatedElsewhere = !simulatedHere && IsSimulatedRemotely(liveMixin.gameObject);
        // A creature nobody simulates (e.g. one the server doesn't simulate) keeps being damaged locally like before instead of
        // becoming immune to the environment and other creatures
        HitOutcome outcome = Route(source, simulatedHere, simulatedElsewhere, changesWithoutSimulator: true);
        if (outcome == HitOutcome.Apply)
        {
            return true;
        }

        // The real hit arrives from the game simulating the dealer and shows itself then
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

    /// <summary>
    ///     Called before LiveMixin.TakeDamage on a vehicle or a Cyclops, outside of a replicated health change.
    /// </summary>
    /// <returns>True if the damage must change the local health</returns>
    public bool ShouldApplyVehicleDamage(LiveMixin liveMixin, NitroxId vehicleId, float originalDamage, Vector3 position, DamageType type, GameObject dealer)
    {
        // A hit forwarded to us by the game that dealt it
        if (remoteDamageTarget == liveMixin)
        {
            return true;
        }

        // A vehicle's health only changes in its simulating game, which shares it as metadata: nobody may keep a hit locally
        HitOutcome outcome = Route(GetHitSource(dealer, type), simulationOwnership.HasAnyLockType(vehicleId), true, changesWithoutSimulator: false);
        if (outcome == HitOutcome.Forward && originalDamage > 0f && liveMixin.IsAlive())
        {
            ForwardHit(liveMixin, vehicleId, originalDamage, position, type, dealer);
        }
        // Not forwarded hits are not shown here either: the simulating game's health update plays the damage on every copy
        return outcome == HitOutcome.Apply;
    }

    /// <summary>
    ///     What a game does with a hit on a target whose health only its simulating game changes.
    /// </summary>
    /// <param name="changesWithoutSimulator">
    ///     Whether a game may keep the damage its own copy takes when nobody simulates the target (creatures, not vehicles).
    /// </param>
    public static HitOutcome Route(HitSource source, bool targetSimulatedHere, bool targetSimulatedElsewhere, bool changesWithoutSimulator)
    {
        if (targetSimulatedHere)
        {
            // The game simulating the dealer computes this hit on its side and forwards it to us
            return source == HitSource.RemoteCopy ? HitOutcome.Ignore : HitOutcome.Apply;
        }
        if (source == HitSource.Local)
        {
            return HitOutcome.Forward;
        }
        return source == HitSource.World && !targetSimulatedElsewhere && changesWithoutSimulator ? HitOutcome.Apply : HitOutcome.Ignore;
    }

    /// <summary>
    ///     Who deals a creature's attacks: its copies never bite (<see cref="CreatureBites" />), and its other attacks (a hold, a ram,
    ///     a stomp) are computed by the game that simulates it as well. A creature nobody simulates attacks in every game.
    /// </summary>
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

    /// <summary>
    ///     Called while a creature's poison or cold damage heals back (LiveMixin.HealTempDamage postfix).
    /// </summary>
    /// <remarks>
    ///     The copies heal in step by themselves; the reports keep the health the server stores for later spawns current.
    /// </remarks>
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
        // Reports come after the spawn packet: once the creature has spawned, the older health of that packet must not win (see EntityMetadataUpdateProcessor)
        if (spawningEntities || !objectExists)
        {
            healthForSpawn[packet.CreatureId] = packet;
        }

        // The id can belong to what the creature turned into (e.g. a cooked fish), and a dead creature only changes through RemoveCreatureCorpse
        if (!objectExists || !liveMixin.IsAlive() || !liveMixin.GetComponent<Creature>())
        {
            return;
        }
        // Picked up here after the simulating player's hit: an item is out of the world, as for a forwarded hit, and the other
        // clients' copies of the item keep the health it was picked up with
        if (liveMixin.TryGetComponent(out Pickupable pickupable) && pickupable.inventoryItem != null)
        {
            Log.Debug($"[{nameof(CreatureHealthManager)}] Dropped a health report of {packet.Health} on {packet.CreatureId}: it is held in an inventory here");
            return;
        }

        WriteHealth(liveMixin, packet.Health, packet.TempDamage);
    }

    /// <summary>
    ///     Called when a creature spawns here: it starts from the health the server keeps for it, not the prefab's, or from a report
    ///     that arrived while it was spawning.
    /// </summary>
    public void ApplyStoredHealth(GameObject gameObject, EntityMetadata metadata)
    {
        if (!gameObject.TryGetComponent(out LiveMixin liveMixin) || !IsHealthSynced(liveMixin, out NitroxId creatureId))
        {
            return;
        }

        // Also when we already hold the lock: we have no value of our own yet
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

    /// <summary>
    ///     Called when the spawn queue is done, like EntityMetadataManager.ClearNewerMetadata.
    /// </summary>
    public void ClearHealthForSpawn() => healthForSpawn.Clear();

    private static void WriteHealth(LiveMixin liveMixin, float health, float tempDamage)
    {
        // Written directly so that no damage receiver, effect or death runs. Never 0, otherwise RemoveCreatureCorpseProcessor would skip the death replay.
        // Above 0, LiveMixin.Start keeps it.
        liveMixin.health = Mathf.Min(health, liveMixin.maxHealth);
        // LiveMixin.HealTempDamage gives it back here at the simulating player's rate, so the copy heals in step without more reports
        liveMixin.tempDamage = tempDamage;
        // Registers LiveMixin.ManagedUpdate while tempDamage > 0; LiveMixin.OnEnable does it for an inactive creature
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

    /// <summary>
    ///     Where a hit comes from, seen from this game: dealt only here, dealt by every game on its own copy, or dealt by the copy of
    ///     something another game simulates. Also used for base cells (<see cref="BaseHullDamages" />).
    /// </summary>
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
        // Another player's body: that player's game deals its hits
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
        // Any other dealer this game or another simulates deals its hits in that game only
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
        // once their simulating player sent a position; one that stays still is only known from the server's ownership changes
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

        // Sent by FlushOutgoingHits in this frame's update, which leaves a creature's attack the time to mark it (OnCreatureAttack).
        // The hits that follow within HIT_BATCH_INTERVAL are summed (e.g. the drill).
    }

    /// <summary>
    ///     Called before LiveMixin.NotifyCreatureDeathsOfCreatureAttack, which a creature's attack calls on its target right after the
    ///     hit. On a copy the hit was forwarded: the simulating player calls it after applying the hit (see <see cref="DamageAction.ByCreatureAttack" />).
    /// </summary>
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

    /// <summary>
    ///     Called when a creature dies while this player simulates it, as its lock is released (CreatureDeath_OnKillAsync_Patch).
    /// </summary>
    public void OnKilledWhileSimulated(NitroxId creatureId) => killedWhileSimulated.Add(creatureId);

    /// <summary>
    ///     Whether this player decides what follows a creature's death: it simulates the creature, or it did when the creature
    ///     died in this frame. CreatureDeath.OnAttackByCreature runs after the death released the lock.
    /// </summary>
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
            // Its spawn here may take longer than the wait; if it never comes, the lock is given back (SimulationOwnership.ClearNewerSimulations)
            // and the hit is sent on to the next simulating player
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

        // We don't have the target (anymore): the server sends the hit to whoever simulates it now
        packetSender.Send(new DamageAction(packet.TargetId, packet.OriginalDamage, packet.Type, packet.LocalPosition, packet.DealerId, (byte)(packet.Hops + 1),
                                           packet.ByCreatureAttack));
    }

    /// <returns>False if the target isn't loaded (yet), true if the hit was applied, dropped or sent on</returns>
    private bool TryApplyForwardedHit(DamageAction packet)
    {
        // Not spawned yet (the lock is deferred until SpawnEntities is done) or already unloaded
        if (!NitroxEntity.TryGetComponentFrom(packet.TargetId, out LiveMixin liveMixin))
        {
            return false;
        }

        // Late hit on a dead target, or the id now belongs to what the creature turned into (e.g. a cooked fish)
        if (!liveMixin.IsAlive())
        {
            return true;
        }
        bool isVehicle = LiveMixinManager.IsVehicleOrCyclops(liveMixin);
        if (!isVehicle && !liveMixin.GetComponent<Creature>())
        {
            return true;
        }
        // Picked up by the local player after the hit was sent: an item now, out of the world as in single player. A fish in an
        // Alien Containment stays in the world (WaterPark.AddItem gives it no inventory item) and takes hits.
        if (!isVehicle && liveMixin.TryGetComponent(out Pickupable pickupable) && pickupable.inventoryItem != null)
        {
            Log.Debug($"[{nameof(CreatureHealthManager)}] Dropped a hit of {packet.OriginalDamage} on {packet.TargetId}: it is held in an inventory here");
            return true;
        }
        // A vehicle's health changes only where it is simulated. The lock moved on since the server routed the hit, or nobody
        // simulates the vehicle and the server sent our own hit back: the server finds the current simulating player, if any.
        if (isVehicle && !simulationOwnership.HasAnyLockType(packet.TargetId))
        {
            Reroute(packet);
            return true;
        }
        // A creature's lock moved to another player since the server routed the hit: on our copy it would never be reported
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
            // CreatureDeath.lastDamageWasHeat is set, and a death spawns the respawner and is broadcast (CreatureDeath_OnKillAsync_Patch).
            // A vehicle plays its damage effects and shares its health (LiveMixin_TakeDamage_Patch), a Cyclops also runs its own
            // damage handling (SubRoot.OnTakeDamage: voice, damage points, the shield's shock on the dealer), and a death is broadcast.
            liveMixin.TakeDamage(packet.OriginalDamage, liveMixin.transform.TransformPoint(packet.LocalPosition.ToUnity()), packet.Type, dealer);
            // As the attack does after its hit (MeleeAttack.OnTouch): CreatureDeath.OnAttackByCreature spawns the respawner of a
            // creature that only comes back when a creature killed it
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
        /// <summary>
        ///     The hit changes the health here.
        /// </summary>
        Apply,

        /// <summary>
        ///     The hit is sent to the target's simulating player and leaves the health here untouched.
        /// </summary>
        Forward,

        /// <summary>
        ///     The hit leaves the health here untouched: the simulating player gets it on its own side.
        /// </summary>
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
