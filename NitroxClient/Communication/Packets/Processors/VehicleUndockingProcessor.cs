using System.Collections;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using NitroxClient.Unity.Helper;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class VehicleUndockingProcessor(Vehicles vehicles, PlayerManager remotePlayerManager, IMultiplayerSession multiplayerSession) : IClientPacketProcessor<VehicleUndocking>
{
    private readonly PlayerManager remotePlayerManager = remotePlayerManager;
    private readonly Vehicles vehicles = vehicles;
    private readonly IMultiplayerSession multiplayerSession = multiplayerSession;

    public Task Process(ClientProcessorContext context, VehicleUndocking packet)
    {
        // The vehicle or its base may not be loaded here (out of range, or no longer there when replayed after loading)
        if (!NitroxEntity.TryGetComponentFrom(packet.VehicleId, out Vehicle vehicle) || !NitroxEntity.TryGetComponentFrom(packet.DockId, out VehicleDockingBay vehicleDockingBay))
        {
            Log.Warn($"[{nameof(VehicleUndockingProcessor)}] Vehicle {packet.VehicleId} or dock {packet.DockId} is not loaded here");
            return Task.CompletedTask;
        }
        GameObject vehicleGo = vehicle.gameObject;

        if (Vehicles.IsRefusedDocking(packet.SessionId, multiplayerSession.Reservation.SessionId, packet.UndockingStart))
        {
            // Another vehicle got the bay first. This game's docking may still be drawing the vehicle in (the refusal comes
            // back quicker than the game's docking takes) or may have finished: either way it must end outside the bay.
            Log.Info($"[{nameof(VehicleUndockingProcessor)}] The server gave bay {packet.DockId} to another vehicle; {packet.VehicleId} leaves it");
            vehicles.EndRemoteDocking(vehicle);
            Vehicles.SendOutOfBay(vehicleDockingBay, vehicle);
            vehicles.DockingRefused(vehicle, vehicleDockingBay);
            return Task.CompletedTask;
        }

        using (PacketSuppressor<VehicleUndocking>.Suppress())
        {
            if (packet.UndockingStart)
            {
                StartVehicleUndocking(packet, vehicleGo, vehicle, vehicleDockingBay);
            }
            else
            {
                FinishVehicleUndocking(packet, vehicle, vehicleDockingBay);
            }
        }
        return Task.CompletedTask;
    }

    private static IEnumerator StartUndockingAnimation(VehicleDockingBay vehicleDockingBay)
    {
        yield return Yielders.WaitFor2Seconds;
        vehicleDockingBay.vehicle_docked_param = false;
    }

    private void StartVehicleUndocking(VehicleUndocking packet, GameObject vehicleGo, Vehicle vehicle, VehicleDockingBay vehicleDockingBay)
    {
        // A docking still played here is cancelled: the vehicle is leaving
        if (vehicles.EndRemoteDocking(vehicle) || vehicleDockingBay.GetDockedVehicle() != vehicle)
        {
            // Not docked in this game (e.g. replayed after loading a snapshot that shows it free): nothing to open
            return;
        }
        vehicleDockingBay.subRoot.BroadcastMessage("OnLaunchBayOpening", SendMessageOptions.DontRequireReceiver);
        SkyEnvironmentChanged.Broadcast(vehicleGo, (GameObject)null);

        if (remotePlayerManager.TryFind(packet.SessionId, out RemotePlayer player))
        {
            // It can happen that the player turns in circles around himself in the vehicle. This stops it.
            player.RigidBody.angularVelocity = Vector3.zero;
            vehicles.SetOnPilotMode(packet.VehicleId, packet.SessionId, true);
        }
        vehicleDockingBay.StartCoroutine(StartUndockingAnimation(vehicleDockingBay));

        if (vehicle.TryGetComponent(out MovementReplicator vehicleMovementReplicator))
        {
            vehicleMovementReplicator.ClearBuffer();
            Log.Debug($"[{nameof(VehicleDockingProcessor)}] Clear MovementReplicator on {packet.VehicleId}");
        }
    }

    private void FinishVehicleUndocking(VehicleUndocking packet, Vehicle vehicle, VehicleDockingBay vehicleDockingBay)
    {
        vehicles.EndRemoteDocking(vehicle);
        // The bay may already hold the next vehicle here (docked while this undocking was still played)
        if (vehicleDockingBay.GetDockedVehicle() == vehicle)
        {
            if (vehicleDockingBay.GetSubRoot().isCyclops)
            {
                vehicleDockingBay.SetVehicleUndocked();
            }
            vehicleDockingBay.dockedVehicle = null;
            vehicleDockingBay.CancelInvoke(nameof(VehicleDockingBay.RepairVehicle));
        }
        if (vehicle.docked)
        {
            vehicle.docked = false;
        }
        if (remotePlayerManager.TryFind(packet.SessionId, out RemotePlayer player))
        {
            // Sometimes the player is not set accordingly which stretches the player's model instead of putting them in place
            // after undocking. This fixes it (the player rigid body seems to not be set right sometimes)
            player.SetSubRoot(null);
            player.SetVehicle(null);
            player.SetVehicle(vehicle);
        }
        vehicles.SetOnPilotMode(packet.VehicleId, packet.SessionId, true);

        if (vehicle.TryGetComponent(out MovementReplicator vehicleMovementReplicator))
        {
            vehicleMovementReplicator.enabled = true;
            Log.Debug($"[{nameof(VehicleDockingProcessor)}] Enabled MovementReplicator on {packet.VehicleId}");
        }

        Log.Debug("Set vehicle undocking complete");
    }
}
