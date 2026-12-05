using System;
using System.Collections.Generic;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours.Vehicles;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

public class MovementBroadcaster : MonoBehaviour
{
    public const int BROADCAST_FREQUENCY = 30;
    public const float BROADCAST_PERIOD = 1f / BROADCAST_FREQUENCY;
    internal const int MAX_MOVEMENTS_PER_PACKET = VehicleMovements.MAX_MOVEMENTS_PER_PACKET;

    public static MovementBroadcaster Instance;

    public Dictionary<NitroxId, MovementReplicator> Replicators = [];
    private readonly Dictionary<NitroxId, WatchedEntry> watchedEntries = [];
    private float latestBroadcastTime;

    public void Start()
    {
        if (Instance)
        {
            Log.Error($"There's already a {nameof(MovementBroadcaster)} Instance alive, destroying the new one.");
            Destroy(this);
            return;
        }
        Instance = this;
    }

    public void OnDestroy()
    {
        Instance = null;
    }

    public void Update()
    {
        float currentTime = (float)this.Resolve<TimeManager>().RealTimeElapsed;
        if (currentTime < latestBroadcastTime + BROADCAST_PERIOD)
        {
            return;
        }
        latestBroadcastTime = currentTime;
        BroadcastLocalData(currentTime);
    }

    public void BroadcastLocalData(float time)
    {
        List<MovementData> data = [];
        List<NitroxId> watchedIds = [..watchedEntries.Keys];

        for (int i = watchedIds.Count - 1; i >= 0; i--)
        {
            NitroxId entryId = watchedIds[i];
            WatchedEntry entry = watchedEntries[entryId];
            
            if (entry.ShouldBroadcastMovement())
            {
                data.Add(entry.GetMovementData(entryId));
                entry.OnBroadcastPosition();
            }
        }

        if (data.Count == 0)
        {
            return;
        }
        IPacketSender packetSender = this.Resolve<IPacketSender>();
        foreach (VehicleMovements packet in CreateMovementPackets(data, time))
        {
            packetSender.Send(packet);
        }
    }

    internal static IEnumerable<VehicleMovements> CreateMovementPackets(List<MovementData> data, double time)
    {
        for (int offset = 0; offset < data.Count; offset += MAX_MOVEMENTS_PER_PACKET)
        {
            int count = Math.Min(MAX_MOVEMENTS_PER_PACKET, data.Count - offset);
            yield return new VehicleMovements(data.GetRange(offset, count), time);
        }
    }

    public static void RegisterWatched(GameObject gameObject, NitroxId entityId)
    {
        if (!Instance)
        {
            return;
        }

        if (!Instance.watchedEntries.ContainsKey(entityId))
        {
            Instance.watchedEntries.Add(entityId, new(entityId, gameObject.transform));
        }
    }

    public static void UnregisterWatched(NitroxId entityId)
    {
        if (Instance)
        {
            Instance.watchedEntries.Remove(entityId);
        }
    }

    public static void RegisterReplicator(MovementReplicator movementReplicator)
    {
        if (Instance)
        {
            // A replicator added again before the old one's OnDestroy ran takes its place
            Instance.Replicators[movementReplicator.objectId] = movementReplicator;
        }
    }

    public static void UnregisterReplicator(MovementReplicator movementReplicator)
    {
        // One destroyed before its Start never registered, and has no id; one replaced must not remove its successor
        if (Instance && movementReplicator.objectId != null &&
            Instance.Replicators.TryGetValue(movementReplicator.objectId, out MovementReplicator registered) && registered == movementReplicator)
        {
            Instance.Replicators.Remove(movementReplicator.objectId);
        }
    }
}
