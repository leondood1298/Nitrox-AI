using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

/// <summary>
///     A Scanner Room camera's state; it stays with the camera when docked, loose in the world or in an inventory.
/// </summary>
[Serializable]
[DataContract]
public class MapRoomCameraMetadata : EntityMetadata
{
    // Assumed battery capacity and LiveMixin health of a new camera (prefab data, not confirmed); the server refuses reports above them
    public const float MAX_ENERGY = 100f;
    public const float MAX_HEALTH = 400f;

    public const int DOCK_COUNT = 2;

    public const int NOT_DOCKED = -1;

    [DataMember(Order = 1)]
    public bool LightOn { get; }

    [DataMember(Order = 2)]
    public float Energy { get; }

    [DataMember(Order = 3)]
    public float Health { get; }

    // Unique in the world, as every screen cycles through all cameras; assigned once by the server, 0 until then
    [DataMember(Order = 4)]
    public int CameraNumber { get; }

    // Only the server changes it
    [DataMember(Order = 5)]
    public int DockingIndex { get; }

    public bool IsDocked => DockingIndex >= 0;

    [IgnoreConstructor]
    protected MapRoomCameraMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public MapRoomCameraMetadata(bool lightOn = false, float energy = MAX_ENERGY, float health = MAX_HEALTH, int cameraNumber = 0, int dockingIndex = NOT_DOCKED)
    {
        LightOn = lightOn;
        Energy = energy;
        Health = health;
        CameraNumber = cameraNumber;
        DockingIndex = dockingIndex;
    }

    public MapRoomCameraMetadata WithLight(bool lightOn) => new(lightOn, Energy, Health, CameraNumber, DockingIndex);

    public MapRoomCameraMetadata WithComponents(float energy, float health) => new(LightOn, energy, health, CameraNumber, DockingIndex);

    public MapRoomCameraMetadata WithCameraNumber(int cameraNumber) => new(LightOn, Energy, Health, cameraNumber, DockingIndex);

    public MapRoomCameraMetadata WithDockingIndex(int dockingIndex) => new(LightOn, Energy, Health, CameraNumber, dockingIndex);

    // A component change is only reported when it crosses into another band
    public static int GetComponentBand(float value, float maximum) => value switch
    {
        <= 0f => 0,
        _ when value <= maximum * 0.1f => 10,
        _ when value <= maximum * 0.25f => 25,
        _ when value <= maximum * 0.5f => 50,
        _ when value <= maximum * 0.75f => 75,
        _ => 100
    };

    public override string ToString()
    {
        return $"[{nameof(MapRoomCameraMetadata)} Number: {CameraNumber}, DockingIndex: {DockingIndex}, LightOn: {LightOn}, Energy: {Energy}, Health: {Health}]";
    }
}
