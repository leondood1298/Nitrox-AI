using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Rooms and cameras coming into the world and leaving it.
/// </summary>
internal sealed partial class ScannerRoomManager
{
    // Called for a newly built room before it becomes reachable
    public void RoomBuilt(MapRoomEntity room)
    {
        using Hold held = Enter();
        roomsById[room.Id] = room;
        // The builder's client cannot know which numbers are free: a new camera is full, intact, dark and in the next free dock.
        // A camera with the id of an existing entity would take its place in the registry, so it is dropped.
        bool[] taken = new bool[MapRoomCameraMetadata.DOCK_COUNT];
        foreach (WorldEntity camera in room.ChildEntities.OfType<WorldEntity>().Where(IsCamera).ToArray())
        {
            int requested = ReadState(camera).DockingIndex;
            int dockingIndex = requested is >= 0 and < MapRoomCameraMetadata.DOCK_COUNT && !taken[requested] ? requested : Array.IndexOf(taken, false);
            if (dockingIndex < 0 || entityRegistry.TryGetEntityById(camera.Id, out Entity? _))
            {
                room.ChildEntities.Remove(camera);
                continue;
            }
            taken[dockingIndex] = true;
            camera.ParentId = room.Id;
            SetState(camera, EnsureCameraNumber(new MapRoomCameraMetadata(dockingIndex: dockingIndex)));
            if (camera is GlobalRootEntity globalRootCamera)
            {
                // Tracked so that it is given a simulating player
                worldEntityManager.AddOrUpdateGlobalRootEntity(globalRootCamera, false);
            }
        }
        RememberCameras(room);
    }

    /// <summary>
    ///     The builder simulates (and recharges) the new cameras and is told the numbers they were given.
    /// </summary>
    public async Task CamerasBuiltAsync(Player builder, MapRoomEntity room)
    {
        using Hold held = await EnterAsync();
        foreach (WorldEntity camera in GetDockedCameras(room))
        {
            if (simulationOwnershipData.GetPlayerForLock(camera.Id) == null && simulationOwnershipData.TryAcquire(camera.Id, builder, SimulationLockType.TRANSIENT))
            {
                await SendToAllAsync(new SimulationOwnershipChange(camera.Id, builder.SessionId, SimulationLockType.TRANSIENT,
                    SimulationWhitelist.ShouldSimulateEntityMovement(camera)));
            }
            await ReplyAsync(builder, new EntityMetadataUpdate(camera.Id, ReadState(camera)));
        }
    }

    public void MoveRooms(IEnumerable<KeyValuePair<NitroxId, NitroxInt3>> cellsByRoomId)
    {
        using Hold held = Enter();
        foreach ((NitroxId roomId, NitroxInt3 cell) in cellsByRoomId)
        {
            if (TryGetRoom(roomId, out MapRoomEntity? room))
            {
                room.Cell = cell;
            }
        }
    }

    /// <summary>
    ///     Called after the room left the entity registry. Cameras in its docks are destroyed with it, as in the game.
    /// </summary>
    public async Task RoomDeconstructedAsync(Player sender, MapRoomEntity room)
    {
        using Hold held = await EnterAsync();
        await RemoveRoomInGateAsync(sender, room);
    }

    public async Task BaseDeconstructedAsync(Player sender, NitroxId formerBaseId)
    {
        using Hold held = await EnterAsync();
        foreach (MapRoomEntity room in roomsById.Values.Where(room => room.ParentId == formerBaseId && !entityRegistry.TryGetEntityById(room.Id, out MapRoomEntity? _)).ToArray())
        {
            await RemoveRoomInGateAsync(sender, room);
        }
    }

    // Called before an entity is destroyed
    public async Task EntityRemovedAsync(Player sender, NitroxId id)
    {
        using Hold held = await EnterAsync();
        CameraView camera = GetCamera(id);
        if (camera.Exists)
        {
            // So a lock request still on its way is refused instead of granted as a lock on an unknown id
            knownCameraIds.TryAdd(id, 0);
            simulationOwnershipData.RevokeOwnerOfId(id);
            if (EndAnyControl(id, "destroy") is { } release)
            {
                await SendToAllAsync(release);
            }
            if (camera.DockedRoom != null)
            {
                diagnostics.RecordAccepted("destroy", camera.DockedRoom, id, sender.SessionId, camera.DockedSlot, "docked_camera_removed");
            }
        }

        await RemoveFromScanResultsAsync(id);
    }

    /// <summary>
    ///     A camera's whole pickup is done here: it leaves its dock and controller in an order clients rely on.
    /// </summary>
    /// <returns>True if the item is a camera and nothing is left for the caller to do.</returns>
    public async Task<bool> EntityPickedUpAsync(Player sender, Entity item)
    {
        NitroxId id = item.Id;
        using Hold held = await EnterAsync();
        CameraView camera = GetCamera(id);
        if (!camera.Exists && !IsCamera(item))
        {
            await RemoveFromScanResultsAsync(id);
            return false;
        }

        knownCameraIds.TryAdd(id, 0);
        bool hadLock = simulationOwnershipData.RevokeOwnerOfId(id);
        if (EndAnyControl(id, "pickup") is { } release)
        {
            await SendToAllAsync(release);
        }
        if (hadLock)
        {
            await SendToAllAsync(new SimulationOwnershipChange(id, SessionId.SERVER_ID, SimulationLockType.TRANSIENT));
        }

        if (camera.WorldCamera is { } worldCamera)
        {
            if (camera.DockedRoom is { } room)
            {
                // MapRoomCamera.OnPickedUp undocks the camera; the player's report of that can still be on its way
                diagnostics.RecordAccepted("pickup", room, id, sender.SessionId, camera.DockedSlot, "undocked");
                Undock(worldCamera, camera.State);
                await SendToAllAsync(new MapRoomCameraUndocked(id, room.Id));
            }
            worldEntityManager.StopTrackingEntity(worldCamera);
        }
        await RemoveFromScanResultsAsync(id);

        MapRoomCameraMetadata state = KeepCameraStateOnReplacementInGate(item);
        // MapRoomCamera.OnPickedUp switches the light off on the picking client only; others would see it lit when dropped
        if (state.LightOn)
        {
            SetState(item, state.WithLight(false));
            diagnostics.RecordAccepted("light", cameraId: id, sessionId: sender.SessionId, reason: "off_pickup");
        }
        entityRegistry.AddOrUpdate(item);

        await SendToOthersAsync(sender, new SpawnEntities(item, forceRespawn: true));
        return true;
    }

    /// <summary>
    ///     A room that is not registered yet must be the piece the update builds, taking the place of its construction ghost.
    /// </summary>
    internal static bool IsValidRoomTopology(EntityRegistry entityRegistry, UpdateBase update)
    {
        if (update.UpdatedMapRooms == null)
        {
            return false;
        }

        HashSet<NitroxInt3> cells = [];
        MapRoomEntity? builtRoom = update.BuiltPieceEntity as MapRoomEntity;
        bool builtRoomValidated = builtRoom == null;
        foreach ((NitroxId roomId, NitroxInt3 cell) in update.UpdatedMapRooms)
        {
            if (!cells.Add(cell))
            {
                return false;
            }
            if (!entityRegistry.TryGetEntityById(roomId, out MapRoomEntity room))
            {
                if (builtRoom == null ||
                    builtRoomValidated ||
                    builtRoom.Id != roomId ||
                    builtRoom.Id != update.FormerGhostId ||
                    builtRoom.Cell != cell ||
                    builtRoom.ParentId != update.BaseId ||
                    !IsPendingRoomGhost(entityRegistry, update))
                {
                    return false;
                }
                room = builtRoom;
                builtRoomValidated = true;
            }
            if (!IsAllowedRoomParent(room.ParentId, update.BaseId, update.ChildrenTransfer))
            {
                return false;
            }
        }
        return builtRoomValidated;
    }

    internal static bool IsAllowedRoomParent(NitroxId? roomParentId, NitroxId baseId, (NitroxId From, NitroxId To) transfer) =>
        roomParentId == baseId || (transfer.To == baseId && transfer.From != null && roomParentId == transfer.From);

    private static bool IsPendingRoomGhost(EntityRegistry entityRegistry, UpdateBase update) =>
        entityRegistry.TryGetEntityById(update.FormerGhostId, out GhostEntity ghost) &&
        ghost.TechType?.Name == "BaseMapRoom" &&
        ghost.ParentId == update.BaseId;

    private async Task RemoveRoomInGateAsync(Player sender, MapRoomEntity mapRoom)
    {
        RememberCameras(mapRoom);
        // Every client drops the results together with its own copy of the room
        scansByRoomId.Remove(mapRoom.Id);
        subscribers.RemoveWhere(subscriber => subscriber.RoomId == mapRoom.Id);

        // Removing the base only stops tracking the base itself; a tracked room would be handed to joiners to simulate
        worldEntityManager.RemoveGlobalRootEntity(mapRoom.Id, false);
        simulationOwnershipData.RevokeOwnerOfId(mapRoom.Id);
        await SendToAllAsync(new DropSimulationOwnership([mapRoom.Id]));

        // Docked cameras left the registry with the room, as in the game (MapRoomCameraDocking.OnDestroy); what is left
        // here is who simulated and flew them. A camera out of its dock stays
        WorldEntity[] cameras = GetDockedCameras(mapRoom);
        foreach (WorldEntity camera in cameras)
        {
            if (camera is GlobalRootEntity)
            {
                worldEntityManager.RemoveGlobalRootEntity(camera.Id, false);
            }
            simulationOwnershipData.RevokeOwnerOfId(camera.Id);
            if (EndAnyControl(camera.Id, "deconstruct", new CameraView(camera, ReadState(camera), mapRoom)) is { } release)
            {
                await SendToAllAsync(release);
            }
            await SendToAllAsync(new DropSimulationOwnership([camera.Id]));
            await RemoveFromScanResultsAsync(camera.Id);
            await SendToAllAsync(new EntityDestroyed(camera.Id));
        }
        // A lock on the room's fabricator would outlive it
        NitroxId[] heldPartIds = mapRoom.ChildEntities.OfType<PathBasedChildEntity>().Where(part => simulationOwnershipData.RevokeOwnerOfId(part.Id)).Select(part => part.Id).ToArray();
        if (heldPartIds.Length > 0)
        {
            await SendToAllAsync(new DropSimulationOwnership([.. heldPartIds]));
        }
        if (roomsById.TryGetValue(mapRoom.Id, out MapRoomEntity? tracked) && ReferenceEquals(tracked, mapRoom))
        {
            roomsById.Remove(mapRoom.Id);
        }
        diagnostics.RecordAccepted("deconstruct", mapRoom, sessionId: sender.SessionId, reason: "locks_reconciled");
        logger.ZLogInformation($"Cleared results, subscriptions, room lock and {cameras.Length} docked camera(s) while deconstructing Scanner Room {mapRoom.Id}");
    }
}
