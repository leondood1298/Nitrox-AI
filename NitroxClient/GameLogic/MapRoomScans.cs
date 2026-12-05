using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Scanner Room scans. The simulating client runs a room's scan and reports what it finds; the other clients show
///     what the server sends. The scan's power is drawn on the simulating client alone.
/// </summary>
public sealed partial class MapRoomScans
{
    private const float PROGRESS_THROTTLE_SECONDS = 0.2f;

    // A base's power is gone for a moment after joining, until the game has connected its sources.
    internal const float POWER_LOSS_SECONDS = 2f;

    private readonly IPacketSender packetSender;
    private readonly ThrottledPacketSender throttledPacketSender;
    private readonly SimulationOwnership simulationOwnership;
    private readonly BasePowerConsumptionForwarder powerConsumptionForwarder;
    private readonly Func<float> secondsSinceStartup;
    private readonly Func<bool> worldLoaded;

    private readonly Dictionary<NitroxId, RoomState> statesByRoomId = [];

    public MapRoomScans(IPacketSender packetSender, ThrottledPacketSender throttledPacketSender, SimulationOwnership simulationOwnership,
        BasePowerConsumptionForwarder powerConsumptionForwarder)
        : this(packetSender, throttledPacketSender, simulationOwnership, powerConsumptionForwarder, static () => Time.realtimeSinceStartup,
            static () => Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted && !BasePowerSources.IsRebuildingBases())
    {
    }

    internal MapRoomScans(IPacketSender packetSender, ThrottledPacketSender throttledPacketSender, SimulationOwnership simulationOwnership,
        BasePowerConsumptionForwarder powerConsumptionForwarder, Func<float> secondsSinceStartup, Func<bool> worldLoaded)
    {
        this.packetSender = packetSender;
        this.throttledPacketSender = throttledPacketSender;
        this.simulationOwnership = simulationOwnership;
        this.powerConsumptionForwarder = powerConsumptionForwarder;
        this.secondsSinceStartup = secondsSinceStartup;
        this.worldLoaded = worldLoaded;
    }

    /// <summary>
    ///     The game drains the room's power in its scan update on every client. Only the simulating client may, and its
    ///     drain is reported to whoever simulates the power sources (see <see cref="BasePowerConsumptionForwarder" />).
    /// </summary>
    public bool BeforeScanUpdate(MapRoomFunctionality mapRoom)
    {
        bool hasEntityId = mapRoom.TryGetNitroxId(out NitroxId roomId);
        bool hasOwnership = hasEntityId && simulationOwnership.HasAnyLockType(roomId);
        if (hasEntityId && IsRoomOf(roomId, mapRoom))
        {
            Update(GetRoom(mapRoom, roomId));
        }
        if (ShouldSuppressPowerDrain(hasEntityId, hasOwnership))
        {
            mapRoom.timeLastPowerDrain = Time.time;
        }
        // A room without an id drains on every client, which must not be reported once per player.
        if (hasOwnership)
        {
            powerConsumptionForwarder.EnterConsumer();
        }
        return hasOwnership;
    }

    public void ScanUpdated(bool simulated)
    {
        if (simulated)
        {
            powerConsumptionForwarder.ExitConsumer();
        }
    }

    public MapRoomMetadata GetMetadata(MapRoomFunctionality mapRoom) =>
        new(mapRoom.typeToScan.ToDto(), mapRoom.numNodesScanned, mapRoom.TryGetNitroxId(out NitroxId? roomId) ? GetGeneration(roomId) : 0);

    public void ApplyMetadata(MapRoomFunctionality mapRoom, MapRoomMetadata metadata)
    {
        if (!TryGetRoom(mapRoom, out IRoom? room))
        {
            Log.Error($"Cannot apply {metadata} to a Scanner Room without an id");
            return;
        }
        ApplyMetadata(room, metadata);
    }

    // Only a scan a player started or stopped on the screen; the game also does it for other reasons.
    public void TargetChosen(MapRoomFunctionality mapRoom)
    {
        if (TryGetRoom(mapRoom, out IRoom? room))
        {
            TargetChosen(room);
        }
    }

    // The hologram update is where the game's scan reveals the next result.
    public void BlipsUpdated(MapRoomFunctionality mapRoom, int nodesScannedBefore)
    {
        if (mapRoom.numNodesScanned != nodesScannedBefore && TryGetRoom(mapRoom, out IRoom? room))
        {
            NodeScanned(room);
        }
    }

    public void RoomDestroyed(MapRoomFunctionality mapRoom)
    {
        // Not looked up by id: the object is on its way out, and its id may already belong to the room built in its place.
        foreach (RoomState state in statesByRoomId.Values)
        {
            if (state.Room is GameRoom gameRoom && ReferenceEquals(gameRoom.MapRoom, mapRoom))
            {
                RoomDestroyed(gameRoom);
                return;
            }
        }
    }

    internal static bool ShouldSuppressPowerDrain(bool hasEntityId, bool hasOwnership) => hasEntityId && !hasOwnership;

    internal long GetGeneration(NitroxId roomId) => statesByRoomId.TryGetValue(roomId, out RoomState? state) ? state.Generation : 0;

    internal void Update(IRoom room)
    {
        RoomState state = GetState(room);
        if (!state.Subscribed)
        {
            // Not only while the screen is on: the HUD shows results far from the room.
            Subscribe(room, state);
        }
        bool simulating = simulationOwnership.HasAnyLockType(room.Id);
        if (simulating != state.Simulating)
        {
            state.Simulating = simulating;
            if (simulating)
            {
                StartSimulating(room, state);
            }
            else
            {
                // Our list is not what the others see; the server answers a subscription with its list.
                Subscribe(room, state);
            }
        }
        float now = secondsSinceStartup();
        if (room.Powered)
        {
            state.Powered = true;
            state.PoweredTime = now;
        }
        else if (state.Powered && now - state.PoweredTime >= POWER_LOSS_SECONDS)
        {
            state.Powered = false;
            if (simulating)
            {
                PowerLost(room);
            }
        }
        // A report for a target still on its way to the server would carry the previous generation and be dropped.
        if (simulating && state.ReportDue && room.Target == state.Target)
        {
            state.ReportDue = false;
            ReportResults(room, state);
        }
    }

    internal void ApplyMetadata(IRoom room, MapRoomMetadata metadata)
    {
        RoomState state = GetState(room);
        if (state.MetadataApplied && metadata.Generation < state.Generation)
        {
            // An update can be applied before the spawn, which carries an older state, has finished.
            Log.Warn($"Ignoring outdated scan state of Scanner Room {room.Id}: generation {metadata.Generation}, known {state.Generation}");
            return;
        }

        TechType target = metadata.TypeToScan.ToUnity();
        bool newGeneration = !state.MetadataApplied || metadata.Generation != state.Generation;
        // The first time, the game is told even when the target matches, so it does what it does when a scan starts.
        bool newTarget = !state.MetadataApplied || room.Target != target;
        bool simulating = simulationOwnership.HasAnyLockType(room.Id);
        // The simulating client keeps scanning while a new target makes its round trip, so it can be ahead of the server.
        bool ahead = simulating && !newTarget && room.NodesScanned > metadata.NumNodesScanned;

        state.MetadataApplied = true;
        state.Generation = metadata.Generation;
        state.Target = target;
        state.NodesKnownToServer = metadata.NumNodesScanned;
        if (newGeneration && !simulating)
        {
            // What the room holds was found for the previous target.
            room.Nodes.Clear();
        }
        if (newTarget)
        {
            room.StartScanning(target);
        }
        if (!ahead)
        {
            room.NodesScanned = metadata.NumNodesScanned;
        }
        room.ShowResults();
        if (newTarget)
        {
            room.ShowTarget();
        }
        if (simulating && newGeneration)
        {
            state.ReportDue = true;
            if (ahead)
            {
                NodeScanned(room);
            }
        }
    }

    // The server answers every client, us included, with the target it settles on and its generation.
    internal void TargetChosen(IRoom room)
    {
        // Progress of the previous target that still waits to be sent would arrive after the new target and be refused.
        throttledPacketSender.RemovePendingPackets(room.Id);
        packetSender.Send(new EntityMetadataUpdate(room.Id, new MapRoomMetadata(room.Target.ToDto(), room.NodesScanned, GetGeneration(room.Id))));
    }

    // Only increases are sent: the game lowers its number when results are gone, and the server refuses a lower one.
    internal void NodeScanned(IRoom room)
    {
        RoomState state = GetState(room);
        if (!simulationOwnership.HasAnyLockType(room.Id) || room.Target != state.Target || room.NodesScanned <= state.NodesKnownToServer)
        {
            return;
        }
        state.NodesKnownToServer = room.NodesScanned;
        throttledPacketSender.SendThrottled(new EntityMetadataUpdate(room.Id, new MapRoomMetadata(room.Target.ToDto(), room.NodesScanned, state.Generation)),
            update => update.Id, PROGRESS_THROTTLE_SECONDS);
    }

    internal void RoomDestroyed(IRoom room)
    {
        if (!statesByRoomId.TryGetValue(room.Id, out RoomState? state) || !ReferenceEquals(state.Room, room))
        {
            return;
        }
        statesByRoomId.Remove(room.Id);
        if (state.Subscribed)
        {
            packetSender.Send(new MapRoomScanSubscription(room.Id, false));
        }
    }

    /// <summary>
    ///     The game stops a scan when the unpowered room's screen switches off, which uGUI_MapRoomScanner_OnDisable_Patch
    ///     prevents (that also happens on every client and on destroy). So the simulating client stops it for everyone here.
    /// </summary>
    private void PowerLost(IRoom room)
    {
        // While joining or rebuilding bases, power comes and goes; the game calls a base powered while it loads.
        if (room.Target == TechType.None || !worldLoaded())
        {
            return;
        }
        room.StartScanning(TechType.None);
        room.ShowTarget();
        TargetChosen(room);
    }

    // A packet can be held back, as during a base resync; then this is tried again.
    private void Subscribe(IRoom room, RoomState state) => state.Subscribed = packetSender.Send(new MapRoomScanSubscription(room.Id, true));

    // The server holds nothing after a restart, and the previous simulating client had other things loaded.
    private void StartSimulating(IRoom room, RoomState state)
    {
        room.ObtainNodes();
        room.ShowResults();
        state.ReportDue = true;
        state.PublishedTypes = null;
        room.ObtainTypes();
        ReportTypes(room);
    }

    // A room built again has the old one's id but starts from nothing.
    private RoomState GetState(IRoom room)
    {
        if (!statesByRoomId.TryGetValue(room.Id, out RoomState? state) || !ReferenceEquals(state.Room, room))
        {
            state = new RoomState(room);
            statesByRoomId[room.Id] = state;
        }
        return state;
    }

    private bool TryGetRoom(MapRoomFunctionality mapRoom, out IRoom? room)
    {
        if (!mapRoom || !mapRoom.TryGetNitroxId(out NitroxId? roomId) || !IsRoomOf(roomId, mapRoom))
        {
            room = null;
            return false;
        }
        room = GetRoom(mapRoom, roomId);
        return true;
    }

    // A room being replaced keeps its id until its object is destroyed.
    private static bool IsRoomOf(NitroxId roomId, MapRoomFunctionality mapRoom) =>
        NitroxEntity.TryGetObjectFrom(roomId, out GameObject gameObject) && gameObject == mapRoom.gameObject;

    private bool TryGetRoom(NitroxId roomId, out IRoom? room)
    {
        if (!NitroxEntity.TryGetObjectFrom(roomId, out GameObject gameObject) || !gameObject.TryGetComponent(out MapRoomFunctionality mapRoom))
        {
            room = null;
            return false;
        }
        room = GetRoom(mapRoom, roomId);
        return true;
    }

    private IRoom GetRoom(MapRoomFunctionality mapRoom, NitroxId roomId) =>
        statesByRoomId.TryGetValue(roomId, out RoomState? state) && state.Room is GameRoom gameRoom && ReferenceEquals(gameRoom.MapRoom, mapRoom)
            ? gameRoom
            : new GameRoom(mapRoom, roomId);

    private sealed class RoomState(IRoom room)
    {
        public IRoom Room => room;

        public long Generation;

        // The server's target; the room's own differs while a target we chose is on its way.
        public TechType Target;

        public int NodesKnownToServer;

        public bool MetadataApplied;
        public bool Subscribed;

        public bool Simulating;

        // False until first seen powered: power missing when a room appears was not lost.
        public bool Powered;

        public float PoweredTime;

        public bool ReportDue;

        public bool TypesReceived;
        public readonly HashSet<TechType> AvailableTypes = [];

        // Null when the next report must be sent whatever it contains.
        public HashSet<TechType>? PublishedTypes;

        public float PublishedRange;
        public float PublishedTime;
    }
}
