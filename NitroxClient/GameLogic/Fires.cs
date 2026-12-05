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
///     Handles all of the <see cref="Fire" />s in the game. The only known Fire spawning is in <see cref="SubFire.CreateFire(SubFire.RoomFire)" />;
///     the fires in the Aurora come loaded with the map.
/// </summary>
public class Fires
{
    // Which fires we are currently broadcasting as dousing
    private readonly HashSet<NitroxId> currentlyDousing = [];

    private readonly HashSet<NitroxId> dousedThisFrame = [];

    private readonly Dictionary<NitroxId, float> localDouseRates = [];

    private readonly LocalPlayer localPlayer;

    private readonly IPacketSender packetSender;

    private readonly ThrottledPacketSender throttledPacketSender;

    private readonly SimulationOwnership simulationOwnership;

    private readonly Dictionary<NitroxId, Dictionary<SessionId, float>> remoteDouseRates = [];

    private const float REGROWTH_REPORT_INTERVAL = 1f;

    public Fires(IPacketSender packetSender, LocalPlayer localPlayer, ThrottledPacketSender throttledPacketSender, SimulationOwnership simulationOwnership)
    {
        this.packetSender = packetSender;
        this.localPlayer = localPlayer;
        this.throttledPacketSender = throttledPacketSender;
        this.simulationOwnership = simulationOwnership;
    }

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

        // The FireExtinguisher calls Douse() every frame while in use; dousedThisFrame becomes the stabler currentlyDousing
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
                // An extinguish packet should be on its way; reset the rates in case they are now invalid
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

        // Never below 0.1 health without an explicit extinguish, or the fire could go out on one client only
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
            fire.livemixin.health = health;
            using (PacketSuppressor<FireDoused>.Suppress())
            {
                fire.Douse(0f);
            }
        }

        if (health <= 0f)
        {
            // Not twice: for the escape pod's fire, Fire.Extinguished ends the intro, which opens the PDA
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

    public float GetRemoteDouseRate(NitroxId fireId)
    {
        return remoteDouseRates.TryGetValue(fireId, out Dictionary<SessionId, float> rates) ? rates.Values.Sum() : 0f;
    }

    // A player who leaves while spraying never sends that they stopped
    public void ForgetPlayer(SessionId sessionId)
    {
        foreach (Dictionary<SessionId, float> rates in remoteDouseRates.Values)
        {
            rates.Remove(sessionId);
        }
    }

    public void RestoreHealth(Fire fire, float health)
    {
        // As in Douse(): never below 0.1 without an explicit extinguish
        fire.livemixin.health = Mathf.Clamp(health, 0.1f, fire.livemixin.maxHealth);
        ShowHealth(fire);

        // Fire.Start() creates the flames a moment after the fire is loaded, at full size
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

    // Douse(0) sizes the fire, its flames and its sound by its health
    private static void ShowHealth(Fire fire)
    {
        using (PacketSuppressor<FireDoused>.Suppress())
        {
            fire.Douse(0f);
        }
    }

    // Every client grows its copy at the same rate; the simulating client tells the server, for players joining later
    public void OnRegrown(Fire fire)
    {
        if (!fire.transform.parent || !fire.transform.parent.TryGetNitroxId(out NitroxId fireId))
        {
            return;
        }

        // A Cyclops fire belongs to the Cyclops' simulating client, which also starts fires (SubFire_CreateFire_Patch)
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
