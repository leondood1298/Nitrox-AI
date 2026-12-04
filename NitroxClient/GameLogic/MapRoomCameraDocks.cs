using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Which Scanner Room camera sits in which dock. On the server a docked camera is a child entity of its room; in the
///     game it is an object of its own that the dock holds on to.
/// </summary>
public sealed class MapRoomCameraDocks(IPacketSender packetSender, SimulationOwnership simulationOwnership, ScannerRoomClientDiagnostics diagnostics)
{
    // Far less than the docks of a room are apart, and assumed to be more than a dock's position differs by between clients
    private const float DOCK_POSITION_SORT_TOLERANCE = 0.01f;

    // Finding a dock's room walks the whole base, which would otherwise happen for every camera every frame
    private readonly ConditionalWeakTable<MapRoomCameraDocking, DockPlace> placesByDock = new();

    // If the server refuses an undock, the camera goes back there
    private readonly Dictionary<NitroxId, MapRoomCameraDocking> lastDockByCameraId = [];

    // A camera spawns with the dock it had when its entity was sent, which can be older than these
    private readonly Dictionary<NitroxId, MapRoomCameraDocked> pendingDocks = [];

    public bool TryGetPlace(MapRoomCameraDocking dockingPoint, out MapRoomFunctionality mapRoom, out int dockingIndex)
    {
        mapRoom = null;
        dockingIndex = MapRoomCameraMetadata.NOT_DOCKED;
        if (!dockingPoint)
        {
            return false;
        }
        DockPlace place = placesByDock.GetOrCreateValue(dockingPoint);
        if (!place.Room)
        {
            place.Room = FindRoom(dockingPoint);
            place.DockingIndex = place.Room ? GetDockingPoints(place.Room).IndexOf(dockingPoint) : MapRoomCameraMetadata.NOT_DOCKED;
        }
        mapRoom = place.Room;
        dockingIndex = place.DockingIndex;
        return mapRoom && dockingIndex >= 0;
    }

    public int GetDockingIndex(MapRoomCamera camera) => TryGetPlace(camera.dockingPoint, out _, out int dockingIndex) ? dockingIndex : MapRoomCameraMetadata.NOT_DOCKED;

    // The game has no order of docks, so they are sorted by where they are, which is the same on every client
    public static List<MapRoomCameraDocking> GetDockingPoints(MapRoomFunctionality mapRoom)
    {
        List<MapRoomCameraDocking> dockingPoints = [];
        if (!mapRoom)
        {
            return dockingPoints;
        }
        Base parentBase = mapRoom.GetComponentInParent<Base>();
        if (parentBase)
        {
            foreach (MapRoomCameraDocking dockingPoint in parentBase.GetComponentsInChildren<MapRoomCameraDocking>(true))
            {
                if (dockingPoint && FindRoom(dockingPoint) == mapRoom)
                {
                    dockingPoints.Add(dockingPoint);
                }
            }
        }
        if (dockingPoints.Count == 0)
        {
            dockingPoints.AddRange(mapRoom.GetComponentsInChildren<MapRoomCameraDocking>(true));
        }
        dockingPoints.Sort((a, b) => CompareWorldPosition(a.transform.position, b.transform.position));
        return dockingPoints;
    }

    public void CameraDocked(MapRoomCameraDocking dockingPoint, MapRoomCamera camera)
    {
        if (PacketSuppressor<MapRoomCameraDocked>.IsSuppressed || !camera || !camera.TryGetNitroxId(out NitroxId cameraId))
        {
            return;
        }
        if (!TryGetPlace(dockingPoint, out MapRoomFunctionality mapRoom, out int dockingIndex) || !mapRoom.TryGetNitroxId(out NitroxId mapRoomId))
        {
            return;
        }
        // The game docks a camera that drifts into a dock on every client that sees it; only the simulating client reports it
        if (!simulationOwnership.HasAnyLockType(cameraId))
        {
            return;
        }
        lastDockByCameraId.Remove(cameraId);
        packetSender.Send(new MapRoomCameraDocked(cameraId, mapRoomId, dockingIndex));
        diagnostics.Record("dock_publish", "ok", cameraId, mapRoomId, slot: dockingIndex);
    }

    public void CameraUndocked(MapRoomCameraDocking dockingPoint, MapRoomCamera camera)
    {
        if (PacketSuppressor<MapRoomCameraUndocked>.IsSuppressed || !camera || !camera.TryGetNitroxId(out NitroxId cameraId))
        {
            return;
        }
        if (!TryGetPlace(dockingPoint, out MapRoomFunctionality mapRoom, out int dockingIndex) || !mapRoom.TryGetNitroxId(out NitroxId mapRoomId))
        {
            return;
        }
        // Picking up a camera someone else simulates also undocks it; the server does that itself on the pickup
        if (!simulationOwnership.HasAnyLockType(cameraId))
        {
            return;
        }
        lastDockByCameraId[cameraId] = dockingPoint;
        packetSender.Send(new MapRoomCameraUndocked(cameraId, mapRoomId));
        diagnostics.Record("undock_publish", "ok", cameraId, mapRoomId, slot: dockingIndex);
    }

    public void ProcessDocked(MapRoomCameraDocked packet)
    {
        if (!NitroxEntity.TryGetComponentFrom(packet.CameraId, out MapRoomCamera camera) ||
            !NitroxEntity.TryGetComponentFrom(packet.MapRoomId, out MapRoomFunctionality mapRoom))
        {
            pendingDocks[packet.CameraId] = packet;
            diagnostics.Record("dock_apply", "pending", packet.CameraId, packet.MapRoomId, slot: packet.DockingIndex, reason: "waiting_object");
            return;
        }
        pendingDocks.Remove(packet.CameraId);
        Dock(camera, mapRoom, packet.DockingIndex);
        diagnostics.Record("dock_apply", "ok", packet.CameraId, packet.MapRoomId, slot: packet.DockingIndex);
    }

    public void ProcessUndocked(MapRoomCameraUndocked packet)
    {
        pendingDocks.Remove(packet.CameraId);
        if (NitroxEntity.TryGetComponentFrom(packet.CameraId, out MapRoomCamera camera))
        {
            Undock(camera);
            diagnostics.Record("undock_apply", "ok", packet.CameraId, packet.MapRoomId);
        }
    }

    // Called when the camera spawns, and when the server refused a dock or undock
    public void ApplyDockingIndex(MapRoomCamera camera, int dockingIndex)
    {
        if (camera.TryGetNitroxId(out NitroxId spawnedCameraId) && pendingDocks.TryGetValue(spawnedCameraId, out MapRoomCameraDocked pendingDock))
        {
            ProcessDocked(pendingDock);
            return;
        }
        if (dockingIndex < 0)
        {
            Undock(camera);
            return;
        }
        if (camera.pickupAble && camera.pickupAble.attached)
        {
            // In an inventory: the answer to an undock can arrive after the pickup that followed it
            return;
        }
        if (camera.dockingPoint && TryGetPlace(camera.dockingPoint, out _, out int currentIndex) && currentIndex == dockingIndex)
        {
            return;
        }
        // The spawner puts a camera under its room's object; one we undocked and the server did not goes back where it was
        MapRoomFunctionality mapRoom = camera.transform.parent ? camera.transform.parent.GetComponent<MapRoomFunctionality>() : null;
        if (!mapRoom && camera.TryGetNitroxId(out NitroxId cameraId) && lastDockByCameraId.TryGetValue(cameraId, out MapRoomCameraDocking lastDock))
        {
            TryGetPlace(lastDock, out mapRoom, out _);
        }
        if (mapRoom)
        {
            Dock(camera, mapRoom, dockingIndex);
        }
    }

    // As MapRoomCameraDocking.Start, which does not run in multiplayer; only the client building the room does this
    public void CreateDefaultCameras(MapRoomFunctionality mapRoom)
    {
        foreach (MapRoomCameraDocking dockingPoint in GetDockingPoints(mapRoom))
        {
            if (dockingPoint.camera || !dockingPoint.cameraPrefab)
            {
                continue;
            }
            GameObject cameraObject = Object.Instantiate(dockingPoint.cameraPrefab);
            CrafterLogic.NotifyCraftEnd(cameraObject, TechType.MapRoomCamera);
            NitroxEntity.SetNewId(cameraObject, new NitroxId());
            using (PacketSuppressor<MapRoomCameraDocked>.Suppress())
            {
                dockingPoint.DockCamera(cameraObject.GetComponent<MapRoomCamera>());
            }
        }
    }

    public static List<GlobalRootEntity> GetCameraEntities(MapRoomFunctionality mapRoom, NitroxId mapRoomId)
    {
        List<GlobalRootEntity> cameras = [];
        List<MapRoomCameraDocking> dockingPoints = GetDockingPoints(mapRoom);
        for (int dockingIndex = 0; dockingIndex < dockingPoints.Count; dockingIndex++)
        {
            MapRoomCamera camera = dockingPoints[dockingIndex].camera;
            if (!camera || !camera.TryGetNitroxId(out NitroxId cameraId) || !camera.TryGetComponent(out PrefabIdentifier prefabIdentifier))
            {
                continue;
            }
            // The server keeps light, battery, health and number; it only takes the dock from here
            cameras.Add(new GlobalRootEntity(camera.transform.ToWorldDto(), (int)LargeWorldEntity.CellLevel.Global, prefabIdentifier.ClassId, true, cameraId,
                TechType.MapRoomCamera.ToDto(), new MapRoomCameraMetadata(dockingIndex: dockingIndex), mapRoomId, []));
        }
        return cameras;
    }

    public static List<Entity> GetCameraEntities(MapRoomEntity mapRoom) =>
        mapRoom.ChildEntities.FindAll(child => child is GlobalRootEntity && TechType.MapRoomCamera.ToDto().Equals(child.TechType));

    public bool MayDockByItself(Collider other)
    {
        MapRoomCamera camera = other ? other.GetComponent<MapRoomCamera>() : null;
        return !camera || !camera.TryGetNitroxId(out NitroxId cameraId) || simulationOwnership.HasAnyLockType(cameraId);
    }

    // A camera a remote player controlled has a non-kinematic rigidbody; in a dock it would be pushed around
    public static void SettleInDock(GameObject cameraObject)
    {
        if (cameraObject && cameraObject.TryGetComponent(out MapRoomCamera camera) && camera.dockingPoint && camera.rigidBody)
        {
            camera.rigidBody.isKinematic = true;
        }
    }

    private static void Dock(MapRoomCamera camera, MapRoomFunctionality mapRoom, int dockingIndex)
    {
        List<MapRoomCameraDocking> dockingPoints = GetDockingPoints(mapRoom);
        if (dockingIndex >= dockingPoints.Count)
        {
            return;
        }
        MapRoomCameraDocking dockingPoint = dockingPoints[dockingIndex];
        if (dockingPoint.camera == camera && dockingPoint.cameraDocked)
        {
            return;
        }
        using (PacketSuppressor<MapRoomCameraDocked>.Suppress())
        using (PacketSuppressor<MapRoomCameraUndocked>.Suppress())
        {
            if (camera.dockingPoint)
            {
                camera.dockingPoint.UndockCamera();
            }
            if (dockingPoint.camera)
            {
                // The server has this dock for the camera that is to go in
                dockingPoint.UndockCamera();
            }
            // In the game a camera is never a child of its dock or its room, and lives on when either is destroyed.
            camera.transform.SetParent(LargeWorldStreamer.main ? LargeWorldStreamer.main.globalRoot.transform : null, true);
            dockingPoint.DockCamera(camera);
        }
        SettleInDock(camera.gameObject);
    }

    private static void Undock(MapRoomCamera camera)
    {
        if (!camera.dockingPoint)
        {
            return;
        }
        using (PacketSuppressor<MapRoomCameraUndocked>.Suppress())
        {
            camera.dockingPoint.UndockCamera();
        }
    }

    private static MapRoomFunctionality FindRoom(MapRoomCameraDocking dockingPoint)
    {
        Base parentBase = dockingPoint.GetComponentInParent<Base>();
        if (parentBase)
        {
            MapRoomFunctionality closestRoom = null;
            float closestSqrDistance = float.MaxValue;
            Vector3 position = dockingPoint.transform.position;
            foreach (MapRoomFunctionality room in parentBase.GetComponentsInChildren<MapRoomFunctionality>(true))
            {
                float sqrDistance = (room.transform.position - position).sqrMagnitude;
                if (sqrDistance < closestSqrDistance)
                {
                    closestSqrDistance = sqrDistance;
                    closestRoom = room;
                }
            }
            if (closestRoom)
            {
                return closestRoom;
            }
        }
        return dockingPoint.GetComponentInParent<MapRoomFunctionality>();
    }

    // Within the tolerance positions count as the same, so clients whose floats differ slightly agree on the order
    internal static int CompareWorldPosition(Vector3 a, Vector3 b)
    {
        if (Mathf.Abs(a.x - b.x) > DOCK_POSITION_SORT_TOLERANCE)
        {
            return a.x.CompareTo(b.x);
        }
        if (Mathf.Abs(a.y - b.y) > DOCK_POSITION_SORT_TOLERANCE)
        {
            return a.y.CompareTo(b.y);
        }
        return a.z.CompareTo(b.z);
    }

    private sealed class DockPlace
    {
        public MapRoomFunctionality Room;
        public int DockingIndex = MapRoomCameraMetadata.NOT_DOCKED;
    }
}
