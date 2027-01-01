using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor;

public class PowerSourceMetadataProcessor : EntityMetadataProcessor<PowerSourceMetadata>
{
    public override void ProcessMetadata(GameObject gameObject, PowerSourceMetadata metadata)
    {
        if (gameObject.TryGetComponent(out PowerSource powerSource))
        {
            // Not PowerSource.SetPower, which only the simulating client may run (PowerSource_SetPower_Patch)
            powerSource.power = Mathf.Clamp(metadata.Power, 0f, powerSource.maxPower);
            BasePowerSources.SetFuelConsumed(powerSource, metadata.SourceType, metadata.FuelConsumed);
            // The game only ever raises the temperature, so a restored thermal plant would forget its peak
            if (metadata.Temperature > 0f && gameObject.TryGetComponent(out ThermalPlant thermalPlant))
            {
                thermalPlant.temperature = Mathf.Max(thermalPlant.temperature, metadata.Temperature);
            }
            RecordApply(gameObject.TryGetNitroxId(out NitroxId sourceId) ? sourceId : null, metadata, true);
        }
        else
        {
            Log.Error($"Could not find PowerSource on {gameObject.name}");
            RecordApply(gameObject.TryGetNitroxId(out NitroxId sourceId) ? sourceId : null, metadata, false);
        }
    }

    // Diagnostics: states applied while joining, and afterwards the server's answers to refused states
    private void RecordApply(NitroxId? sourceId, PowerSourceMetadata metadata, bool objectFound)
    {
        if (!Multiplayer.Active)
        {
            return;
        }
        bool initialSyncCompleted = Multiplayer.Main && Multiplayer.Main.InitialSyncCompleted;
        bool waitScreenWaiting = WaitScreen.IsWaiting;
        if (!initialSyncCompleted || waitScreenWaiting)
        {
            Resolve<BasePowerClientDiagnostics>().RecordSourceApply(sourceId, metadata, objectFound, initialSyncCompleted, waitScreenWaiting, "metadata");
            return;
        }
        // The simulating client is only sent its source's state when the server refused its own
        if (sourceId != null && Resolve<SimulationOwnership>().HasAnyLockType(sourceId) && !BasePowerSources.IsRebuildingBases())
        {
            Resolve<BasePowerClientDiagnostics>().RecordSourceRejected(sourceId, metadata, "server_restored_stored_state");
        }
    }
}
