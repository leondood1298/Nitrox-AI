using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;

[Serializable, DataContract]
public class MapRoomEntity : GlobalRootEntity
{
    // Submarine/Build/MapRoomCamera.prefab
    private const string CAMERA_CLASS_ID = "733fd479-0760-4bc2-a03e-281cbf02bfa4";
    private const float CAMERA_MAX_HEALTH = 400;
    private const string CAMERA_BATTERY_SLOT_PATH = "BatterySlot";
    private const string FABRICATOR_PATH = "MapRoomFabricatorSpawn/MapRoomFabricator(Clone)";
    private static readonly string[] dockingPointPaths = ["dockingPoint1", "dockingPoint2"];

    [DataMember(Order = 1)]
    public NitroxInt3 Cell { get; set; }

    [IgnoreConstructor]
    protected MapRoomEntity()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public MapRoomEntity(NitroxId id, NitroxId parentId, NitroxInt3 cell)
    {
        Id = id;
        ParentId = parentId;
        Cell = cell;

        Transform = new();
        // Set to true to prevent movement simulation
        SpawnedByServer = true;
    }

    /// <remarks>
    /// Used for deserialization.
    /// <see cref="WorldEntity.SpawnedByServer"/> is set to true to prevent movement simulation
    /// </remarks>
    public MapRoomEntity(NitroxInt3 cell, NitroxTransform transform, int level, string classId, bool spawnedByServer, NitroxId id, NitroxTechType techType, EntityMetadata metadata, NitroxId parentId, List<Entity> childEntities) :
        base(transform, level, classId, true, id, techType, metadata, parentId, childEntities)
    {
        Cell = cell;
    }

    /// <summary>
    ///     The parts a newly built scanner room has: two docks, each with a camera, and a fabricator.
    ///     Their ids are derived from the room's id, so that the server and every client know them by the same ids.
    /// </summary>
    /// <param name="mapRoomId">The room's id</param>
    /// <param name="cameraCount">How many cameras there are already. The game numbers new cameras from there.</param>
    public static List<Entity> CreateDefaultChildren(NitroxId mapRoomId, int cameraCount)
    {
        List<Entity> children = [];
        NitroxId lastId = mapRoomId;
        foreach (string dockingPointPath in dockingPointPaths)
        {
            NitroxId dockId = lastId.Increment();
            NitroxId cameraId = dockId.Increment();
            NitroxId batteryId = cameraId.Increment();
            lastId = batteryId;
            cameraCount++;

            InstalledBatteryEntity battery = CreateCameraBattery(batteryId, cameraId);
            NitroxTransform transform = new(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One);
            GlobalRootEntity camera = new(transform, GLOBAL_ROOT_LEVEL, CAMERA_CLASS_ID, true, cameraId, new NitroxTechType("MapRoomCamera"), new MapRoomCameraMetadata(cameraCount, false, CAMERA_MAX_HEALTH), dockId, [battery]);
            children.Add(new PathBasedChildEntity(dockingPointPath, dockId, null, null, mapRoomId, [camera]));
        }
        children.Add(new PathBasedChildEntity(FABRICATOR_PATH, lastId.Increment(), null, null, mapRoomId, []));
        return children;
    }

    public static InstalledBatteryEntity CreateCameraBattery(NitroxId batteryId, NitroxId cameraId)
    {
        return new InstalledBatteryEntity("", CAMERA_BATTERY_SLOT_PATH, batteryId, new NitroxTechType("Battery"), null, cameraId, []);
    }

    public override string ToString()
    {
        return $"[MapRoomEntity Id: {Id}, Cell: {Cell}]";
    }
}
