using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     A docked camera is a child entity of its room, as a docked vehicle is of its moonpool; its dock is
///     <see cref="MapRoomCameraMetadata.DockingIndex" />.
/// </summary>
internal sealed partial class ScannerRoomManager
{
    /// <summary>
    ///     A refused report's sender has docked the camera locally and is sent the camera's real state to undo that.
    /// </summary>
    /// <returns>Whether the camera sits in that dock now.</returns>
    public async Task<bool> DockCameraAsync(Player sender, MapRoomCameraDocked packet)
    {
        using Hold held = await EnterAsync();
        CameraView camera = GetCamera(packet.CameraId);
        bool roomWasKnown = packet.MapRoomId != null && roomsById.ContainsKey(packet.MapRoomId);
        TryGetRoom(packet.MapRoomId, out MapRoomEntity? room);
        // Only a camera out in the world can be docked: a dock report can cross the pickup on its way to the server
        string? refusal = packet.DockingIndex is < 0 or >= MapRoomCameraMetadata.DOCK_COUNT ? "invalid_slot" :
                          room == null ? roomWasKnown ? "room_removed" : "unknown_room" :
                          camera.WorldCamera == null ? "unknown_camera" : null;
        if (refusal == null && camera.DockedRoom == room && camera.State.DockingIndex == packet.DockingIndex)
        {
            diagnostics.RecordAccepted("dock", room, packet.CameraId, sender.SessionId, packet.DockingIndex, "idempotent");
            return true;
        }
        refusal ??= simulationOwnershipData.GetPlayerForLock(packet.CameraId) != sender ? "non_owner" :
                    camera.DockedRoom != null || GetDockedCamera(room!, packet.DockingIndex) != null ? "slot_conflict" : null;
        if (refusal != null || room == null || camera.WorldCamera is not { } worldCamera)
        {
            diagnostics.RecordRejected("dock", room, packet.CameraId, sender.SessionId, packet.DockingIndex, refusal);
            await CorrectDockingAsync(sender, camera);
            return false;
        }

        knownCameraIds.TryAdd(worldCamera.Id, 0);
        SetParent(worldCamera, room);
        SetState(worldCamera, EnsureCameraNumber(camera.State).WithDockingIndex(packet.DockingIndex));
        diagnostics.RecordAccepted("dock", room, worldCamera.Id, sender.SessionId, packet.DockingIndex, "changed");

        // The player who flew the camera in keeps control while it is docked, as in the game. Any other exclusive
        // lock (a Stalker carrying the camera) ended with the dock and becomes plain simulation
        if (simulationOwnershipData.TryGetLock(worldCamera.Id, out SimulationOwnershipData.PlayerLock playerLock) && !IsController(worldCamera.Id, playerLock.Player.SessionId))
        {
            await GiveUpExclusiveLockAsync(worldCamera.Id, playerLock.Player);
        }
        await SendToOthersAsync(sender, packet);
        return true;
    }

    /// <returns>Whether the camera is out of that room's docks now.</returns>
    public async Task<bool> UndockCameraAsync(Player sender, MapRoomCameraUndocked packet)
    {
        using Hold held = await EnterAsync();
        CameraView camera = GetCamera(packet.CameraId);
        TryGetRoom(packet.MapRoomId, out MapRoomEntity? room);
        if (camera.WorldCamera is { } looseCamera && camera.DockedRoom == null)
        {
            diagnostics.RecordAccepted("undock", room, looseCamera.Id, sender.SessionId, reason: "idempotent");
            return true;
        }
        string? refusal = camera.WorldCamera == null ? "unknown_camera" :
                          room == null || camera.DockedRoom != room ? "not_docked_there" :
                          simulationOwnershipData.GetPlayerForLock(packet.CameraId) != sender ? "non_owner" : null;
        if (refusal != null || camera.WorldCamera is not { } worldCamera)
        {
            diagnostics.RecordRejected("undock", room, packet.CameraId, sender.SessionId, camera.DockedSlot, refusal);
            await CorrectDockingAsync(sender, camera);
            return false;
        }

        Undock(worldCamera, camera.State);
        diagnostics.RecordAccepted("undock", room, worldCamera.Id, sender.SessionId, camera.DockedSlot, "changed");
        await SendToOthersAsync(sender, packet);
        return true;
    }

    private static WorldEntity? GetDockedCamera(MapRoomEntity room, int dockingIndex) =>
        room.ChildEntities.OfType<WorldEntity>().FirstOrDefault(child => IsCamera(child) && ReadState(child).DockingIndex == dockingIndex);

    private static WorldEntity[] GetDockedCameras(MapRoomEntity room) =>
        room.ChildEntities.OfType<WorldEntity>().Where(child => IsCamera(child) && ReadState(child).IsDocked).ToArray();

    private void Undock(WorldEntity camera, MapRoomCameraMetadata state)
    {
        SetParent(camera, null);
        SetState(camera, state.WithDockingIndex(MapRoomCameraMetadata.NOT_DOCKED));
        worldEntityManager.TrackEntityInTheWorld(camera);
    }

    /// <summary>
    ///     Only the entity tree changes: the camera's transform stays a place in the world, as in the game, which does not
    ///     put a docked camera under its room either.
    /// </summary>
    private void SetParent(WorldEntity camera, MapRoomEntity? room)
    {
        if (camera.ParentId != null && entityRegistry.TryGetEntityById(camera.ParentId, out Entity? parent))
        {
            parent.ChildEntities.RemoveAll(child => child.Id == camera.Id);
        }
        camera.ParentId = room?.Id;
        room?.ChildEntities.Add(camera);
    }

    /// <summary>
    ///     Gives a loaded camera whose place is missing or NaN a place again: a loose one goes into the first free dock,
    ///     otherwise it is put at the room's base.
    /// </summary>
    private void PlaceCamerasWithoutPlace()
    {
        WorldEntity[] lost = [.. entityRegistry.GetEntities<WorldEntity>()
                                               .Where(camera => IsCamera(camera) && (camera.Transform == null || !camera.Transform.IsFinite()))
                                               .OrderBy(camera => camera.Id.ToString(), StringComparer.Ordinal)];
        foreach (WorldEntity camera in lost)
        {
            CameraView view = GetCamera(camera.Id);
            MapRoomEntity? room = view.DockedRoom;
            string outcome = room != null ? $"stays in dock {view.DockedSlot} of Scanner Room {room.Id}" : "";
            if (room == null && TryFindFreeDock(out MapRoomEntity? freeRoom, out int dockingIndex))
            {
                SetParent(camera, freeRoom);
                SetState(camera, view.State.WithDockingIndex(dockingIndex));
                room = freeRoom;
                outcome = $"was put into dock {dockingIndex} of Scanner Room {room.Id}";
            }
            MapRoomEntity? placeRoom = room ?? GetRooms().OrderBy(candidate => candidate.Id.ToString(), StringComparer.Ordinal).FirstOrDefault();
            NitroxVector3 place = placeRoom != null ? GetBasePosition(placeRoom) : NitroxVector3.Zero;
            if (room == null)
            {
                outcome = placeRoom != null ? $"was put at the base of Scanner Room {placeRoom.Id}" : "was put at the origin of the world, as there is no Scanner Room";
            }
            camera.Transform ??= new NitroxTransform();
            camera.Transform.SetParent(null, false);
            camera.Transform.LocalPosition = place;
            camera.Transform.LocalRotation = NitroxQuaternion.Identity;
            camera.Transform.LocalScale = NitroxVector3.One;
            logger.ZLogWarning($"Scanner Room camera {camera.Id} (number {view.State.CameraNumber}) was saved without a valid place and {outcome}, at {place}");
            diagnostics.RecordAccepted("heal_place", room, camera.Id, slot: room != null ? ReadState(camera).DockingIndex : null, reason: room != null ? "docked" : "placed");
        }
    }

    private bool TryFindFreeDock([NotNullWhen(true)] out MapRoomEntity? room, out int dockingIndex)
    {
        foreach (MapRoomEntity candidate in GetRooms().OrderBy(candidate => candidate.Id.ToString(), StringComparer.Ordinal))
        {
            for (int index = 0; index < MapRoomCameraMetadata.DOCK_COUNT; index++)
            {
                if (GetDockedCamera(candidate, index) == null)
                {
                    room = candidate;
                    dockingIndex = index;
                    return true;
                }
            }
        }
        room = null;
        dockingIndex = MapRoomCameraMetadata.NOT_DOCKED;
        return false;
    }

    // A room's transform is empty on the server; its base has a place
    private NitroxVector3 GetBasePosition(MapRoomEntity room) =>
        room.ParentId != null && entityRegistry.TryGetEntityById(room.ParentId, out WorldEntity? parent) && parent.Transform != null && parent.Transform.Position.IsFinite()
            ? parent.Transform.Position
            : NitroxVector3.Zero;

    private async Task CorrectDockingAsync(Player sender, CameraView camera)
    {
        if (camera.WorldCamera is { } worldCamera)
        {
            await ReplyAsync(sender, new EntityMetadataUpdate(worldCamera.Id, camera.State));
        }
    }
}
