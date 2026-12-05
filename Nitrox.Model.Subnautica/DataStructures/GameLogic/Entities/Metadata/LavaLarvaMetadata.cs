using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

// A Lava Larva attached to a vehicle or Cyclops (AttachToVehicle)
[Serializable, DataContract]
public class LavaLarvaMetadata : CreatureMetadata
{
    [DataMember(Order = 1)]
    public bool Attached { get; }

    [DataMember(Order = 2)]
    public NitroxId VehicleId { get; }

    // Index in the vehicle's LavaLarvaTarget.attachPoints
    [DataMember(Order = 3)]
    public int AttachPoint { get; }

    [IgnoreConstructor]
    protected LavaLarvaMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public LavaLarvaMetadata(bool attached, NitroxId vehicleId, int attachPoint, float infectedAmount, float enzymeEndTime = NO_ENZYME, bool hasLeash = false,
                             NitroxVector3 leashPosition = default, bool hasSize = false, float size = 0f, float health = UNKNOWN_HEALTH, float tempDamage = 0f)
        : base(infectedAmount, enzymeEndTime, hasLeash, leashPosition, hasSize, size, health, tempDamage)
    {
        Attached = attached;
        VehicleId = vehicleId;
        AttachPoint = attachPoint;
    }

    public LavaLarvaMetadata Detached()
    {
        return new LavaLarvaMetadata(false, null, -1, InfectedAmount, EnzymeEndTime, HasLeash, LeashPosition, HasSize, Size);
    }

    public override string ToString()
    {
        return $"[{nameof(LavaLarvaMetadata)} Attached: {Attached}, VehicleId: {VehicleId}, AttachPoint: {AttachPoint}, {base.ToString()}]";
    }
}
