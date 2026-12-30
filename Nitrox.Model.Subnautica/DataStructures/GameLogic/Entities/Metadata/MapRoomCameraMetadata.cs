using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

[Serializable]
[DataContract]
public class MapRoomCameraMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public int CameraNumber { get; }

    [DataMember(Order = 2)]
    public bool LightOn { get; }

    [DataMember(Order = 3)]
    public float Health { get; }

    [IgnoreConstructor]
    protected MapRoomCameraMetadata()
    {
        //Constructor for serialization. Has to be "protected" for json serialization.
    }

    public MapRoomCameraMetadata(int cameraNumber, bool lightOn, float health)
    {
        CameraNumber = cameraNumber;
        LightOn = lightOn;
        Health = health;
    }

    public override string ToString()
    {
        return $"[{nameof(MapRoomCameraMetadata)} CameraNumber: {CameraNumber}, LightOn: {LightOn}, Health: {Health}]";
    }
}
