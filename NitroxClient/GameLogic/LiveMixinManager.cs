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
    // The radius DamageOnPickup.OnKill passes to DamageSystem.RadiusDamage
    private const float KILL_DAMAGE_RADIUS = 5f;

    private readonly SimulationOwnership simulationOwnership;
    private static readonly HashSet<string> broadcastDeathClassIdWhitelist = new()
    {
        "7d307502-46b7-4f86-afb0-65fe8867f893" // Crash (fish)
    };

    public bool IsRemoteHealthChanging { get; private set; }

    // For the log line of a vehicle's destruction
    public string LastAppliedVehicleHit { get; set; } = "none";

    /// <summary>
    ///     True while <see cref="ReplayRemoteKill"/> notifies an object's components of a death which happened for another player.
    /// </summary>
    public bool IsReplayingRemoteKill { get; private set; }

    // CreatureDeath.Start also sends OnKill, for a creature that was spawned already dead
    public bool IsKillInProgress => killsInProgress > 0;

    private int killsInProgress;

    public void EnterKill() => killsInProgress++;

    public void ExitKill() => killsInProgress = System.Math.Max(0, killsInProgress - 1);

    public LiveMixinManager(SimulationOwnership simulationOwnership)
    {
        this.simulationOwnership = simulationOwnership;
    }

    // Currently, we only apply live mixin updates to vehicles and Scanner Room cameras as there is more work to implement
    // damage for regular entities like fish.
    public bool IsWhitelistedUpdateType(LiveMixin entity) => IsVehicleOrCamera(entity);

    public static bool IsVehicleOrCamera(LiveMixin entity)
    {
        Vehicle vehicle = entity.GetComponent<Vehicle>();
        SubRoot subRoot = entity.GetComponent<SubRoot>();

        return vehicle || (subRoot && subRoot.isCyclops) || entity.GetComponent<MapRoomCamera>();
    }
    
    /// <summary>
    ///     A wild plant cut to death with a knife gives nothing more, but its health is not synced: it is removed for everyone.
    /// </summary>
    public static bool IsHarvestedToDeath(LiveMixin liveMixin)
    {
        GameObject gameObject = liveMixin.gameObject;
        bool isCreature = gameObject.GetComponent<Creature>() || gameObject.GetComponent<CreatureDeath>();
        bool comesBack = gameObject.GetComponent<CoralBlendWhite>() || gameObject.GetComponent<RespawnOnKill>();
        return RemovesHarvestableForEveryone(isCreature, comesBack, TechData.GetHarvestType(CraftData.GetTechType(gameObject)));
    }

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

    /// <summary>
    ///     Shows a death which <see cref="LiveMixin.Kill"/> ran on another client, for an object that is then removed here.
    /// </summary>
    public void ShowRemoteDeath(LiveMixin liveMixin)
    {
        // Already died here too, e.g. cut by both players at once
        if (!liveMixin.IsAlive())
        {
            return;
        }

        Vector3 position = liveMixin.transform.position;
        if (liveMixin.deathEffect)
        {
            UWE.Utils.InstantiateWrap(liveMixin.deathEffect, position, Quaternion.identity);
        }

        // DamageOnPickup.OnKill (an Acid Mushroom's acid) only reaches the local player of the client where the object died
        Player localPlayer = Player.main;
        if (!liveMixin.TryGetComponent(out DamageOnPickup damageOnPickup) || !damageOnPickup.damageOnKill || !localPlayer)
        {
            return;
        }
        // A base, a sub or a vehicle shields the player
        if (!localPlayer.liveMixin || !localPlayer.CanBeAttacked() || localPlayer.GetVehicle())
        {
            return;
        }
        float distance = Vector3.Distance(position, localPlayer.transform.position);
        float damage = damageOnPickup.damageAmount * Mathf.Max(0f, (KILL_DAMAGE_RADIUS - distance) / KILL_DAMAGE_RADIUS);
        if (damage > 0f)
        {
            localPlayer.liveMixin.TakeDamage(damage, default, damageOnPickup.damageType);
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
                // LiveMixin.TakeDamage plays its effects only for a positive damage: a vehicle's loss is passed as such, but never
                // down to zero, as the death comes from the simulating client. Other objects (base cells) only move the health.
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
