using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     Everything the server knows and decides about Scanner Rooms and their cameras. Scan results, available types and
///     subscriptions are not part of any entity: they are neither saved nor sent to a joining player.
/// </summary>
/// <remarks>
///     One gate guards all of it, and change packets are queued before it is left so clients see changes in order.
///     The gate is taken before the <see cref="SimulationOwnershipData" /> lock and is not reentrant: nothing awaited
///     inside it may call a method of this class that enters it.
/// </remarks>
internal sealed partial class ScannerRoomManager(IPacketSender packetSender, EntityRegistry entityRegistry, WorldEntityManager worldEntityManager,
    SimulationOwnershipData simulationOwnershipData, PlayerManager playerManager, ScannerRoomDiagnostics diagnostics,
    ILogger<ScannerRoomManager> logger) : ISessionCleaner
{
    private static readonly NitroxTechType MAP_ROOM_CAMERA_TECH_TYPE = new("MapRoomCamera");

    private readonly SemaphoreSlim gate = new(1, 1);

    // The entity registry stays the authority on which of these still exist. Only used inside the gate
    private readonly Dictionary<NitroxId, MapRoomEntity> roomsById = [];

    /// <summary>
    ///     Kept after the camera is gone, so a request still on its way is refused as one for a camera instead of handled as
    ///     one for an ordinary entity. Written inside the gate, read from anywhere.
    /// </summary>
    private readonly ConcurrentDictionary<NitroxId, byte> knownCameraIds = new();

    // Camera control ends in RevokeLocksOfSessionAsync, which has to run before the cameras are handed to other players
    public async Task OnEventAsync(ISessionCleaner.Args args)
    {
        using Hold held = await EnterAsync();
        // Session ids are handed out again after a delay, so a subscription must not outlive its session
        subscribers.RemoveWhere(subscriber => subscriber.SessionId == args.Session.Id);
    }

    // Does not enter the gate
    public bool IsScannerCamera(NitroxId id) => id != null && (knownCameraIds.ContainsKey(id) || IsWorldCamera(id));

    public bool IsDockedCamera(WorldEntity entity) =>
        IsCamera(entity) && entity.ParentId != null && entityRegistry.TryGetEntityById(entity.ParentId, out MapRoomEntity? _);

    internal static bool HoldsScannerRoomState(Entity entity) => entity is MapRoomEntity || IsCamera(entity) || entity.Metadata is MapRoomCameraMetadata;

    // An entity has one metadata slot; anything else in it would lose the room's or camera's state for later joiners
    public MetadataUpdateResult RejectReplacement(Player sender, Entity target, EntityMetadata metadata)
    {
        using Hold held = Enter();
        CameraView camera = GetCamera(target.Id);
        diagnostics.RecordRejected("metadata", target as MapRoomEntity ?? camera.DockedRoom, camera.Exists ? target.Id : null, sender.SessionId, reason: $"replaced_by_{metadata.GetType().Name}");
        return MetadataUpdateResult.Reject;
    }

    // Called once the saved world is in the entity registry and before any player can connect
    public void WorldLoaded()
    {
        using Hold held = Enter();
        foreach (MapRoomEntity room in entityRegistry.GetEntities<MapRoomEntity>())
        {
            roomsById[room.Id] = room;
            RememberCameras(room);
        }
        List<Entity> cameras = entityRegistry.GetAllEntities().Where(IsCamera).ToList();
        lastCameraNumber = cameras.Count == 0 ? 0 : cameras.Max(camera => ReadState(camera).CameraNumber);
        // In a fixed order, so cameras without numbers get the same ones every time the world is loaded
        foreach (Entity camera in cameras.OrderBy(camera => camera.Id.ToString(), StringComparer.Ordinal))
        {
            SetState(camera, EnsureCameraNumber(ReadState(camera)));
        }
        PlaceCamerasWithoutPlace();
        foreach (MapRoomEntity room in GetRooms())
        {
            diagnostics.RecordCheckpoint("load", room);
        }
    }

    public ScannerRoomSnapshot? GetSnapshot(NitroxId roomId)
    {
        using Hold held = Enter();
        return TryGetRoom(roomId, out MapRoomEntity? room) ? Capture(room) : null;
    }

    public IReadOnlyList<ScannerRoomSnapshot> GetSnapshots() => GetSnapshots(out _);

    // worldCameras leaves out cameras in an inventory
    public IReadOnlyList<ScannerRoomSnapshot> GetSnapshots(out IReadOnlyList<ScannerCameraSnapshot> worldCameras)
    {
        using Hold held = Enter();
        worldCameras = [.. entityRegistry.GetEntities<WorldEntity>()
                                         .Where(IsCamera)
                                         .OrderBy(camera => camera.Id.ToString(), StringComparer.Ordinal)
                                         .Select(camera => new ScannerCameraSnapshot(camera.Id, ReadState(camera), camera.Transform?.Position))];
        return [.. GetRooms().OrderBy(room => room.Id.ToString(), StringComparer.Ordinal).Select(Capture)];
    }

    /// <summary>
    ///     Replaces every Scanner Room by a copy taken at one moment, so a save or resync can serialize on its own thread
    ///     while packets keep changing the live rooms.
    /// </summary>
    public List<GlobalRootEntity> DetachRooms(IEnumerable<GlobalRootEntity> entities, out IReadOnlyList<ScannerRoomSnapshot> rooms)
    {
        using Hold held = Enter();
        return DetachRoomsInGate(entities, out rooms);
    }

    /// <inheritdoc cref="DetachRooms(IEnumerable{GlobalRootEntity}, out IReadOnlyList{ScannerRoomSnapshot})" />
    public List<GlobalRootEntity> DetachRooms(IEnumerable<GlobalRootEntity> entities) => DetachRooms(entities, out _);

    internal async Task<IDisposable> HoldGateAsync() => await EnterAsync();

    private List<GlobalRootEntity> DetachRoomsInGate(IEnumerable<GlobalRootEntity> entities, out IReadOnlyList<ScannerRoomSnapshot> rooms)
    {
        List<ScannerRoomSnapshot> copies = [];
        List<GlobalRootEntity> detached = [];
        foreach (GlobalRootEntity entity in entities)
        {
            switch (entity)
            {
                case MapRoomEntity room:
                    detached.Add(Detach(room, copies));
                    break;
                case BuildEntity build when build.ChildEntities.Exists(child => child is MapRoomEntity):
                    // The base is copied shallowly so the room's copy can take its place
                    List<Entity> children = [.. build.ChildEntities.Select(child => child is MapRoomEntity room ? Detach(room, copies) : child)];
                    detached.Add(new BuildEntity(build.BaseData, build.Transform, build.Level, build.ClassId, build.SpawnedByServer, build.Id, build.TechType,
                        build.Metadata, build.ParentId, children)
                    { OperationId = build.OperationId });
                    break;
                case BuildEntity build:
                    // Copied too: building packets keep replacing its data and pieces while the reply is serialized
                    detached.Add(new BuildEntity(build.BaseData, build.Transform, build.Level, build.ClassId, build.SpawnedByServer, build.Id, build.TechType,
                        build.Metadata, build.ParentId, [.. build.ChildEntities])
                    { OperationId = build.OperationId });
                    break;
                default:
                    detached.Add(entity);
                    break;
            }
        }
        rooms = copies;
        return detached;
    }

    private MapRoomEntity Detach(MapRoomEntity room, List<ScannerRoomSnapshot> copies)
    {
        ScannerRoomSnapshot snapshot = Capture(room);
        copies.Add(snapshot);
        return snapshot.Room;
    }

    private ScannerRoomSnapshot Capture(MapRoomEntity room)
    {
        scansByRoomId.TryGetValue(room.Id, out RoomScan? scan);
        return new ScannerRoomSnapshot(CopyRoom(room), scan?.Results.Count ?? 0, scan?.AvailableTypes.Count ?? 0);
    }

    // Copies the cameras and fabricator too; the room's other children are shared with the original
    private static MapRoomEntity CopyRoom(MapRoomEntity room) => new(room.Id, room.ParentId!, room.Cell)
    {
        TechType = room.TechType,
        Metadata = room.Metadata,
        ChildEntities = [.. room.ChildEntities.Select(CopyChild)],
        Transform = room.Transform,
        Level = room.Level,
        ClassId = room.ClassId,
        SpawnedByServer = room.SpawnedByServer
    };

    private static Entity CopyChild(Entity child) => child switch
    {
        GlobalRootEntity camera when IsCamera(camera) =>
            new GlobalRootEntity(camera.Transform, camera.Level, camera.ClassId, camera.SpawnedByServer, camera.Id, camera.TechType, camera.Metadata, camera.ParentId, [.. camera.ChildEntities]),
        PathBasedChildEntity part => new PathBasedChildEntity(part.Path, part.Id, part.TechType, part.Metadata, part.ParentId, [.. part.ChildEntities]),
        _ => child
    };

    private async ValueTask<Hold> EnterAsync()
    {
        await gate.WaitAsync();
        return new Hold(gate);
    }

    private Hold Enter()
    {
        gate.Wait();
        return new Hold(gate);
    }

    // A room the registry no longer holds stays in roomsById until its deconstruction has been handled
    private bool TryGetRoom(NitroxId? roomId, [NotNullWhen(true)] out MapRoomEntity? room)
    {
        room = null;
        if (roomId == null || !entityRegistry.TryGetEntityById(roomId, out room))
        {
            return false;
        }
        TrackRoom(room);
        return true;
    }

    private void TrackRoom(MapRoomEntity room)
    {
        if (roomsById.TryGetValue(room.Id, out MapRoomEntity? tracked) && ReferenceEquals(tracked, room))
        {
            return;
        }
        roomsById[room.Id] = room;
        RememberCameras(room);
    }

    private void RememberCameras(MapRoomEntity room)
    {
        foreach (Entity child in room.ChildEntities)
        {
            if (IsCamera(child))
            {
                knownCameraIds.TryAdd(child.Id, 0);
            }
        }
    }

    private List<MapRoomEntity> GetRooms()
    {
        List<MapRoomEntity> rooms = new(roomsById.Count);
        foreach (NitroxId roomId in roomsById.Keys.ToArray())
        {
            if (TryGetRoom(roomId, out MapRoomEntity? room))
            {
                rooms.Add(room);
            }
        }
        return rooms;
    }

    private MapRoomEntity? FindRoom(Optional<NitroxId> roomId) => roomId.HasValue && TryGetRoom(roomId.Value, out MapRoomEntity? room) ? room : null;

    private bool IsWorldCamera(NitroxId cameraId) => TryGetWorldCamera(cameraId, out _);

    private bool TryGetWorldCamera(NitroxId cameraId, [NotNullWhen(true)] out WorldEntity? camera) =>
        entityRegistry.TryGetEntityById(cameraId, out camera) && MAP_ROOM_CAMERA_TECH_TYPE.Equals(camera.TechType);

    internal static bool IsCamera(Entity? entity) => entity != null && MAP_ROOM_CAMERA_TECH_TYPE.Equals(entity.TechType);

    private CameraView GetCamera(NitroxId? cameraId)
    {
        if (cameraId == null || !entityRegistry.TryGetEntityById(cameraId, out Entity? entity) || !IsCamera(entity))
        {
            return new CameraView(null, new MapRoomCameraMetadata(), null);
        }
        MapRoomEntity? dockedRoom = entity is WorldEntity && entity.ParentId != null && TryGetRoom(entity.ParentId, out MapRoomEntity? room) ? room : null;
        return new CameraView(entity, ReadState(entity), dockedRoom);
    }

    private ValueTask ReplyAsync<T>(Player player, T packet) where T : Packet => packetSender.SendPacketAsync(packet, player.SessionId);

    private ValueTask SendToAllAsync<T>(T packet) where T : Packet => packetSender.SendPacketToAllAsync(packet);

    private ValueTask SendToOthersAsync<T>(Player player, T packet) where T : Packet => packetSender.SendPacketToOthersAsync(packet, player.SessionId);

    private readonly struct Hold(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }

    private readonly record struct CameraView(Entity? Entity, MapRoomCameraMetadata State, MapRoomEntity? DockedRoom)
    {
        public bool Exists => Entity != null;

        // Null if the camera is in an inventory or does not exist
        public WorldEntity? WorldCamera => Entity as WorldEntity;

        public bool IsLooseWorldCamera => Entity is WorldEntity && DockedRoom == null;

        public int DockedSlot => DockedRoom != null ? State.DockingIndex : MapRoomCameraMetadata.NOT_DOCKED;
    }
}
