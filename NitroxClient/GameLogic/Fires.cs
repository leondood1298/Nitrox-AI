using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.Helpers;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Handles all of the <see cref="Fire" />s in the game. Currently, the only known Fire spawning is in
///     <see cref="SubFire.CreateFire(SubFire.RoomFire)" />. The
///     fires in the Aurora come loaded with the map and do not grow in size. If we want to create a Fire spawning mechanic
///     outside of Cyclops fires, it should be
///     added to <see cref="Fires.Create(CyclopsFireData)" />. Fire dousing goes by Id and does not need to be
///     modified
/// </summary>
public class Fires
{
    // Which fires we are currently broadcasting as dousing
    private readonly HashSet<NitroxId> currentlyDousing = [];

    // Whether Douse() was called on a fire this frame
    private readonly HashSet<NitroxId> dousedThisFrame = [];

    // The last douse rate per second of a fire
    private readonly Dictionary<NitroxId, float> localDouseRates = [];

    private readonly LocalPlayer localPlayer;

    private readonly IPacketSender packetSender;

    private readonly ThrottledPacketSender throttledPacketSender;

    private readonly SimulationOwnership simulationOwnership;

    // How much other players are dousing fires
    private readonly Dictionary<NitroxId, Dictionary<SessionId, float>> remoteDouseRates = [];

    private const float REGROWTH_REPORT_INTERVAL = 1f;

    public Fires(IPacketSender packetSender, LocalPlayer localPlayer, ThrottledPacketSender throttledPacketSender, SimulationOwnership simulationOwnership)
    {
        this.packetSender = packetSender;
        this.localPlayer = localPlayer;
        this.throttledPacketSender = throttledPacketSender;
        this.simulationOwnership = simulationOwnership;
    }

    /// <summary>
    ///     Triggered when <see cref="SubFire.CreateFire(SubFire.RoomFire)" /> is executed. To create a new fire manually,
    ///     call <see cref="Create(CyclopsFireData)" />
    /// </summary>
    public void OnCreate(Fire fire, SubFire.RoomFire room, int nodeIndex)
    {
        if (!fire.fireSubRoot.TryGetIdOrWarn(out NitroxId subRootId))
        {
            return;
        }

        GameObject gameObject = fire.transform.parent.gameObject;

        NitroxId fireId = NitroxEntity.GenerateNewId(gameObject);
        CyclopsFireEntity entity = new(room.roomLinks.room, nodeIndex, fireId, subRootId);

        EntitySpawnedByClient packet = new(entity);
        packetSender.Send(packet);
    }

    public void OnDouse(Fire fire, float amount)
    {
        if (PacketSuppressor<FireDoused>.IsSuppressed)
        {
            return;
        }

        if (!fire.transform.parent.TryGetIdOrWarn(out NitroxId fireId))
        {
            return;
        }

        // A waiting regrowth report holds the health from before this douse
        throttledPacketSender.RemovePendingPackets(RegrowthKey(fireId));

        if (fire.livemixin.health <= 0f || fire.IsExtinguished())
        {
            // OneShot is true so SessionId and DouseRate are unused
            FireDoused packet = new(fireId, fire.livemixin.health, null, 0f, true);
            packetSender.Send(packet);
            Unregister(fireId);
            return;
        }

        if (amount >= 20f)
        {
            // Large values are one-time and not done every frame
            FireDoused packet = new(fireId, fire.livemixin.health, null, 0f, true);
            packetSender.Send(packet);
            return;
        }

        localDouseRates[fireId] = amount / Time.deltaTime;
        dousedThisFrame.Add(fireId);
    }

    public void OnUpdate(Fire fire)
    {
        if (!fire.transform.parent.TryGetIdOrWarn(out NitroxId fireId))
        {
            return;
        }

        // Fires don't track whether they are currently being doused.
        // Instead, the FireExtinguisher just calls Douse() on the fire every
        // frame, or not at all if the extinguisher is not in use.
        // We detect this method call by continuously updating dousedThisFrame,
        // then convert that into a more stable flag in currentlyDoused.

        bool isDousing = dousedThisFrame.Contains(fireId);
        bool wasDousing = currentlyDousing.Contains(fireId);

        if (isDousing && !wasDousing)
        {
            currentlyDousing.Add(fireId);
            float douseRate = localDouseRates.GetOrDefault(fireId, 20f);
            FireDoused packet = new(fireId, fire.livemixin.health, localPlayer.SessionId, douseRate, false);
            packetSender.Send(packet);
        }
        else if (!isDousing && wasDousing)
        {
            currentlyDousing.Remove(fireId);
            FireDoused packet = new(fireId, fire.livemixin.health, localPlayer.SessionId, 0f, false);
            packetSender.Send(packet);
        }

        // Smoothly apply damage effect from other players
        float douseAmount = GetRemoteDouseRate(fireId) * Time.deltaTime;
        if (douseAmount > 0f)
        {
            if (fire.livemixin.health - douseAmount > 0.1f)
            {
                using (PacketSuppressor<FireDoused>.Suppress())
                {
                    fire.Douse(douseAmount);
                }
            }
            else
            {
                // We should be about to receive an extinguish packet. If not,
                // something has gone wrong, so reset everything in case the rates are now invalid
                remoteDouseRates.Remove(fireId);
            }
        }

        dousedThisFrame.Remove(fireId);
    }

    public void Douse(NitroxId fireId, float health, SessionId? sessionId, float douseRate, bool oneShot)
    {
        Optional<GameObject> fireGameObject = NitroxEntity.GetObjectFrom(fireId);
        if (!fireGameObject.HasValue)
        {
            Log.Warn($"Can't find fire entity with id {fireId}");
            return;
        }

        Fire fire = fireGameObject.Value.GetComponentInChildren<Fire>();
        if (!fire)
        {
            Log.Error($"Fire object with id {fireId} missing component");
            return;
        }

        throttledPacketSender.RemovePendingPackets(RegrowthKey(fireId));

        // Prevents a desync where the fire could extinguish for one player but not another:
        // this way we can never bring the fire to below 0.1 health without an explicit extinguish
        float newHealth = Math.Max(health, 0.1f);
        float douseAmount = fire.livemixin.health - newHealth;

        if (douseAmount > 0f)
        {
            using (PacketSuppressor<FireDoused>.Suppress())
            {
                fire.Douse(douseAmount);
            }
        }
        else if (!fire.IsExtinguished())
        {
            // Fire health went up
            fire.livemixin.health = health;
            using (PacketSuppressor<FireDoused>.Suppress())
            {
                fire.Douse(0f);
            }
        }

        if (health <= 0f)
        {
            // Not again when the local player put it out at the same moment: for the escape pod's fire,
            // Fire.Extinguished ends the intro (IntroLifepodDirector.ConcludeIntroSequence), which opens the PDA
            if (!fire.IsExtinguished())
            {
                fire.Extinguished();
            }
            Unregister(fireId);
            return;
        }

        if (!oneShot && sessionId.HasValue)
        {
            SetRemoteDouseRate(fireId, sessionId.Value, douseRate);
        }
    }

    public void SetRemoteDouseRate(NitroxId fireId, SessionId sessionId, float douseRate)
    {
        remoteDouseRates.TryAdd(fireId, []);
        remoteDouseRates[fireId][sessionId] = douseRate;
    }

    /// <returns>How much remote players take from the fire per second, together.</returns>
    public float GetRemoteDouseRate(NitroxId fireId)
    {
        return remoteDouseRates.TryGetValue(fireId, out Dictionary<SessionId, float> rates) ? rates.Values.Sum() : 0f;
    }

    /// <summary>
    ///     A player who leaves while spraying never sends that they stopped: their rate would go on putting out the fire here.
    /// </summary>
    public void ForgetPlayer(SessionId sessionId)
    {
        foreach (Dictionary<SessionId, float> rates in remoteDouseRates.Values)
        {
            rates.Remove(sessionId);
        }
    }

    /// <summary>
    ///     Gives a fire that is loaded the strength it had left when it was last sprayed.
    /// </summary>
    public void RestoreHealth(Fire fire, float health)
    {
        // As in Douse(): never below 0.1 without an explicit extinguish
        fire.livemixin.health = Mathf.Clamp(health, 0.1f, fire.livemixin.maxHealth);
        ShowHealth(fire);

        // Fire.Start() creates the flames a moment after the fire is loaded, at full size; they take the fire's
        // strength the next time it is doused
        if (!fire.fireFX)
        {
            UWE.CoroutineHost.StartCoroutine(ShowHealthOnceFlamesExist(fire));
        }
    }

    private static IEnumerator ShowHealthOnceFlamesExist(Fire fire)
    {
        while (fire && !fire.fireFX)
        {
            yield return null;
        }
        if (fire)
        {
            ShowHealth(fire);
        }
    }

    /// <summary>
    ///     Douse(0) sizes the fire, its flames and its sound by its health.
    /// </summary>
    private static void ShowHealth(Fire fire)
    {
        using (PacketSuppressor<FireDoused>.Suppress())
        {
            fire.Douse(0f);
        }
    }

    /// <summary>
    ///     Called after a fire grew back (Fire.ManagedUpdate, from half a second after its last douse). Every client grows
    ///     its copy at the same rate; the simulating player tells the server, which spawns the fire for later players.
    /// </summary>
    public void OnRegrown(Fire fire)
    {
        // A fire without an id (the intro fire before it is synced) is not shared
        if (!fire.transform.parent || !fire.transform.parent.TryGetNitroxId(out NitroxId fireId))
        {
            return;
        }

        // A Cyclops fire belongs to the Cyclops' simulating player, who also starts fires (SubFire_CreateFire_Patch)
        NitroxId simulatedId = fireId;
        if (fire.fireSubRoot && !fire.fireSubRoot.TryGetIdOrWarn(out simulatedId))
        {
            return;
        }
        if (simulationOwnership.HasAnyLockType(simulatedId))
        {
            throttledPacketSender.SendThrottled(new FireRegrowth(fireId, fire.livemixin.health), _ => RegrowthKey(fireId), REGROWTH_REPORT_INTERVAL);
        }
    }

    // Not the bare id: Entities.BroadcastMetadataUpdate throttles with the id as key in the same sender
    private static object RegrowthKey(NitroxId fireId) => (typeof(FireRegrowth), fireId);

    private void Unregister(NitroxId id)
    {
        remoteDouseRates.Remove(id);
        localDouseRates.Remove(id);
        currentlyDousing.Remove(id);
        throttledPacketSender.RemovePendingPackets(RegrowthKey(id));
    }
}
