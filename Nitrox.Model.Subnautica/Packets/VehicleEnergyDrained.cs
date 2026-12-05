using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Energy Lava Larvae simulated here drained from a vehicle another client simulates; that client takes it from the vehicle's cells.
/// </summary>
[Serializable]
public sealed class VehicleEnergyDrained : Packet
{
    public NitroxId VehicleId { get; }
    public float Amount { get; }

    public VehicleEnergyDrained(NitroxId vehicleId, float amount)
    {
        VehicleId = vehicleId;
        Amount = amount;
    }

    public override string ToString()
    {
        return $"[{nameof(VehicleEnergyDrained)} VehicleId: {VehicleId}, Amount: {Amount}]";
    }
}
