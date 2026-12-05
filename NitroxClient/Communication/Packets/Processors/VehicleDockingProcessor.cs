using System.Collections;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.Vehicles;
using NitroxClient.Unity.Helper;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class VehicleDockingProcessor(Vehicles vehicles) : IClientPacketProcessor<VehicleDocking>
{
    // Longer than the game's undocking and than a refusal's way back from the server
    private const float MAX_WAIT_FOR_BAY_SECONDS = 10f;

    private readonly Vehicles vehicles = vehicles;

    public Task Process(ClientProcessorContext context, VehicleDocking packet)
    {
        if (!NitroxEntity.TryGetComponentFrom(packet.VehicleId, out Vehicle vehicle))
        {
            Log.Error($"[{nameof(VehicleDockingProcessor)}] could not find Vehicle component on {packet.VehicleId}");
            return Task.CompletedTask;
        }

        if (!NitroxEntity.TryGetComponentFrom(packet.DockId, out VehicleDockingBay dockingBay))
        {
            Log.Error($"[{nameof(VehicleDockingProcessor)}] could not find VehicleDockingBay component on {packet.DockId}");
            return Task.CompletedTask;
        }

        if (dockingBay.GetDockedVehicle() == vehicle)
        {
            // Already docked there, e.g. from the snapshot this packet was held for
            vehicles.SetOnPilotMode(packet.VehicleId, packet.SessionId, false);
            return Task.CompletedTask;
        }

        int dockingNumber = vehicles.BeginRemoteDocking(vehicle, dockingBay);
        VehicleMovementReplicator vehicleMovementReplicator = vehicle.GetComponent<VehicleMovementReplicator>();
        vehicle.StartCoroutine(DelayAnimationAndDisablePiloting(vehicle, vehicleMovementReplicator, dockingBay, packet.VehicleId, packet.SessionId, dockingNumber));
        return Task.CompletedTask;
    }

    private IEnumerator DelayAnimationAndDisablePiloting(Vehicle vehicle, VehicleMovementReplicator vehicleMovementReplicator, VehicleDockingBay vehicleDockingBay, NitroxId vehicleId,
                                                         SessionId sessionId, int dockingNumber)
    {
        // Consider the vehicle movement latency (we don't teleport the vehicle to the docking position)
        if (vehicleMovementReplicator)
        {
            // NB: We don't have a lifetime ahead of us
            float waitTime = Mathf.Clamp(vehicleMovementReplicator.MaxAllowedLatency, 0f, 2f);
            yield return new WaitForSeconds(waitTime);
        }
        else
        {
            yield return Yielders.WaitFor1Second;
        }

        // The server gave this vehicle the bay, so another vehicle in it is on its way out (our refused docking or an undocking).
        // Docking over it would leave two vehicles marked docked in one bay.
        float waited = 0f;
        while (vehicleDockingBay && vehicles.IsRemoteDockingCurrent(vehicle, dockingNumber) && Vehicles.GetOtherVehicleInBay(vehicleDockingBay, vehicle) &&
               waited < MAX_WAIT_FOR_BAY_SECONDS)
        {
            yield return null;
            waited += Time.deltaTime;
        }

        // Undocked meanwhile (e.g. both were held during loading), or the bay was destroyed
        if (!vehicles.IsRemoteDockingCurrent(vehicle, dockingNumber) || !vehicleDockingBay)
        {
            yield break;
        }
        vehicles.EndRemoteDocking(vehicle);

        Vehicle stillInBay = Vehicles.GetOtherVehicleInBay(vehicleDockingBay, vehicle);
        if (stillInBay)
        {
            Log.Warn($"[{nameof(VehicleDockingProcessor)}] Bay of {vehicleDockingBay.GetSubRoot().name} still held {stillInBay.name} when {vehicleId} docked there; sending it out");
            Vehicles.SendOutOfBay(vehicleDockingBay, stillInBay);
        }

        // DockVehicle sets the rigid body kinematic of the vehicle to true, we don't want that behaviour
        // Therefore disable kinematic (again) to remove the bouncing behavior
        Vehicles.DockWithoutPlayer(vehicleDockingBay, vehicle);
        vehicle.useRigidbody.isKinematic = false;

        yield return Yielders.WaitFor2Seconds;
        vehicles.SetOnPilotMode(vehicleId, sessionId, false);
    }
}
