using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     A room's scan results. The simulating client's game fills and reports them; other clients fill them from the server.
/// </summary>
public sealed partial class MapRoomScans
{
    private const float RESULT_CHANGE_THROTTLE_SECONDS = 0.5f;

    // Ten centimetres: a result of the same type this close to where a resource was picked up is taken for it.
    private const float PICKUP_POSITION_TOLERANCE_SQUARED = 0.01f;

    // One centimetre: a resource registered again closer than this to where it was has not moved.
    private const float MOVED_SQR_DISTANCE_THRESHOLD = 0.0001f;

    public bool ScansLocally(MapRoomFunctionality mapRoom) => !TryGetRoom(mapRoom, out IRoom? room) || ScansLocally(room);

    public bool ObtainsResultsLocally(MapRoomFunctionality mapRoom, TechType target) => !TryGetRoom(mapRoom, out IRoom? room) || ObtainsResultsLocally(room, target);

    public void ResourceDiscovered(MapRoomFunctionality mapRoom, ResourceTrackerDatabase.ResourceInfo info)
    {
        if (TryGetRoom(mapRoom, out IRoom? room))
        {
            ResourceDiscovered(room, info);
        }
    }

    public void ResourceRemoved(MapRoomFunctionality mapRoom, ResourceTrackerDatabase.ResourceInfo info)
    {
        if (TryGetRoom(mapRoom, out IRoom? room))
        {
            ResourceRemoved(room, info);
        }
    }

    /// <summary>
    ///     Asked before the game registers a resource: registering one it already has overwrites where it was.
    /// </summary>
    public static Vector3? FindRegisteredPosition(string uniqueId, TechType techType)
    {
        ResourceTrackerDatabase.ResourceInfo existing = FindRegistered(uniqueId, techType);
        return existing != null ? existing.position : null;
    }

    /// <summary>
    ///     For a resource it already had, the game only takes the new position and tells nobody, so a move is reported here.
    /// </summary>
    public void ResourceRegistered(string uniqueId, TechType techType, Vector3 position, Vector3? previousPosition)
    {
        if (!previousPosition.HasValue || (previousPosition.Value - position).sqrMagnitude < MOVED_SQR_DISTANCE_THRESHOLD)
        {
            return;
        }
        ResourceTrackerDatabase.ResourceInfo moved = FindRegistered(uniqueId, techType);
        if (moved == null)
        {
            return;
        }
        foreach (MapRoomFunctionality mapRoom in MapRoomFunctionality.mapRooms)
        {
            if (TryGetRoom(mapRoom, out IRoom? room))
            {
                ResourceMoved(room, moved);
            }
        }
    }

    public void ResultsObtained(MapRoomFunctionality mapRoom)
    {
        if (TryGetRoom(mapRoom, out IRoom? room))
        {
            ResultsObtained(room);
        }
    }

    // The server tells the other players about a picked up resource, but not the one who picked it up.
    public void RemoveResource(NitroxId resourceId, TechType techType, Vector3 position)
    {
        string id = resourceId.ToString();
        foreach (MapRoomFunctionality mapRoom in MapRoomFunctionality.mapRooms)
        {
            if (TryGetRoom(mapRoom, out IRoom? room))
            {
                RemoveResource(room, id, techType, position);
            }
        }
        RemoveHudNode(id, techType, position);
    }

    // For a room about to be deconstructed, so that nothing of it stays on the HUD.
    public void ClearResults(MapRoomFunctionality mapRoom)
    {
        mapRoom.resourceNodes.Clear();
        mapRoom.numNodesScanned = 0;
        ShowResults(mapRoom);
    }

    public void ApplySnapshot(MapRoomScanSnapshot snapshot)
    {
        if (TryGetRoom(snapshot.MapRoomId, out IRoom? room))
        {
            ApplySnapshot(room, snapshot);
        }
    }

    public void ApplyChange(MapRoomScanResultChanged change)
    {
        if (TryGetRoom(change.MapRoomId, out IRoom? room))
        {
            ApplyChange(room, change);
        }
    }

    // Only the simulating client scans: every client has other parts of the world loaded.
    internal bool ScansLocally(IRoom room) => simulationOwnership.HasAnyLockType(room.Id);

    internal bool ObtainsResultsLocally(IRoom room, TechType target)
    {
        if (ScansLocally(room))
        {
            return true;
        }
        // The game would have emptied the list first. What the server sent for this target stays: the game
        // also asks when only the scan range changed.
        room.Nodes.RemoveAll(info => info.techType != target);
        return false;
    }

    // The server is sent the new list and answers with the one every client gets.
    internal void ResultsObtained(IRoom room)
    {
        if (simulationOwnership.HasAnyLockType(room.Id))
        {
            GetState(room).ReportDue = true;
        }
    }

    internal void ResourceDiscovered(IRoom room, ResourceTrackerDatabase.ResourceInfo info)
    {
        if (!simulationOwnership.HasAnyLockType(room.Id))
        {
            return;
        }
        if (!IsOfTarget(room, info))
        {
            Evict(room, info);
            return;
        }
        if (!IsInRange(room, info))
        {
            // The game adds a matching resource within a fixed distance, whatever the room's range is.
            Evict(room, info);
            ReportResult(room, info, removed: true, isRangeExit: true, throttled: true);
            return;
        }

        // The game later removes its own entry by reference; one the server added under the same id would stay behind.
        if (UpsertLiveDiscoveredResource(room.Nodes, info))
        {
            ResultsChanged(room);
        }
        ReportResult(room, info, removed: false, isRangeExit: false, throttled: false);
    }

    internal void ResourceRemoved(IRoom room, ResourceTrackerDatabase.ResourceInfo info)
    {
        if (info == null || !IsOfTarget(room, info) || !simulationOwnership.HasAnyLockType(room.Id))
        {
            return;
        }
        // The game removes by reference. An entry the server added under the same id has to go as well.
        Evict(room, info);
        ReportResult(room, info, removed: true, isRangeExit: false, throttled: false);
    }

    internal void ResourceMoved(IRoom room, ResourceTrackerDatabase.ResourceInfo info)
    {
        if (info == null || !IsOfTarget(room, info) || !simulationOwnership.HasAnyLockType(room.Id))
        {
            return;
        }
        bool leftRange = !IsInRange(room, info);
        ReportResult(room, info, leftRange, leftRange, throttled: true);
    }

    internal void ApplySnapshot(IRoom room, MapRoomScanSnapshot snapshot)
    {
        RoomState state = GetState(room);
        // After a server start nobody has reported the types yet; until then every client lists its own.
        if (snapshot.AvailableTypes.Count > 0 || state.TypesReceived)
        {
            SetAvailableTypes(room, state, snapshot.AvailableTypes);
        }
        if (snapshot.Generation != state.Generation)
        {
            return;
        }
        ReconcileSnapshot(room.Nodes, snapshot.Results);
        ResultsChanged(room);
    }

    internal void ApplyChange(IRoom room, MapRoomScanResultChanged change)
    {
        if (change.Generation != GetState(room).Generation)
        {
            return;
        }
        ApplyChangeToList(room.Nodes, change);
        ResultsChanged(room);
    }

    internal static void RemoveResource(IRoom room, string resourceId, TechType techType, Vector3 position)
    {
        if (RemoveFromList(room.Nodes, resourceId, techType, position))
        {
            ResultsChanged(room);
        }
    }

    internal static void ReconcileSnapshot(List<ResourceTrackerDatabase.ResourceInfo> target, IEnumerable<MapRoomScanResultRecord> results)
    {
        target.Clear();
        foreach (MapRoomScanResultRecord result in results)
        {
            target.Add(ToResourceInfo(result));
        }
    }

    internal static void ApplyChangeToList(List<ResourceTrackerDatabase.ResourceInfo> target, MapRoomScanResultChanged change)
    {
        MapRoomScanResultRecord result = change.Result;
        if (change.Removed)
        {
            RemoveFromList(target, result.ResourceId);
            return;
        }
        int index = target.FindIndex(info => info.uniqueId == result.ResourceId);
        if (index < 0)
        {
            target.Add(ToResourceInfo(result));
            return;
        }

        // Changed, not replaced: on the simulating client the game later removes this entry by reference, and a
        // copy would stay behind as a ghost when its cell unloads.
        ResourceTrackerDatabase.ResourceInfo existing = target[index];
        existing.techType = result.TechType.ToUnity();
        existing.position = result.Position.ToUnity();
        for (int duplicateIndex = target.Count - 1; duplicateIndex > index; duplicateIndex--)
        {
            if (target[duplicateIndex].uniqueId == result.ResourceId)
            {
                target.RemoveAt(duplicateIndex);
            }
        }
    }

    // Makes the entry the game just added the only one with its id.
    internal static bool UpsertLiveDiscoveredResource(List<ResourceTrackerDatabase.ResourceInfo> target, ResourceTrackerDatabase.ResourceInfo liveInfo)
    {
        if (target == null || liveInfo == null || string.IsNullOrEmpty(liveInfo.uniqueId))
        {
            return false;
        }

        int firstMatchIndex = target.FindIndex(info => info != null && info.uniqueId == liveInfo.uniqueId);
        if (firstMatchIndex < 0)
        {
            target.Add(liveInfo);
            return true;
        }

        int matchCount = 0;
        bool onlyMatchIsLive = false;
        foreach (ResourceTrackerDatabase.ResourceInfo info in target)
        {
            if (info != null && info.uniqueId == liveInfo.uniqueId)
            {
                matchCount++;
                onlyMatchIsLive = ReferenceEquals(info, liveInfo);
            }
        }
        if (matchCount == 1 && onlyMatchIsLive)
        {
            return false;
        }

        target.RemoveAll(info => info != null && info.uniqueId == liveInfo.uniqueId);
        target.Insert(Math.Min(firstMatchIndex, target.Count), liveInfo);
        return true;
    }

    internal static bool EvictDiscoveredResourceFromList(List<ResourceTrackerDatabase.ResourceInfo> target, ResourceTrackerDatabase.ResourceInfo info)
    {
        if (target == null || info == null)
        {
            return false;
        }
        return string.IsNullOrEmpty(info.uniqueId)
            ? target.RemoveAll(candidate => ReferenceEquals(candidate, info)) > 0
            : RemoveFromList(target, info.uniqueId);
    }

    internal static bool RemoveFromList(List<ResourceTrackerDatabase.ResourceInfo> target, string resourceId) => RemoveFromList(target, resourceId, TechType.None, null);

    internal static bool RemoveFromSet(HashSet<ResourceTrackerDatabase.ResourceInfo> target, string resourceId) => RemoveFromSet(target, resourceId, TechType.None, null);

    internal static bool RemoveFromList(List<ResourceTrackerDatabase.ResourceInfo> target, string resourceId, TechType techType, Vector3? pickupPosition) =>
        target.RemoveAll(info => MatchesPickup(info, resourceId, techType, pickupPosition)) > 0;

    internal static bool RemoveFromSet(HashSet<ResourceTrackerDatabase.ResourceInfo> target, string resourceId, TechType techType, Vector3? pickupPosition) =>
        target.RemoveWhere(info => MatchesPickup(info, resourceId, techType, pickupPosition)) > 0;

    // A resource's id can change when it is picked up, so it is also matched by type at the pickup place.
    internal static bool MatchesPickup(ResourceTrackerDatabase.ResourceInfo info, string resourceId, TechType techType, Vector3? pickupPosition) =>
        info.uniqueId == resourceId || pickupPosition.HasValue && techType != TechType.None && info.techType == techType &&
        (info.position - pickupPosition.Value).sqrMagnitude <= PICKUP_POSITION_TOLERANCE_SQUARED;

    private void ReportResults(IRoom room, RoomState state)
    {
        List<MapRoomScanResultRecord> results = [];
        foreach (ResourceTrackerDatabase.ResourceInfo info in room.Nodes)
        {
            if (IsOfTarget(room, info) && IsInRange(room, info))
            {
                results.Add(new MapRoomScanResultRecord(info.uniqueId, info.techType.ToDto(), info.position.ToDto()));
            }
        }
        packetSender.Send(new MapRoomScanReport(room.Id, state.Generation, room.ScanOrigin.ToDto(), room.ScanRange, results));
    }

    private void ReportResult(IRoom room, ResourceTrackerDatabase.ResourceInfo info, bool removed, bool isRangeExit, bool throttled)
    {
        RoomState state = GetState(room);
        if (room.Target != state.Target)
        {
            // The server has not confirmed this target yet. The full list is reported once it has.
            return;
        }
        MapRoomScanResultReport report = new(room.Id, state.Generation, new MapRoomScanResultRecord(info.uniqueId, info.techType.ToDto(), info.position.ToDto()), removed,
            isRangeExit, room.ScanOrigin.ToDto(), room.ScanRange);
        if (throttled)
        {
            throttledPacketSender.SendThrottled(report, sent => (sent.MapRoomId, sent.Result.ResourceId), RESULT_CHANGE_THROTTLE_SECONDS);
        }
        else
        {
            packetSender.Send(report);
        }
    }

    private static ResourceTrackerDatabase.ResourceInfo FindRegistered(string uniqueId, TechType techType)
    {
        foreach (ResourceTrackerDatabase.ResourceInfo info in ResourceTrackerDatabase.GetNodes(techType))
        {
            if (info.uniqueId == uniqueId)
            {
                return info;
            }
        }
        return null;
    }

    private static void Evict(IRoom room, ResourceTrackerDatabase.ResourceInfo info)
    {
        if (EvictDiscoveredResourceFromList(room.Nodes, info))
        {
            ResultsChanged(room);
        }
    }

    // The scan cannot have revealed more than there is to find.
    private static void ResultsChanged(IRoom room)
    {
        room.NodesScanned = Math.Min(room.NodesScanned, room.Nodes.Count);
        room.ShowResults();
    }

    private static bool IsOfTarget(IRoom room, ResourceTrackerDatabase.ResourceInfo info) =>
        info != null && !string.IsNullOrEmpty(info.uniqueId) && info.techType == room.Target;

    private static bool IsInRange(IRoom room, ResourceTrackerDatabase.ResourceInfo info) =>
        (room.ScanOrigin - info.position).sqrMagnitude <= room.ScanRange * room.ScanRange;

    private static ResourceTrackerDatabase.ResourceInfo ToResourceInfo(MapRoomScanResultRecord result) => new()
    {
        uniqueId = result.ResourceId,
        techType = result.TechType.ToUnity(),
        position = result.Position.ToUnity()
    };
}
