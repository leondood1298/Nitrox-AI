using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.GameLogic.FMOD;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class LiveMixinManager
{
    private readonly SimulationOwnership simulationOwnership;
    private static readonly HashSet<string> broadcastDeathClassIdWhitelist = new()
    {
        "7d307502-46b7-4f86-afb0-65fe8867f893" // Crash (fish)
    };

    public bool IsRemoteHealthChanging { get; private set; }

    /// <summary>
    ///     The last hit this game applied to a vehicle or Cyclops it simulates, for the log line of a destruction ([VDK1]).
    /// </summary>
    public string LastAppliedVehicleHit { get; set; } = "none";

    /// <summary>
    ///     True while <see cref="ReplayRemoteKill"/> notifies an object's components of a death which happened for another player.
    /// </summary>
    public bool IsReplayingRemoteKill { get; private set; }

    /// <summary>
    ///     Whether a <see cref="LiveMixin.Kill" /> is running on this client right now, i.e. something is actually dying
    ///     here. <see cref="CreatureDeath.Start" /> also sends OnKill, for a creature that was spawned already dead.
    /// </summary>
    public bool IsKillInProgress => killsInProgress > 0;

    private int killsInProgress;

    public void EnterKill() => killsInProgress++;

    public void ExitKill() => killsInProgress = System.Math.Max(0, killsInProgress - 1);

    public LiveMixinManager(SimulationOwnership simulationOwnership)
    {
        this.simulationOwnership = simulationOwnership;
    }

    // Currently, we only apply live mixin updates to vehicles as there is more work to implement
    // damage for regular entities like fish.
    public bool IsWhitelistedUpdateType(LiveMixin entity) => IsVehicleOrCyclops(entity);

    public static bool IsVehicleOrCyclops(LiveMixin entity)
    {
        Vehicle vehicle = entity.GetComponent<Vehicle>();
        SubRoot subRoot = entity.GetComponent<SubRoot>();

        return (vehicle || (subRoot && subRoot.isCyclops));
    }
    
    /// <summary>
    ///     A wild plant cut to death with a knife (one whose harvest type gives samples while it is alive) gives nothing
    ///     more in the game of the player who cut it. Its health is not synced, so the
    ///     others could cut it again for more: it is removed for them and kept removed. A creature keeps its own path
    ///     (RemoveCreatureCorpse), and a plant whose scripts bring it back to life after its death is left alone.
    /// </summary>
    public static bool IsHarvestedToDeath(LiveMixin liveMixin)
    {
        GameObject gameObject = liveMixin.gameObject;
        bool isCreature = gameObject.GetComponent<Creature>() || gameObject.GetComponent<CreatureDeath>();
        bool comesBack = gameObject.GetComponent<CoralBlendWhite>() || gameObject.GetComponent<RespawnOnKill>();
        return RemovesHarvestableForEveryone(isCreature, comesBack, TechData.GetHarvestType(CraftData.GetTechType(gameObject)));
    }

    /// <inheritdoc cref="IsHarvestedToDeath" />
    public static bool RemovesHarvestableForEveryone(bool isCreature, bool comesBack, HarvestType harvestType)
    {
        return !isCreature && !comesBack && harvestType == HarvestType.DamageAlive;
    }

    public bool ShouldBroadcastDeath(LiveMixin liveMixin)
    {
        if (liveMixin.TryGetComponent(out UniqueIdentifier uniqueIdentifier) && !string.IsNullOrEmpty(uniqueIdentifier.classId))
        {
            return broadcastDeathClassIdWhitelist.Contains(uniqueIdentifier.classId);
        }
        
        return true;
    }

    /// <summary>
    ///     Sends the "OnKill" message which <see cref="LiveMixin.Kill"/> sent on the killer's side, for a death of which only
    ///     <see cref="CreatureDeath"/>'s part was replicated (see RemoveCreatureCorpseProcessor).
    ///     Without it, the other components (e.g. AI, animations, sounds) keep acting as if the object was alive.
    /// </summary>
    public void ReplayRemoteKill(LiveMixin liveMixin)
    {
        // Deaths broadcast with EntityDestroyed (see LiveMixin_Kill_Patch) are replicated by destroying the object
        if (liveMixin.destroyOnDeath || ShouldBroadcastDeath(liveMixin))
        {
            return;
        }

        GameObject gameObject = liveMixin.gameObject;
        // Entities which didn't die can be attached to the object (e.g. a grabbed vehicle or the local player),
        // in which case only the object's own components are notified
        bool notifyChildren = !(Player.main && Player.main.transform.IsChildOf(gameObject.transform)) &&
                              !gameObject.GetComponentInChildren<Vehicle>(true);

        IsReplayingRemoteKill = true;
        try
        {
            // The consequences of this death were already broadcast by the player for whom it happened
            using (PacketSuppressor<EntityDestroyed>.Suppress())
            using (PacketSuppressor<EntitySpawnedByClient>.Suppress())
            using (PacketSuppressor<EntityMetadataUpdate>.Suppress())
            using (FMODSystem.SuppressSendingSounds())
            {
                // The damage type isn't known, receivers without a parameter still get the message
                if (notifyChildren)
                {
                    gameObject.BroadcastMessage("OnKill", DamageType.Normal, SendMessageOptions.DontRequireReceiver);
                }
                else
                {
                    gameObject.SendMessage("OnKill", DamageType.Normal, SendMessageOptions.DontRequireReceiver);
                }
            }
        }
        finally
        {
            IsReplayingRemoteKill = false;
        }
    }

    public bool ShouldApplyNextHealthUpdate(LiveMixin receiver, GameObject dealer = null)
    {
        if (!receiver.TryGetNitroxId(out NitroxId id))
        {
            return false;
        }

        if (!simulationOwnership.HasAnyLockType(id) && !IsRemoteHealthChanging)
        {
            return false;
        }


        return !IsDockedVehicleCollision(receiver, dealer);
    }

    /// <summary>
    ///     Whether this health change is caused by the collision of a vehicle docked in (or docking into) the receiver, which must not harm it.
    /// </summary>
    public static bool IsDockedVehicleCollision(LiveMixin receiver, GameObject dealer)
    {
        if (!dealer)
        {
            return false;
        }

        Vehicle dealerVehicle = dealer.GetComponent<Vehicle>();
        VehicleDockingBay vehicleDockingBay = receiver.GetComponentInChildren<VehicleDockingBay>();

        if (vehicleDockingBay && dealerVehicle)
        {
            if (vehicleDockingBay.GetDockedVehicle() == dealerVehicle ||
                vehicleDockingBay.interpolatingVehicle == dealerVehicle ||
                vehicleDockingBay.nearbyVehicle == dealerVehicle)
            {
                Log.Debug($"Dealer {dealer} is vehicle and currently docked or nearby {receiver}, do not harm it!");
                return true;
            }
        }

        return false;
    }

    public void SyncRemoteHealth(LiveMixin liveMixin, float remoteHealth, Vector3 position = default, DamageType damageType = DamageType.Normal)
    {
        if (liveMixin.health == remoteHealth)
        {
            return;
        }

        float difference = remoteHealth - liveMixin.health;

        IsRemoteHealthChanging = true;

        // We catch the exceptions here because we don't want IsRemoteHealthChanging to be stuck to true
        try
        {
            if (difference < 0)
            {
                // LiveMixin.TakeDamage does health = Max(0, health - damage) and plays its effects only for a positive
                // damage. A vehicle's or Cyclops' loss is passed as such so that its copies show the hit, but never
                // down to zero: the death comes from the simulating player (EntityDestroyed, Cyclops metadata).
                // Other objects keep the former call, which only moves the health (e.g. base cells, whose damage
                // receivers would open leaks here).
                if (IsWhitelistedUpdateType(liveMixin) && remoteHealth > 0f)
                {
                    liveMixin.TakeDamage(-difference, position, damageType);
                }
                else
                {
                    liveMixin.TakeDamage(difference, position, damageType);
                }
            }
            else
            {
                liveMixin.AddHealth(difference);
            }
        } catch (Exception e)
        {
            Log.Error(e, $"Encountered an expcetion while processing health update");
        }

        IsRemoteHealthChanging = false;

        // We mainly only do the above to trigger damage effects and sounds.  After those, we sync the remote value
        // to ensure that any floating point discrepencies aren't an issue.
        liveMixin.health = remoteHealth;
    }
}
