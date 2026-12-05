using System;
using FMOD.Studio;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic.FMOD;

namespace NitroxClient.GameLogic;

/// <summary>
///     The part that recharges a camera in a dock.
/// </summary>
public sealed partial class MapRoomCameraStates
{
    // As in MapRoomCamera.UpdateEnergyRecharge
    private const float DOCK_CHARGE_FRACTION_PER_UPDATE = 0.1f;

    private readonly BasePowerConsumptionForwarder powerConsumptionForwarder;

    // Stands in for MapRoomCamera.UpdateEnergyRecharge, which every client would run, each taking energy from the base
    public void UpdateEnergyRecharge(MapRoomCamera camera)
    {
        // The base power the camera draws is reported to the client simulating the power sources
        powerConsumptionForwarder.EnterConsumer();
        try
        {
            Recharge(camera);
        }
        finally
        {
            powerConsumptionForwarder.ExitConsumer();
        }
    }

    internal static float CalculateDockCharge(float current, float capacity)
    {
        if (capacity <= 0f || current >= capacity)
        {
            return 0f;
        }
        return Math.Min(capacity - Math.Max(0f, current), capacity * DOCK_CHARGE_FRACTION_PER_UPDATE);
    }

    internal static bool IsRechargedByAnotherPlayer(float reportedEnergy, float capacity, bool basePowered) =>
        // The last bit of a charge can stay unreported: a report needs a change of at least ENERGY_REPORT_THRESHOLD
        basePowered && capacity - reportedEnergy >= ENERGY_REPORT_THRESHOLD;

    private void Recharge(MapRoomCamera camera)
    {
        if (!CanSimulateDockedCamera(camera))
        {
            PlayChargingOfAnotherPlayer(camera);
            ReportIfChanged(camera);
            return;
        }

        bool charging = false;
        if (camera.energyMixin.battery != null)
        {
            float current = camera.energyMixin.charge;
            float amount = CalculateDockCharge(current, camera.energyMixin.capacity);
            if (amount > 0f)
            {
                PowerRelay relay = camera.dockingPoint.GetComponentInParent<PowerRelay>();
                float consumed = 0f;
                if (relay)
                {
                    PowerSystem.ConsumeEnergy(relay, amount, out consumed);
                }
                // As in the game, whatever the base supplied is added: ConsumeEnergy returns false for a partial draw but still takes it
                if (!GameModeUtils.RequiresPower())
                {
                    camera.energyMixin.AddEnergy(amount);
                    charging = true;
                }
                else if (consumed > 0f)
                {
                    camera.energyMixin.AddEnergy(consumed);
                    charging = true;
                }
            }
        }
        SetChargingSound(camera, charging);
        ReportIfChanged(camera);
    }

    // The game plays the charging sound only where the camera is recharged; the other clients derive it from the camera's state
    private void PlayChargingOfAnotherPlayer(MapRoomCamera camera)
    {
        bool charging = false;
        if (camera && camera.dockingPoint && camera.energyMixin.battery != null && camera.TryGetNitroxId(out NitroxId _))
        {
            PowerRelay relay = camera.dockingPoint.GetComponentInParent<PowerRelay>();
            bool basePowered = !GameModeUtils.RequiresPower() || relay && relay.GetPower() > 0f;
            charging = IsRechargedByAnotherPlayer(camera.energyMixin.charge, camera.energyMixin.capacity, basePowered);
        }
        using (FMODSystem.SuppressSendingSounds())
        {
            SetChargingSound(camera, charging);
        }
    }

    private static void SetChargingSound(MapRoomCamera camera, bool charging)
    {
        if (!camera)
        {
            return;
        }
        if (charging)
        {
            camera.chargingSound.Play();
        }
        else
        {
            camera.chargingSound.Stop(STOP_MODE.ALLOWFADEOUT);
        }
    }

    private bool CanSimulateDockedCamera(MapRoomCamera camera) =>
        camera && camera.dockingPoint && camera.TryGetNitroxId(out NitroxId cameraId) && simulationOwnership.HasAnyLockType(cameraId);
}
