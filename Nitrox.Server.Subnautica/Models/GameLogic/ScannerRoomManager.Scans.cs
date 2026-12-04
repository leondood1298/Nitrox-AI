using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     What a room scans for (its metadata), what it found and which types it could scan for. Results and types are held
///     in memory only, as in the game, which scans again when it starts. The room's simulating client runs the scan and reports.
/// </summary>
internal sealed partial class ScannerRoomManager
{
    // Well above anything the game produces, small enough that made-up reports cannot fill the server's memory
    internal const int MAX_SNAPSHOT_RESULTS = 10000;
    private const int MAX_RESOURCE_ID_LENGTH = 256;
    private const int MAX_SCAN_TYPES = 512;

    private readonly Dictionary<NitroxId, RoomScan> scansByRoomId = [];

    private readonly HashSet<(NitroxId RoomId, SessionId SessionId)> subscribers = [];

    private readonly HashSet<NitroxId> roomsSentFabricatorState = [];

    /// <summary>
    ///     Any player who sees the room may choose a target; only its simulating player reports progress. A new target is
    ///     echoed to the sender too, as the server sets its generation; a refused sender is given the room's real state.
    /// </summary>
    public MetadataUpdateResult AcceptRoomMetadata(Player sender, Entity target, MapRoomMetadata requested)
    {
        if (target is not MapRoomEntity room)
        {
            logger.ZLogWarning($"Player {sender.Name} tried applying Map Room metadata to non-Map Room entity {target.Id}");
            return MetadataUpdateResult.Reject;
        }

        using Hold held = Enter();
        TrackRoom(room);
        MapRoomMetadata? previous = room.Metadata as MapRoomMetadata;
        MapRoomMetadata stored = previous ?? new MapRoomMetadata(NitroxTechType.None, 0);
        if (!sender.CanSee(room))
        {
            logger.ZLogWarning($"Player {sender.Name} tried updating Map Room {room.Id} while it was not visible");
            return MetadataUpdateResult.RejectAndCorrect(stored);
        }
        if (IsScanProgress(previous, requested) && simulationOwnershipData.GetPlayerForLock(room.Id) != sender)
        {
            diagnostics.RecordRejected("scan_progress", room, sessionId: sender.SessionId, reason: "non_owner");
            return MetadataUpdateResult.RejectAndCorrect(stored);
        }
        if (!TryApplyScanMetadata(room, requested, out MapRoomMetadata accepted))
        {
            logger.ZLogDebug($"Rejected stale or duplicate Map Room metadata for {room.Id}: requested {requested}, current {room.Metadata}");
            diagnostics.RecordStaleScanRequest(room, sender.SessionId, requested);
            return MetadataUpdateResult.RejectAndCorrect(stored);
        }

        if (previous != null && Equals(previous.TypeToScan, accepted.TypeToScan) && previous.Generation == accepted.Generation)
        {
            return MetadataUpdateResult.Accept(accepted);
        }
        if (scansByRoomId.TryGetValue(room.Id, out RoomScan? scan))
        {
            scan.Begin(accepted.Generation);
        }
        diagnostics.RecordAccepted("scan_target", room, sessionId: sender.SessionId, reason: accepted.TypeToScan?.Name ?? "none");
        return MetadataUpdateResult.AcceptAndEcho(accepted);
    }

    /// <summary>
    ///     The room's fabricator is a child entity with its own id; stored on the room, crafting state would replace what it scans for.
    /// </summary>
    public MetadataUpdateResult RejectFabricatorStateForRoom(Player sender, MapRoomEntity room)
    {
        using Hold held = Enter();
        // Once per room: the client sends this with every craft
        if (roomsSentFabricatorState.Add(room.Id))
        {
            diagnostics.RecordRejected("fabricator", room, sessionId: sender.SessionId, reason: "sent_for_room");
        }
        return MetadataUpdateResult.Reject;
    }

    /// <summary>
    ///     The settled list also goes back to the sender, whose own list lacks what its client has not loaded.
    /// </summary>
    public async Task ReportScanAsync(Player sender, MapRoomScanReport packet)
    {
        // Read before the gate is entered: this walks every entity of the world
        List<WorldEntity>? worldEntities = IsSimulatedBy(packet.MapRoomId, sender) ? entityRegistry.GetEntities<WorldEntity>() : null;
        using Hold held = await EnterAsync();
        if (!TryGetRoom(packet.MapRoomId, out MapRoomEntity? room))
        {
            diagnostics.RecordRejected("scan_snapshot", sessionId: sender.SessionId, reason: "unknown_room");
            return;
        }
        if (worldEntities == null || !IsSimulatedBy(room.Id, sender))
        {
            diagnostics.RecordRejected("scan_snapshot", room, sessionId: sender.SessionId, reason: "non_owner");
            return;
        }
        if (!TryResolveScanAnchor(entityRegistry, room, out NitroxVector3 scanAnchor))
        {
            diagnostics.RecordRejected("scan_snapshot", room, sessionId: sender.SessionId, reason: "invalid_anchor");
            return;
        }
        RoomScan scan = GetScan(room);
        if (!TryApplyScanReport(room, scan, packet, worldEntities, scanAnchor, out bool changed))
        {
            diagnostics.RecordRejected("scan_snapshot", room, sessionId: sender.SessionId, reason: $"stale_or_invalid_gen_{packet.Generation}_room_gen_{GetScanMetadata(room).Generation}");
            return;
        }
        diagnostics.RecordAccepted("scan_snapshot", room, sessionId: sender.SessionId, reason: $"results_{scan.Results.Count}");
        MapRoomScanSnapshot snapshot = CreateSnapshot(room, scan);
        await ReplyAsync(sender, snapshot);
        if (changed)
        {
            await SendToSubscribersAsync(room.Id, snapshot, sender);
        }
    }

    /// <summary>
    ///     A report the server knows better than (the resource still exists in range) is answered with the full list.
    /// </summary>
    public async Task ReportScanResultAsync(Player sender, MapRoomScanResultReport packet)
    {
        using Hold held = await EnterAsync();
        if (!TryGetRoom(packet.MapRoomId, out MapRoomEntity? room) || !IsSimulatedBy(room.Id, sender))
        {
            diagnostics.RecordRejected("scan_snapshot", room, sessionId: sender.SessionId, reason: room == null ? "result_unknown_room" : "result_non_owner");
            return;
        }
        NitroxVector3? scanAnchor = TryResolveScanAnchor(entityRegistry, room, out NitroxVector3 resolvedAnchor) ? resolvedAnchor : null;
        RoomScan scan = GetScan(room);
        switch (ApplyScanResultReport(room, scan, packet, entityRegistry, scanAnchor, out MapRoomScanResultRecord? accepted))
        {
            case ScanResultOutcome.CHANGED:
                MapRoomScanResultChanged change = new(room.Id, scan.Generation, accepted!, packet.Removed);
                await ReplyAsync(sender, change);
                await SendToSubscribersAsync(room.Id, change, sender);
                break;
            case ScanResultOutcome.CORRECTION_REQUIRED:
                await ReplyAsync(sender, CreateSnapshot(room, scan));
                break;
            case ScanResultOutcome.REFUSED:
                diagnostics.RecordRejected("scan_snapshot", room, sessionId: sender.SessionId, reason: $"result_stale_or_invalid_gen_{packet.Generation}_room_gen_{GetScanMetadata(room).Generation}");
                break;
        }
    }

    public async Task ReportScanTypesAsync(Player sender, MapRoomScanTypesReport packet)
    {
        // Read before the gate is entered: this walks every entity of the world
        List<WorldEntity>? worldEntities = IsSimulatedBy(packet.MapRoomId, sender) ? entityRegistry.GetEntities<WorldEntity>() : null;
        using Hold held = await EnterAsync();
        if (!TryGetRoom(packet.MapRoomId, out MapRoomEntity? room))
        {
            diagnostics.RecordRejected("scan_types", sessionId: sender.SessionId, reason: "unknown_room");
            return;
        }
        if (worldEntities == null || !IsSimulatedBy(room.Id, sender))
        {
            diagnostics.RecordRejected("scan_types", room, sessionId: sender.SessionId, reason: "non_owner");
            return;
        }
        if (!TryResolveScanAnchor(entityRegistry, room, out NitroxVector3 scanAnchor))
        {
            diagnostics.RecordRejected("scan_types", room, sessionId: sender.SessionId, reason: "invalid_anchor");
            return;
        }
        RoomScan scan = GetScan(room);
        bool reporterHasSurroundings = HasRoomSurroundingsLoaded(entityRegistry, sender, room);
        if (!TryApplyScanTypesReport(room, scan, packet, worldEntities, scanAnchor, reporterHasSurroundings, out bool changed, out bool keptStored))
        {
            diagnostics.RecordRejected("scan_types", room, sessionId: sender.SessionId, reason: "stale_or_invalid");
            return;
        }
        if (keptStored)
        {
            diagnostics.RecordRejected("scan_types", room, sessionId: sender.SessionId, reason: $"far_holder_kept_types_{scan.AvailableTypes.Count}");
            return;
        }
        diagnostics.RecordAccepted("scan_types", room, sessionId: sender.SessionId, reason: $"types_{scan.AvailableTypes.Count}", stateRevision: scan.AvailableTypesVersion);
        MapRoomScanTypesChanged types = new(room.Id, [.. scan.AvailableTypes]);
        await ReplyAsync(sender, types);
        if (changed)
        {
            await SendToSubscribersAsync(room.Id, types, sender);
        }
    }

    public async Task SetSubscriptionAsync(Player player, NitroxId roomId, bool subscribed)
    {
        using Hold held = await EnterAsync();
        if (!TryGetRoom(roomId, out MapRoomEntity? room))
        {
            return;
        }
        if (!subscribed)
        {
            subscribers.Remove((roomId, player.SessionId));
            return;
        }
        subscribers.Add((roomId, player.SessionId));
        await ReplyAsync(player, CreateSnapshot(room, GetScan(room)));
    }

    // A room never given a target has no metadata yet: it scans for nothing, at the first generation
    internal static MapRoomMetadata GetScanMetadata(MapRoomEntity room) => room.Metadata as MapRoomMetadata ?? NotScanning();

    private static MapRoomMetadata NotScanning() => new(NitroxTechType.None, 0);

    internal static bool IsScanProgress(MapRoomMetadata? current, MapRoomMetadata requested) =>
        current != null && requested.TypeToScan.Equals(current.TypeToScan) && requested.NumNodesScanned > current.NumNodesScanned;

    internal static bool TryApplyScanMetadata(MapRoomEntity room, MapRoomMetadata requested, out MapRoomMetadata accepted)
    {
        if (!TryAcceptScanMetadata(room.Metadata as MapRoomMetadata, requested, out accepted))
        {
            return false;
        }
        room.Metadata = accepted;
        return true;
    }

    /// <summary>
    ///     Only accepted if made against the room's current generation. A new target starts a new generation; more nodes
    ///     scanned of the same target is progress.
    /// </summary>
    internal static bool TryAcceptScanMetadata(MapRoomMetadata? current, MapRoomMetadata requested, out MapRoomMetadata accepted)
    {
        current ??= NotScanning();
        accepted = current;

        if (requested.Generation != current.Generation)
        {
            return false;
        }

        if (!requested.TypeToScan.Equals(current.TypeToScan))
        {
            accepted = new MapRoomMetadata(requested.TypeToScan, 0, current.Generation + 1);
            return true;
        }

        if (requested.NumNodesScanned <= current.NumNodesScanned)
        {
            return false;
        }

        accepted = new MapRoomMetadata(current.TypeToScan, requested.NumNodesScanned, current.Generation);
        return true;
    }

    // Adds the matching entities the server knows in range
    internal static bool TryApplyScanReport(MapRoomEntity room, RoomScan scan, MapRoomScanReport requested, IEnumerable<WorldEntity> worldEntities, NitroxVector3 scanAnchor,
        out bool changed)
    {
        changed = false;
        MapRoomMetadata metadata = GetScanMetadata(room);
        if (requested.MapRoomId != room.Id || requested.Generation != metadata.Generation ||
            requested.Results == null || requested.Results.Count > MAX_SNAPSHOT_RESULTS || worldEntities == null ||
            !TryNormalizeScanQuery(requested.ScanOrigin, requested.ScanRange, scanAnchor, out NitroxVector3 scanOrigin, out float scanRange))
        {
            return false;
        }
        if (!IsScanRangeAllowed(room, scanRange))
        {
            return false;
        }
        if (metadata.TypeToScan.Equals(NitroxTechType.None) && requested.Results.Count != 0)
        {
            return false;
        }
        HashSet<string> ids = [];
        foreach (MapRoomScanResultRecord result in requested.Results)
        {
            if (result == null || !IsValidResourceId(result.ResourceId) || result.TechType == null || !IsFinite(result.Position) || !ids.Add(result.ResourceId) ||
                !result.TechType.Equals(metadata.TypeToScan) || !IsWithinRange(scanOrigin, result.Position, scanRange))
            {
                return false;
            }
        }

        scan.Begin(metadata.Generation);
        changed = scan.TryReplace(MergeScanResults(requested.Results, worldEntities, metadata.TypeToScan, scanOrigin, scanRange, MAX_SNAPSHOT_RESULTS));
        return true;
    }

    /// <param name="accepted">Its position is the server's where the server has the entity.</param>
    internal static ScanResultOutcome ApplyScanResultReport(MapRoomEntity room, RoomScan scan, MapRoomScanResultReport requested, EntityRegistry entityRegistry,
        NitroxVector3? scanAnchor, out MapRoomScanResultRecord? accepted)
    {
        accepted = null;
        MapRoomScanResultRecord? reported = requested.Result;
        MapRoomMetadata metadata = GetScanMetadata(room);
        if (requested.MapRoomId != room.Id || reported == null || !IsValidResourceId(reported.ResourceId) || reported.TechType == null ||
            requested.Generation != metadata.Generation || (!requested.Removed && !IsFinite(reported.Position)) ||
            requested.IsRangeExit && !requested.Removed || entityRegistry == null ||
            metadata.TypeToScan.Equals(NitroxTechType.None) || !reported.TechType.Equals(metadata.TypeToScan))
        {
            return ScanResultOutcome.REFUSED;
        }
        scan.Begin(metadata.Generation);
        bool hasLiveExactEntity = TryGetLiveExactWorldEntity(entityRegistry, reported.ResourceId, metadata.TypeToScan, out WorldEntity liveExactEntity);
        bool hasQuery = TryGetScanQuery(room, requested.ScanOrigin, requested.ScanRange, scanAnchor, out NitroxVector3 scanOrigin, out float scanRange);
        if (requested.Removed)
        {
            MapRoomScanResultRecord? current = scan.Results.Find(result => result.ResourceId == reported.ResourceId);
            if (current == null)
            {
                return ScanResultOutcome.UNCHANGED;
            }
            if (!requested.IsRangeExit && !hasLiveExactEntity)
            {
                // Only the sender ever knew this resource, so the server takes its word that it is gone
                return Remove(scan, current, out accepted);
            }
            if (!hasQuery)
            {
                // Without a valid query an unloaded resource cannot be told from one out of range
                return ScanResultOutcome.REFUSED;
            }

            NitroxVector3 position = hasLiveExactEntity ? liveExactEntity.Transform.Position : reported.Position;
            if (!IsFinite(position))
            {
                return ScanResultOutcome.REFUSED;
            }
            if (!IsWithinRange(scanOrigin, position, scanRange))
            {
                return Remove(scan, current, out accepted);
            }
            // Still there: the sender unloaded its cell or saw it from elsewhere, and gets the list back
            return hasLiveExactEntity ? ScanResultOutcome.CORRECTION_REQUIRED : ScanResultOutcome.REFUSED;
        }

        if (!hasQuery)
        {
            return ScanResultOutcome.REFUSED;
        }
        NitroxVector3 acceptedPosition = hasLiveExactEntity ? liveExactEntity.Transform.Position : reported.Position;
        if (!IsFinite(acceptedPosition) || !IsWithinRange(scanOrigin, acceptedPosition, scanRange))
        {
            return ScanResultOutcome.REFUSED;
        }
        bool isNewResult = scan.Results.TrueForAll(result => result.ResourceId != reported.ResourceId);
        if (isNewResult && scan.Results.Count >= MAX_SNAPSHOT_RESULTS)
        {
            return ScanResultOutcome.REFUSED;
        }
        accepted = new MapRoomScanResultRecord(reported.ResourceId, reported.TechType, acceptedPosition);
        return scan.TryApply(accepted) ? ScanResultOutcome.CHANGED : ScanResultOutcome.UNCHANGED;
    }

    internal static bool TryApplyScanTypesReport(MapRoomEntity room, RoomScan scan, MapRoomScanTypesReport requested, IEnumerable<WorldEntity> worldEntities,
        NitroxVector3 scanAnchor, out bool changed) =>
        TryApplyScanTypesReport(room, scan, requested, worldEntities, scanAnchor, true, out changed, out _);

    // True when the room's base cannot be found
    internal static bool HasRoomSurroundingsLoaded(EntityRegistry entityRegistry, Player player, MapRoomEntity room) =>
        !SimulationSurroundings.TryGetRoot(entityRegistry, room, out GlobalRootEntity? root, out NitroxVector3 rootPosition) ||
        SimulationSurroundings.HasLoaded(player, root.Id, rootPosition);

    /// <param name="reporterHasSurroundings">
    ///     A client without the world around the room loaded finds nothing in range and would blank the screen for
    ///     everybody: then a list that drops a stored type is not stored (<paramref name="keptStored" />).
    /// </param>
    internal static bool TryApplyScanTypesReport(MapRoomEntity room, RoomScan scan, MapRoomScanTypesReport requested, IEnumerable<WorldEntity> worldEntities,
        NitroxVector3 scanAnchor, bool reporterHasSurroundings, out bool changed, out bool keptStored)
    {
        changed = false;
        keptStored = false;
        if (requested.MapRoomId != room.Id || requested.TechTypes == null || requested.TechTypes.Count > MAX_SCAN_TYPES ||
            requested.DetectableTechTypes == null || requested.DetectableTechTypes.Count > MAX_SCAN_TYPES || worldEntities == null ||
            !TryNormalizeScanQuery(requested.ScanOrigin, requested.ScanRange, scanAnchor, out NitroxVector3 scanOrigin, out float scanRange))
        {
            return false;
        }
        if (!IsScanRangeAllowed(room, scanRange))
        {
            return false;
        }
        HashSet<NitroxTechType> unique = [];
        foreach (NitroxTechType techType in requested.TechTypes)
        {
            if (techType == null || techType.Equals(NitroxTechType.None) || !unique.Add(techType))
            {
                return false;
            }
        }
        HashSet<NitroxTechType> detectable = [];
        foreach (NitroxTechType techType in requested.DetectableTechTypes)
        {
            if (techType == null || techType.Equals(NitroxTechType.None) || !detectable.Add(techType))
            {
                return false;
            }
        }
        List<NitroxTechType> merged = MergeScanTypes(unique, detectable, worldEntities, scanOrigin, scanRange);
        if (!reporterHasSurroundings && scan.AvailableTypesVersion > 0 && !scan.AvailableTypes.TrueForAll(merged.Contains))
        {
            keptStored = true;
            return true;
        }
        changed = scan.TrySetAvailableTypes(merged);
        return true;
    }

    private static ScanResultOutcome Remove(RoomScan scan, MapRoomScanResultRecord current, out MapRoomScanResultRecord? removed)
    {
        removed = current;
        return scan.TryRemove(current.ResourceId) ? ScanResultOutcome.CHANGED : ScanResultOutcome.UNCHANGED;
    }

    private static bool TryGetScanQuery(MapRoomEntity room, NitroxVector3 requestedOrigin, float requestedRange, NitroxVector3? scanAnchor, out NitroxVector3 scanOrigin,
        out float scanRange)
    {
        scanOrigin = NitroxVector3.Zero;
        scanRange = 0f;
        return scanAnchor.HasValue && TryNormalizeScanQuery(requestedOrigin, requestedRange, scanAnchor.Value, out scanOrigin, out scanRange) &&
               IsScanRangeAllowed(room, scanRange);
    }

    private RoomScan GetScan(MapRoomEntity room)
    {
        if (!scansByRoomId.TryGetValue(room.Id, out RoomScan? scan))
        {
            scan = new RoomScan();
            scansByRoomId[room.Id] = scan;
        }
        scan.Begin((room.Metadata as MapRoomMetadata)?.Generation ?? 0);
        return scan;
    }

    private static MapRoomScanSnapshot CreateSnapshot(MapRoomEntity room, RoomScan scan) =>
        new(room.Id, scan.Generation, CloneResults(scan.Results), [.. scan.AvailableTypes]);

    private async Task RemoveFromScanResultsAsync(NitroxId entityId)
    {
        string resourceId = entityId.ToString();
        foreach (MapRoomEntity room in GetRooms())
        {
            if (!scansByRoomId.ContainsKey(room.Id))
            {
                continue;
            }
            RoomScan scan = GetScan(room);
            if (scan.Results.Find(result => result.ResourceId == resourceId) is { } found && scan.TryRemove(resourceId))
            {
                await SendToSubscribersAsync(room.Id, new MapRoomScanResultChanged(room.Id, scan.Generation, found, true));
            }
        }
    }

    private bool IsSimulatedBy(NitroxId? roomId, Player player) => roomId != null && simulationOwnershipData.GetPlayerForLock(roomId) == player;

    private async Task SendToSubscribersAsync<T>(NitroxId roomId, T packet, Player? except = null) where T : Packet
    {
        if (!subscribers.Any(subscriber => subscriber.RoomId == roomId))
        {
            return;
        }
        foreach (Player player in playerManager.GetConnectedPlayers())
        {
            if (player != except && subscribers.Contains((roomId, player.SessionId)))
            {
                await packetSender.SendPacketAsync(packet, player.SessionId);
            }
        }
    }

    private static bool IsValidResourceId(string resourceId) => !string.IsNullOrEmpty(resourceId) && resourceId.Length <= MAX_RESOURCE_ID_LENGTH;

    private static List<MapRoomScanResultRecord> CloneResults(IEnumerable<MapRoomScanResultRecord> results) =>
        results.Select(result => new MapRoomScanResultRecord(result.ResourceId, result.TechType, result.Position)).ToList();

    private static bool TryGetLiveExactWorldEntity(EntityRegistry entityRegistry, string resourceId, NitroxTechType target, out WorldEntity worldEntity)
    {
        worldEntity = null!;
        return Guid.TryParse(resourceId, out Guid guid) &&
               entityRegistry.TryGetEntityById(new NitroxId(guid), out worldEntity!) &&
               worldEntity.TechType != null && worldEntity.TechType.Equals(target) && worldEntity.Transform != null;
    }

    internal enum ScanResultOutcome
    {
        CHANGED,
        UNCHANGED,
        REFUSED,

        // Dropped, and the sender's own list is now wrong and has to be replaced
        CORRECTION_REQUIRED
    }

    internal sealed class RoomScan
    {
        public long Generation { get; private set; }

        public List<MapRoomScanResultRecord> Results { get; private set; } = [];

        public List<NitroxTechType> AvailableTypes { get; private set; } = [];

        // 0 as long as nobody has reported a list of types
        public long AvailableTypesVersion { get; private set; }

        public void Begin(long generation)
        {
            if (generation != Generation)
            {
                Generation = generation;
                Results = [];
            }
        }

        public bool TryReplace(List<MapRoomScanResultRecord> results)
        {
            if (Results.Count == results.Count && Results.Zip(results, (left, right) =>
                    left.ResourceId == right.ResourceId && left.TechType.Equals(right.TechType) && left.Position.Equals(right.Position)).All(equal => equal))
            {
                return false;
            }
            Results = CloneResults(results);
            return true;
        }

        public bool TryApply(MapRoomScanResultRecord result)
        {
            MapRoomScanResultRecord? current = Results.Find(record => record.ResourceId == result.ResourceId);
            if (current == null)
            {
                Results.Add(result);
                return true;
            }
            if (current.TechType.Equals(result.TechType) && current.Position.Equals(result.Position))
            {
                return false;
            }
            current.TechType = result.TechType;
            current.Position = result.Position;
            return true;
        }

        public bool TryRemove(string resourceId) => Results.RemoveAll(record => record.ResourceId == resourceId) > 0;

        public bool TrySetAvailableTypes(List<NitroxTechType> types)
        {
            if (AvailableTypesVersion > 0 && AvailableTypes.SequenceEqual(types))
            {
                return false;
            }
            AvailableTypes = types;
            AvailableTypesVersion++;
            return true;
        }
    }
}
