using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;

namespace NitroxClient.GameLogic;

/// <summary>
///     Light, battery and health of Scanner Room cameras. The client flying a camera changes its light, the simulating client its battery and health.
///     What we decide is never taken back from the server: our own report coming back is older than the game's state by then.
/// </summary>
public sealed partial class MapRoomCameraStates
{
    private const float ENERGY_REPORT_THRESHOLD = 0.5f;
    private const float HEALTH_REPORT_THRESHOLD = 0.05f;

    private readonly IPacketSender packetSender;
    private readonly SimulationOwnership simulationOwnership;
    private readonly ScannerRoomClientDiagnostics diagnostics;

    // What the server and we last told each other; a camera picked up or dropped gets a new object with its prefab's values.
    private readonly Dictionary<NitroxId, Known> knownByCameraId = [];

    internal MapRoomCameraStates(IPacketSender packetSender, SimulationOwnership simulationOwnership, ScannerRoomClientDiagnostics diagnostics)
    {
        this.packetSender = packetSender;
        this.simulationOwnership = simulationOwnership;
        this.diagnostics = diagnostics;
    }

    internal void Apply<TCamera>(TCamera camera, MapRoomCameraMetadata state) where TCamera : ICamera
    {
        bool known = knownByCameraId.TryGetValue(camera.Id, out Known previous) && ReferenceEquals(previous.Body, camera.Body);
        // A new object knows nothing yet, whoever simulates it.
        bool takeComponents = !known || !simulationOwnership.HasAnyLockType(camera.Id);
        bool takeLight = !known || !simulationOwnership.HasExclusiveLock(camera.Id);
        if (takeComponents)
        {
            camera.ApplyComponents(state.Energy, state.Health);
            diagnostics.RecordComponentApplied(camera.Id, state.Energy, state.Health, true);
        }
        if (takeLight)
        {
            if (!known || previous.LightOn != state.LightOn)
            {
                diagnostics.Record("light_apply", "ok", camera.Id, reason: state.LightOn ? "on" : "off");
            }
            camera.LightOn = state.LightOn;
        }
        knownByCameraId[camera.Id] = new Known(camera.Body, takeLight ? state.LightOn : previous.LightOn, takeComponents ? state.Energy : previous.Energy,
            takeComponents ? state.Health : previous.Health, state.CameraNumber, state.DockingIndex);
    }

    internal void ReportIfChanged<TCamera>(TCamera camera) where TCamera : ICamera
    {
        if (!simulationOwnership.HasAnyLockType(camera.Id))
        {
            return;
        }
        // Before the server's state is applied the object shows its prefab's values, and no energy while its battery is put in.
        if (!knownByCameraId.TryGetValue(camera.Id, out Known known) || !ReferenceEquals(known.Body, camera.Body) || !camera.CanReport)
        {
            return;
        }
        // Unless we fly the camera, the light is sent as the server has it so the report does not look like a light switch.
        bool lightOn = simulationOwnership.HasExclusiveLock(camera.Id) ? camera.LightOn : known.LightOn;
        float energy = camera.Energy;
        float health = camera.Health;
        if (lightOn == known.LightOn && !HasChangedEnough(known.Energy, energy, camera.EnergyCapacity, ENERGY_REPORT_THRESHOLD) &&
            !HasChangedEnough(known.Health, health, camera.MaxHealth, HEALTH_REPORT_THRESHOLD))
        {
            return;
        }
        knownByCameraId[camera.Id] = known with { LightOn = lightOn, Energy = energy, Health = health };
        // The number and the dock are the server's; it ignores what is sent for them.
        packetSender.Send(new EntityMetadataUpdate(camera.Id, new MapRoomCameraMetadata(lightOn, energy, health, known.CameraNumber, known.DockingIndex)));
    }

    // Reaching empty or full is always reported: the step that gets there is mostly smaller than the threshold.
    internal static bool HasChangedEnough(float known, float current, float maximum, float threshold) =>
        Math.Abs(known - current) >= threshold || current != known && (current <= 0f || current >= maximum);

    // A camera's health is the simulating client's to change, like a vehicle's. A remote repair is passed to it (see Welder_Weld_Patch).
    internal bool ChangesHealthHere(NitroxId cameraId, bool applyingServerState) => applyingServerState || simulationOwnership.HasAnyLockType(cameraId);

    // A destroyed camera reports zero health before it is removed (see LiveMixin_Kill_Patch); one removed otherwise still has health.
    internal static bool WasKilled(float reportedHealth) =>
        reportedHealth < HEALTH_REPORT_THRESHOLD;

    internal interface ICamera
    {
        NitroxId Id { get; }

        object Body { get; }

        bool LightOn { get; set; }
        float Energy { get; }
        float Health { get; }

        float EnergyCapacity { get; }

        float MaxHealth { get; }

        bool CanReport { get; }

        void ApplyComponents(float energy, float health);
    }

    private readonly record struct Known(object Body, bool LightOn, float Energy, float Health, int CameraNumber, int DockingIndex);
}
